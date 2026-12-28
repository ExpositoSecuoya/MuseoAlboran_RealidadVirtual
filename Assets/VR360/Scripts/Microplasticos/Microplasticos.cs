using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VR360
{
    /// <summary>
    /// Microplásticos en suspensión alrededor del visitante. Las manos revuelven el agua (<see cref="AguaManos"/>)
    /// y el agua mueve las partículas; las manos no las tocan. Todo se calcula en la GPU con Microplasticos.compute
    /// y se dibuja con una sola malla, en una llamada por material.
    /// <see cref="tasaAparicion"/> y <see cref="tiempoVida"/> se animan desde la Timeline. Solo funciona en Play.
    /// </summary>
    [DisallowMultipleComponent]
    public class Microplasticos : MonoBehaviour
    {
        private const int HilosPorGrupo = 64;
        private const float DeltaMaximo = 1f / 30f;

        private static readonly int IdParticulas = Shader.PropertyToID("_Particulas");
        private static readonly int IdDibujo = Shader.PropertyToID("_Dibujo");
        private static readonly int IdEstado = Shader.PropertyToID("_Estado");
        private static readonly int IdContador = Shader.PropertyToID("_Contador");
        private static readonly int IdMaxParticulas = Shader.PropertyToID("_MaxParticulas");
        private static readonly int IdNacen = Shader.PropertyToID("_Nacen");
        private static readonly int IdSemilla = Shader.PropertyToID("_Semilla");
        private static readonly int IdDelta = Shader.PropertyToID("_Delta");
        private static readonly int IdTiempo = Shader.PropertyToID("_Tiempo");
        private static readonly int IdCentro = Shader.PropertyToID("_Centro");
        private static readonly int IdRadio = Shader.PropertyToID("_Radio");
        private static readonly int IdReparto = Shader.PropertyToID("_Reparto");
        private static readonly int IdTiempoVida = Shader.PropertyToID("_TiempoVida");
        private static readonly int IdVariacionVida = Shader.PropertyToID("_VariacionVida");
        private static readonly int IdTiempoCrecer = Shader.PropertyToID("_TiempoCrecer");
        private static readonly int IdTiempoEncoger = Shader.PropertyToID("_TiempoEncoger");
        private static readonly int IdTamano = Shader.PropertyToID("_Tamano");
        private static readonly int IdTamanoAngular = Shader.PropertyToID("_TamanoAngular");
        private static readonly int IdCercania = Shader.PropertyToID("_Cercania");
        private static readonly int IdDeriva = Shader.PropertyToID("_Deriva");
        private static readonly int IdGiroMedio = Shader.PropertyToID("_GiroMedio");
        private static readonly int IdRespuesta = Shader.PropertyToID("_Respuesta");
        private static readonly int IdTurbulenciaFina = Shader.PropertyToID("_TurbulenciaFina");

        [Header("Control (animable en la Timeline)")]
        [Tooltip("Spawn rate: partículas que aparecen por segundo. A 0 no aparece ninguna más y las que hay desaparecen al cumplir su vida.")]
        [Min(0f)] public float tasaAparicion = 600f;

        [Tooltip("Lifetime: segundos que vive cada partícula. También afecta a las que ya existen: al bajarlo, las más viejas desaparecen; a 0, todas.")]
        [Min(0f)] public float tiempoVida = 30f;

        [Header("Partículas")]
        [Tooltip("A cada partícula le toca uno al azar. Repetir un material hace que salga más. Su shader debe ser S_Microplastico u otro con el nodo Microplastico. Cada elemento es una llamada de dibujo.")]
        [SerializeField] private Material[] materiales = Array.Empty<Material>();

        [Tooltip("Máximo de partículas a la vez. En marcha hay unas «tasa × vida»; al llegar al máximo dejan de aparecer hasta que se libere sitio.")]
        [SerializeField, Range(256, 65536)] private int maxParticulas = 20000;

        [Tooltip("Lado mínimo y máximo de cada plano, en metros. Abundan más las pequeñas.")]
        [SerializeField] private Vector2 tamano = new Vector2(0.003f, 0.011f);

        [Tooltip("Tamaño mínimo aparente (lado / distancia). Evita que las lejanas parpadeen al ser menores que un píxel.")]
        [SerializeField, Range(0f, 0.005f)] private float tamanoAngularMinimo = 0.0012f;

        [Tooltip("Variación de la vida de una partícula a otra: 0,3 es ±30 %.")]
        [SerializeField, Range(0f, 1f)] private float variacionVida = 0.3f;

        [Tooltip("Segundos que tarda una partícula en crecer al aparecer.")]
        [SerializeField, Min(0.05f)] private float segundosCrecer = 1.5f;

        [Tooltip("Segundos que tarda en encoger al desaparecer.")]
        [SerializeField, Min(0.05f)] private float segundosEncoger = 1.5f;

        [Header("Espacio")]
        [Tooltip("Cabeza del visitante. Si se deja vacío, la cámara principal.")]
        [SerializeField] private Transform cabeza;

        [Tooltip("Radio alrededor del visitante que ocupan las partículas, en metros.")]
        [SerializeField, Min(0.5f)] private float radio = 5f;

        [Tooltip("3: repartidas por igual en todo el volumen. Más bajo: más densas cerca del visitante, donde llegan las manos.")]
        [SerializeField, Range(1f, 3f)] private float reparto = 2f;

        [Tooltip("Distancia a la cabeza a la que una partícula desaparece (X) y a la que se ve entera (Y), en metros.")]
        [SerializeField] private Vector2 cercania = new Vector2(0.15f, 0.35f);

        [Header("Movimiento")]
        [Tooltip("Velocidad de la corriente suave que las mece siempre, en m/s.")]
        [SerializeField, Min(0f)] private float deriva = 0.03f;

        [Tooltip("Giro medio sobre el eje de la vista, en grados por segundo. Las partículas siempre miran al visitante.")]
        [SerializeField, Min(0f)] private float giro = 25f;

        [Tooltip("Rapidez con la que siguen al agua. Más bajo: van con más retraso, como si pesaran.")]
        [SerializeField, Min(0.1f)] private float respuesta = 6f;

        [Tooltip("Remolinos pequeños que se añaden donde el agua está revuelta.")]
        [SerializeField, Range(0f, 1f)] private float turbulenciaFina = 0.25f;

        [Header("Agua y manos")]
        [SerializeField] private AguaManos.Ajustes ajustesAgua = new AguaManos.Ajustes();

        [Tooltip("Puntos extra que también revuelven el agua: mandos, o un objeto de prueba en el Editor.")]
        [SerializeField] private Transform[] puntosExtra = Array.Empty<Transform>();

        [Header("Referencias")]
        [SerializeField] private ComputeShader compute;

        /// <summary>True si puede quedar alguna partícula; si no, no se calcula ni se dibuja nada.</summary>
        public bool HayParticulas { get; private set; }

        /// <summary>True mientras se simula el agua porque las manos la han movido hace poco.</summary>
        public bool AguaActiva => _agua != null && _agua.Activa;

        /// <summary>Buffer de dibujo (posición y lado, giro) de cada partícula, para pruebas.</summary>
        public GraphicsBuffer BufferDibujo => _dibujo;

        private readonly List<Material> _validos = new();
        private readonly uint[] _cero = { 0u };

        private GraphicsBuffer _dibujo;
        private GraphicsBuffer _estado;
        private GraphicsBuffer _contador;
        private Mesh _malla;
        private MaterialPropertyBlock _bloque;
        private AguaManos _agua;
        private PuntosMano _puntos;
        private SceneManager _sm;
        private int _kLimpiar;
        private int _kMover;
        private int _grupos;
        private bool _preparado;

        private float _porNacer;
        private float _edadMasJoven;
        private float _caducadas;
        private float _tiempo;
        private uint _semilla;

        private void OnEnable()
        {
            _preparado = Preparar();
        }

        private void Start()
        {
            _sm = SceneManager.Instancia;
            if (_sm != null)
                _sm.OnExperienciaReseteada += Vaciar;
        }

        private void OnDisable()
        {
            _preparado = false;
            HayParticulas = false;
            _dibujo?.Release();
            _estado?.Release();
            _contador?.Release();
            _dibujo = _estado = _contador = null;
            _agua?.Liberar();
            _agua = null;
            if (_malla != null)
                Destroy(_malla);
        }

        private void OnDestroy()
        {
            if (_sm != null)
                _sm.OnExperienciaReseteada -= Vaciar;
        }

        // Después de que la Timeline haya aplicado sus valores.
        private void LateUpdate()
        {
            if (!_preparado || !BuscarCabeza())
                return;

            float delta = Mathf.Min(Time.deltaTime, DeltaMaximo);
            if (delta > 0f)
                Avanzar(delta);
            if (HayParticulas)
                Dibujar();
        }

        /// <summary>Quita todas las partículas de golpe y calma el agua. Se llama solo al resetearse la experiencia.</summary>
        [ContextMenu("Vaciar")]
        public void Vaciar()
        {
            if (!_preparado)
                return;

            _porNacer = 0f;
            HayParticulas = false;
            _agua.Calmar();
            _puntos.Olvidar();
            compute.SetInt(IdMaxParticulas, maxParticulas);
            compute.SetBuffer(_kLimpiar, IdDibujo, _dibujo);
            compute.SetBuffer(_kLimpiar, IdEstado, _estado);
            compute.Dispatch(_kLimpiar, _grupos, 1, 1);
        }

        private bool Preparar()
        {
            _validos.Clear();
            foreach (Material material in materiales)
                if (material != null)
                    _validos.Add(material);

            if (compute == null || _validos.Count == 0 || !SystemInfo.supportsComputeShaders)
            {
                Debug.LogWarning("[VR360] A los microplásticos les falta el compute shader o algún material.", this);
                return false;
            }

            _kLimpiar = compute.FindKernel("LimpiarParticulas");
            _kMover = compute.FindKernel("MoverParticulas");
            _grupos = Mathf.CeilToInt(maxParticulas / (float)HilosPorGrupo);
            _dibujo = new GraphicsBuffer(GraphicsBuffer.Target.Structured, maxParticulas, 32);
            _estado = new GraphicsBuffer(GraphicsBuffer.Target.Structured, maxParticulas, 32);
            _contador = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, 4);
            _malla = MallaMicroplasticos.Crear(maxParticulas, _validos.Count, 7);
            _bloque ??= new MaterialPropertyBlock();
            _bloque.SetBuffer(IdParticulas, _dibujo);
            // De reserva: en Vulkan, un dibujo de estos materiales sin buffer asignado se salta con un aviso.
            Shader.SetGlobalBuffer(IdParticulas, _dibujo);
            _agua = new AguaManos(compute, ajustesAgua);
            _puntos = new PuntosMano(puntosExtra);
            _preparado = true;
            Vaciar();
            return true;
        }

        private bool BuscarCabeza()
        {
            if (cabeza == null && Camera.main != null)
                cabeza = Camera.main.transform;
            return cabeza != null;
        }

        private void Avanzar(float delta)
        {
            int nacen = ContarNacimientos(delta);
            if (!HayParticulas)
            {
                _agua.Calmar();
                _puntos.Olvidar();
                return;
            }

            _tiempo += delta;
            _puntos.Actualizar(Time.deltaTime);
            _agua.Actualizar(_puntos, cabeza.position, delta);

            compute.SetInt(IdMaxParticulas, maxParticulas);
            compute.SetInt(IdNacen, nacen);
            compute.SetInt(IdSemilla, (int)(++_semilla & 0x7fffffff));
            compute.SetFloat(IdDelta, delta);
            compute.SetFloat(IdTiempo, _tiempo);
            compute.SetVector(IdCentro, cabeza.position);
            compute.SetFloat(IdRadio, radio);
            compute.SetFloat(IdReparto, reparto);
            compute.SetFloat(IdTiempoVida, tiempoVida);
            compute.SetFloat(IdVariacionVida, variacionVida);
            compute.SetFloat(IdTiempoCrecer, segundosCrecer);
            compute.SetFloat(IdTiempoEncoger, segundosEncoger);
            compute.SetVector(IdTamano, tamano);
            compute.SetFloat(IdTamanoAngular, tamanoAngularMinimo);
            compute.SetVector(IdCercania, cercania);
            compute.SetFloat(IdDeriva, deriva);
            compute.SetFloat(IdGiroMedio, giro * Mathf.Deg2Rad);
            compute.SetFloat(IdRespuesta, respuesta);
            compute.SetFloat(IdTurbulenciaFina, turbulenciaFina);

            if (nacen > 0)
                _contador.SetData(_cero);
            compute.SetBuffer(_kMover, IdDibujo, _dibujo);
            compute.SetBuffer(_kMover, IdEstado, _estado);
            compute.SetBuffer(_kMover, IdContador, _contador);
            _agua.Asignar(_kMover);
            compute.Dispatch(_kMover, _grupos, 1, 1);
        }

        // Cuántas aparecen en este frame. También averigua, sin preguntar a la GPU, si puede quedar alguna viva.
        private int ContarNacimientos(float delta)
        {
            int nacen = 0;
            if (tasaAparicion > 0f && tiempoVida > 0f)
            {
                _porNacer = Mathf.Min(_porNacer + tasaAparicion * delta, maxParticulas);
                nacen = Mathf.FloorToInt(_porNacer);
                _porNacer -= nacen;
            }

            if (nacen > 0)
            {
                HayParticulas = true;
                _edadMasJoven = 0f;
                _caducadas = 0f;
            }
            else if (HayParticulas)
            {
                _edadMasJoven += delta;
                _caducadas = _edadMasJoven > tiempoVida * (1f + variacionVida) ? _caducadas + delta : 0f;
                if (_caducadas > segundosEncoger + 0.2f)
                    HayParticulas = false;
            }

            return nacen;
        }

        private void Dibujar()
        {
            var parametros = new RenderParams
            {
                layer = gameObject.layer,
                renderingLayerMask = RenderingLayerMask.defaultRenderingLayerMask,
                worldBounds = new Bounds(cabeza.position, Vector3.one * (radio * 2f)),
                matProps = _bloque,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off
            };

            for (int i = 0; i < _validos.Count; i++)
            {
                parametros.material = _validos[i];
                Graphics.RenderMesh(parametros, _malla, i, Matrix4x4.identity);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Transform centro = cabeza != null ? cabeza : Camera.main != null ? Camera.main.transform : transform;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireSphere(centro.position, radio);
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
            Gizmos.DrawWireCube(centro.position + ajustesAgua.desplazamiento, Vector3.one * ajustesAgua.lado);
        }
    }
}
