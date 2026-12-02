using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.UI;
#endif

namespace VR360
{
    /// <summary>
    /// Menú de idioma en forma de panel con botones para pulsar con el dedo: genera los botones,
    /// avisa al SceneManager y evita las pulsaciones accidentales. No decide transiciones. Todo su
    /// comportamiento se ajusta en el prefab LanguagePanel.
    /// </summary>
    [RequireComponent(typeof(GazeFollowPanel))]
    public class LanguagePanel : MenuIdioma
    {
        [Tooltip("Canvas World Space del panel.")]
        [SerializeField] private Canvas canvas;

        [Tooltip("Agrupa el panel para el fundido al ocultarlo.")]
        [SerializeField] private CanvasGroup grupo;

        [Tooltip("Contenedor con GridLayoutGroup donde se generan los botones de idioma.")]
        [SerializeField] private Transform contenedorIdiomas;

        [Tooltip("Prefab del botón de idioma.")]
        [SerializeField] private LanguageButton prefabBotonIdioma;

        [Tooltip("Botón de subtítulos.")]
        [SerializeField] private SubtitleToggle botonSubtitulos;

        [Tooltip("Botón Play.")]
        [SerializeField] private BotonPoke botonPlay;

        [Tooltip("Fuente 2D del sonido de clic.")]
        [SerializeField] private AudioSource fuenteClic;

        [Header("Comportamiento")]
        [Tooltip("Duración en segundos del fundido al ocultar el panel tras pulsar Play.")]
        [SerializeField, Min(0f)] private float duracionFundido = 0.3f;

        [Tooltip("Tiempo en segundos que el panel queda bloqueado tras una pulsación válida, para evitar dobles pulsaciones.")]
        [SerializeField, Min(0f)] private float bloqueoTrasPulsacion = 0.5f;

        [Tooltip("Distancia en metros que se hunde un botón al pulsarlo.")]
        [SerializeField, Min(0f)] private float hundimientoBoton = 0.005f;

        [Tooltip("Sonido corto que suena al pulsar un botón.")]
        [SerializeField] private AudioClip sonidoClic;

        private readonly List<LanguageButton> _botones = new List<LanguageButton>();
        private readonly HashSet<BotonPoke> _botonesConDedo = new HashSet<BotonPoke>();
        private SceneManager _sm;
        private GazeFollowPanel _seguimiento;
        private float _bloqueadoHasta;
        private bool _ocultando;

        /// <summary>False mientras dura el bloqueo anti doble pulsación, el fundido o el movimiento del panel.</summary>
        public bool AceptaPulsaciones =>
            !_ocultando && Time.unscaledTime >= _bloqueadoHasta && !_seguimiento.Bloqueado;

        /// <summary>True mientras haya un dedo (o el ratón, en el Editor) encima de algún botón.</summary>
        public bool HayDedoEncima => _botonesConDedo.Count > 0;

        /// <summary>Distancia que se hunde un botón, en unidades locales del canvas.</summary>
        public float HundimientoLocal => hundimientoBoton / transform.lossyScale.z;

        public override void Inicializar(SceneManager sceneManager)
        {
            _sm = sceneManager;
            _seguimiento = GetComponent<GazeFollowPanel>();
            _seguimiento.Inicializar(_sm, () => HayDedoEncima);
            canvas.worldCamera = _sm.cabeza.GetComponent<Camera>();

#if UNITY_EDITOR
            // Sin XR en el Editor no hay dedos: el ratón sirve para probar el panel en la vista Game.
            if (canvas.GetComponent<GraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<GraphicRaycaster>();
#endif

            foreach (LanguageEntry entrada in _sm.idiomas.entradas)
            {
                LanguageButton boton = Instantiate(prefabBotonIdioma, contenedorIdiomas);
                boton.Configurar(entrada, this, _sm);
                _botones.Add(boton);
            }

            botonSubtitulos.Inicializar(_sm, this);
            botonPlay.Inicializar(this);
            botonPlay.OnPulsado += _sm.Reproducir;

            if (fuenteClic != null)
                fuenteClic.clip = sonidoClic;

            _sm.OnIdiomaCambiado += ResaltarIdioma;
            ResaltarIdioma(_sm.IdiomaActual);
        }

        /// <summary>Muestra el panel al instante, colocado delante de la cabeza.</summary>
        public override void Mostrar()
        {
            _ocultando = false;
            gameObject.SetActive(true);
            grupo.alpha = 1f;
            _seguimiento.ColocarDelante();
        }

        /// <summary>Oculta el panel con un fundido.</summary>
        public override void Ocultar()
        {
            _ocultando = true;
        }

        /// <summary>Lo llaman los botones cuando un dedo entra o sale de ellos.</summary>
        public void NotificarDedoEncima(BotonPoke boton, bool encima)
        {
            if (encima)
                _botonesConDedo.Add(boton);
            else
                _botonesConDedo.Remove(boton);
        }

        /// <summary>Registra una pulsación válida y bloquea el panel. Devuelve false si debe ignorarse.</summary>
        public bool RegistrarPulsacion()
        {
            if (!AceptaPulsaciones)
                return false;

            _bloqueadoHasta = Time.unscaledTime + bloqueoTrasPulsacion;
            if (fuenteClic != null && sonidoClic != null)
                fuenteClic.PlayOneShot(sonidoClic);
            return true;
        }

        private void OnDestroy()
        {
            if (_sm != null)
                _sm.OnIdiomaCambiado -= ResaltarIdioma;
        }

        private void Update()
        {
            if (_sm == null)
                return;

            // El bloqueo anti doble pulsación no corta los rayos: así el botón sigue hundido y con
            // su color mientras el dedo está dentro. Las pulsaciones se filtran en AceptaPulsaciones.
            grupo.blocksRaycasts = !_ocultando && !_seguimiento.Bloqueado;

            if (!_ocultando)
                return;

            grupo.alpha = duracionFundido > 0f ? Mathf.MoveTowards(grupo.alpha, 0f, Time.unscaledDeltaTime / duracionFundido) : 0f;
            if (grupo.alpha <= 0f)
            {
                _ocultando = false;
                gameObject.SetActive(false);
            }
        }

        private void ResaltarIdioma(LanguageEntry entrada)
        {
            foreach (LanguageButton boton in _botones)
                boton.Resaltar(boton.Entrada == entrada);
        }
    }
}
