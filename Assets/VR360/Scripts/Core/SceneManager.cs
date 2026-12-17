using System;
using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace VR360
{
    /// <summary>
    /// Configuración y máquina de estados de la experiencia. Es el único script que decide
    /// transiciones; los demás leen de aquí la configuración y no guardan copia propia.
    /// </summary>
    [DisallowMultipleComponent]
    public class SceneManager : MonoBehaviour
    {
        public static SceneManager Instancia { get; private set; }

        [Header("Subtítulos")]
        [Tooltip("Check principal de build. Si está desmarcado no se carga ningún subtítulo, se oculta el botón de subtítulos y el SubtitleController se desactiva.")]
        public bool subtitulosIncluidosEnBuild = true;

        [Tooltip("Si está marcado (y el check anterior también), el panel muestra el botón de subtítulos.")]
        public bool permitirEleccionUsuario = true;

        [Tooltip("Estado inicial del botón de subtítulos, o estado fijo si el usuario no puede elegir.")]
        public bool subtitulosActivosPorDefecto = true;

        [Tooltip("Estilo editable de los subtítulos (distancia, ángulo, tamaño, opacidad y colores).")]
        public SubtitleStyle estiloSubtitulos;

        [Header("Idiomas")]
        [Tooltip("Base de datos con el vídeo común y los subtítulos de cada idioma. Las voces están en la Timeline (grupo Locuciones).")]
        public LanguageDatabase idiomas;

        [Tooltip("Código del idioma preseleccionado al abrir el panel. Play funciona sin tocar ningún idioma.")]
        public string idiomaPorDefecto = "es";

        [Header("Vídeo")]
        [Tooltip("TimelineMaestra: el vídeo sigue a la Timeline de la experiencia. VideoMaestro: alternativa si el vídeo da saltos en el Quest; la Timeline (y la voz) se corrige al superar el umbral de desincronización.")]
        public ModoSincronizacion modoSincronizacion = ModoSincronizacion.TimelineMaestra;

        [Tooltip("Diferencia máxima en segundos entre la duración de la Timeline y la del vídeo antes de avisar en consola.")]
        [Min(0f)] public float toleranciaDuracionAudioVideo = 0.1f;

        [Tooltip("Duración en segundos del fundido desde negro al volver al panel de idioma.")]
        [Min(0f)] public float duracionFundidoEscena = 0.3f;

        [Tooltip("Duración en segundos del fundido a negro al terminar la experiencia, antes de volver al panel de idioma.")]
        [Min(0f)] public float duracionFundidoFinal = 1.5f;

        [Header("Audio")]
        [Tooltip("Duración en segundos del fundido de entrada y salida del audio al pulsar Play o pausar.")]
        [Min(0f)] public float duracionFundidoAudio = 0.2f;

        [Tooltip("Diferencia máxima en segundos entre vídeo y Timeline antes de corregir.")]
        [Min(0f)] public float umbralDesincronizacion = 0.08f;

        [Tooltip("Desfase en segundos a partir del cual se fuerza un salto del vídeo al tiempo del audio, porque el reloj externo no recupera diferencias grandes.")]
        [Min(0.1f)] public float umbralResincronizarVideo = 0.5f;

        [Tooltip("Segundos de espera tras un salto forzado antes de permitir otro, para no encadenar saltos mientras el vídeo se recupera.")]
        [Min(0f)] public float esperaTrasResincronizar = 3f;

        [Header("Gafas")]
        [Tooltip("Tiempo en segundos sin presencia antes de dar por quitadas las gafas, para ignorar falsos negativos del sensor. Al quitárselas, la experiencia vuelve siempre al principio y el menú aparece al ponérselas.")]
        [Min(0f)] public float segundosConfirmarRetirada = 1f;

        [Header("Realidad mixta")]
        [Tooltip("La elección de idioma se hace en realidad mixta, viendo la sala real, y al elegir se pasa al vídeo con una transición. Si está desmarcado, todo es realidad virtual.")]
        public bool seleccionEnRealidadMixta = true;

        [Header("Recentrado")]
        [Tooltip("Al arrancar y cada vez que alguien se pone las gafas, gira el mundo para que la pantalla inicial del vídeo quede delante, como al mantener pulsado el botón Meta. Si el usuario recentra con el botón Meta, se vuelve a alinear.")]
        public bool recentrarAlPonerGafas = true;

        [Header("Kiosco")]
        [Tooltip("Uso desatendido: la pantalla no se suspende, la app sigue en segundo plano, la vista se recentra al ponerse las gafas y se ocultan las herramientas de depuración.")]
        public bool modoKiosco = false;

        [Header("Interacción")]
        [Tooltip("Habilita los mandos con rayo como respaldo de las manos, para pulsar con gatillo.")]
        public bool permitirMandos = false;

        [Header("Depuración")]
        [Tooltip("Muestra estado, tiempo de ausencia y desfase vídeo-audio. Se ignora en modo kiosco.")]
        public bool modoDebug = false;

        [Tooltip("En el Editor alterna gafas puestas y quitadas. Se ignora en modo kiosco.")]
        public KeyCode teclaSimularGafas = KeyCode.P;

        [Tooltip("Herramienta de pruebas para adelantar y atrasar el vídeo: un panel que se pulsa con el dedo al mirar hacia abajo, teclas en el Editor y una barra en este Inspector. Desmárcalo para la build final. Se ignora en modo kiosco.")]
        public bool permitirSaltoVideo = true;

        /// <summary>True si la herramienta de salto de vídeo de pruebas está disponible.</summary>
        public bool SaltoVideoActivo => permitirSaltoVideo && !modoKiosco;

        [Header("Referencias de escena")]
        [Tooltip("Transform de la cámara principal.")]
        public Transform cabeza;

        [Tooltip("XR Origin del rig, usado para recentrar la vista al ponerse las gafas.")]
        public XROrigin xrOrigin;

        [Tooltip("Controlador de vídeo y audio.")]
        public VideoController videoController;

        [Tooltip("Timeline de la experiencia, el reloj maestro (objeto «Timeline VR360»).")]
        public TimelineExperiencia timelineExperiencia;

        [Tooltip("Detector de gafas puestas y quitadas.")]
        public HeadsetPresenceMonitor monitorPresencia;

        [Tooltip("Controlador de subtítulos.")]
        public SubtitleController controladorSubtitulos;

        [Tooltip("Esfera del vídeo 360 y transición entre la realidad mixta y el vídeo. Opcional: sin ella, el vídeo se ve con el skybox.")]
        public TransicionRealidad transicionRealidad;

        [Tooltip("Fundidos a negro delante de la cámara.")]
        public Fader fader;

        [Tooltip("Panel de depuración.")]
        public DebugOverlay debugOverlay;

        [Tooltip("Gestor del rig que activa manos o mandos según lo que detecte.")]
        public XRInputModalityManager gestorModalidad;

        [Tooltip("Rayos y modelos de los mandos, activos solo con permitirMandos.")]
        public GameObject[] objetosMandos;

        /// <summary>Estado actual de la experiencia.</summary>
        public Estado EstadoActual { get; private set; } = Estado.SeleccionIdioma;

        /// <summary>Idioma resaltado en el panel.</summary>
        public LanguageEntry IdiomaActual { get; private set; }

        /// <summary>
        /// Menú de idioma en uso: el que esté activo en la escena al arrancar. Para probar otro
        /// estilo de menú se desactiva el prefab del actual y se activa el del otro.
        /// </summary>
        public MenuIdioma MenuActual { get; private set; }

        /// <summary>True solo si los subtítulos están en la build y la elección actual lo permite.</summary>
        public bool SubtitulosActivos =>
            subtitulosIncluidosEnBuild &&
            (permitirEleccionUsuario ? _eleccionSubtitulos : subtitulosActivosPorDefecto);

        /// <summary>Segundos transcurridos desde la retirada de las gafas, medidos con reloj real.</summary>
        public double SegundosAusencia =>
            EstadoActual == Estado.Ausente ? (DateTime.UtcNow - _momentoRetirada).TotalSeconds : 0d;

        public event Action<Estado, Estado> OnEstadoCambiado;
        public event Action<LanguageEntry> OnIdiomaCambiado;
        public event Action<bool> OnSubtitulosCambiados;
        public event Action OnExperienciaReseteada;

        private bool _eleccionSubtitulos;
        private DateTime _momentoRetirada;
        private XRInputSubsystem _entradaXR;
        private Coroutine _finEnCurso;
        private readonly List<XRInputSubsystem> _subsistemasEntrada = new();

        private bool DebeRecentrar => recentrarAlPonerGafas || modoKiosco;

        private void Awake()
        {
            if (Instancia != null && Instancia != this)
            {
                Debug.LogError("[VR360] Hay más de un SceneManager en la escena; se ignora este.", this);
                enabled = false;
                return;
            }

            Instancia = this;
        }

        private void OnDestroy()
        {
            if (Instancia == this)
                Instancia = null;
            if (_entradaXR != null)
                _entradaXR.trackingOriginUpdated -= AlRecentrarElSistema;
        }

        private void Start()
        {
            MenuActual = BuscarMenuActivo();
            if (!ReferenciasCompletas())
            {
                enabled = false;
                return;
            }

            AplicarModoKiosco();
            AplicarMandos();

            _eleccionSubtitulos = subtitulosActivosPorDefecto;
            IdiomaActual = ResolverIdiomaPorDefecto();

            monitorPresencia.Inicializar(this);
            monitorPresencia.OnGafasQuitadas += AlQuitarGafas;
            monitorPresencia.OnGafasPuestas += AlPonerGafas;

            timelineExperiencia.Inicializar(this);
            timelineExperiencia.OnFinAlcanzado += AlTerminarTimeline;

            videoController.Inicializar(this);
            videoController.Preparar();

            MenuActual.Inicializar(this);

            if (controladorSubtitulos != null)
            {
                controladorSubtitulos.gameObject.SetActive(subtitulosIncluidosEnBuild);
                if (subtitulosIncluidosEnBuild)
                    controladorSubtitulos.Inicializar(this);
            }

            if (fader != null)
                fader.Inicializar(this);

            if (debugOverlay != null)
            {
                bool mostrarDepuracion = modoDebug && !modoKiosco;
                debugOverlay.gameObject.SetActive(mostrarDepuracion);
                if (mostrarDepuracion)
                    debugOverlay.Inicializar(this);
            }

            EntrarEnSeleccion();
            StartCoroutine(PrepararRecentrado());
        }

        // Al arrancar, la pose de la cabeza aún puede no ser real: se espera al seguimiento para el primer
        // recentrado y para escuchar el recentrado del sistema (botón Meta).
        private IEnumerator PrepararRecentrado()
        {
            float limite = Time.unscaledTime + 5f;
            while (!CabezaConSeguimiento() && Time.unscaledTime < limite)
                yield return null;

            // Un frame más para que la cámara ya tenga la pose nueva.
            yield return null;

            SubsystemManager.GetSubsystems(_subsistemasEntrada);
            foreach (XRInputSubsystem subsistema in _subsistemasEntrada)
            {
                if (!subsistema.running)
                    continue;
                _entradaXR = subsistema;
                _entradaXR.trackingOriginUpdated += AlRecentrarElSistema;
                break;
            }

            if (DebeRecentrar)
                RecentrarYRecolocar();
        }

        // El usuario ha recentrado con el botón Meta: el giro que se aplicó al rig ya no vale. La pose de la
        // cabeza se actualiza después del aviso, así que se espera un par de frames.
        private void AlRecentrarElSistema(XRInputSubsystem subsistema)
        {
            if (DebeRecentrar && isActiveAndEnabled)
                StartCoroutine(RecentrarTrasRecentradoDelSistema());
        }

        private IEnumerator RecentrarTrasRecentradoDelSistema()
        {
            yield return null;
            yield return null;
            RecentrarYRecolocar();
        }

        private static bool CabezaConSeguimiento()
        {
            InputDevice dispositivo = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            return dispositivo.isValid && dispositivo.TryGetFeatureValue(CommonUsages.isTracked, out bool rastreada) && rastreada;
        }

        private void RecentrarYRecolocar()
        {
            Recentrar();
            if (EstadoActual == Estado.SeleccionIdioma && MenuActual != null)
                MenuActual.Recolocar();
        }

        private void OnValidate()
        {
            if (!subtitulosIncluidosEnBuild && permitirEleccionUsuario)
                Debug.LogWarning("[VR360] subtitulosIncluidosEnBuild está desmarcado: permitirEleccionUsuario se ignora en runtime.", this);
        }

        /// <summary>Selecciona un idioma sin arrancar la reproducción. Lo llaman los botones de idioma.</summary>
        public void SeleccionarIdioma(string codigo)
        {
            if (EstadoActual != Estado.SeleccionIdioma)
                return;

            LanguageEntry entrada = idiomas.Buscar(codigo);
            if (entrada == null)
            {
                Debug.LogWarning($"[VR360] El idioma '{codigo}' no está en la base de datos.", this);
                return;
            }

            IdiomaActual = entrada;
            OnIdiomaCambiado?.Invoke(entrada);
        }

        /// <summary>Activa o desactiva los subtítulos. Lo llama el botón de subtítulos.</summary>
        public void EstablecerSubtitulos(bool activos)
        {
            if (EstadoActual != Estado.SeleccionIdioma || !subtitulosIncluidosEnBuild || !permitirEleccionUsuario)
                return;

            _eleccionSubtitulos = activos;
            OnSubtitulosCambiados?.Invoke(SubtitulosActivos);
        }

        /// <summary>Inicia la experiencia con el idioma resaltado; la transición se abre delante de la mirada.</summary>
        public void Reproducir()
        {
            Reproducir(cabeza.position + cabeza.forward);
        }

        /// <summary>
        /// Inicia la experiencia con el idioma resaltado. Si se estaba en realidad mixta, el vídeo se
        /// abre desde <paramref name="origenTransicion"/> (por ejemplo, la pompa elegida). Lo llama el menú al elegir.
        /// </summary>
        public void Reproducir(Vector3 origenTransicion)
        {
            if (EstadoActual != Estado.SeleccionIdioma)
                return;

            MenuActual.Ocultar();
            if (transicionRealidad != null)
                transicionRealidad.PasarAVirtual(origenTransicion - cabeza.position);
            // Aplica las voces del idioma y reconstruye la Timeline durante la transición, que oculta el tirón.
            videoController.Reanudar();
            CambiarEstado(Estado.Reproduciendo);
        }

        /// <summary>Muestra el menú con la Timeline parada (en el segundo 0 salvo pausa) y ya evaluada.</summary>
        private void EntrarEnSeleccion()
        {
            videoController.Pausar();

            if (transicionRealidad != null)
            {
                if (seleccionEnRealidadMixta)
                    transicionRealidad.PonerRealidadMixta();
                else
                    transicionRealidad.PonerVirtual();
            }

            MenuActual.Mostrar();
            if (fader != null)
                fader.FundirDesdeNegro();

            CambiarEstado(Estado.SeleccionIdioma);
        }

        /// <summary>
        /// Al quitarse las gafas la experiencia vuelve siempre al principio: vídeo en el segundo 0,
        /// audio cortado e idioma y subtítulos por defecto, para la siguiente persona.
        /// </summary>
        private void AlQuitarGafas()
        {
            if (EstadoActual == Estado.Ausente)
                return;

            CancelarFin();
            ResetearExperiencia();
            _momentoRetirada = DateTime.UtcNow;
            CambiarEstado(Estado.Ausente);
        }

        /// <summary>Al ponerse las gafas aparece el menú, con el vídeo al inicio.</summary>
        private void AlPonerGafas()
        {
            if (EstadoActual != Estado.Ausente)
                return;

            // Se repite el salto al segundo 0 por si el Quest suspendió la app antes de completarlo.
            ResetearExperiencia();

            // Quien se pone las gafas tiene siempre delante la pantalla inicial del vídeo y el menú.
            if (DebeRecentrar)
                Recentrar();

            EntrarEnSeleccion();
        }

        /// <summary>
        /// La Timeline ha llegado al final: fundido a negro y vuelta al menú en el segundo 0, conservando el
        /// idioma y los subtítulos elegidos. El reseteo completo solo se hace al quitarse las gafas.
        /// </summary>
        private void AlTerminarTimeline()
        {
            if (EstadoActual != Estado.Reproduciendo || _finEnCurso != null)
                return;

            _finEnCurso = StartCoroutine(TerminarExperiencia());
        }

        private IEnumerator TerminarExperiencia()
        {
            videoController.Pausar();
            if (fader != null)
            {
                fader.FundirANegro(duracionFundidoFinal);
                while (!fader.EnNegro)
                    yield return null;
            }

            _finEnCurso = null;
            if (EstadoActual != Estado.Reproduciendo)
                yield break;

            videoController.ResetearAlInicio();
            OnExperienciaReseteada?.Invoke();
            EntrarEnSeleccion();
        }

        private void CancelarFin()
        {
            if (_finEnCurso == null)
                return;

            StopCoroutine(_finEnCurso);
            _finEnCurso = null;
        }

        /// <summary>Vídeo a 0, subtítulos al índice 0, elección de subtítulos e idioma a sus valores por defecto.</summary>
        private void ResetearExperiencia()
        {
            videoController.ResetearAlInicio();
            IdiomaActual = ResolverIdiomaPorDefecto();
            OnIdiomaCambiado?.Invoke(IdiomaActual);
            RestablecerSubtitulos();
            OnExperienciaReseteada?.Invoke();
        }

        private void RestablecerSubtitulos()
        {
            _eleccionSubtitulos = subtitulosActivosPorDefecto;
            OnSubtitulosCambiados?.Invoke(SubtitulosActivos);
        }

        private void CambiarEstado(Estado nuevo)
        {
            Estado anterior = EstadoActual;
            EstadoActual = nuevo;
            OnEstadoCambiado?.Invoke(anterior, nuevo);
        }

        private LanguageEntry ResolverIdiomaPorDefecto()
        {
            LanguageEntry entrada = idiomas.Buscar(idiomaPorDefecto);
            if (entrada != null)
                return entrada;

            Debug.LogWarning($"[VR360] idiomaPorDefecto '{idiomaPorDefecto}' no está en la base de datos; se usa el primero.", this);
            return idiomas.entradas.Count > 0 ? idiomas.entradas[0] : null;
        }

        private void AplicarModoKiosco()
        {
            if (!modoKiosco)
                return;

            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.runInBackground = true;
        }

        private void AplicarMandos()
        {
            if (objetosMandos != null)
            {
                foreach (GameObject objeto in objetosMandos)
                {
                    if (objeto != null)
                        objeto.SetActive(permitirMandos);
                }
            }

            if (permitirMandos || gestorModalidad == null)
                return;

            // Sin mandos, el gestor deja de activar sus objetos aunque el usuario coja uno.
            GameObject izquierdo = gestorModalidad.leftController;
            GameObject derecho = gestorModalidad.rightController;
            gestorModalidad.leftController = null;
            gestorModalidad.rightController = null;
            if (izquierdo != null)
                izquierdo.SetActive(false);
            if (derecho != null)
                derecho.SetActive(false);
        }

        /// <summary>Gira el rig para que el frente del vídeo quede donde mira el usuario.</summary>
        private void Recentrar()
        {
            if (xrOrigin == null)
                return;

            Vector3 arriba = xrOrigin.transform.up;
            Vector3 mirada = Vector3.ProjectOnPlane(cabeza.forward, arriba);
            if (mirada.sqrMagnitude < 0.0001f)
                return;

            xrOrigin.RotateAroundCameraUsingOriginUp(Vector3.SignedAngle(mirada, Vector3.forward, arriba));
        }

        /// <summary>Devuelve el menú de idioma activo en la escena; los desactivados se ignoran.</summary>
        private MenuIdioma BuscarMenuActivo()
        {
            MenuIdioma[] menus = FindObjectsByType<MenuIdioma>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (menus.Length > 1)
                Debug.LogWarning($"[VR360] Hay {menus.Length} menús de idioma activos; se usa '{menus[0].name}'. Desactiva los que no quieras usar.", this);

            return menus.Length > 0 ? menus[0] : null;
        }

        private bool ReferenciasCompletas()
        {
            bool completas = cabeza != null && videoController != null && timelineExperiencia != null && monitorPresencia != null && idiomas != null;
            if (!completas)
                Debug.LogError("[VR360] Faltan referencias en el SceneManager; la experiencia no arranca.", this);

            if (MenuActual == null)
            {
                Debug.LogError("[VR360] No hay ningún menú de idioma activo en la escena (por ejemplo, el prefab LanguagePanel); la experiencia no arranca.", this);
                completas = false;
            }

            return completas;
        }
    }
}
