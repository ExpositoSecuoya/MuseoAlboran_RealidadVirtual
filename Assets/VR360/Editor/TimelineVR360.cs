using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Debug = UnityEngine.Debug;

namespace VR360.EditorTools
{
    /// <summary>
    /// Timeline de la experiencia para trabajar sin darle a Play: al mover el cursor o reproducir la Timeline
    /// se ve el 360 de ese segundo y las apariciones tal como estarán, y se oye la voz. La locución (clips) y
    /// el recorrido (marcadores) se editan en la Timeline y se copian a la pompa, que es lo que usa el juego.
    /// El fotograma del 360 lo saca ffmpeg en segundo plano: tarda alrededor de un segundo, así que al
    /// reproducir el fondo se actualiza a saltos; la pompa y la voz van fluidas.
    /// </summary>
    [InitializeOnLoad]
    public static class TimelineVR360
    {
        private const string RutaTimeline = "Assets/VR360/Timeline/Experiencia.playable";
        private const string NombreObjeto = "Timeline VR360";
        private const double EsperaFotogramasPropios = 0.4d;

        private static DirectorApariciones s_director;
        private static double s_segundoPedido = -1d;
        private static double s_segundoMostrado = -1d;
        private static double s_segundoEnCurso = -1d;
        private static Process s_proceso;
        private static string s_archivoSalida;

        private static double s_ultimoSegundo = -1d;
        private static double s_ultimoCambio;
        private static bool s_propiosMostrados = true;
        private static readonly List<Texture2D> s_texturasPropias = new();
        private static readonly List<VideoTransparente> s_conTextura = new();

        static TimelineVR360()
        {
            MezcladorVideo360.AlEvaluar = AlEvaluar;
            MezcladorVideo360.AlTerminar = AlTerminar;
            EditorApplication.update += Actualizar;
        }

        [MenuItem("VR360/Timeline de la experiencia")]
        public static void AbrirOCrear()
        {
            PlayableDirector existente = BuscarTimelineEnEscena();
            if (existente == null)
                existente = Crear();
            if (existente == null)
                return;

            AnadirPistasApariciones(existente);
            Selection.activeGameObject = existente.gameObject;
            EditorApplication.ExecuteMenuItem("Window/Sequencing/Timeline");
        }

        public static PlayableDirector BuscarTimelineEnEscena()
        {
            foreach (PlayableDirector director in UnityEngine.Object.FindObjectsByType<PlayableDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (director.playableAsset is TimelineAsset asset && BuscarPista<PistaVideo360>(asset) != null)
                    return director;
            return null;
        }

        /// <summary>Pista de recorrido de la Timeline enlazada a esta aparición, si la hay.</summary>
        public static bool BuscarPistaRecorrido(Aparicion aparicion, out PlayableDirector timeline, out PistaRecorrido pista)
        {
            pista = null;
            timeline = BuscarTimelineEnEscena();
            if (timeline == null)
                return false;

            foreach (TrackAsset candidata in ((TimelineAsset)timeline.playableAsset).GetOutputTracks())
            {
                if (candidata is PistaRecorrido recorrido && timeline.GetGenericBinding(recorrido) as Aparicion == aparicion)
                {
                    pista = recorrido;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Clip de la Timeline que marca cuándo se ve esta aparición (pista de infografía), si lo hay.</summary>
        public static bool BuscarClipAparicion(Aparicion aparicion, out PlayableDirector timeline, out TimelineClip clip)
        {
            clip = null;
            if (!BuscarPistaRecorrido(aparicion, out timeline, out PistaRecorrido pista) || pista is not PistaAparicion)
                return false;

            foreach (TimelineClip candidato in pista.GetClips())
                if (clip == null || candidato.start < clip.start)
                    clip = candidato;
            return clip != null;
        }

        /// <summary>Mueve el clip de la aparición para que empiece en ese segundo, sin cambiar su duración.</summary>
        public static void MoverClipAparicion(PlayableDirector timeline, TimelineClip clip, double segundo)
        {
            Undo.RecordObject(clip.GetParentTrack(), "Mover aparición");
            clip.start = Math.Max(0d, segundo);
            EditorUtility.SetDirty(clip.GetParentTrack());
            Refrescar(timeline);
        }

        /// <summary>
        /// Crea una pista de infografía para cada aparición activa del director que aún no tenga pista (todas
        /// menos la presentadora, que va por tramos de locución), con un clip en su tiempo actual. Así, al
        /// añadir una infografía nueva a la escena basta con abrir la Timeline para poder ajustarla.
        /// </summary>
        public static void AnadirPistasApariciones(PlayableDirector timeline)
        {
            if (timeline.playableAsset is not TimelineAsset asset || timeline.GetGenericBinding(BuscarPista<PistaVideo360>(asset)) is not DirectorApariciones director)
                return;

            var conPista = new HashSet<Aparicion>();
            foreach (TrackAsset pista in asset.GetOutputTracks())
                if (timeline.GetGenericBinding(pista) is Aparicion enlazada)
                    conPista.Add(enlazada);

            int creadas = 0;
            foreach (Aparicion aparicion in director.GetComponentsInChildren<Aparicion>(false))
            {
                if (aparicion is PompaPresentadora || conPista.Contains(aparicion))
                    continue;

                Undo.RegisterCompleteObjectUndo(asset, "Añadir pista de aparición");
                var pista = asset.CreateTrack<PistaAparicion>(null, aparicion.name);
                TimelineClip clip = pista.CreateClip<ClipAparicion>();
                clip.displayName = aparicion.name;
                clip.start = aparicion.Inicio;
                clip.clipIn = aparicion.InicioVideo;
                clip.duration = DuracionEnPantalla(aparicion);
                foreach (Aparicion.Posicion posicion in aparicion.Recorrido)
                    pista.CreateMarker<MarcaPosicion>(posicion.segundo).CopiarDe(posicion);

                Undo.RecordObject(timeline, "Añadir pista de aparición");
                timeline.SetGenericBinding(pista, aparicion);
                creadas++;
            }

            if (creadas == 0)
                return;

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(timeline.gameObject.scene);
            EditorSceneManager.SaveScene(timeline.gameObject.scene);
            Refrescar(timeline);
            Debug.Log($"[VR360] Añadidas {creadas} pistas de apariciones a la Timeline: mueve o estira sus clips para ajustar cuándo se ven.", timeline);
        }

        // Segundos en pantalla: los que tenga puestos o, si dura lo que su vídeo, lo que mide el archivo.
        private static float DuracionEnPantalla(Aparicion aparicion)
        {
            float puesta = new SerializedObject(aparicion).FindProperty("duracion").floatValue;
            if (puesta > 0f)
                return puesta;
            if (aparicion.Video != null && Ffmpeg.LeerInformacion(aparicion.Video.RutaArchivo, out double largo, out _, out _) && largo > 0.1d)
                return Mathf.Max(0.1f, (float)largo - aparicion.InicioVideo);
            return aparicion.DuracionEfectiva;
        }

        /// <summary>Guarda donde está ahora la aparición como posición del recorrido en el cursor de la Timeline.</summary>
        public static void GuardarPosicionEnCursor(Aparicion aparicion, PlayableDirector timeline, PistaRecorrido pista)
        {
            double segundo = timeline.time;
            MarcaPosicion marca = null;
            foreach (IMarker existente in pista.GetMarkers())
                if (existente is MarcaPosicion candidata && Math.Abs(candidata.time - segundo) < 0.25d)
                    marca = candidata;

            if (marca == null)
            {
                Undo.RegisterCompleteObjectUndo(pista, "Añadir posición");
                marca = pista.CreateMarker<MarcaPosicion>(segundo);
            }
            else
            {
                Undo.RecordObject(marca, "Cambiar posición");
            }

            marca.TomarPunto(aparicion.transform.localPosition);
            EditorUtility.SetDirty(marca);
            EditorUtility.SetDirty(pista);
            Refrescar(timeline);
        }

        /// <summary>Quita la posición del recorrido que haya a menos de un cuarto de segundo del cursor.</summary>
        public static bool BorrarPosicionEnCursor(PlayableDirector timeline, PistaRecorrido pista)
        {
            foreach (IMarker existente in pista.GetMarkers())
            {
                if (existente is MarcaPosicion marca && Math.Abs(marca.time - timeline.time) < 0.25d)
                {
                    Undo.RegisterCompleteObjectUndo(pista, "Borrar posición");
                    pista.DeleteMarker(marca);
                    Refrescar(timeline);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Vuelve a crear los clips de locución a partir de los tramos de la pompa (tras recalcularlos).</summary>
        public static void ReconstruirLocucion(PompaPresentadora pompa)
        {
            PlayableDirector timeline = BuscarTimelineEnEscena();
            if (timeline == null)
                return;

            foreach (TrackAsset pista in ((TimelineAsset)timeline.playableAsset).GetOutputTracks())
            {
                if (pista is not PistaLocucion locucion || timeline.GetGenericBinding(locucion) as PompaPresentadora != pompa)
                    continue;

                Undo.RegisterCompleteObjectUndo(locucion, "Reconstruir locución");
                foreach (TimelineClip clip in new List<TimelineClip>(locucion.GetClips()))
                    locucion.DeleteClip(clip);
                CrearClipsLocucion(locucion, pompa);
            }
            Refrescar(timeline);
        }

        private static void Refrescar(PlayableDirector timeline)
        {
            AssetDatabase.SaveAssetIfDirty(timeline.playableAsset);
            if (TimelineEditor.inspectedDirector == timeline)
                TimelineEditor.Refresh(RefreshReason.ContentsModified);
            else
                timeline.RebuildGraph();
            timeline.Evaluate();
        }

        private static PlayableDirector Crear()
        {
            SceneManager sceneManager = UnityEngine.Object.FindFirstObjectByType<SceneManager>();
            DirectorApariciones director = UnityEngine.Object.FindFirstObjectByType<DirectorApariciones>();
            PompaPresentadora pompa = UnityEngine.Object.FindFirstObjectByType<PompaPresentadora>();
            if (sceneManager == null || director == null)
            {
                EditorUtility.DisplayDialog("Timeline VR360", "Abre la escena Main: hace falta el SceneManager y el DirectorApariciones.", "Vale");
                return null;
            }

            string video = sceneManager.idiomas.ResolverUrlVideo();
            if (!Ffmpeg.LeerInformacion(video, out double duracion, out _, out _))
            {
                EditorUtility.DisplayDialog("Timeline VR360", "No puedo leer la duración del vídeo 360 (" + video + "). Hace falta ffmpeg.", "Vale");
                return null;
            }

            var asset = AssetDatabase.LoadAssetAtPath<TimelineAsset>(RutaTimeline);
            if (asset == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RutaTimeline) ?? "Assets");
                asset = ScriptableObject.CreateInstance<TimelineAsset>();
                AssetDatabase.CreateAsset(asset, RutaTimeline);
                asset.editorSettings.frameRate = 30d;
                asset.durationMode = TimelineAsset.DurationMode.FixedLength;
                asset.fixedDuration = duracion;

                var pista360 = asset.CreateTrack<PistaVideo360>(null, "Vídeo 360");
                TimelineClip clip360 = pista360.CreateClip<ClipVideo360>();
                clip360.start = 0d;
                clip360.duration = duracion;
                clip360.displayName = "Vídeo 360";

                LanguageEntry idioma = sceneManager.idiomas.Buscar(sceneManager.idiomaPorDefecto);
                if (idioma != null && idioma.audio != null)
                {
                    var voz = asset.CreateTrack<AudioTrack>(null, $"Voz ({idioma.codigo})");
                    TimelineClip clipVoz = voz.CreateClip(idioma.audio);
                    clipVoz.start = 0d;
                }

                if (pompa != null)
                {
                    CrearClipsLocucion(asset.CreateTrack<PistaLocucion>(null, "Locución de la presentadora"), pompa);
                    var recorrido = asset.CreateTrack<PistaRecorrido>(null, "Recorrido de la presentadora");
                    foreach (Aparicion.Posicion posicion in pompa.Recorrido)
                        recorrido.CreateMarker<MarcaPosicion>(posicion.segundo).CopiarDe(posicion);
                }

                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
            }

            var objeto = new GameObject(NombreObjeto) { tag = "EditorOnly" };
            Undo.RegisterCreatedObjectUndo(objeto, "Crear Timeline VR360");
            var timeline = objeto.AddComponent<PlayableDirector>();
            timeline.playableAsset = asset;
            timeline.playOnAwake = false;
            timeline.extrapolationMode = DirectorWrapMode.Hold;
            foreach (TrackAsset pista in asset.GetOutputTracks())
            {
                if (pista is PistaVideo360)
                    timeline.SetGenericBinding(pista, director);
                else if ((pista is PistaLocucion || pista is PistaRecorrido) && pompa != null)
                    timeline.SetGenericBinding(pista, pompa);
            }

            EditorSceneManager.MarkSceneDirty(objeto.scene);
            EditorSceneManager.SaveScene(objeto.scene);
            Debug.Log($"[VR360] Timeline creada en {RutaTimeline} y enlazada en el objeto '{NombreObjeto}' (solo existe en el Editor).", objeto);
            return timeline;
        }

        private static void CrearClipsLocucion(PistaLocucion pista, PompaPresentadora pompa)
        {
            foreach (PompaPresentadora.Tramo tramo in pompa.Tramos)
            {
                TimelineClip clip = pista.CreateClip<ClipTramo>();
                clip.start = tramo.inicioVoz;
                clip.duration = Mathf.Max(0.1f, tramo.finVoz - tramo.inicioVoz);
                clip.displayName = tramo.nombre;
                ((ClipTramo)clip.asset).CopiarDe(tramo);
            }
        }

        private static T BuscarPista<T>(TimelineAsset asset) where T : TrackAsset
        {
            foreach (TrackAsset pista in asset.GetOutputTracks())
                if (pista is T buscada)
                    return buscada;
            return null;
        }

        // ---------- Vista previa ----------

        private static void AlEvaluar(PlayableDirector timeline, DirectorApariciones director, double segundo)
        {
            s_director = director;
            Sincronizar(timeline);

            Vector3 ojos = director.transform.position;
            director.PublicarCentroUsuario();
            foreach (Aparicion aparicion in director.Apariciones)
                if (aparicion != null && aparicion.isActiveAndEnabled)
                    aparicion.PrevisualizarEn(segundo, ojos);

            if (Math.Abs(segundo - s_ultimoSegundo) > 0.0001d)
            {
                s_ultimoSegundo = segundo;
                s_ultimoCambio = EditorApplication.timeSinceStartup;
                s_propiosMostrados = false;
            }

            s_segundoPedido = segundo;
            SceneView.RepaintAll();
        }

        private static void AlTerminar(DirectorApariciones director)
        {
            // Se llama también cada vez que la Timeline reconstruye su grafo; la siguiente evaluación lo vuelve a poner.
            QuitarTexturasPropias();
            s_propiosMostrados = false;
            s_ultimoCambio = EditorApplication.timeSinceStartup;
            if (director == null)
                return;
            foreach (Aparicion aparicion in director.Apariciones)
                if (aparicion != null)
                    aparicion.VistaPrevia(director.transform.position);
        }

        /// <summary>Copia los clips de locución y los marcadores de recorrido a los componentes de la escena.</summary>
        private static void Sincronizar(PlayableDirector timeline)
        {
            if (timeline.playableAsset is not TimelineAsset asset)
                return;

            foreach (TrackAsset pista in asset.GetOutputTracks())
            {
                if (pista is PistaLocucion locucion && timeline.GetGenericBinding(locucion) is PompaPresentadora pompa)
                {
                    var tramos = new List<PompaPresentadora.Tramo>();
                    foreach (TimelineClip clip in locucion.GetClips())
                        if (clip.asset is ClipTramo datos)
                            tramos.Add(datos.ATramo(clip.displayName, (float)clip.start, (float)clip.end));
                    tramos.Sort((a, b) => a.inicioVoz.CompareTo(b.inicioVoz));
                    if (pompa.EstablecerTramos(tramos))
                        EditorUtility.SetDirty(pompa);
                }
                else if (pista is PistaRecorrido recorrido && timeline.GetGenericBinding(recorrido) is Aparicion aparicion)
                {
                    // Pista de infografía: su clip marca cuándo se ve. Si hay varios, manda el primero.
                    if (recorrido is PistaAparicion)
                    {
                        TimelineClip primero = null;
                        int numero = 0;
                        foreach (TimelineClip clip in recorrido.GetClips())
                        {
                            numero++;
                            if (primero == null || clip.start < primero.start)
                                primero = clip;
                        }
                        if (primero != null && aparicion.EstablecerTiempos((float)primero.start, (float)primero.duration, (float)primero.clipIn))
                            EditorUtility.SetDirty(aparicion);
                        AvisarSiHaceFalta(recorrido, aparicion, numero, primero, asset.duration);
                    }

                    var posiciones = new List<Aparicion.Posicion>();
                    foreach (IMarker marcador in recorrido.GetMarkers())
                        if (marcador is MarcaPosicion marca)
                            posiciones.Add(marca.APosicion());
                    posiciones.Sort((a, b) => a.segundo.CompareTo(b.segundo));
                    if (aparicion.EstablecerRecorrido(posiciones))
                        EditorUtility.SetDirty(aparicion);
                }
            }
        }

        // Último aviso dado por cada pista de aparición, para no repetirlo en cada evaluación.
        private static readonly Dictionary<TrackAsset, string> s_avisos = new();

        /// <summary>
        /// Avisa en la consola, una vez por problema, si una pista de infografía se ha quedado sin clip, tiene
        /// varios (solo cuenta el primero) o su clip empieza después del final del 360: en los tres casos la
        /// aparición no sale cuando se espera. Pasa, por ejemplo, al arrastrar un clip a otra pista.
        /// </summary>
        private static void AvisarSiHaceFalta(TrackAsset pista, Aparicion aparicion, int numero, TimelineClip primero, double final)
        {
            string aviso = null;
            if (numero == 0)
                aviso = $"La pista «{pista.name}» no tiene clip, así que «{aparicion.name}» se queda con su último tiempo ({aparicion.Inicio:0.0} s). ¿Se ha arrastrado su clip a otra pista? Devuélvelo o crea uno con clic derecho > Add Clip Aparicion.";
            else if (numero > 1)
                aviso = $"La pista «{pista.name}» tiene {numero} clips y solo cuenta el primero ({primero.start:0.0} s); «{aparicion.name}» sale una sola vez. Si alguno es de otra infografía, llévalo a su pista.";
            else if (primero.start >= final)
                aviso = $"El clip de «{aparicion.name}» empieza en el {primero.start:0.0} s, después del final del vídeo 360 ({final:0.0} s): no llegará a verse.";

            s_avisos.TryGetValue(pista, out string anterior);
            if (aviso == anterior)
                return;

            s_avisos[pista] = aviso;
            if (aviso != null)
                Debug.LogWarning("[VR360] " + aviso, aparicion);
        }

        private static void Actualizar()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || s_director == null)
                return;

            if (s_proceso != null)
            {
                if (!s_proceso.HasExited)
                    return;
                CargarFotograma360();
            }

            if (s_segundoPedido >= 0d && Math.Abs(s_segundoPedido - s_segundoMostrado) > 0.02d)
                LanzarFotograma360(s_segundoPedido);

            if (!s_propiosMostrados && EditorApplication.timeSinceStartup - s_ultimoCambio > EsperaFotogramasPropios)
            {
                s_propiosMostrados = true;
                MostrarFotogramasPropios(s_ultimoSegundo);
            }
        }

        private static void LanzarFotograma360(double segundo)
        {
            RenderTexture destino = Textura360();
            string ffmpeg = Ffmpeg.Ruta;
            SceneManager sceneManager = UnityEngine.Object.FindFirstObjectByType<SceneManager>();
            string video = s_director.RutaVideoReferencia(sceneManager);
            if (destino == null || ffmpeg == null || string.IsNullOrEmpty(video) || !File.Exists(video))
            {
                s_segundoMostrado = segundo;
                return;
            }

            s_archivoSalida = Path.Combine(Path.GetTempPath(), "VR360_timeline_360.jpg");
            if (File.Exists(s_archivoSalida))
                File.Delete(s_archivoSalida);

            int ancho = Mathf.Min(destino.width, 4096);
            string tiempo = Math.Max(0d, segundo).ToString("0.###", CultureInfo.InvariantCulture);
            var info = new ProcessStartInfo(ffmpeg, $"-v error -y -ss {tiempo} -i \"{video}\" -frames:v 1 -q:v 3 -vf scale={ancho}:-2 \"{s_archivoSalida}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };

            try
            {
                s_proceso = Process.Start(info);
                s_segundoEnCurso = segundo;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[VR360] No se ha podido arrancar ffmpeg para la Timeline: " + error.Message);
                s_segundoMostrado = segundo;
            }
        }

        private static void CargarFotograma360()
        {
            s_proceso.Dispose();
            s_proceso = null;
            s_segundoMostrado = s_segundoEnCurso;

            RenderTexture destino = Textura360();
            if (destino == null || !File.Exists(s_archivoSalida))
                return;

            var textura = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            if (textura.LoadImage(File.ReadAllBytes(s_archivoSalida)))
                Graphics.Blit(textura, destino);
            UnityEngine.Object.DestroyImmediate(textura);

            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        /// <summary>Cuando el cursor se queda quieto, pone el fotograma del vídeo propio de cada aparición visible (la presentadora…).</summary>
        private static void MostrarFotogramasPropios(double segundo)
        {
            QuitarTexturasPropias();
            foreach (Aparicion aparicion in s_director.Apariciones)
            {
                VideoTransparente video = aparicion != null ? aparicion.Video : null;
                if (video == null || !aparicion.isActiveAndEnabled || !aparicion.SeVeEn(segundo))
                    continue;

                string archivo = video.RutaArchivo;
                if (!Ffmpeg.LeerInformacion(archivo, out _, out int ancho, out _))
                    continue;

                Texture2D textura = Ffmpeg.ExtraerFotograma(archivo, aparicion.TiempoVideoEn(segundo), Math.Max(ancho, 256), out _);
                if (textura == null)
                    continue;

                s_texturasPropias.Add(textura);
                s_conTextura.Add(video);
                video.MostrarTextura(textura);
            }
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        private static void QuitarTexturasPropias()
        {
            foreach (VideoTransparente video in s_conTextura)
                if (video != null)
                    video.QuitarVistaPrevia();
            s_conTextura.Clear();
            foreach (Texture2D textura in s_texturasPropias)
                if (textura != null)
                    UnityEngine.Object.DestroyImmediate(textura);
            s_texturasPropias.Clear();
        }

        private static RenderTexture Textura360()
        {
            SceneManager sceneManager = UnityEngine.Object.FindFirstObjectByType<SceneManager>();
            if (sceneManager == null || sceneManager.videoController == null)
                return null;
            return new SerializedObject(sceneManager.videoController).FindProperty("texturaVideo")?.objectReferenceValue as RenderTexture;
        }
    }

    /// <summary>Inspector de un marcador de recorrido: botones para tomar la posición de la escena o llevarla allí.</summary>
    [CustomEditor(typeof(MarcaPosicion))]
    public class MarcaPosicionEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var marca = (MarcaPosicion)target;
            PlayableDirector timeline = TimelineEditor.inspectedDirector;
            var aparicion = timeline != null && marca.parent != null ? timeline.GetGenericBinding(marca.parent) as Aparicion : null;
            if (aparicion == null)
                return;

            EditorGUILayout.Space(6f);
            EditorGUILayout.HelpBox($"Segundo {marca.time:0.00}. Mueve «{aparicion.name}» en la escena y pulsa «Tomar su posición actual» para guardarla aquí.", MessageType.None);

            if (GUILayout.Button("Tomar su posición actual"))
            {
                Undo.RecordObject(marca, "Tomar posición");
                marca.TomarPunto(aparicion.transform.localPosition);
                EditorUtility.SetDirty(marca);
                TimelineEditor.Refresh(RefreshReason.ContentsModified);
            }

            if (GUILayout.Button("Llevar el cursor a este segundo"))
            {
                timeline.time = marca.time;
                timeline.Evaluate();
                TimelineEditor.Refresh(RefreshReason.WindowNeedsRedraw);
            }
        }
    }
}
