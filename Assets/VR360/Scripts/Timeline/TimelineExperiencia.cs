using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace VR360
{
    /// <summary>
    /// Reloj maestro de la experiencia: la Timeline «Experiencia» se reproduce de verdad en juego y todo lo
    /// demás (vídeo 360, apariciones, subtítulos) sigue su tiempo. Al empezar a reproducir deja sonar solo
    /// el grupo de locución del idioma elegido, dentro del grupo «Locuciones», y silencia los demás.
    /// Escucha al <see cref="SceneManager"/>, que sigue siendo el único que cambia de estado.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayableDirector))]
    public class TimelineExperiencia : MonoBehaviour
    {
        /// <summary>Nombre del grupo raíz que contiene un subgrupo por idioma, llamado con su código.</summary>
        public const string NombreGrupoLocuciones = "Locuciones";

        // Margen antes del final para dar la experiencia por terminada; con Hold el tiempo se queda en la duración.
        private const double MargenFin = 1d / 60d;

        [Tooltip("Director con la Timeline de la experiencia. Si se deja vacío, el de este objeto.")]
        [SerializeField] private PlayableDirector director;

        /// <summary>Se emite una vez al llegar la Timeline a su final reproduciendo.</summary>
        public event Action OnFinAlcanzado;

        /// <summary>Tiempo actual de la Timeline en segundos.</summary>
        public double Tiempo => director != null ? director.time : 0d;

        /// <summary>Duración de la Timeline en segundos.</summary>
        public double Duracion => director != null ? director.duration : 0d;

        /// <summary>True mientras la Timeline avanza.</summary>
        public bool EstaReproduciendo { get; private set; }

        public PlayableDirector Director => director;

        private SceneManager _sm;
        private TimelineAsset _asset;
        private readonly Dictionary<string, GroupTrack> _gruposIdioma = new();
        private readonly Dictionary<TrackAsset, bool> _mutesOriginales = new();
        private bool _finNotificado;

        /// <summary>Configura el director y deja la Timeline parada en el segundo 0, ya evaluada.</summary>
        public void Inicializar(SceneManager sceneManager)
        {
            _sm = sceneManager;
            if (director == null)
                director = GetComponent<PlayableDirector>();

            director.playOnAwake = false;
            director.timeUpdateMode = DirectorUpdateMode.DSPClock;
            director.extrapolationMode = DirectorWrapMode.Hold;

            _asset = director.playableAsset as TimelineAsset;
            if (_asset == null)
            {
                Debug.LogError("[VR360] El director de la experiencia no tiene una TimelineAsset.", this);
                return;
            }

            BuscarGruposIdioma();
            GuardarMutesOriginales();

            _sm.OnExperienciaReseteada += AlResetear;
            Detener(0d);
        }

        private void OnDestroy()
        {
            if (_sm != null)
                _sm.OnExperienciaReseteada -= AlResetear;

#if UNITY_EDITOR
            // Al salir de Play el asset no debe quedar con los mutes que puso el juego.
            RestaurarMutes();
#endif
        }

        /// <summary>
        /// Deja sonar solo el grupo de locución del idioma actual y arranca desde <paramref name="segundos"/>.
        /// Reconstruye el grafo, así que conviene llamarlo durante una transición que oculte el tirón.
        /// </summary>
        public void Reproducir(double segundos)
        {
            if (_asset == null)
                return;

            AplicarIdioma(_sm.IdiomaActual != null ? _sm.IdiomaActual.codigo : _sm.idiomaPorDefecto);
            director.RebuildGraph();
            director.time = segundos;
            director.Evaluate();
            director.Play();
            EstaReproduciendo = true;
            _finNotificado = false;
        }

        /// <summary>Pausa la Timeline conservando el tiempo y el grafo.</summary>
        public void Pausar()
        {
            if (_asset == null)
                return;

            EstaReproduciendo = false;
            if (director.state == PlayState.Playing)
                director.Pause();
        }

        /// <summary>Para la Timeline en ese segundo y la evalúa, para que todo quede en su estado de ese momento.</summary>
        public void Detener(double segundos)
        {
            if (_asset == null)
                return;

            EstaReproduciendo = false;
            _finNotificado = false;
            if (director.state == PlayState.Playing)
                director.Pause();
            director.time = segundos;
            director.Evaluate();
        }

        /// <summary>Salta a ese segundo sin cambiar si avanza o no. Las señales que quedan en medio no se disparan.</summary>
        public void IrA(double segundos)
        {
            if (_asset == null)
                return;

            director.time = segundos;
            _finNotificado = false;
            if (!EstaReproduciendo)
                director.Evaluate();
        }

        private void Update()
        {
            if (!EstaReproduciendo || _finNotificado || _asset == null)
                return;

            if (director.time >= director.duration - MargenFin)
            {
                _finNotificado = true;
                OnFinAlcanzado?.Invoke();
            }
        }

        private void AlResetear()
        {
            RestaurarMutes();
        }

        /// <summary>Desmuta el grupo de ese código y muta los demás grupos de idioma.</summary>
        private void AplicarIdioma(string codigo)
        {
            bool encontrado = false;
            foreach (KeyValuePair<string, GroupTrack> par in _gruposIdioma)
            {
                bool suena = par.Key == codigo;
                encontrado |= suena;
                if (par.Value.muted == suena)
                    par.Value.muted = !suena;
            }

            if (!encontrado)
                Debug.LogWarning($"[VR360] No hay grupo de locución '{codigo}' dentro de «{NombreGrupoLocuciones}»; no sonará ninguna voz.", this);
        }

        private void BuscarGruposIdioma()
        {
            _gruposIdioma.Clear();
            foreach (TrackAsset raiz in _asset.GetRootTracks())
            {
                if (raiz is not GroupTrack locuciones || raiz.name != NombreGrupoLocuciones)
                    continue;

                foreach (TrackAsset hijo in locuciones.GetChildTracks())
                    if (hijo is GroupTrack grupo && _sm.idiomas.Buscar(grupo.name) != null && !_gruposIdioma.ContainsKey(grupo.name))
                        _gruposIdioma.Add(grupo.name, grupo);
            }

            if (_gruposIdioma.Count == 0)
                Debug.LogWarning($"[VR360] La Timeline no tiene grupo «{NombreGrupoLocuciones}» con subgrupos por idioma; no sonará ninguna voz.", this);
        }

        private void GuardarMutesOriginales()
        {
            _mutesOriginales.Clear();
            foreach (GroupTrack grupo in _gruposIdioma.Values)
                _mutesOriginales[grupo] = grupo.muted;
        }

        private void RestaurarMutes()
        {
            foreach (KeyValuePair<TrackAsset, bool> par in _mutesOriginales)
                if (par.Key != null)
                    par.Key.muted = par.Value;
        }
    }
}
