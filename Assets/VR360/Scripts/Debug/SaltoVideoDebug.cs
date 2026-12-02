using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VR360
{
    /// <summary>
    /// Herramienta de pruebas para adelantar y atrasar el vídeo sin verlo entero. En las gafas es un
    /// panel pequeño que queda abajo, al mirar hacia el regazo, y se pulsa con el índice; en el Editor
    /// también hay teclas. Solo funciona con <see cref="SceneManager.permitirSaltoVideo"/> marcado
    /// (desmarcarlo para la build final) y nunca en modo kiosco.
    /// </summary>
    public class SaltoVideoDebug : MonoBehaviour
    {
        // Medidas del panel en milímetros: el canvas se escala a 1 unidad = 1 mm.
        private const float AnchoBoton = 56f;
        private const float AltoBoton = 56f;
        private const float Separacion = 8f;
        private const float AltoEtiqueta = 30f;
        private const float Margen = 10f;

        [Header("Saltos")]
        [Tooltip("Segundos que se mueve el vídeo con los botones y teclas de salto corto.")]
        [Min(0.1f)] public float saltoCorto = 10f;

        [Tooltip("Segundos que se mueve el vídeo con los botones y teclas de salto largo.")]
        [Min(0.1f)] public float saltoLargo = 60f;

        [Header("Panel en las gafas")]
        [Tooltip("Distancia en metros del panel a los ojos; debe quedar al alcance del dedo.")]
        [SerializeField, Min(0.1f)] private float distancia = 0.45f;

        [Tooltip("Grados por debajo del horizonte. Con unos 50° no se ve mirando al frente y basta con bajar la vista.")]
        [SerializeField, Range(0f, 80f)] private float anguloBajo = 50f;

        [Tooltip("Grados que puede girar la cabeza antes de que el panel la siga.")]
        [SerializeField, Range(0f, 90f)] private float margenGiro = 25f;

        [Tooltip("Grados por segundo a los que el panel alcanza a la cabeza.")]
        [SerializeField, Min(1f)] private float velocidadGiro = 120f;

        [Tooltip("Tiempo en segundos entre pulsaciones válidas, para no saltar dos veces sin querer.")]
        [SerializeField, Min(0f)] private float bloqueoTrasPulsacion = 0.35f;

        [Tooltip("Fondo de los botones; vacío = rectángulo liso.")]
        [SerializeField] private Sprite spriteBoton;

        [Tooltip("Fuente de los textos; vacío = la fuente por defecto de TextMeshPro.")]
        [SerializeField] private TMP_FontAsset fuente;

        [SerializeField] private Color colorFondo = new Color(0f, 0f, 0f, 0.6f);
        [SerializeField] private Color colorBoton = new Color(1f, 1f, 1f, 0.18f);
        [SerializeField] private Color colorHover = new Color(1f, 1f, 1f, 0.4f);
        [SerializeField] private Color colorPulsado = new Color(0.45f, 0.75f, 1f, 1f);

        [Header("Teclas (Editor)")]
        [Tooltip("Atrasa el salto corto. Las flechas y Shift ya los usa el simulador XR.")]
        public KeyCode teclaAtrasCorto = KeyCode.J;

        [Tooltip("Adelanta el salto corto.")]
        public KeyCode teclaAdelanteCorto = KeyCode.L;

        [Tooltip("Atrasa el salto largo.")]
        public KeyCode teclaAtrasLargo = KeyCode.U;

        [Tooltip("Adelanta el salto largo.")]
        public KeyCode teclaAdelanteLargo = KeyCode.O;

        [Tooltip("Vuelve al segundo 0.")]
        public KeyCode teclaInicio = KeyCode.Home;

        private class Boton
        {
            public RectTransform rect;
            public Image fondo;
            public System.Action accion;
            public float pulsadoHasta;
        }

        private readonly List<Boton> _botones = new List<Boton>();
        private readonly List<XRPokeInteractor> _dedos = new List<XRPokeInteractor>();
        private readonly Dictionary<XRPokeInteractor, Vector3> _puntaAnterior = new Dictionary<XRPokeInteractor, Vector3>();
        private readonly Key[] _claves = new Key[5];
        private GameObject _panel;
        private TMP_Text _etiqueta;
        private float _yaw;
        private float _bloqueadoHasta;
        private int _segundoMostrado = -1;
        private int _duracionMostrada = -1;

        /// <summary>Mueve el vídeo los segundos indicados (negativo hacia atrás).</summary>
        public static void Saltar(double segundos)
        {
            VideoController video = Video();
            if (video != null)
                IrA(video.TiempoActual + segundos);
        }

        /// <summary>Lleva el vídeo al segundo indicado y lo avisa en consola.</summary>
        public static void IrA(double segundos)
        {
            VideoController video = Video();
            if (video == null)
                return;

            video.IrA(segundos);
            Debug.Log($"[VR360] Salto de prueba a {Formatear(video.TiempoActual)} de {Formatear(video.Duracion)}.");
        }

        /// <summary>Tiempo como m:ss.</summary>
        public static string Formatear(double segundos)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt((float)segundos));
            return $"{total / 60}:{total % 60:00}";
        }

        private static VideoController Video()
        {
            SceneManager sm = SceneManager.Instancia;
            return sm != null && sm.SaltoVideoActivo ? sm.videoController : null;
        }

        private void Awake()
        {
            ConvertirTeclas();
        }

        private void OnValidate()
        {
            ConvertirTeclas();
        }

        private void Update()
        {
            ComprobarTeclas();
        }

        private void LateUpdate()
        {
            SceneManager sm = SceneManager.Instancia;
            bool visible = sm != null && sm.SaltoVideoActivo && sm.cabeza != null && sm.EstadoActual != Estado.Ausente;
            if (!visible)
            {
                if (_panel != null && _panel.activeSelf)
                    _panel.SetActive(false);
                return;
            }

            if (_panel == null)
                CrearPanel(sm);
            if (!_panel.activeSelf)
            {
                _panel.SetActive(true);
                _yaw = YawCabeza(sm.cabeza);
                _puntaAnterior.Clear();
            }

            bool dedoEncima = ComprobarDedos();
#if UNITY_EDITOR
            ComprobarRaton(sm);
#endif
            Colocar(sm.cabeza, dedoEncima);
            ActualizarEtiqueta(sm.videoController);
        }

        private void ComprobarTeclas()
        {
            Keyboard teclado = Keyboard.current;
            if (teclado == null || Video() == null)
                return;

            if (Pulsada(teclado, 0))
                Saltar(-saltoCorto);
            else if (Pulsada(teclado, 1))
                Saltar(saltoCorto);
            else if (Pulsada(teclado, 2))
                Saltar(-saltoLargo);
            else if (Pulsada(teclado, 3))
                Saltar(saltoLargo);
            else if (Pulsada(teclado, 4))
                IrA(0d);
        }

        private bool Pulsada(Keyboard teclado, int indice)
        {
            return _claves[indice] != Key.None && teclado[_claves[indice]].wasPressedThisFrame;
        }

        private void ConvertirTeclas()
        {
            KeyCode[] teclas = { teclaAtrasCorto, teclaAdelanteCorto, teclaAtrasLargo, teclaAdelanteLargo, teclaInicio };
            for (int i = 0; i < teclas.Length; i++)
            {
                // KeyCode y Key del Input System comparten nombre en letras y teclas especiales como Home.
                if (!System.Enum.TryParse(teclas[i].ToString(), out _claves[i]))
                {
                    _claves[i] = Key.None;
                    if (teclas[i] != KeyCode.None)
                        Debug.LogWarning($"[VR360] La tecla {teclas[i]} no tiene equivalente en el Input System.", this);
                }
            }
        }

        /// <summary>
        /// Un botón se pulsa cuando la punta de un índice lo atraviesa desde delante, igual que las pompas.
        /// Devuelve true si hay un dedo encima de algún botón, para que el panel no se mueva entonces.
        /// </summary>
        private bool ComprobarDedos()
        {
            bool encima = false;
            foreach (Boton boton in _botones)
                boton.fondo.color = Time.unscaledTime < boton.pulsadoHasta ? colorPulsado : colorBoton;

            foreach (XRPokeInteractor dedo in _dedos)
            {
                if (dedo == null || !dedo.isActiveAndEnabled)
                    continue;

                Vector3 punta = dedo.GetAttachTransform(null).position;
                bool hayAnterior = _puntaAnterior.TryGetValue(dedo, out Vector3 anterior);
                _puntaAnterior[dedo] = punta;

                foreach (Boton boton in _botones)
                {
                    if (!DentroDelBoton(boton, punta, out float profundidad))
                        continue;

                    // Profundidad en metros: negativa delante del botón (lado del usuario), positiva detrás.
                    if (profundidad > -0.04f && profundidad < 0.03f)
                    {
                        encima = true;
                        if (Time.unscaledTime >= boton.pulsadoHasta)
                            boton.fondo.color = colorHover;
                    }

                    if (hayAnterior && profundidad >= 0f && profundidad < 0.03f &&
                        DentroDelBoton(boton, anterior, out float profundidadAnterior) && profundidadAnterior < 0f)
                    {
                        Pulsar(boton);
                    }
                }
            }

            return encima;
        }

#if UNITY_EDITOR
        // Sin gafas en el Editor no hay dedos: un clic sobre el panel en la vista Game sirve para probarlo.
        private void ComprobarRaton(SceneManager sm)
        {
            Mouse raton = Mouse.current;
            if (UnityEngine.XR.XRSettings.isDeviceActive || raton == null || !raton.leftButton.wasPressedThisFrame)
                return;

            Camera camara = sm.cabeza.GetComponent<Camera>();
            if (camara == null)
                return;

            Ray rayo = camara.ScreenPointToRay(raton.position.ReadValue());
            Plane plano = new Plane(_panel.transform.forward, _panel.transform.position);
            if (!plano.Raycast(rayo, out float distanciaRayo))
                return;

            Vector3 punto = rayo.GetPoint(distanciaRayo);
            foreach (Boton boton in _botones)
            {
                if (DentroDelBoton(boton, punto, out _))
                {
                    Pulsar(boton);
                    return;
                }
            }
        }
#endif

        private static bool DentroDelBoton(Boton boton, Vector3 puntoMundo, out float profundidadMetros)
        {
            Vector3 local = boton.rect.InverseTransformPoint(puntoMundo);
            profundidadMetros = local.z * boton.rect.lossyScale.z;
            return boton.rect.rect.Contains(new Vector2(local.x, local.y));
        }

        private void Pulsar(Boton boton)
        {
            if (Time.unscaledTime < _bloqueadoHasta)
                return;

            _bloqueadoHasta = Time.unscaledTime + bloqueoTrasPulsacion;
            boton.pulsadoHasta = Time.unscaledTime + 0.15f;
            boton.fondo.color = colorPulsado;
            boton.accion();
        }

        /// <summary>
        /// Va con la cabeza en posición y solo sigue su giro horizontal cuando se sale del margen, así
        /// se queda quieto al bajar la vista para pulsarlo.
        /// </summary>
        private void Colocar(Transform cabeza, bool dedoEncima)
        {
            float yawCabeza = YawCabeza(cabeza);
            float diferencia = Mathf.DeltaAngle(_yaw, yawCabeza);
            if (!dedoEncima && Mathf.Abs(diferencia) > margenGiro)
                _yaw = Mathf.MoveTowardsAngle(_yaw, yawCabeza - Mathf.Sign(diferencia) * margenGiro * 0.5f, velocidadGiro * Time.unscaledDeltaTime);

            Quaternion direccion = Quaternion.Euler(anguloBajo, _yaw, 0f);
            Vector3 posicion = cabeza.position + direccion * Vector3.forward * distancia;
            _panel.transform.SetPositionAndRotation(posicion, Quaternion.LookRotation(posicion - cabeza.position, Vector3.up));
        }

        private static float YawCabeza(Transform cabeza)
        {
            Vector3 mirada = Vector3.ProjectOnPlane(cabeza.forward, Vector3.up);
            if (mirada.sqrMagnitude < 0.0001f)
                mirada = Vector3.ProjectOnPlane(cabeza.up, Vector3.up);
            return Quaternion.LookRotation(mirada, Vector3.up).eulerAngles.y;
        }

        private void ActualizarEtiqueta(VideoController video)
        {
            int segundo = Mathf.FloorToInt((float)video.TiempoActual);
            int duracion = Mathf.FloorToInt((float)video.Duracion);
            if (segundo == _segundoMostrado && duracion == _duracionMostrada)
                return;

            _segundoMostrado = segundo;
            _duracionMostrada = duracion;
            _etiqueta.text = $"Pruebas   {Formatear(segundo)} / {Formatear(duracion)}";
        }

        private void CrearPanel(SceneManager sm)
        {
            _dedos.AddRange(FindObjectsByType<XRPokeInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None));

            int numero = 5;
            float ancho = numero * AnchoBoton + (numero - 1) * Separacion + 2f * Margen;
            float alto = AltoEtiqueta + AltoBoton + 2f * Margen;

            _panel = new GameObject("PanelSaltoVideo", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _panel.transform.SetParent(transform, false);
            _panel.transform.localScale = Vector3.one * 0.001f;
            Canvas canvas = _panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = sm.cabeza.GetComponent<Camera>();
            canvas.sortingOrder = 100;
            _panel.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            RectTransform raiz = (RectTransform)_panel.transform;
            raiz.sizeDelta = new Vector2(ancho, alto);

            Image fondo = CrearImagen("Fondo", raiz, Vector2.zero, new Vector2(ancho, alto));
            fondo.color = colorFondo;

            _etiqueta = CrearTexto("Tiempo", raiz, new Vector2(0f, alto * 0.5f - Margen - AltoEtiqueta * 0.5f),
                new Vector2(ancho - 2f * Margen, AltoEtiqueta), 18f);

            string corto = $"{saltoCorto:0.#} s";
            string largo = saltoLargo >= 60f && saltoLargo % 60f == 0f ? $"{saltoLargo / 60f:0} min" : $"{saltoLargo:0.#} s";
            AgregarBoton(raiz, 0, numero, alto, "|<", () => IrA(0d));
            AgregarBoton(raiz, 1, numero, alto, "-" + largo, () => Saltar(-saltoLargo));
            AgregarBoton(raiz, 2, numero, alto, "-" + corto, () => Saltar(-saltoCorto));
            AgregarBoton(raiz, 3, numero, alto, "+" + corto, () => Saltar(saltoCorto));
            AgregarBoton(raiz, 4, numero, alto, "+" + largo, () => Saltar(saltoLargo));
        }

        private void AgregarBoton(RectTransform raiz, int indice, int numero, float alto, string texto, System.Action accion)
        {
            float anchoFila = numero * AnchoBoton + (numero - 1) * Separacion;
            float x = -anchoFila * 0.5f + AnchoBoton * 0.5f + indice * (AnchoBoton + Separacion);
            float y = -alto * 0.5f + Margen + AltoBoton * 0.5f;

            Image imagen = CrearImagen("Boton" + indice, raiz, new Vector2(x, y), new Vector2(AnchoBoton, AltoBoton));
            imagen.color = colorBoton;
            CrearTexto("Texto", imagen.rectTransform, Vector2.zero, new Vector2(AnchoBoton, AltoBoton), 15f);
            imagen.GetComponentInChildren<TMP_Text>().text = texto;

            _botones.Add(new Boton { rect = imagen.rectTransform, fondo = imagen, accion = accion });
        }

        private Image CrearImagen(string nombre, RectTransform padre, Vector2 posicion, Vector2 tamano)
        {
            GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)objeto.transform;
            rect.SetParent(padre, false);
            rect.anchoredPosition = posicion;
            rect.sizeDelta = tamano;

            Image imagen = objeto.GetComponent<Image>();
            imagen.raycastTarget = false;
            if (spriteBoton != null)
            {
                imagen.sprite = spriteBoton;
                imagen.type = spriteBoton.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                imagen.pixelsPerUnitMultiplier = 4f;
            }
            return imagen;
        }

        private TMP_Text CrearTexto(string nombre, RectTransform padre, Vector2 posicion, Vector2 tamano, float tamanoFuente)
        {
            GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform rect = (RectTransform)objeto.transform;
            rect.SetParent(padre, false);
            rect.anchoredPosition = posicion;
            rect.sizeDelta = tamano;

            TextMeshProUGUI texto = objeto.GetComponent<TextMeshProUGUI>();
            if (fuente != null)
                texto.font = fuente;
            texto.fontSize = tamanoFuente;
            texto.alignment = TextAlignmentOptions.Center;
            texto.color = Color.white;
            texto.raycastTarget = false;
            texto.textWrappingMode = TextWrappingModes.NoWrap;
            return texto;
        }
    }
}
