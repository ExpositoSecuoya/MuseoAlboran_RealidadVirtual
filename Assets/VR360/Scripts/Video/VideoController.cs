using System;
using UnityEngine;
using UnityEngine.Video;

namespace VR360
{
    /// <summary>
    /// Reproduce el vídeo 360 común y el audio del idioma elegido. El audio es el reloj maestro,
    /// así cambiar de idioma es solo cambiar de clip en el mismo segundo.
    /// </summary>
    public class VideoController : MonoBehaviour
    {
        // Tiempo que se espera a un salto en curso; un vídeo pesado puede tardar varios segundos.
        private const float SegundosMaximosSalto = 10f;

        [Tooltip("Reproductor del vídeo 360, sin pista de audio.")]
        [SerializeField] private VideoPlayer videoPlayer;

        [Tooltip("Fuente 2D que reproduce el audio del idioma elegido.")]
        [SerializeField] private AudioSource audioSource;

        [Tooltip("RenderTexture 2:1 que usa el material del skybox.")]
        [SerializeField] private RenderTexture texturaVideo;

        /// <summary>Se emite cada vez que el audio (o el vídeo, si no hay audio) vuelve a 0 en bucle.</summary>
        public event Action OnBucleCompletado;

        public bool EstaPreparado { get; private set; }

        /// <summary>True desde que se pide reproducir hasta que la pausa se hace efectiva.</summary>
        public bool EstaReproduciendo { get; private set; }

        /// <summary>Frames de vídeo que el decodificador no ha llegado a tiempo de entregar.</summary>
        public int FramesPerdidos { get; private set; }

        /// <summary>Saltos forzados del vídeo para recuperar la sincronía con el audio.</summary>
        public int SaltosForzados { get; private set; }

        /// <summary>Tiempo actual en segundos: el del audio o, si no hay audio, el del vídeo.</summary>
        public double TiempoActual
        {
            get
            {
                if (!EstaReproduciendo)
                    return _tiempoPausado;
                if (TieneAudio)
                    return (double)audioSource.timeSamples / audioSource.clip.frequency;
                return EstaPreparado ? videoPlayer.time : _tiempoPausado;
            }
        }

        /// <summary>Diferencia en segundos entre audio y vídeo, teniendo en cuenta el salto del bucle.</summary>
        public double DesfaseActual
        {
            get
            {
                if (!EstaPreparado || !TieneAudio)
                    return 0d;

                double desfase = Math.Abs(TiempoActual - videoPlayer.time);
                double duracion = videoPlayer.length;
                return duracion > 0d ? Math.Min(desfase, Math.Abs(duracion - desfase)) : desfase;
            }
        }

        /// <summary>Duración en segundos: la del audio o, si no hay audio, la del vídeo (0 si aún no se conoce).</summary>
        public double Duracion
        {
            get
            {
                if (TieneAudio)
                    return audioSource.clip.length;
                return EstaPreparado ? videoPlayer.length : 0d;
            }
        }

        private bool TieneAudio => audioSource.clip != null;
        private bool AudioEsMaestro => TieneAudio && _sm.modoSincronizacion == ModoSincronizacion.AudioMaestro;

        private SceneManager _sm;
        private double _tiempoPausado;
        private int _ultimosSamples;
        private float _volumenObjetivo;
        private bool _pausaTrasFundido;
        private float _proximaResincronizacion;

        /// <summary>Aplica la configuración fija del reproductor y de la fuente de audio.</summary>
        public void Inicializar(SceneManager sceneManager)
        {
            _sm = sceneManager;

            videoPlayer.playOnAwake = false;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.skipOnDrop = true;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = texturaVideo;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            videoPlayer.isLooping = _sm.reproducirEnBucle;
            videoPlayer.prepareCompleted += AlPrepararVideo;
            videoPlayer.errorReceived += AlFallarVideo;
            videoPlayer.loopPointReached += AlLlegarAlFinDelVideo;
            videoPlayer.seekCompleted += AlCompletarSalto;
            videoPlayer.frameDropped += AlPerderFrame;

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.loop = _sm.reproducirEnBucle;
            audioSource.volume = 0f;

            LimpiarTextura();
        }

        /// <summary>Prepara el vídeo y deja vídeo y audio en pausa en el segundo 0.</summary>
        public void Preparar(LanguageEntry entrada)
        {
            AsignarClip(entrada);

            LanguageDatabase baseDatos = _sm.idiomas;
            if (baseDatos.origenVideo == OrigenVideo.VideoClip)
            {
                videoPlayer.source = VideoSource.VideoClip;
                videoPlayer.clip = baseDatos.videoClip;
            }
            else
            {
                videoPlayer.source = VideoSource.Url;
                videoPlayer.url = baseDatos.ResolverUrlVideo();
            }

            videoPlayer.Prepare();
        }

        /// <summary>Reanuda vídeo y audio en el mismo frame, con fundido de entrada del volumen.</summary>
        public void Reanudar()
        {
            Arrancar(1f);
        }

        /// <summary>Reanuda con el audio a volumen cero, para que el reloj siga corriendo sin que se oiga.</summary>
        public void ReanudarSilenciado()
        {
            Arrancar(0f);
        }

        /// <summary>Pausa vídeo y audio conservando el tiempo, con fundido de salida salvo que sea instantánea.</summary>
        public void Pausar(bool instantanea = false)
        {
            if (!EstaReproduciendo)
                return;

            _volumenObjetivo = 0f;
            if (instantanea)
                DetenerAhora();
            else
                _pausaTrasFundido = true;
        }

        /// <summary>Cambia al audio de otro idioma en el mismo segundo, sin alterar si estaba sonando o no.</summary>
        public void CambiarAudio(LanguageEntry entrada)
        {
            double tiempo = TiempoActual;
            bool sonaba = EstaReproduciendo;

            audioSource.Stop();
            AsignarClip(entrada);
            _tiempoPausado = tiempo;

            if (!TieneAudio)
                return;

            FijarTiempoAudio(tiempo);
            if (sonaba)
                audioSource.Play();
        }

        /// <summary>
        /// Lleva vídeo y audio al segundo indicado sin cambiar si sonaban o no. Herramienta de pruebas
        /// para no tener que ver el vídeo entero; los subtítulos y las apariciones siguen al nuevo tiempo.
        /// </summary>
        public void IrA(double segundos)
        {
            double duracion = Duracion;
            // Un poco antes del final, para no disparar el fin o el bucle justo al llegar.
            if (duracion > 0d)
                segundos = Math.Min(segundos, duracion - 0.1d);
            segundos = Math.Max(0d, segundos);

            _tiempoPausado = segundos;
            if (TieneAudio)
                FijarTiempoAudio(segundos);

            if (!EstaPreparado)
                return;

            if (EstaReproduciendo)
            {
                if (AudioEsMaestro)
                    videoPlayer.externalReferenceTime = segundos;
                videoPlayer.time = segundos;
                if (!videoPlayer.isPlaying)
                    videoPlayer.Play();

                // No forzar resincronizaciones mientras el salto está en curso; al completarse se acorta.
                _proximaResincronizacion = Time.unscaledTime + SegundosMaximosSalto;
            }
            else
            {
                MostrarFrameActual();
            }
        }

        /// <summary>Lleva vídeo y audio al segundo 0 y los deja en pausa.</summary>
        public void ResetearAlInicio()
        {
            _pausaTrasFundido = false;
            _volumenObjetivo = 0f;
            _tiempoPausado = 0d;
            EstaReproduciendo = false;

            audioSource.Stop();
            audioSource.volume = 0f;
            if (TieneAudio)
                FijarTiempoAudio(0d);

            if (EstaPreparado)
                MostrarFrameActual();
        }

        private void Update()
        {
            if (_sm == null)
                return;

            ActualizarFundido();

            if (!EstaReproduciendo)
                return;

            if (TieneAudio)
                ComprobarBucleYFin();

            if (EstaReproduciendo)
                Sincronizar();
        }

        private void Arrancar(float volumen)
        {
            _pausaTrasFundido = false;
            _volumenObjetivo = volumen;

            if (EstaReproduciendo)
                return;

            if (TieneAudio && _tiempoPausado >= audioSource.clip.length)
                _tiempoPausado = 0d;

            EstaReproduciendo = true;

            if (TieneAudio)
            {
                audioSource.volume = 0f;
                FijarTiempoAudio(_tiempoPausado);
                audioSource.Play();
            }

            if (EstaPreparado)
            {
                // Al congelar un frame el vídeo se adelanta un poco: se alinea antes de arrancar.
                if (Math.Abs(videoPlayer.time - _tiempoPausado) > _sm.umbralDesincronizacion)
                    videoPlayer.time = _tiempoPausado;

                if (AudioEsMaestro)
                    videoPlayer.externalReferenceTime = _tiempoPausado;
                videoPlayer.Play();
            }
        }

        private void DetenerAhora()
        {
            _pausaTrasFundido = false;
            _tiempoPausado = TiempoActual;
            EstaReproduciendo = false;

            audioSource.volume = 0f;
            audioSource.Pause();
            if (EstaPreparado)
                videoPlayer.Pause();
        }

        private void ActualizarFundido()
        {
            float duracion = _sm.duracionFundidoAudio;
            float paso = duracion > 0f ? Time.unscaledDeltaTime / duracion : 1f;
            audioSource.volume = Mathf.MoveTowards(audioSource.volume, _volumenObjetivo, paso);

            if (_pausaTrasFundido && Mathf.Approximately(audioSource.volume, _volumenObjetivo))
                DetenerAhora();
        }

        private void ComprobarBucleYFin()
        {
            int samples = audioSource.timeSamples;

            // Solo un salto grande es el bucle; una corrección de sincronía retrocede muy poco.
            if (samples < _ultimosSamples - audioSource.clip.samples / 2)
                OnBucleCompletado?.Invoke();
            _ultimosSamples = samples;

            if (!_sm.reproducirEnBucle && !audioSource.isPlaying && Application.isFocused)
            {
                _tiempoPausado = audioSource.clip.length;
                EstaReproduciendo = false;
                if (EstaPreparado)
                    videoPlayer.Pause();
            }
        }

        private void Sincronizar()
        {
            if (!EstaPreparado)
                return;

            if (AudioEsMaestro)
            {
                double tiempo = TiempoActual;
                videoPlayer.externalReferenceTime = tiempo;

                // El reloj externo corrige la deriva, pero no recupera un vídeo que se ha quedado muy atrás.
                if (DesfaseActual > _sm.umbralResincronizarVideo && Time.unscaledTime >= _proximaResincronizacion)
                {
                    videoPlayer.time = tiempo;
                    SaltosForzados++;

                    // Margen por si el salto no llega a completarse; al completarse se acorta.
                    _proximaResincronizacion = Time.unscaledTime + SegundosMaximosSalto;
                }
            }
            else if (TieneAudio && DesfaseActual > _sm.umbralDesincronizacion)
            {
                FijarTiempoAudio(videoPlayer.time);
            }
        }

        private void AlCompletarSalto(VideoPlayer reproductor)
        {
            _proximaResincronizacion = Time.unscaledTime + _sm.esperaTrasResincronizar;
        }

        private void AlPerderFrame(VideoPlayer reproductor)
        {
            FramesPerdidos++;
        }

        private void AsignarClip(LanguageEntry entrada)
        {
            audioSource.clip = entrada != null ? entrada.audio : null;
            _ultimosSamples = 0;

            if (entrada != null && entrada.audio == null)
                Debug.LogWarning($"[VR360] El idioma '{entrada.codigo}' no tiene audio asignado; se reproduce solo el vídeo.", this);

            videoPlayer.timeReference = AudioEsMaestro ? VideoTimeReference.ExternalTime : VideoTimeReference.InternalTime;
        }

        private void FijarTiempoAudio(double segundos)
        {
            AudioClip clip = audioSource.clip;
            audioSource.timeSamples = Mathf.Clamp((int)(segundos * clip.frequency), 0, clip.samples - 1);
            _ultimosSamples = audioSource.timeSamples;
        }

        private void AlPrepararVideo(VideoPlayer reproductor)
        {
            EstaPreparado = true;
            AvisarSiDuracionesDifieren();

            if (EstaReproduciendo)
            {
                reproductor.time = TiempoActual;
                reproductor.Play();
            }
            else
            {
                MostrarFrameActual();
            }
        }

        /// <summary>
        /// Lleva el vídeo a su tiempo de pausa y lo deja congelado ahí. Un VideoPlayer preparado o
        /// en pausa no refresca la textura por sí solo, así que reproduce hasta el primer frame listo.
        /// </summary>
        private void MostrarFrameActual()
        {
            videoPlayer.frameReady -= AlMostrarFrame;
            videoPlayer.frameReady += AlMostrarFrame;
            videoPlayer.sendFrameReadyEvents = true;
            if (AudioEsMaestro)
                videoPlayer.externalReferenceTime = _tiempoPausado;
            videoPlayer.time = _tiempoPausado;
            videoPlayer.Play();
        }

        private void AlMostrarFrame(VideoPlayer reproductor, long frame)
        {
            // Puede llegar un frame anterior al salto; pausar ahí lo cancelaría y dejaría la imagen vieja.
            if (!EstaReproduciendo && Math.Abs(reproductor.time - _tiempoPausado) > _sm.umbralResincronizarVideo)
                return;

            reproductor.frameReady -= AlMostrarFrame;
            reproductor.sendFrameReadyEvents = false;
            if (!EstaReproduciendo)
                reproductor.Pause();
        }

        private void AvisarSiDuracionesDifieren()
        {
            foreach (LanguageEntry entrada in _sm.idiomas.entradas)
            {
                if (entrada.audio == null)
                    continue;

                double diferencia = Math.Abs(entrada.audio.length - videoPlayer.length);
                if (diferencia > _sm.toleranciaDuracionAudioVideo)
                    Debug.LogWarning($"[VR360] El audio '{entrada.codigo}' dura {entrada.audio.length:F2} s y el vídeo {videoPlayer.length:F2} s (diferencia de {diferencia:F2} s).", this);
            }
        }

        private void AlFallarVideo(VideoPlayer reproductor, string mensaje)
        {
            Debug.LogError($"[VR360] No se puede reproducir el vídeo '{reproductor.url}': {mensaje}", this);
        }

        private void AlLlegarAlFinDelVideo(VideoPlayer reproductor)
        {
            if (!TieneAudio && _sm.reproducirEnBucle)
                OnBucleCompletado?.Invoke();
        }

        private void LimpiarTextura()
        {
            RenderTexture anterior = RenderTexture.active;
            RenderTexture.active = texturaVideo;
            GL.Clear(false, true, Color.black);
            RenderTexture.active = anterior;
        }
    }
}
