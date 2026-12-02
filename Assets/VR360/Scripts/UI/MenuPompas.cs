using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace VR360
{
    /// <summary>
    /// Menú de idioma con pompas que flotan delante del usuario. Al tocar una pompa con el dedo,
    /// estalla y empieza el vídeo en ese idioma. Una mano guía recorre las pompas para enseñar el
    /// gesto y la frase de arriba cambia al idioma de la pompa señalada; la mano se aparta cuando el
    /// usuario acerca la suya, y entonces la frase sigue a la pompa más cercana a su dedo.
    /// </summary>
    [RequireComponent(typeof(GazeFollowPanel))]
    public class MenuPompas : MenuIdioma
    {
        [Tooltip("Prefab de una pompa.")]
        [SerializeField] private Pompa prefabPompa;

        [Tooltip("Contenedor donde se generan las pompas.")]
        [SerializeField] private Transform contenedorPompas;

        [Tooltip("Frase «Selecciona un idioma» encima de las pompas.")]
        [SerializeField] private TMP_Text titulo;

        [Tooltip("Mano 3D que enseña a tocar las pompas.")]
        [SerializeField] private ManoGuia manoGuia;

        [Tooltip("Opcional: anillo de flechas a la altura de la cintura que señala hacia las pompas cuando el usuario mira a otro lado.")]
        [SerializeField] private FlechasGuia flechasGuia;

        [Tooltip("Opcional (alternativa a las flechas): partículas que llevan la mirada hacia las pompas cuando el usuario mira a otro lado.")]
        [SerializeField] private AtractorMirada atractorMirada;

        [Tooltip("Fuente 2D del sonido al estallar.")]
        [SerializeField] private AudioSource fuenteSonido;

        [Tooltip("Sonido corto al estallar una pompa.")]
        [SerializeField] private AudioClip sonidoEstallido;

        [Tooltip("Sonido suave cuando una pompa pasa a ser la que el dedo va a tocar. Si se deja vacío, se genera un «blip» corto.")]
        [SerializeField] private AudioClip sonidoCerca;

        [Tooltip("Volumen del sonido al acercar el dedo. A 0 no suena.")]
        [SerializeField, Range(0f, 1f)] private float volumenCerca = 0.25f;

        [Tooltip("Cercanía (de 0 a 1) a partir de la cual la pompa pasa a ser la que se va a tocar y suena el aviso.")]
        [SerializeField, Range(0.05f, 1f)] private float umbralSonidoCerca = 0.5f;

        [Header("Texto")]
        [Tooltip("Color de la frase «Selecciona un idioma».")]
        [SerializeField] private Color colorTitulo = Color.white;

        [Tooltip("Color del nombre del idioma dentro de cada pompa.")]
        [SerializeField] private Color colorNombres = Color.white;

        [Tooltip("Opcional: pastilla oscura detrás de la frase para que se lea sobre cualquier fondo. Su ancho sigue a la frase en cada idioma.")]
        [SerializeField] private MeshRenderer etiquetaTitulo;

        [Tooltip("Espacio en metros entre la frase y los extremos de su etiqueta.")]
        [SerializeField, Min(0f)] private float margenEtiquetaTitulo = 0.022f;

        [Tooltip("Alto en metros de la etiqueta de la frase.")]
        [SerializeField, Min(0.001f)] private float altoEtiquetaTitulo = 0.048f;

        [Header("Disposición")]
        [Tooltip("Distancia horizontal en metros entre pompas de una misma fila.")]
        [SerializeField, Min(0.01f)] private float separacion = 0.15f;

        [Tooltip("Distancia vertical en metros entre las dos filas.")]
        [SerializeField, Min(0.01f)] private float separacionFilas = 0.12f;

        [Tooltip("Desplazamiento lateral en metros entre las dos filas, para que queden al tresbolillo.")]
        [SerializeField] private float desfaseFilas = 0.075f;

        [Tooltip("Curvatura de las filas: las pompas de los lados quedan más cerca del usuario.")]
        [SerializeField, Min(0f)] private float curvatura = 0.8f;

        [Tooltip("Altura en metros de la frase sobre el centro de las pompas.")]
        [SerializeField] private float alturaTitulo = 0.15f;

        [Header("Comportamiento")]
        [Tooltip("Segundos tras aparecer el menú en los que tocar no hace nada, para evitar toques sin querer.")]
        [SerializeField, Min(0f)] private float bloqueoInicial = 0.6f;

        [Tooltip("Distancia en metros a la superficie de la pompa a la que el dedo ya cuenta como dentro: estalla justo antes de tocarla.")]
        [SerializeField, Min(0f)] private float margenToque = 0.015f;

        [Tooltip("Distancia en metros a la superficie de una pompa a partir de la cual empieza a crecer y avivarse al acercar el dedo.")]
        [SerializeField, Min(0.001f)] private float distanciaResalte = 0.06f;

        [Tooltip("Distancia en metros entre el dedo y el centro de una pompa a partir de la cual el usuario está acercando la mano: la mano guía se aparta y la frase sigue a la pompa más cercana.")]
        [SerializeField, Min(0f)] private float distanciaManoCerca = 0.15f;

        [Tooltip("Segundos sin acercar la mano tras los que vuelve la mano guía.")]
        [SerializeField, Min(0f)] private float esperaVolverGuia = 4f;

        [Tooltip("Duración en segundos del fundido de las pompas que no se han elegido.")]
        [SerializeField, Min(0.01f)] private float duracionFundido = 0.4f;

        [Tooltip("Duración en segundos de cada mitad del cambio de idioma de la frase.")]
        [SerializeField, Min(0.01f)] private float duracionCambioTitulo = 0.15f;

        private readonly List<Pompa> _pompas = new List<Pompa>();
        private readonly List<XRPokeInteractor> _dedos = new List<XRPokeInteractor>();
        private readonly Dictionary<XRPokeInteractor, Vector3> _puntaAnterior = new Dictionary<XRPokeInteractor, Vector3>();
        private float[] _cercanias = new float[0];
        private Vector3[] _puntosDedo = new Vector3[0];
        private Pompa _pompaObjetivo;
        private SceneManager _sm;
        private GazeFollowPanel _seguimiento;
        private float _tiempoMostrado;
        private float _ultimaCercania = float.NegativeInfinity;
        private bool _dedoCerca;
        private bool _ocultando;
        private float _tiempoOcultando;
        private LanguageEntry _idiomaTitulo;
        private LanguageEntry _idiomaTituloPendiente;
        private float _alfaTitulo = 1f;
        private MaterialPropertyBlock _bloqueEtiquetaTitulo;
        private float _anchoEtiquetaTitulo;
        private float _anchoEtiquetaTituloObjetivo;
        private float _centroEtiquetaTitulo;
        private float _centroEtiquetaTituloObjetivo;

        private static readonly int IdOpacidad = Shader.PropertyToID("_Opacidad");
        private static readonly int IdTamano = Shader.PropertyToID("_Tamano");

        private bool AceptaToques =>
            !_ocultando && Time.unscaledTime - _tiempoMostrado >= bloqueoInicial && !_seguimiento.Bloqueado;

        public override void Inicializar(SceneManager sceneManager)
        {
            _sm = sceneManager;
            _seguimiento = GetComponent<GazeFollowPanel>();
            _seguimiento.Inicializar(_sm, () => _dedoCerca);
            _bloqueEtiquetaTitulo = new MaterialPropertyBlock();

            CrearPompas();
            manoGuia.Inicializar(_pompas);
            manoGuia.OnSenalar += pompa => CambiarTitulo(pompa.Entrada);
            if (atractorMirada != null)
                atractorMirada.Inicializar(_sm.cabeza, contenedorPompas);
            if (flechasGuia != null)
                flechasGuia.Inicializar(_sm.cabeza, contenedorPompas);

            if (fuenteSonido != null)
                fuenteSonido.clip = sonidoEstallido;
            if (sonidoCerca == null)
                sonidoCerca = CrearBlip();

            // Puntas de los índices de las manos y de los mandos; se filtran cada frame por las activas.
            _dedos.AddRange(FindObjectsByType<XRPokeInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        }

        /// <summary>Muestra las pompas enteras delante de la cabeza y pone en marcha la mano guía.</summary>
        public override void Mostrar()
        {
            gameObject.SetActive(true);
            _ocultando = false;
            _tiempoMostrado = Time.unscaledTime;
            _ultimaCercania = float.NegativeInfinity;
            _dedoCerca = false;
            _pompaObjetivo = null;
            _puntaAnterior.Clear();

            foreach (Pompa pompa in _pompas)
                pompa.Reiniciar();

            PonerTitulo(_sm.IdiomaActual);
            AplicarOpacidadEtiquetaTitulo(1f);
            _seguimiento.ColocarDelante();
            manoGuia.Empezar();
            if (atractorMirada != null)
                atractorMirada.Encender();
            if (flechasGuia != null)
                flechasGuia.Encender();
        }

        /// <summary>Desvanece las pompas que quedan, la frase y la mano, y luego desactiva el menú.</summary>
        public override void Ocultar()
        {
            if (_ocultando)
                return;

            _ocultando = true;
            _tiempoOcultando = 0f;
            manoGuia.Detener();
            if (atractorMirada != null)
                atractorMirada.Apagar();
            if (flechasGuia != null)
                flechasGuia.Apagar();
            foreach (Pompa pompa in _pompas)
                pompa.Desvanecer(duracionFundido);
        }

        private void Update()
        {
            if (_sm == null)
                return;

            if (_ocultando)
            {
                _tiempoOcultando += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(_tiempoOcultando / duracionFundido);
                titulo.alpha = _alfaTitulo * (1f - k);
                AplicarOpacidadEtiquetaTitulo(1f - k);
                if (k >= 1f)
                    gameObject.SetActive(false);
                return;
            }

            ComprobarDedos();
#if UNITY_EDITOR
            ComprobarRaton();
#endif
            ActualizarTitulo();
        }

        private void CrearPompas()
        {
            List<LanguageEntry> entradas = _sm.idiomas.entradas;
            int primeraFila = Mathf.CeilToInt(entradas.Count / 2f);

            for (int i = 0; i < entradas.Count; i++)
            {
                int fila = i < primeraFila ? 0 : 1;
                int columna = fila == 0 ? i : i - primeraFila;
                int enFila = fila == 0 ? primeraFila : entradas.Count - primeraFila;

                float x = (columna - (enFila - 1) * 0.5f) * separacion + (fila == 0 ? -0.5f : 0.5f) * desfaseFilas;
                float y = (fila == 0 ? 0.5f : -0.5f) * separacionFilas;
                float z = -curvatura * x * x;

                Pompa pompa = Instantiate(prefabPompa, contenedorPompas);
                pompa.Configurar(entradas[i], _sm.idiomas, new Vector3(x, y, z), colorNombres);
                _pompas.Add(pompa);
            }

            titulo.transform.localPosition = new Vector3(0f, alturaTitulo, 0f);
            titulo.color = colorTitulo;
            _cercanias = new float[_pompas.Count];
            _puntosDedo = new Vector3[_pompas.Count];
        }

        /// <summary>
        /// Una pompa estalla cuando la punta de un índice entra en ella de frente o de lado. Si el
        /// dedo ya estaba dentro (por ejemplo, al aparecer el menú encima de la mano) o llega por
        /// detrás, no cuenta hasta que salga y vuelva a entrar.
        /// </summary>
        private void ComprobarDedos()
        {
            float distanciaMinima = float.PositiveInfinity;
            Pompa masCercana = null;
            System.Array.Clear(_cercanias, 0, _cercanias.Length);

            foreach (XRPokeInteractor dedo in _dedos)
            {
                if (dedo == null || !dedo.isActiveAndEnabled)
                    continue;

                Vector3 punta = dedo.GetAttachTransform(null).position;
                bool hayAnterior = _puntaAnterior.TryGetValue(dedo, out Vector3 anterior);
                _puntaAnterior[dedo] = punta;

                for (int i = 0; i < _pompas.Count; i++)
                {
                    Pompa pompa = _pompas[i];
                    if (!pompa.Disponible)
                        continue;

                    if (AceptaToques && hayAnterior && pompa.Contiene(punta, margenToque) &&
                        !pompa.Contiene(anterior, margenToque) && !pompa.VieneDeDetras(anterior))
                    {
                        Elegir(pompa);
                        return;
                    }

                    float distancia = pompa.Distancia(punta);
                    if (distancia < distanciaMinima)
                    {
                        distanciaMinima = distancia;
                        masCercana = pompa;
                    }

                    float cercania = 1f - Mathf.Clamp01(pompa.DistanciaASuperficie(punta) / distanciaResalte);
                    if (cercania > _cercanias[i])
                    {
                        _cercanias[i] = cercania;
                        _puntosDedo[i] = punta;
                    }
                }
            }

            int objetivo = -1;
            for (int i = 0; i < _pompas.Count; i++)
            {
                _pompas[i].Acercar(_cercanias[i], _puntosDedo[i]);
                if (objetivo < 0 || _cercanias[i] > _cercanias[objetivo])
                    objetivo = i;
            }

            AvisarPompaObjetivo(objetivo);

            _dedoCerca = distanciaMinima < distanciaManoCerca;
            if (_dedoCerca)
            {
                _ultimaCercania = Time.unscaledTime;
                manoGuia.Mostrar(false);
                CambiarTitulo(masCercana.Entrada);
            }
            else if (Time.unscaledTime - _ultimaCercania >= esperaVolverGuia)
            {
                manoGuia.Mostrar(true);
            }
        }

#if UNITY_EDITOR
        /// <summary>Sin gafas en el Editor, un clic en una pompa la elige, para probar el menú en la vista Game.</summary>
        private void ComprobarRaton()
        {
            Mouse raton = Mouse.current;
            if (UnityEngine.XR.XRSettings.isDeviceActive || raton == null || !raton.leftButton.wasPressedThisFrame || !AceptaToques)
                return;

            Camera camara = _sm.cabeza.GetComponent<Camera>();
            if (camara == null)
                return;

            Ray rayo = camara.ScreenPointToRay(raton.position.ReadValue());
            foreach (Pompa pompa in _pompas)
            {
                if (!pompa.Disponible)
                    continue;

                Vector3 cercano = rayo.origin + rayo.direction * Mathf.Max(0f, Vector3.Dot(pompa.Centro - rayo.origin, rayo.direction));
                if (pompa.Contiene(cercano, 0f))
                {
                    Elegir(pompa);
                    return;
                }
            }
        }
#endif

        /// <summary>
        /// Suena un aviso suave cuando una pompa pasa a ser la que el dedo va a tocar. Hay margen para
        /// que no se repita: la pompa deja de ser la elegida solo cuando el dedo se aleja bastante.
        /// </summary>
        private void AvisarPompaObjetivo(int indice)
        {
            if (_pompaObjetivo != null)
            {
                int actual = _pompas.IndexOf(_pompaObjetivo);
                if (actual < 0 || !_pompaObjetivo.Disponible || _cercanias[actual] < umbralSonidoCerca * 0.5f)
                    _pompaObjetivo = null;
            }

            if (indice < 0 || _cercanias[indice] < umbralSonidoCerca || _pompas[indice] == _pompaObjetivo)
                return;

            _pompaObjetivo = _pompas[indice];
            if (fuenteSonido != null && sonidoCerca != null && volumenCerca > 0f)
                fuenteSonido.PlayOneShot(sonidoCerca, volumenCerca);
        }

        /// <summary>«Blip» corto y suave que sube de tono, para no depender de un fichero de sonido.</summary>
        private static AudioClip CrearBlip()
        {
            const int frecuencia = 44100;
            const float duracion = 0.09f;
            int muestras = Mathf.CeilToInt(frecuencia * duracion);
            var datos = new float[muestras];
            float fase = 0f;
            for (int i = 0; i < muestras; i++)
            {
                float t = (float)i / frecuencia;
                float tono = Mathf.Lerp(700f, 1050f, t / duracion);
                fase += 2f * Mathf.PI * tono / frecuencia;
                float envolvente = Mathf.Clamp01(t * 300f) * Mathf.Exp(-t * 40f);
                datos[i] = Mathf.Sin(fase) * envolvente * 0.6f;
            }

            AudioClip clip = AudioClip.Create("BlipCerca", muestras, 1, frecuencia, false);
            clip.SetData(datos, 0);
            return clip;
        }

        private void Elegir(Pompa pompa)
        {
            pompa.Estallar();
            if (fuenteSonido != null && sonidoEstallido != null)
                fuenteSonido.PlayOneShot(sonidoEstallido);

            _sm.SeleccionarIdioma(pompa.Entrada.codigo);
            _sm.Reproducir(pompa.Centro);
        }

        private void PonerTitulo(LanguageEntry entrada)
        {
            _idiomaTitulo = entrada;
            _idiomaTituloPendiente = null;
            _alfaTitulo = 1f;
            AplicarTitulo(entrada);
            titulo.alpha = 1f;

            // Al aparecer el menú, la etiqueta toma su ancho al instante, sin animarse.
            _anchoEtiquetaTitulo = _anchoEtiquetaTituloObjetivo;
            _centroEtiquetaTitulo = _centroEtiquetaTituloObjetivo;
            ColocarEtiquetaTitulo();
        }

        private void CambiarTitulo(LanguageEntry entrada)
        {
            if (entrada == null)
                return;

            _idiomaTituloPendiente = entrada == _idiomaTitulo ? null : entrada;
        }

        /// <summary>La frase se funde, cambia de idioma y vuelve a aparecer.</summary>
        private void ActualizarTitulo()
        {
            float paso = Time.unscaledDeltaTime / duracionCambioTitulo;
            if (_idiomaTituloPendiente != null)
            {
                _alfaTitulo = Mathf.MoveTowards(_alfaTitulo, 0f, paso);
                if (_alfaTitulo <= 0f)
                {
                    _idiomaTitulo = _idiomaTituloPendiente;
                    _idiomaTituloPendiente = null;
                    AplicarTitulo(_idiomaTitulo);
                }
            }
            else
            {
                _alfaTitulo = Mathf.MoveTowards(_alfaTitulo, 1f, paso);
            }

            titulo.alpha = _alfaTitulo;

            // La etiqueta no parpadea con cada cambio: se queda visible y cambia de ancho suavemente.
            if (etiquetaTitulo != null)
            {
                float suavizado = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
                _anchoEtiquetaTitulo = Mathf.Lerp(_anchoEtiquetaTitulo, _anchoEtiquetaTituloObjetivo, suavizado);
                _centroEtiquetaTitulo = Mathf.Lerp(_centroEtiquetaTitulo, _centroEtiquetaTituloObjetivo, suavizado);
                ColocarEtiquetaTitulo();
            }
        }

        private void AplicarTitulo(LanguageEntry entrada)
        {
            if (entrada == null)
                return;

            TMP_FontAsset fuente = _sm.idiomas.FuentePara(entrada);
            if (fuente != null)
                titulo.font = fuente;

            string texto = string.IsNullOrEmpty(entrada.textoElegir) ? entrada.nombreNativo : entrada.textoElegir;
            titulo.isRightToLeftText = entrada.derechaAIzquierda;
            titulo.text = entrada.derechaAIzquierda ? ArabicShaper.Preparar(texto) : texto;
            MedirEtiquetaTitulo();
        }

        /// <summary>Mide la frase ya maquetada y fija el ancho al que irá su etiqueta.</summary>
        private void MedirEtiquetaTitulo()
        {
            if (etiquetaTitulo == null)
                return;

            titulo.ForceMeshUpdate();
            Bounds limites = titulo.textBounds;
            _anchoEtiquetaTituloObjetivo = Mathf.Max(limites.size.x + 2f * margenEtiquetaTitulo, altoEtiquetaTitulo);
            _centroEtiquetaTituloObjetivo = limites.center.x;
        }

        private void ColocarEtiquetaTitulo()
        {
            if (etiquetaTitulo == null || _bloqueEtiquetaTitulo == null)
                return;

            Transform t = etiquetaTitulo.transform;
            t.localPosition = titulo.transform.localPosition + new Vector3(_centroEtiquetaTitulo, 0f, 0.003f);
            t.localRotation = titulo.transform.localRotation;
            t.localScale = new Vector3(_anchoEtiquetaTitulo, altoEtiquetaTitulo, 1f);
            _bloqueEtiquetaTitulo.SetVector(IdTamano, new Vector4(_anchoEtiquetaTitulo, altoEtiquetaTitulo, 0f, 0f));
            etiquetaTitulo.SetPropertyBlock(_bloqueEtiquetaTitulo);
        }

        private void AplicarOpacidadEtiquetaTitulo(float opacidad)
        {
            if (etiquetaTitulo == null || _bloqueEtiquetaTitulo == null)
                return;

            _bloqueEtiquetaTitulo.SetFloat(IdOpacidad, opacidad);
            etiquetaTitulo.SetPropertyBlock(_bloqueEtiquetaTitulo);
        }
    }
}
