using System;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Destrucción de la esfera de hexágonos. <see cref="destruccion"/> (0-1) se anima desde la Timeline y rompe
    /// los hexágonos en un orden fijo; con la destrucción empezada, las manos también los rompen al tocarlos.
    /// Los trozos los mueve el shader S_Hexagon_Destroy a partir del momento de rotura de cada hexágono; los
    /// palos caen con física real (<see cref="PalosFisicos"/>). Fuera de Play, mover el valor enseña la caída de
    /// los trozos, y los palos sueltos simplemente desaparecen.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class EsferaDestruccion : MonoBehaviour
    {
        private const int NumeroVoces = 8;
        // Tiempo de rotura de los hexágonos que ya habían caído al colocar la destrucción en un punto.
        private const float RotoHaceMucho = 0.0001f;
        private const float MargenRetroceso = 0.0005f;

        private static readonly int IdRotura = Shader.PropertyToID("_HexRotura");
        private static readonly int IdParametrosA = Shader.PropertyToID("_HexParametrosA");
        private static readonly int IdParametrosB = Shader.PropertyToID("_HexParametrosB");
        private static readonly int IdReloj = Shader.PropertyToID("_HexReloj");
        private static readonly int IdPoseA = Shader.PropertyToID("_PaloPoseA");
        private static readonly int IdPoseB = Shader.PropertyToID("_PaloPoseB");

        [Header("Control")]
        [Tooltip("0: esfera entera. 1: todo roto. Es el valor que se anima en la Timeline.")]
        [Range(0f, 1f)] public float destruccion;

        [Header("Referencias")]
        [SerializeField] private HexagonDestroyData datos;
        [SerializeField] private MeshRenderer trozos;
        [SerializeField] private MeshRenderer palos;

        [Tooltip("Objeto a la altura del suelo real. Si se deja vacío, se usa Altura Suelo.")]
        [SerializeField] private Transform suelo;

        [Tooltip("Altura del suelo en el mundo, en metros.")]
        [SerializeField] private float alturaSuelo = 0f;

        [Header("Orden de rotura")]
        [Tooltip("Con la misma semilla, los hexágonos se rompen siempre en el mismo orden.")]
        [SerializeField] private int semilla = 7;

        [Tooltip("Hexágonos por los que empieza la destrucción.")]
        [SerializeField, Range(1, 10)] private int hexagonosIniciales = 4;

        [Tooltip("Proporción de hexágonos que se rompen sueltos, lejos de los ya rotos.")]
        [SerializeField, Range(0f, 1f)] private float proporcionSueltos = 0.12f;

        [Tooltip("Proporción de hexágonos que se rompen poco a poco; el resto cae en el derrumbe final.")]
        [SerializeField, Range(0f, 1f)] private float proporcionProgresiva = 0.8f;

        [Tooltip("Valor de destrucción en el que empieza el derrumbe final.")]
        [SerializeField, Range(0.1f, 0.99f)] private float inicioDerrumbe = 0.9f;

        [Header("Trozos")]
        [Tooltip("Velocidad inicial hacia fuera desde el centro de la esfera, en m/s.")]
        [SerializeField, Min(0f)] private float velocidadSalida = 0.35f;

        [Tooltip("Rapidez con la que se frenan la salida y el empujón de la mano.")]
        [SerializeField, Min(0.1f)] private float frenado = 2.5f;

        [Tooltip("Gravedad de los trozos en m/s². 4,9 es la mitad de la real.")]
        [SerializeField, Min(0f)] private float gravedad = 4.9f;

        [Tooltip("Giro medio de cada trozo, en grados por segundo.")]
        [SerializeField, Min(0f)] private float giro = 70f;

        [Tooltip("Metros sobre el suelo a los que un trozo empieza a encoger.")]
        [SerializeField, Min(0.05f)] private float alturaDesvanecer = 0.5f;

        [Tooltip("Metros sobre el suelo a los que ya ha desaparecido.")]
        [SerializeField, Min(0f)] private float alturaDesaparecer = 0.05f;

        [Header("Palos")]
        [SerializeField] private PalosFisicos.Ajustes ajustesPalos = new PalosFisicos.Ajustes();

        [Header("Manos")]
        [Tooltip("Distancia en metros a la cara de un hexágono a la que un punto de la mano (palma o yema) cuenta como contacto.")]
        [SerializeField, Min(0f)] private float distanciaContacto = 0.02f;

        [Tooltip("Parte de la velocidad de la mano que se pasa a los trozos.")]
        [SerializeField, Range(0f, 1f)] private float fuerzaMano = 0.4f;

        [Tooltip("Empujón máximo de la mano, en m/s.")]
        [SerializeField, Min(0f)] private float empujonMaximo = 0.8f;

        [Tooltip("Puntos extra que también rompen al tocar: mandos, o un objeto de prueba en el Editor.")]
        [SerializeField] private Transform[] puntosExtra = Array.Empty<Transform>();

        [Header("Sonido (opcional)")]
        [Tooltip("Sonidos de un hexágono al romperse; se elige uno al azar.")]
        [SerializeField] private AudioClip[] sonidosRotura = Array.Empty<AudioClip>();

        [Tooltip("Sonidos de un palo al llegar al suelo; se elige uno al azar.")]
        [SerializeField] private AudioClip[] sonidosPalo = Array.Empty<AudioClip>();

        [SerializeField, Range(0f, 1f)] private float volumenRotura = 0.8f;
        [SerializeField, Range(0f, 1f)] private float volumenPalo = 0.4f;

        [Header("Vista previa y depuración")]
        [Tooltip("Solo fuera de Play: segundos que se supone que dura la destrucción de 0 a 1, para ver los trozos a mitad de caída.")]
        [SerializeField, Min(0.5f)] private float segundosVistaPrevia = 20f;

        [Tooltip("Hexágono (0-161) que rompe la opción «Romper hexágono» del menú contextual.")]
        [SerializeField, Range(0, HexagonDestroyData.NumeroHexagonos - 1)] private int hexagonoDepuracion;

        [Tooltip("Dibuja el índice de cada hexágono en la vista de escena, con el objeto seleccionado.")]
        [SerializeField] private bool dibujarIndices;

        /// <summary>Un hexágono se rompe: índice, posición y si lo ha roto una mano.</summary>
        public event Action<int, Vector3, bool> OnHexagonoRoto;

        /// <summary>Un palo llega al suelo.</summary>
        public event Action<Vector3> OnPaloEnSuelo;

        /// <summary>Hexágonos rotos hasta ahora.</summary>
        public int HexagonosRotos { get; private set; }

        /// <summary>Cuerpos físicos en uso; nunca pasa del máximo de la reserva.</summary>
        public int CuerposActivos => _fisica != null ? _fisica.CuerposActivos : 0;

        /// <summary>True cuando ya no queda nada que dibujar.</summary>
        public bool Terminada { get; private set; }

        public HexagonDestroyData Datos => datos;

        // xyz: empujón de la mano en el mundo. w: 0 si está entero; si no, 1 + segundo de rotura.
        private readonly Vector4[] _rotura = new Vector4[HexagonDestroyData.NumeroHexagonos];
        private readonly float[] _umbral = new float[HexagonDestroyData.NumeroHexagonos];
        private readonly int[] _orden = new int[HexagonDestroyData.NumeroHexagonos];
        private readonly byte[] _apoyosRotos = new byte[HexagonDestroyData.NumeroPalos];
        private int[] _inicioPalos;
        private int[] _palosHexagono;

        private MaterialPropertyBlock _bloqueTrozos;
        private MaterialPropertyBlock _bloquePalos;
        private Vector4 _parametrosA;
        private Vector4 _parametrosB;
        private bool _roturaCambiada;

        private PalosFisicos _fisica;
        private PuntosMano _puntos;
        private VocesDestruccion _voces;
        private SceneManager _sm;

        private float _reloj;
        private float _ultimaRotura;
        private float _destruccionAplicada;
        private int _siguiente;
        private bool _preparada;

        private float AlturaSueloMundo => suelo != null ? suelo.position.y : alturaSuelo;

        private void OnEnable()
        {
            _preparada = Preparar();
            if (!_preparada)
                return;

            if (Application.isPlaying)
                PonerEntera();
            else
                ActualizarVistaPrevia();
        }

        private void Start()
        {
            if (!Application.isPlaying)
                return;

            _sm = SceneManager.Instancia;
            if (_sm != null)
                _sm.OnExperienciaReseteada += Reiniciar;
        }

        private void OnDisable()
        {
            if (!_preparada)
                return;

            if (Application.isPlaying)
            {
                PonerEntera();
                return;
            }

            // Fuera de Play no debe quedar rastro de la vista previa en los renderers.
            if (trozos != null)
                trozos.SetPropertyBlock(null);
            if (palos != null)
                palos.SetPropertyBlock(null);
        }

        private void OnDestroy()
        {
            if (_sm != null)
                _sm.OnExperienciaReseteada -= Reiniciar;
            if (_fisica != null)
                _fisica.Liberar();
        }

        private void OnValidate()
        {
            if (!isActiveAndEnabled || !_preparada)
                return;

            CalcularOrden();
            if (!Application.isPlaying)
                ActualizarVistaPrevia();
        }

        // La Timeline avisa aquí al mover su cursor fuera de Play.
        private void OnDidApplyAnimationProperties()
        {
            if (!Application.isPlaying && _preparada)
                ActualizarVistaPrevia();
        }

        /// <summary>
        /// Vuelve a dejar la esfera entera, con la destrucción a 0 y todos los palos en su sitio. Se llama solo
        /// al resetearse la experiencia.
        /// </summary>
        [ContextMenu("Reiniciar")]
        public void Reiniciar()
        {
            destruccion = 0f;
            if (!_preparada)
                return;

            if (Application.isPlaying)
                PonerEntera();
            else
                ActualizarVistaPrevia();
        }

        /// <summary>Rompe un hexágono (0-161) con un empujón opcional en m/s. No hace nada si ya estaba roto.</summary>
        public void Romper(int hexagono, Vector3 empujon = default, bool tocado = false)
        {
            if (!_preparada || !Application.isPlaying || _rotura[hexagono].w > 0f)
                return;

            AnotarRotura(hexagono, empujon, _reloj);
            for (int i = _inicioPalos[hexagono]; i < _inicioPalos[hexagono + 1]; i++)
                if (++_apoyosRotos[_palosHexagono[i]] == 2)
                    _fisica.Soltar(_palosHexagono[i], _reloj);

            Vector3 posicion = trozos.transform.TransformPoint(datos.centros[hexagono]);
            _voces.Sonar(sonidosRotura, posicion, volumenRotura);
            OnHexagonoRoto?.Invoke(hexagono, posicion, tocado);
        }

        [ContextMenu("Romper hexágono")]
        private void RomperHexagonoDepuracion()
        {
            if (Application.isPlaying)
                Romper(hexagonoDepuracion);
            else
                Debug.Log("[VR360] Romper un hexágono suelto solo funciona en Play; fuera de Play, mueve «Destrucción».", this);
        }

        private bool Preparar()
        {
            if (datos == null || !datos.EsValido || trozos == null || palos == null)
            {
                Debug.LogWarning("[VR360] A la esfera de destrucción le faltan referencias o datos (menú VR360/Hexágonos/Regenerar datos de destrucción).", this);
                return false;
            }

            _bloqueTrozos ??= new MaterialPropertyBlock();
            _bloquePalos ??= new MaterialPropertyBlock();
            if (_inicioPalos == null)
                AgruparPalosPorHexagono();
            CalcularOrden();
            AmpliarLimites();

            if (Application.isPlaying && _fisica == null)
            {
                // Fuera de la jerarquía: la escala de la esfera no debe deformar los colisionadores.
                var raiz = new GameObject(name + "_Fisica");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(raiz, gameObject.scene);
                _puntos = new PuntosMano(puntosExtra);
                _fisica = new PalosFisicos(datos, ajustesPalos, palos.transform, raiz.transform, _puntos.Total);
                _fisica.OnPaloEnSuelo += AlLlegarPaloAlSuelo;
                _voces = new VocesDestruccion(raiz.transform, NumeroVoces, sonidosRotura.Length > 0 || sonidosPalo.Length > 0);
            }

            return true;
        }

        private void AgruparPalosPorHexagono()
        {
            _inicioPalos = new int[HexagonDestroyData.NumeroHexagonos + 1];
            _palosHexagono = new int[HexagonDestroyData.NumeroPalos * 2];
            foreach (HexagonDestroyData.Palo palo in datos.palos)
            {
                _inicioPalos[palo.hexagonoA + 1]++;
                _inicioPalos[palo.hexagonoB + 1]++;
            }

            for (int i = 0; i < HexagonDestroyData.NumeroHexagonos; i++)
                _inicioPalos[i + 1] += _inicioPalos[i];

            var puestos = new int[HexagonDestroyData.NumeroHexagonos];
            for (int i = 0; i < datos.palos.Length; i++)
            {
                int a = datos.palos[i].hexagonoA;
                int b = datos.palos[i].hexagonoB;
                _palosHexagono[_inicioPalos[a] + puestos[a]++] = i;
                _palosHexagono[_inicioPalos[b] + puestos[b]++] = i;
            }
        }

        private void CalcularOrden()
        {
            OrdenDestruccion.Calcular(datos, semilla, hexagonosIniciales, proporcionSueltos, proporcionProgresiva,
                inicioDerrumbe, _orden, _umbral);
        }

        // El shader mueve los vértices lejos de la malla: sin límites amplios, los trozos desaparecerían al
        // dejar de mirar la esfera.
        private void AmpliarLimites()
        {
            float altura = Mathf.Max(0f, trozos.transform.position.y - AlturaSueloMundo);
            foreach (MeshRenderer renderer in new[] { trozos, palos })
            {
                Vector3 escala = renderer.transform.lossyScale;
                float menor = Mathf.Max(1e-5f, Mathf.Min(Mathf.Abs(escala.x), Mathf.Abs(escala.y), Mathf.Abs(escala.z)));
                float radio = datos.radioEsfera * Mathf.Max(Mathf.Abs(escala.x), Mathf.Abs(escala.y), Mathf.Abs(escala.z));
                renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * (2f * (radio + altura + 1.5f) / menor));
            }
        }

        private void PonerEntera()
        {
            Array.Clear(_rotura, 0, _rotura.Length);
            Array.Clear(_apoyosRotos, 0, _apoyosRotos.Length);
            HexagonosRotos = 0;
            _reloj = 0f;
            _ultimaRotura = 0f;
            _destruccionAplicada = 0f;
            _siguiente = 0;
            _roturaCambiada = true;
            if (_puntos != null)
                _puntos.Olvidar();
            if (_fisica != null)
                _fisica.Reiniciar();
            if (_voces != null)
                _voces.Callar();
            if (trozos == null || palos == null)
                return;

            Terminada = false;
            trozos.forceRenderingOff = false;
            palos.forceRenderingOff = false;
            Enviar();
        }

        private void LateUpdate()
        {
            if (!_preparada)
                return;

            if (!Application.isPlaying)
            {
                ActualizarVistaPrevia();
                return;
            }

            float delta = Time.deltaTime;
            if (HexagonosRotos > 0)
                _reloj += delta;

            // La Timeline ha vuelto atrás: se recoloca todo como si se hubiera llegado a este punto hace rato.
            if (destruccion < _destruccionAplicada - MargenRetroceso)
            {
                PonerEntera();
                ColocarEn(destruccion);
            }

            _destruccionAplicada = destruccion;
            while (_siguiente < _orden.Length && _umbral[_orden[_siguiente]] <= destruccion)
                Romper(_orden[_siguiente++]);

            if (destruccion > 0f && !Terminada)
            {
                _puntos.Actualizar(delta);
                BuscarContactos();
            }

            if (HexagonosRotos == 0 && !_roturaCambiada && !_fisica.Cambiado)
                return;

            _fisica.Actualizar(_reloj, AlturaSueloMundo, trozos.transform.position);
            Enviar();
            OcultarLoTerminado();
        }

        private void FixedUpdate()
        {
            if (_fisica != null && HexagonosRotos > 0)
                _fisica.ActualizarFisica(_puntos);
        }

        private void AnotarRotura(int hexagono, Vector3 empujon, float momento)
        {
            _rotura[hexagono] = new Vector4(empujon.x, empujon.y, empujon.z, 1f + momento);
            _ultimaRotura = Mathf.Max(_ultimaRotura, momento);
            _roturaCambiada = true;
            HexagonosRotos++;
        }

        private void ColocarEn(float valor)
        {
            // El reloj arranca adelantado para que lo ya roto haya terminado de caer.
            _reloj = DuracionCaida();
            while (_siguiente < _orden.Length && _umbral[_orden[_siguiente]] <= valor)
            {
                int hexagono = _orden[_siguiente++];
                AnotarRotura(hexagono, Vector3.zero, RotoHaceMucho);
                for (int i = _inicioPalos[hexagono]; i < _inicioPalos[hexagono + 1]; i++)
                    if (++_apoyosRotos[_palosHexagono[i]] == 2)
                        _fisica.Quitar(_palosHexagono[i]);
            }
        }

        /// <summary>Segundos que tarda en llegar al suelo un trozo del punto más alto, con margen.</summary>
        private float DuracionCaida()
        {
            float escala = Mathf.Abs(trozos.transform.lossyScale.y);
            float altura = trozos.transform.position.y - AlturaSueloMundo + datos.radioEsfera * escala + 0.5f;
            return Mathf.Sqrt(2f * Mathf.Max(0.1f, altura) / Mathf.Max(0.1f, gravedad)) + 1f;
        }

        /// <summary>
        /// Un punto de la mano toca la esfera si está cerca de su superficie o la ha cruzado desde el frame
        /// anterior; rompe el hexágono cuyo centro tiene más cerca. Sin colisionadores.
        /// </summary>
        private void BuscarContactos()
        {
            Transform malla = trozos.transform;
            float escala = Mathf.Max(1e-5f, Mathf.Abs(malla.lossyScale.x));
            float radio = datos.radioEsfera;
            float tolerancia = datos.semigrosor + distanciaContacto / escala;

            for (int i = 0; i < _puntos.Total; i++)
            {
                if (!_puntos.Activo[i])
                    continue;

                Vector3 actual = malla.InverseTransformPoint(_puntos.Posicion[i]);
                Vector3 anterior = malla.InverseTransformPoint(_puntos.Anterior[i]);
                float distancia = actual.magnitude - radio;
                float distanciaAnterior = anterior.magnitude - radio;
                Vector3 contacto = actual;
                if (Mathf.Abs(distancia) > tolerancia)
                {
                    if (distancia * distanciaAnterior >= 0f)
                        continue;
                    contacto = Vector3.Lerp(anterior, actual, distanciaAnterior / (distanciaAnterior - distancia));
                }

                int hexagono = HexagonoMasCercano(contacto);
                if (_rotura[hexagono].w > 0f)
                    continue;

                Vector3 empujon = Vector3.ClampMagnitude(_puntos.Velocidad[i] * fuerzaMano, empujonMaximo);
                Romper(hexagono, empujon, true);
            }
        }

        private int HexagonoMasCercano(Vector3 punto)
        {
            int mejor = 0;
            float menor = float.MaxValue;
            for (int i = 0; i < datos.centros.Length; i++)
            {
                float distancia = (datos.centros[i] - punto).sqrMagnitude;
                if (distancia >= menor)
                    continue;
                menor = distancia;
                mejor = i;
            }

            return mejor;
        }

        private void AlLlegarPaloAlSuelo(Vector3 posicion)
        {
            _voces.Sonar(sonidosPalo, posicion, volumenPalo);
            OnPaloEnSuelo?.Invoke(posicion);
        }

        private void OcultarLoTerminado()
        {
            bool trozosCaidos = HexagonosRotos == HexagonDestroyData.NumeroHexagonos && _reloj - _ultimaRotura > DuracionCaida();
            bool palosCaidos = _fisica.Desaparecidos == HexagonDestroyData.NumeroPalos;
            if (trozos.forceRenderingOff != trozosCaidos)
                trozos.forceRenderingOff = trozosCaidos;
            if (palos.forceRenderingOff != palosCaidos)
                palos.forceRenderingOff = palosCaidos;
            Terminada = trozosCaidos && palosCaidos;
        }

        /// <summary>El reloj va en cada frame (un número); las roturas y las poses, solo si han cambiado.</summary>
        private void Enviar()
        {
            Shader.SetGlobalFloat(IdReloj, _reloj);

            float piso = AlturaSueloMundo;
            var a = new Vector4(velocidadSalida, frenado, gravedad, giro * Mathf.Deg2Rad);
            var b = new Vector4(piso + alturaDesvanecer, piso + Mathf.Min(alturaDesaparecer, alturaDesvanecer - 0.01f), 0f, 0f);
            if (_roturaCambiada || a != _parametrosA || b != _parametrosB)
            {
                _roturaCambiada = false;
                _parametrosA = a;
                _parametrosB = b;
                _bloqueTrozos.SetVectorArray(IdRotura, _rotura);
                _bloqueTrozos.SetVector(IdParametrosA, a);
                _bloqueTrozos.SetVector(IdParametrosB, b);
                trozos.SetPropertyBlock(_bloqueTrozos);
            }

            if (_fisica != null && _fisica.Cambiado)
            {
                _fisica.Cambiado = false;
                EnviarPalos(_fisica.PoseA, _fisica.PoseB);
            }
        }

        private void EnviarPalos(Vector4[] poseA, Vector4[] poseB)
        {
            _bloquePalos.SetVectorArray(IdPoseA, poseA);
            _bloquePalos.SetVectorArray(IdPoseB, poseB);
            palos.SetPropertyBlock(_bloquePalos);
        }

        /// <summary>Fuera de Play: el estado depende solo del valor, así que se puede ir adelante y atrás.</summary>
        private void ActualizarVistaPrevia()
        {
#if UNITY_EDITOR
            if (trozos == null || palos == null || datos == null)
                return;

            _reloj = destruccion * segundosVistaPrevia;
            for (int i = 0; i < _rotura.Length; i++)
                _rotura[i] = _umbral[i] <= destruccion ? new Vector4(0f, 0f, 0f, 1f + _umbral[i] * segundosVistaPrevia) : Vector4.zero;

            _previaA ??= new Vector4[HexagonDestroyData.NumeroPalos];
            _previaB ??= new Vector4[HexagonDestroyData.NumeroPalos];
            for (int i = 0; i < _previaA.Length; i++)
            {
                bool suelto = _umbral[datos.palos[i].hexagonoA] <= destruccion && _umbral[datos.palos[i].hexagonoB] <= destruccion;
                _previaA[i] = suelto ? new Vector4(0f, 0f, 0f, 1f) : Vector4.zero;
            }

            _roturaCambiada = true;
            Enviar();
            EnviarPalos(_previaA, _previaB);
#endif
        }

#if UNITY_EDITOR
        private Vector4[] _previaA;
        private Vector4[] _previaB;

        private void OnDrawGizmosSelected()
        {
            if (!dibujarIndices || datos == null || trozos == null)
                return;

            for (int i = 0; i < datos.centros.Length; i++)
                UnityEditor.Handles.Label(trozos.transform.TransformPoint(datos.centros[i] * 1.04f), i.ToString());
        }
#endif
    }
}
