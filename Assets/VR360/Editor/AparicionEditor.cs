using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VR360.EditorTools
{
    /// <summary>
    /// Herramientas para colocar las apariciones viendo el vídeo 360: muestra el fotograma de un segundo
    /// del 360 en las vistas de escena y Game, junto con el fotograma de cada aparición que se vea en ese
    /// momento, y permite mirar desde los ojos del usuario y colocar la aparición donde se está mirando.
    /// </summary>
    [CustomEditor(typeof(Aparicion), true)]
    [CanEditMultipleObjects]
    public class AparicionEditor : Editor
    {
        private const string RutaPrefabPanel = "Assets/VR360/Prefabs/PanelVideo.prefab";
        private const string RutaPrefabPompa = "Assets/VR360/Prefabs/PompaPresentadora.prefab";
        private const string RutaPrefabLupa = "Assets/VR360/Prefabs/PanelLupa.prefab";

        private static double s_segundo = -1d;
        private static readonly List<Texture2D> s_texturas = new();
        private static readonly HashSet<VideoTransparente> s_conVistaPrevia = new();

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (targets.Length > 1)
                return;

            var aparicion = (Aparicion)target;
            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("Colocar sobre el vídeo 360", EditorStyles.boldLabel);

            DirectorApariciones director = aparicion.GetComponentInParent<DirectorApariciones>();
            if (director == null)
            {
                EditorGUILayout.HelpBox("Pon esta aparición dentro de un objeto con DirectorApariciones: es el que la hace aparecer y marca dónde están los ojos del usuario.", MessageType.Warning);
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Las herramientas de colocación funcionan fuera de Play.", MessageType.Info);
                return;
            }

            if (Ffmpeg.Ruta == null)
            {
                EditorGUILayout.HelpBox("Para ver los fotogramas hace falta ffmpeg. Instálalo (por ejemplo con «winget install Gyan.FFmpeg») o indica dónde está ffmpeg.exe.", MessageType.Warning);
                if (GUILayout.Button("Buscar ffmpeg.exe…"))
                {
                    string ruta = EditorUtility.OpenFilePanel("Dónde está ffmpeg.exe", "", "exe");
                    if (!string.IsNullOrEmpty(ruta))
                        Ffmpeg.Ruta = ruta;
                }
                return;
            }

            SceneManager sceneManager = BuscarSceneManager();
            if (aparicion is PompaPresentadora presentadora)
                DibujarLocucion(presentadora, sceneManager);

            string archivo360 = director.RutaVideoReferencia(sceneManager);
            Ffmpeg.LeerInformacion(archivo360, out double duracion360, out _, out _);

            EditorGUILayout.HelpBox($"Se ve del segundo {aparicion.Inicio:F1} al {aparicion.Fin:F1} del vídeo 360 ({Formato(aparicion.Inicio)} a {Formato(aparicion.Fin)}).", MessageType.None);

            if (s_segundo < 0d)
                s_segundo = aparicion.Inicio + Mathf.Min(1f, aparicion.DuracionEfectiva * 0.5f);

            float maximo = (float)Math.Max(duracion360, aparicion.Fin + 1d);
            s_segundo = EditorGUILayout.Slider(new GUIContent("Segundo del 360", "Momento del vídeo 360 que se muestra con «Ver este segundo»."), (float)s_segundo, 0f, maximo);
            EditorGUILayout.LabelField(" ", Formato(s_segundo) + (duracion360 > 0d ? "  de  " + Formato(duracion360) : ""));

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Su inicio", "Lleva el segundo a cuando empieza a verse.")))
                    s_segundo = aparicion.Inicio + 0.1d;
                if (GUILayout.Button(new GUIContent("Su mitad", "Lleva el segundo a la mitad de su tiempo en pantalla.")))
                    s_segundo = (aparicion.Inicio + aparicion.Fin) * 0.5d;
                if (GUILayout.Button(new GUIContent("Usar como inicio", "Hace que empiece a aparecer en este segundo del 360.")))
                {
                    // Con pista en la Timeline, lo que manda es su clip: se mueve el clip.
                    if (TimelineVR360.BuscarClipAparicion(aparicion, out var timelineClip, out var clip))
                    {
                        TimelineVR360.MoverClipAparicion(timelineClip, clip, s_segundo);
                    }
                    else
                    {
                        serializedObject.Update();
                        serializedObject.FindProperty("inicio").floatValue = (float)s_segundo;
                        serializedObject.ApplyModifiedProperties();
                    }
                }
            }

            if (TimelineVR360.BuscarClipAparicion(aparicion, out _, out var clipActual))
                EditorGUILayout.HelpBox($"Cuándo se ve se edita en la Timeline: mueve o estira el clip «{clipActual.displayName}». Inicio, duración e inicio del vídeo se copian de ahí.", MessageType.Info);

            if (GUILayout.Button(new GUIContent("Ver este segundo", "Muestra el fotograma del 360 y de las apariciones que se ven en ese momento."), GUILayout.Height(28f)))
                VerSegundo(director, sceneManager, archivo360, s_segundo);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Mirar desde el usuario", "Pone la vista de escena en los ojos del usuario mirando a esta aparición.")))
                    MirarDesdeUsuario(director, aparicion);
                if (GUILayout.Button(new GUIContent("Colocar en el centro de la vista", "La mueve al centro de la vista de escena, a la misma distancia del usuario.")))
                    ColocarEnElCentro(director, aparicion);
            }

            DibujarRecorrido(aparicion, director);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Orientar hacia el usuario"))
                {
                    Undo.RecordObject(aparicion.transform, "Orientar aparición");
                    aparicion.MirarA(director.transform.position);
                }
                if (GUILayout.Button("Quitar vista previa"))
                    QuitarVistaPrevia(sceneManager);
            }

            EditorGUILayout.HelpBox(
                "1. Busca el segundo en el que debe verse y pulsa «Ver este segundo».\n" +
                "2. Pulsa «Mirar desde el usuario». En la vista de escena gira con el botón derecho del ratón (sin moverte) hasta tener delante el sitio del 360.\n" +
                "3. Pulsa «Colocar en el centro de la vista» y ajusta con el gizmo la distancia y el tamaño.",
                MessageType.Info);
        }

        /// <summary>Lista de posiciones del recorrido y botones para guardar donde está ahora en el segundo elegido.</summary>
        private static void DibujarRecorrido(Aparicion aparicion, DirectorApariciones director)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Recorrido (moverla alrededor del usuario)", EditorStyles.boldLabel);

            Vector3 ahora = aparicion.transform.localPosition;
            EditorGUILayout.LabelField("Ahora está a", DescribirPunto(ahora));

            var lista = new System.Text.StringBuilder();
            foreach (Aparicion.Posicion posicion in aparicion.Recorrido)
                lista.AppendLine($"{Formato(posicion.segundo)}  {DescribirAngulo(posicion.angulo)}, {posicion.distancia:0.00} m, altura {posicion.altura:+0.00;-0.00} m" +
                                 (posicion.duracion > 0f ? $"  (tarda {posicion.duracion:0.#} s)" : "  (de golpe)"));
            EditorGUILayout.HelpBox(lista.Length > 0
                ? lista.ToString().TrimEnd()
                : "Sin recorrido: se queda siempre donde está el objeto. Guarda una posición para empezar; la primera vale desde el principio.", MessageType.None);

            // Con Timeline, el recorrido se edita allí (marcadores) y los botones usan su cursor.
            if (TimelineVR360.BuscarPistaRecorrido(aparicion, out var timeline, out var pista))
            {
                EditorGUILayout.HelpBox($"El recorrido se edita en la Timeline (pista «{pista.name}»). Mueve el cursor, coloca la aparición en la escena y guarda.", MessageType.Info);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(new GUIContent($"Guardar posición en el cursor ({Formato(timeline.time)})", "Añade un marcador en el cursor de la Timeline con donde está ahora el objeto, o cambia el que ya haya ahí.")))
                        TimelineVR360.GuardarPosicionEnCursor(aparicion, timeline, pista);
                    if (GUILayout.Button("Borrar la del cursor") && !TimelineVR360.BorrarPosicionEnCursor(timeline, pista))
                        Debug.Log($"[VR360] No hay ningún marcador de posición en el cursor ({Formato(timeline.time)}).", aparicion);
                }
                if (GUILayout.Button("Abrir la Timeline"))
                    TimelineVR360.AbrirOCrear();
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Guardar posición en este segundo", "Guarda donde está ahora el objeto como el sitio al que se mueve en el segundo elegido arriba. Si ya hay una a menos de medio segundo, la sustituye.")))
                {
                    Undo.RecordObject(aparicion, "Guardar posición del recorrido");
                    aparicion.GuardarPosicion((float)s_segundo, aparicion.transform.localPosition);
                    EditorUtility.SetDirty(aparicion);
                }

                using (new EditorGUI.DisabledScope(!aparicion.TieneRecorrido))
                {
                    if (GUILayout.Button(new GUIContent("Borrar la de este segundo", "Quita la posición guardada a menos de medio segundo del segundo elegido.")))
                    {
                        Undo.RecordObject(aparicion, "Borrar posición del recorrido");
                        if (!aparicion.BorrarPosicion((float)s_segundo))
                            Debug.Log($"[VR360] No hay ninguna posición guardada cerca de {Formato(s_segundo)}.", aparicion);
                        EditorUtility.SetDirty(aparicion);
                    }
                }
            }

            using (new EditorGUI.DisabledScope(!aparicion.TieneRecorrido))
            {
                if (GUILayout.Button(new GUIContent("Llevarla a su sitio en este segundo", "Mueve el objeto a donde estará en el segundo elegido según el recorrido, sin sacar fotogramas.")))
                {
                    Undo.RecordObject(aparicion.transform, "Llevar aparición a su sitio");
                    aparicion.transform.localPosition = aparicion.PosicionEn(s_segundo);
                    aparicion.MirarA(director.transform.position);
                }
            }
        }

        private static string DescribirPunto(Vector3 punto)
        {
            float angulo = Mathf.Atan2(punto.x, punto.z) * Mathf.Rad2Deg;
            float distancia = new Vector2(punto.x, punto.z).magnitude;
            return $"{DescribirAngulo(angulo)}, {distancia:0.00} m, altura {punto.y:+0.00;-0.00} m";
        }

        private static string DescribirAngulo(float angulo)
        {
            if (Mathf.Abs(angulo) < 0.5f)
                return "al frente";
            if (Mathf.Abs(angulo) > 179.5f)
                return "detrás";
            return $"{Mathf.Abs(angulo):0}° a la {(angulo > 0f ? "derecha" : "izquierda")}";
        }

        /// <summary>Resumen de los tramos de la presentadora y botón para recalcularlos con los subtítulos.</summary>
        private static void DibujarLocucion(PompaPresentadora presentadora, SceneManager sceneManager)
        {
            var resumen = new System.Text.StringBuilder();
            foreach (PompaPresentadora.Tramo tramo in presentadora.Tramos)
                resumen.AppendLine($"{Formato(tramo.inicioVoz)}–{Formato(tramo.finVoz)}  {tramo.entrada} / {tramo.salida}  {tramo.nombre}");
            if (resumen.Length > 0)
                EditorGUILayout.HelpBox("Voz en cada tramo:\n" + resumen.ToString().TrimEnd(), MessageType.None);

            string idiomas = string.Join(", ", presentadora.IdiomasReferencia);
            var contenido = new GUIContent("Ajustar tramos a la locución",
                $"Calcula cuándo hay voz con los subtítulos de {idiomas} y pone un tramo por cada bloque. Si sale el mismo número de bloques, conserva las animaciones de cada tramo.");
            if (!GUILayout.Button(contenido))
                return;

            if (sceneManager == null || sceneManager.idiomas == null)
            {
                Debug.LogWarning("[VR360] No encuentro el SceneManager o su base de datos de idiomas.");
                return;
            }

            var listas = new List<List<EntradaSubtitulo>>();
            foreach (string codigo in presentadora.IdiomasReferencia)
            {
                LanguageEntry entrada = sceneManager.idiomas.Buscar(codigo);
                if (entrada == null || entrada.subtitulos == null)
                {
                    Debug.LogWarning($"[VR360] El idioma '{codigo}' no tiene subtítulos; no cuenta para los tramos.");
                    continue;
                }
                listas.Add(SrtParser.Parsear(entrada.subtitulos.text));
            }

            if (listas.Count == 0)
                return;

            List<Vector2> bloques = PompaPresentadora.CalcularBloquesDeVoz(listas, 1.8f);
            DirectorApariciones director = presentadora.GetComponentInParent<DirectorApariciones>();
            double duracion360 = 0d;
            if (director != null)
                Ffmpeg.LeerInformacion(director.RutaVideoReferencia(sceneManager), out duracion360, out _, out _);

            Undo.RecordObject(presentadora, "Ajustar tramos a la locución");
            presentadora.AjustarTramos(bloques, (float)duracion360);
            EditorUtility.SetDirty(presentadora);
            TimelineVR360.ReconstruirLocucion(presentadora);
            Debug.Log($"[VR360] La presentadora tiene {bloques.Count} tramos de locución, calculados con {idiomas}.", presentadora);
        }

        private static void VerSegundo(DirectorApariciones director, SceneManager sceneManager, string archivo360, double segundo)
        {
            try
            {
                EditorUtility.DisplayProgressBar("Vista previa", "Sacando el fotograma del vídeo 360…", 0.2f);
                RenderTexture destino = TexturaVideo360(sceneManager);
                if (destino != null)
                {
                    Texture2D fotograma = Ffmpeg.ExtraerFotograma(archivo360, segundo, destino.width, out string error);
                    if (fotograma != null)
                    {
                        Graphics.Blit(fotograma, destino);
                        UnityEngine.Object.DestroyImmediate(fotograma);
                    }
                    else
                    {
                        Debug.LogWarning("[VR360] No se ha podido sacar el fotograma del vídeo 360: " + error);
                    }
                }
                else
                {
                    Debug.LogWarning("[VR360] No encuentro la RenderTexture del vídeo 360 (VideoController > Textura Video).");
                }

                LiberarTexturas();
                director.PublicarCentroUsuario();
                Vector3 ojos = director.transform.position;
                Aparicion[] apariciones = director.Apariciones;
                for (int i = 0; i < apariciones.Length; i++)
                {
                    Aparicion aparicion = apariciones[i];
                    VideoTransparente video = aparicion.Video;
                    bool seVe = aparicion.isActiveAndEnabled && aparicion.SeVeEn(segundo);

                    if (video != null)
                        video.QuitarVistaPrevia();
                    if (!seVe)
                        continue;

                    EditorUtility.DisplayProgressBar("Vista previa", "Sacando el fotograma de " + aparicion.name + "…", 0.4f + 0.6f * i / apariciones.Length);
                    if (video != null)
                    {
                        string archivo = video.RutaArchivo;
                        LeerProporcionYDuracion(aparicion, video, archivo);
                        Ffmpeg.LeerInformacion(archivo, out _, out int ancho, out _);
                        Texture2D propio = Ffmpeg.ExtraerFotograma(archivo, aparicion.TiempoVideoEn(segundo),Math.Max(ancho, 256), out string error);
                        if (propio != null)
                        {
                            s_texturas.Add(propio);
                            s_conVistaPrevia.Add(video);
                            video.MostrarTextura(propio);
                        }
                        else
                        {
                            Debug.LogWarning($"[VR360] No se ha podido sacar el fotograma de '{aparicion.name}': {error}", aparicion);
                        }
                    }

                    Undo.RecordObject(aparicion.transform, "Vista previa de aparición");
                    if (aparicion.TieneRecorrido)
                        aparicion.transform.localPosition = aparicion.PosicionEn(segundo);
                    aparicion.VistaPrevia(ojos);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        private static void QuitarVistaPrevia(SceneManager sceneManager)
        {
            foreach (VideoTransparente video in s_conVistaPrevia)
                if (video != null)
                    video.QuitarVistaPrevia();
            s_conVistaPrevia.Clear();
            LiberarTexturas();

            RenderTexture destino = TexturaVideo360(sceneManager);
            if (destino != null)
            {
                RenderTexture anterior = RenderTexture.active;
                RenderTexture.active = destino;
                GL.Clear(false, true, Color.black);
                RenderTexture.active = anterior;
            }

            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        // Rellena la duración de su vídeo y la proporción de la imagen visible (sin la mitad del alfa).
        private static void LeerProporcionYDuracion(Aparicion aparicion, VideoTransparente video, string archivo)
        {
            if (!Ffmpeg.LeerInformacion(archivo, out double duracion, out int ancho, out int alto))
                return;

            float empaquetado = 2f;
            Material material = video.Superficie != null ? video.Superficie.sharedMaterial : null;
            if (material != null && material.HasProperty("_Empaquetado"))
                empaquetado = material.GetFloat("_Empaquetado");

            float proporcion = empaquetado > 2.5f ? alto / (ancho * 0.5f)
                             : empaquetado > 1.5f ? alto * 0.5f / ancho
                             : (float)alto / ancho;

            var objeto = new SerializedObject(aparicion);
            SerializedProperty propiedadProporcion = objeto.FindProperty("proporcion");
            if (propiedadProporcion != null && Mathf.Abs(propiedadProporcion.floatValue - proporcion) > 0.0005f)
                propiedadProporcion.floatValue = proporcion;
            SerializedProperty propiedadDuracion = objeto.FindProperty("duracionVideo");
            if (propiedadDuracion != null && Mathf.Abs(propiedadDuracion.floatValue - (float)duracion) > 0.01f)
                propiedadDuracion.floatValue = (float)duracion;
            objeto.ApplyModifiedProperties();
        }

        private static void MirarDesdeUsuario(DirectorApariciones director, Aparicion aparicion)
        {
            SceneView vista = SceneView.lastActiveSceneView;
            if (vista == null)
                return;

            Vector3 ojos = director.transform.position;
            Vector3 direccion = aparicion.transform.position - ojos;
            if (direccion.sqrMagnitude < 0.0001f)
                direccion = director.transform.forward;

            var marcador = new GameObject("VR360_Ojos") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                marcador.transform.SetPositionAndRotation(ojos, Quaternion.LookRotation(direccion, Vector3.up));
                vista.in2DMode = false;
                vista.orthographic = false;
                vista.AlignViewToObject(marcador.transform);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(marcador);
            }
            vista.Repaint();
        }

        private static void ColocarEnElCentro(DirectorApariciones director, Aparicion aparicion)
        {
            SceneView vista = SceneView.lastActiveSceneView;
            if (vista == null || vista.camera == null)
                return;

            Vector3 ojos = director.transform.position;
            float distancia = Vector3.Distance(ojos, aparicion.transform.position);
            if (distancia < 0.3f)
                distancia = 2f;

            Undo.RecordObject(aparicion.transform, "Colocar aparición");
            aparicion.transform.position = ojos + vista.camera.transform.forward * distancia;
            aparicion.MirarA(ojos);
        }

        private static void LiberarTexturas()
        {
            foreach (Texture2D textura in s_texturas)
                if (textura != null)
                    UnityEngine.Object.DestroyImmediate(textura);
            s_texturas.Clear();
        }

        private static SceneManager BuscarSceneManager()
        {
            return UnityEngine.Object.FindFirstObjectByType<SceneManager>(FindObjectsInactive.Include);
        }

        private static RenderTexture TexturaVideo360(SceneManager sceneManager)
        {
            if (sceneManager == null || sceneManager.videoController == null)
                return null;
            var objeto = new SerializedObject(sceneManager.videoController);
            return objeto.FindProperty("texturaVideo")?.objectReferenceValue as RenderTexture;
        }

        private static string Formato(double segundos)
        {
            TimeSpan tiempo = TimeSpan.FromSeconds(Math.Max(0d, segundos));
            return tiempo.TotalHours >= 1d ? tiempo.ToString(@"h\:mm\:ss\.f") : tiempo.ToString(@"m\:ss\.f");
        }

        [MenuItem("GameObject/VR360/Panel de vídeo (infografía)", false, 10)]
        private static void CrearPanel(MenuCommand comando)
        {
            CrearDesdePrefab(RutaPrefabPanel, "Panel de vídeo");
        }

        [MenuItem("GameObject/VR360/Infografía con lupa (mira anclada al fondo)", false, 10)]
        private static void CrearLupa(MenuCommand comando)
        {
            CrearDesdePrefab(RutaPrefabLupa, "Infografía con lupa");
        }

        [MenuItem("GameObject/VR360/Pompa con presentadora", false, 11)]
        private static void CrearPompa(MenuCommand comando)
        {
            CrearDesdePrefab(RutaPrefabPompa, "Pompa con presentadora");
        }

        private static void CrearDesdePrefab(string ruta, string nombre)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            DirectorApariciones director = UnityEngine.Object.FindFirstObjectByType<DirectorApariciones>(FindObjectsInactive.Include);
            if (prefab == null || director == null)
            {
                EditorUtility.DisplayDialog(nombre, prefab == null ? "No encuentro el prefab " + ruta : "La escena no tiene un objeto con DirectorApariciones.", "Vale");
                return;
            }

            var instancia = (GameObject)PrefabUtility.InstantiatePrefab(prefab, director.transform);
            Undo.RegisterCreatedObjectUndo(instancia, "Crear " + nombre);

            Vector3 ojos = director.transform.position;
            SceneView vista = SceneView.lastActiveSceneView;
            Vector3 adelante = vista != null && vista.camera != null ? vista.camera.transform.forward : director.transform.forward;
            instancia.transform.position = ojos + adelante * 2f;
            instancia.GetComponent<Aparicion>()?.MirarA(ojos);
            Selection.activeGameObject = instancia;
        }
    }
}
