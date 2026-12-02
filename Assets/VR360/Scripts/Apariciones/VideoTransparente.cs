using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace VR360
{
    /// <summary>
    /// Reproduce un vídeo con la transparencia empaquetada (color arriba y alfa abajo) sobre una superficie
    /// con el shader VR360/VideoTransparente, al compás del vídeo 360. Solo decodifica mientras hace falta;
    /// fuera de su momento se detiene y libera el decodificador.
    /// Lleva su propio reloj y se corrige con saltos: con el reloj externo el reproductor podía quedarse
    /// sin entregar fotogramas durante segundos, y la pompa o el panel salían vacíos.
    /// </summary>
    public class VideoTransparente : MonoBehaviour
    {
        // Margen para dar por perdido un salto que no avisa de que ha terminado.
        private const float EsperaMaximaSalto = 2f;

        // Sin fotogramas nuevos durante este tiempo, reproduciendo, se considera atascado.
        private const float SegundosSinFotograma = 0.75f;

        // Tiempo mínimo entre un salto y el siguiente: un salto nuevo cancela el anterior.
        private const float EsperaEntreSaltos = 1.5f;

        public enum Origen
        {
            StreamingAssets,
            VideoClip
        }

        private static readonly int IdTextura = Shader.PropertyToID("_MainTex");
        private static readonly int IdOpacidad = Shader.PropertyToID("_Opacidad");

        [Tooltip("Superficie que muestra el vídeo, con un material del shader VR360/VideoTransparente.")]
        [SerializeField] private Renderer superficie;

        [Tooltip("Otras superficies que muestran el mismo vídeo, por ejemplo cada capa de una infografía partida. Comparten el decodificador.")]
        [SerializeField] private Renderer[] superficiesExtra;

        [SerializeField] private Origen origen = Origen.StreamingAssets;

        [Tooltip("Ruta dentro de StreamingAssets, por ejemplo videos/infografia_alfa.mp4.")]
        [SerializeField] private string rutaVideo;

        [Tooltip("Clip importado en el proyecto, si el origen es VideoClip.")]
        [SerializeField] private VideoClip clip;

        [Tooltip("Desfase en segundos a partir del cual el vídeo salta al tiempo correcto en vez de esperar a que el reloj lo corrija.")]
        [SerializeField, Min(0.05f)] private float umbralSalto = 0.3f;

        private VideoPlayer _reproductor;
        private RenderTexture _textura;
        private MaterialPropertyBlock _bloque;
        private bool _preparando;
        private float _opacidad = 1f;

        // True desde que la sincronización pide reproducir hasta que pide pausar o detener. No se usa
        // isPlaying: puede tardar en ponerse a true y llevaba a pedir Play y saltos una y otra vez.
        private bool _arrancado;
        private bool _cebando;
        private bool _saltando;
        private float _inicioSalto;
        private float _siguienteSalto;
        private long _ultimoFotograma = -1;
        private float _momentoUltimoFotograma;

        public Renderer Superficie => superficie;
        public bool Preparado => _reproductor != null && _reproductor.isPrepared;
        public double Duracion => Preparado ? _reproductor.length : 0d;

        /// <summary>Ruta del archivo de vídeo en disco; la usan las herramientas del Editor.</summary>
        public string RutaArchivo
        {
            get
            {
                if (origen == Origen.StreamingAssets)
                    return string.IsNullOrEmpty(rutaVideo) ? null : Path.Combine(Application.streamingAssetsPath, rutaVideo);
#if UNITY_EDITOR
                return clip != null ? Path.GetFullPath(UnityEditor.AssetDatabase.GetAssetPath(clip)) : null;
#else
                return null;
#endif
            }
        }

        /// <summary>Empieza a preparar el vídeo, si no lo está ya. Se puede llamar cada frame.</summary>
        public void Preparar()
        {
            if (Preparado || _preparando)
                return;

            if (_reproductor == null)
                CrearReproductor();

            if (origen == Origen.VideoClip)
            {
                if (clip == null)
                    return;
                _reproductor.source = VideoSource.VideoClip;
                _reproductor.clip = clip;
            }
            else
            {
                if (string.IsNullOrEmpty(rutaVideo))
                    return;
                _reproductor.source = VideoSource.Url;
                _reproductor.url = Path.Combine(Application.streamingAssetsPath, rutaVideo);
            }

            _preparando = true;
            _reproductor.Prepare();
        }

        /// <summary>Lleva el vídeo al segundo indicado de su propio tiempo y lo reproduce o lo pausa.</summary>
        public void Sincronizar(double tiempo, bool reproduciendo)
        {
            if (!Preparado)
                return;

            // Al final se queda en su último fotograma: sin bucle, no se vuelve a arrancar.
            if (!reproduciendo || tiempo >= _reproductor.length - 0.05d)
            {
                Pausar();
                return;
            }

            tiempo = Math.Max(0d, tiempo);
            float ahora = Time.unscaledTime;
            if (_saltando && ahora - _inicioSalto > EsperaMaximaSalto)
                _saltando = false;

            if (!_arrancado)
            {
                _arrancado = true;
                _cebando = false;
                if (Math.Abs(_reproductor.time - tiempo) > umbralSalto)
                    Saltar(tiempo);
                _reproductor.Play();
                ReiniciarVigilancia();
                return;
            }

            // Mientras salta no se toca: otro salto o un Play cancelarían el que está en curso.
            if (_saltando)
                return;

            long fotograma = _reproductor.frame;
            if (fotograma != _ultimoFotograma)
            {
                _ultimoFotograma = fotograma;
                _momentoUltimoFotograma = ahora;
            }

            bool atascado = ahora - _momentoUltimoFotograma > SegundosSinFotograma;
            bool desfasado = Math.Abs(_reproductor.time - tiempo) > umbralSalto;
            if ((atascado || desfasado) && ahora >= _siguienteSalto)
            {
                if (atascado)
                    Registrar($"no entregaba fotogramas; se vuelve a pedir el segundo {tiempo:F1}");
                Saltar(tiempo);
                _reproductor.Play();
            }
        }

        /// <summary>Detiene el vídeo y libera el decodificador. Se puede llamar cada frame.</summary>
        public void Detener()
        {
            if (_reproductor == null || (!_preparando && !_reproductor.isPrepared))
                return;

            _preparando = false;
            _arrancado = false;
            _cebando = false;
            _saltando = false;
            _reproductor.frameReady -= AlCebar;
            _reproductor.sendFrameReadyEvents = false;
            _reproductor.Stop();
            LimpiarTextura();
        }

        private void Pausar()
        {
            if (!_arrancado)
                return;

            _arrancado = false;
            _reproductor.Pause();
        }

        private void Saltar(double tiempo)
        {
            float ahora = Time.unscaledTime;
            _reproductor.time = tiempo;
            _saltando = true;
            _inicioSalto = ahora;
            _siguienteSalto = ahora + EsperaEntreSaltos;
            _momentoUltimoFotograma = ahora;
        }

        private void ReiniciarVigilancia()
        {
            _ultimoFotograma = _reproductor.frame;
            _momentoUltimoFotograma = Time.unscaledTime;
            _siguienteSalto = Time.unscaledTime + EsperaEntreSaltos;
        }

        private void AlCompletarSalto(VideoPlayer reproductor)
        {
            _saltando = false;
            _momentoUltimoFotograma = Time.unscaledTime;
        }

        // Tras prepararse, decodifica hasta el primer fotograma y se queda ahí: al aparecer ya tiene
        // imagen, en vez de salir vacío mientras el decodificador arranca.
        private void Cebar()
        {
            _cebando = true;
            _reproductor.frameReady -= AlCebar;
            _reproductor.frameReady += AlCebar;
            _reproductor.sendFrameReadyEvents = true;
            _reproductor.Play();
        }

        private void AlCebar(VideoPlayer reproductor, long fotograma)
        {
            reproductor.frameReady -= AlCebar;
            reproductor.sendFrameReadyEvents = false;
            if (_cebando && !_arrancado)
                reproductor.Pause();
            _cebando = false;
        }

        private void Registrar(string mensaje)
        {
            SceneManager sceneManager = SceneManager.Instancia;
            if (sceneManager != null && sceneManager.modoDebug)
                Debug.Log($"[VR360] Vídeo de '{name}': {mensaje}", this);
        }

        public void FijarOpacidad(float opacidad)
        {
            _opacidad = opacidad;
            AplicarBloque(null);
        }

        /// <summary>Muestra una textura cualquiera en la superficie. Lo usa la vista previa del Editor.</summary>
        public void MostrarTextura(Texture textura)
        {
            AplicarBloque(textura);
        }

        /// <summary>Quita la vista previa del Editor y deja las superficies como en el material.</summary>
        public void QuitarVistaPrevia()
        {
            if (superficie != null)
                superficie.SetPropertyBlock(null);
            if (superficiesExtra == null)
                return;
            foreach (Renderer extra in superficiesExtra)
                if (extra != null)
                    extra.SetPropertyBlock(null);
        }

        private void CrearReproductor()
        {
            _reproductor = gameObject.AddComponent<VideoPlayer>();
            _reproductor.playOnAwake = false;
            _reproductor.waitForFirstFrame = true;

            // Con skipOnDrop, en Windows un vídeo a 30 fps que se pausa tras el primer fotograma (o tarda en
            // arrancar) descarta todos los fotogramas y se queda congelado aunque diga que se reproduce.
            // Si se queda atrás, la sincronización lo corrige con un salto.
            _reproductor.skipOnDrop = false;
            _reproductor.isLooping = false;
            _reproductor.audioOutputMode = VideoAudioOutputMode.None;
            _reproductor.renderMode = VideoRenderMode.RenderTexture;
            _reproductor.timeReference = VideoTimeReference.InternalTime;
            _reproductor.prepareCompleted += AlPreparar;
            _reproductor.errorReceived += AlFallar;
            _reproductor.seekCompleted += AlCompletarSalto;
        }

        private void AlPreparar(VideoPlayer reproductor)
        {
            _preparando = false;
            int ancho = (int)reproductor.width;
            int alto = (int)reproductor.height;

            if (_textura == null || _textura.width != ancho || _textura.height != alto)
            {
                if (_textura != null)
                    _textura.Release();

                // sRGB, como cualquier textura de vídeo: el shader devuelve el alfa a su valor original.
                _textura = new RenderTexture(ancho, alto, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "Video_" + name,
                    wrapMode = TextureWrapMode.Clamp
                };
                _textura.Create();
            }

            LimpiarTextura();
            reproductor.targetTexture = _textura;
            AplicarBloque(_textura);
            Registrar($"preparado ({ancho}x{alto}, {reproductor.length:F1} s)");

            if (!_arrancado)
                Cebar();
        }

        private void AlFallar(VideoPlayer reproductor, string mensaje)
        {
            _preparando = false;
            Debug.LogError($"[VR360] No se puede reproducir el vídeo '{reproductor.url}' de '{name}': {mensaje}", this);
        }

        // Negro con alfa empaquetado es transparente: mientras llega el primer fotograma no se ve nada.
        private void LimpiarTextura()
        {
            if (_textura == null)
                return;

            RenderTexture anterior = RenderTexture.active;
            RenderTexture.active = _textura;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = anterior;
        }

        private void AplicarBloque(Texture textura)
        {
            AplicarBloque(superficie, textura);
            if (superficiesExtra == null)
                return;
            foreach (Renderer extra in superficiesExtra)
                AplicarBloque(extra, textura);
        }

        // Lee el bloque antes de escribir para no borrar lo que pongan otros scripts (zona, recorte).
        private void AplicarBloque(Renderer render, Texture textura)
        {
            if (render == null)
                return;

            _bloque ??= new MaterialPropertyBlock();
            render.GetPropertyBlock(_bloque);
            if (textura != null)
                _bloque.SetTexture(IdTextura, textura);
            _bloque.SetFloat(IdOpacidad, _opacidad);
            render.SetPropertyBlock(_bloque);
        }

        private void OnDestroy()
        {
            if (_textura != null)
            {
                _textura.Release();
                Destroy(_textura);
            }
        }
    }
}
