using System;
using UnityEngine;
using UnityEngine.Video;

namespace VR360
{
    /// <summary>
    /// Reproduce el vídeo 360 común siguiendo el reloj de la Timeline de la experiencia
    /// (<see cref="TimelineExperiencia"/>), que es la que reproduce las voces de cada idioma. Aquí solo se
    /// controlan el arranque y la pausa (con fundido del volumen de la fuente de voz) y la sincronía del vídeo.
    /// </summary>
    public class VideoController : MonoBehaviour
    {
        // Tiempo que se espera a un salto en curso; un vídeo pesado puede tardar varios segundos.
        private const float SegundosMaximosSalto = 10f;

        // Un poco antes del final al saltar, para no disparar el fin justo al llegar.
        private const double MargenFinalSalto = 0.1d;

        [Tooltip("Reproductor del vídeo 360, sin pista de audio.")]
        [SerializeField] private VideoPlayer videoPlayer;

        [Tooltip("Fuente a la que están enlazadas las pistas de voz de la Timeline: la de la pompa de la presentadora, espacializada (su configuración 3D se respeta). Su volumen hace los fundidos, también de los demás sonidos de la pompa.")]
        [SerializeField] private AudioSource audioSource;

        [Tooltip("RenderTexture 2:1 que usa el material del skybox.")]
        [SerializeField] private RenderTexture texturaVideo;

        public bool EstaPreparado { get; private set; }

        /// <summary>True desde que se pide reproducir hasta que la pausa se hace efectiva.</summary>
        public bool EstaReproduciendo { get; private set; }

        /// <summary>Frames de vídeo que el decodificador no ha llegado a tiempo de entregar.</summary>
        public int FramesPerdidos { get; private set; }

        /// <summary>Saltos forzados del vídeo para recuperar la sincronía con la Timeline.</summary>
        public int SaltosForzados { get; private set; }

        /// <summary>Tiempo actual en segundos: el de la Timeline de la experiencia.</summary>
        public double TiempoActual => _timeline != null ? _timeline.Tiempo : 0d;

        /// <summary>Diferencia en segundos entre la Timeline y el vídeo.</summary>
        public double DesfaseActual => EstaPreparado && _timeline != null ? Math.Abs(TiempoActual - videoPlayer.time) : 0d;

        /// <summary>Duración en segundos: la de la Timeline.</summary>
        public double Duracion => _timeline != null ? _timeline.Duracion : 0d;

        private bool TimelineEsMaestra => _sm.modoSincronizacion == ModoSincronizacion.TimelineMaestra;

        private SceneManager _sm;
        private TimelineExperiencia _timeline;
        private float _volumenObjetivo;
        private bool _pausaTrasFundido;
        private float _proximaResincronizacion;

        /// <summary>Aplica la configuración fija del reproductor y de la fuente de audio.</summary>
        public void Inicializar(SceneManager sceneManager)
        {
            _sm = sceneManager;
            _timeline = _sm.timelineExperiencia;

            videoPlayer.playOnAwake = false;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.skipOnDrop = true;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = texturaVideo;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            videoPlayer.isLooping = false;
            videoPlayer.timeReference = TimelineEsMaestra ? VideoTimeReference.ExternalTime : VideoTimeReference.InternalTime;
            videoPlayer.prepareCompleted += AlPrepararVideo;
            videoPlayer.errorReceived += AlFallarVideo;
            videoPlayer.seekCompleted += AlCompletarSalto;
            videoPlayer.frameDropped += AlPerderFrame;

            // El clip lo pone la Timeline; la fuente aporta su espacialización (la voz sale de la pompa) y el volumen para los fundidos.
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.clip = null;
            audioSource.volume = 0f;

            LimpiarTextura();
        }

        /// <summary>Prepara el vídeo y lo deja en pausa en el segundo 0.</summary>
        public void Preparar()
        {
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

        /// <summary>
        /// Arranca la Timeline (con la voz del idioma actual) y el vídeo en el mismo frame, con fundido de
        /// entrada del volumen. Reconstruye el grafo de la Timeline: llamarlo durante una transición.
        /// </summary>
        public void Reanudar()
        {
            _pausaTrasFundido = false;
            _volumenObjetivo = 1f;

            if (EstaReproduciendo)
                return;

            double tiempo = TiempoActual;
            if (Duracion > 0d && tiempo >= Duracion - MargenFinalSalto)
                tiempo = 0d;

            EstaReproduciendo = true;
            audioSource.volume = 0f;
            if (_timeline != null)
                _timeline.Reproducir(tiempo);

            if (EstaPreparado)
            {
                // Al congelar un frame el vídeo se adelanta un poco: se alinea antes de arrancar.
                if (Math.Abs(videoPlayer.time - tiempo) > _sm.umbralDesincronizacion)
                    videoPlayer.time = tiempo;

                if (TimelineEsMaestra)
                    videoPlayer.externalReferenceTime = tiempo;
                videoPlayer.Play();
            }
        }

        /// <summary>Pausa Timeline y vídeo conservando el tiempo, con fundido de salida salvo que sea instantánea.</summary>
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

        /// <summary>
        /// Lleva Timeline y vídeo al segundo indicado sin cambiar si avanzan o no. Herramienta de pruebas
        /// para no tener que ver el vídeo entero; los subtítulos y las apariciones siguen al nuevo tiempo.
        /// Las señales de la Timeline que quedan en medio del salto no se disparan.
        /// </summary>
        public void IrA(double segundos)
        {
            double duracion = Duracion;
            if (duracion > 0d)
                segundos = Math.Min(segundos, duracion - MargenFinalSalto);
            segundos = Math.Max(0d, segundos);

            if (_timeline != null)
                _timeline.IrA(segundos);

            if (!EstaPreparado)
                return;

            if (EstaReproduciendo)
            {
                if (TimelineEsMaestra)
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

        /// <summary>Lleva Timeline y vídeo al segundo 0 y los deja parados, con la Timeline evaluada.</summary>
        public void ResetearAlInicio()
        {
            _pausaTrasFundido = false;
            _volumenObjetivo = 0f;
            EstaReproduciendo = false;
            audioSource.volume = 0f;

            if (_timeline != null)
                _timeline.Detener(0d);

            if (EstaPreparado)
                MostrarFrameActual();
        }

        private void Update()
        {
            if (_sm == null)
                return;

            ActualizarFundido();

            if (EstaReproduciendo)
                Sincronizar();
        }

        private void DetenerAhora()
        {
            _pausaTrasFundido = false;
            EstaReproduciendo = false;

            audioSource.volume = 0f;
            if (_timeline != null)
                _timeline.Pausar();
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

        private void Sincronizar()
        {
            if (!EstaPreparado || _timeline == null)
                return;

            if (TimelineEsMaestra)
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
            else if (DesfaseActual > _sm.umbralDesincronizacion && videoPlayer.isPlaying)
            {
                // Vídeo maestro: se corrige el tiempo de la Timeline (y con él la voz) hacia el del vídeo.
                _timeline.IrA(videoPlayer.time);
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
        /// Lleva el vídeo al tiempo de la Timeline y lo deja congelado ahí. Un VideoPlayer preparado o
        /// en pausa no refresca la textura por sí solo, así que reproduce hasta el primer frame listo.
        /// </summary>
        private void MostrarFrameActual()
        {
            videoPlayer.frameReady -= AlMostrarFrame;
            videoPlayer.frameReady += AlMostrarFrame;
            videoPlayer.sendFrameReadyEvents = true;
            double tiempo = TiempoActual;
            if (TimelineEsMaestra)
                videoPlayer.externalReferenceTime = tiempo;
            videoPlayer.time = tiempo;
            videoPlayer.Play();
        }

        private void AlMostrarFrame(VideoPlayer reproductor, long frame)
        {
            // Puede llegar un frame anterior al salto; pausar ahí lo cancelaría y dejaría la imagen vieja.
            if (!EstaReproduciendo && Math.Abs(reproductor.time - TiempoActual) > _sm.umbralResincronizarVideo)
                return;

            reproductor.frameReady -= AlMostrarFrame;
            reproductor.sendFrameReadyEvents = false;
            if (!EstaReproduciendo)
                reproductor.Pause();
        }

        private void AvisarSiDuracionesDifieren()
        {
            double diferencia = Math.Abs(Duracion - videoPlayer.length);
            if (Duracion > 0d && diferencia > _sm.toleranciaDuracionAudioVideo)
                Debug.LogWarning($"[VR360] La Timeline dura {Duracion:F2} s y el vídeo {videoPlayer.length:F2} s (diferencia de {diferencia:F2} s).", this);
        }

        private void AlFallarVideo(VideoPlayer reproductor, string mensaje)
        {
            Debug.LogError($"[VR360] No se puede reproducir el vídeo '{reproductor.url}': {mensaje}", this);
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
