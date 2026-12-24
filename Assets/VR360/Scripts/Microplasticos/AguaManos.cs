using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace VR360
{
    /// <summary>
    /// Simulación simplificada del agua en una rejilla 3D alrededor del visitante, en la GPU. Las manos empujan
    /// el agua y esta se arremolina, se frena y se calma. Con el agua en calma no se calcula nada.
    /// </summary>
    public class AguaManos
    {
        [Serializable]
        public class Ajustes
        {
            [Tooltip("Lado del cubo de agua que se simula alrededor del visitante, en metros. Fuera, las partículas solo flotan.")]
            [Min(0.5f)] public float lado = 2f;

            [Tooltip("Celdas por lado. Más celdas dan remolinos más finos; el coste crece al cubo.")]
            [Range(16, 48)] public int resolucion = 32;

            [Tooltip("Iteraciones de presión. Con pocas, el agua se comprime un poco delante de la mano.")]
            [Range(2, 24)] public int iteracionesPresion = 8;

            [Tooltip("Centro del cubo respecto a la cabeza, en metros: algo por debajo, donde se mueven las manos.")]
            public Vector3 desplazamiento = new Vector3(0f, -0.3f, 0f);

            [Header("Manos")]
            [Tooltip("Radio de agua que empuja la palma (y cada punto extra), en metros.")]
            [Min(0.01f)] public float radioPalma = 0.13f;

            [Tooltip("Radio de agua que empuja cada yema, en metros. Nunca baja de una celda.")]
            [Min(0.01f)] public float radioDedo = 0.06f;

            [Tooltip("Parte de la velocidad de la mano que se pasa al agua.")]
            [Range(0f, 1.5f)] public float fuerza = 1f;

            [Tooltip("Rapidez con la que el agua junto a la mano toma su velocidad.")]
            [Min(0.1f)] public float arrastre = 25f;

            [Tooltip("Velocidad máxima del agua, en m/s. También frena los saltos del seguimiento de manos.")]
            [Min(0.1f)] public float velocidadMaxima = 1.5f;

            [Tooltip("Por debajo de esta velocidad, una mano no despierta el agua en calma, en m/s.")]
            [Min(0f)] public float velocidadMinima = 0.08f;

            [Header("Agua")]
            [Tooltip("Rapidez con la que el agua se calma. Más bajo: las estelas duran más.")]
            [Min(0.05f)] public float amortiguacion = 0.6f;

            [Tooltip("Refuerzo de los remolinos mientras las manos se mueven.")]
            [Range(0f, 20f)] public float remolinos = 4f;
        }

        private const int MaxPuntos = 32;
        // La rejilla no se recoloca hasta que el visitante se aparta esta parte de su lado.
        private const float MargenCentro = 0.08f;

        private static readonly int IdVelocidadLeer = Shader.PropertyToID("_VelocidadLeer");
        private static readonly int IdVelocidadEscribir = Shader.PropertyToID("_VelocidadEscribir");
        private static readonly int IdRotacionalLeer = Shader.PropertyToID("_RotacionalLeer");
        private static readonly int IdRotacionalEscribir = Shader.PropertyToID("_RotacionalEscribir");
        private static readonly int IdDivergenciaLeer = Shader.PropertyToID("_DivergenciaLeer");
        private static readonly int IdDivergenciaEscribir = Shader.PropertyToID("_DivergenciaEscribir");
        private static readonly int IdPresionLeer = Shader.PropertyToID("_PresionLeer");
        private static readonly int IdPresionEscribir = Shader.PropertyToID("_PresionEscribir");
        private static readonly int IdResolucion = Shader.PropertyToID("_Resolucion");
        private static readonly int IdCelda = Shader.PropertyToID("_Celda");
        private static readonly int IdOrigen = Shader.PropertyToID("_Origen");
        private static readonly int IdOrigenPrevio = Shader.PropertyToID("_OrigenPrevio");
        private static readonly int IdSalto = Shader.PropertyToID("_Salto");
        private static readonly int IdDelta = Shader.PropertyToID("_Delta");
        private static readonly int IdAmortiguacion = Shader.PropertyToID("_Amortiguacion");
        private static readonly int IdRemolinos = Shader.PropertyToID("_Remolinos");
        private static readonly int IdVelocidadMaxima = Shader.PropertyToID("_VelocidadMaxima");
        private static readonly int IdArrastre = Shader.PropertyToID("_Arrastre");
        private static readonly int IdNumPuntos = Shader.PropertyToID("_NumPuntos");
        private static readonly int IdPuntoPosicion = Shader.PropertyToID("_PuntoPosicion");
        private static readonly int IdPuntoAnterior = Shader.PropertyToID("_PuntoAnterior");
        private static readonly int IdPuntoVelocidad = Shader.PropertyToID("_PuntoVelocidad");
        private static readonly int IdAguaActiva = Shader.PropertyToID("_AguaActiva");

        /// <summary>False con el agua en calma: no se simula ni se consulta.</summary>
        public bool Activa { get; private set; }

        public RenderTexture Velocidad => _velocidadA;

        private readonly ComputeShader _compute;
        private readonly Ajustes _ajustes;
        private readonly int _resolucion;
        private readonly int _grupos;
        private readonly float _celda;
        private readonly int _kLimpiar, _kAdvectar, _kRotacional, _kConfinar, _kDivergencia, _kPresion, _kProyectar;

        private readonly Vector4[] _posicion = new Vector4[MaxPuntos];
        private readonly Vector4[] _anterior = new Vector4[MaxPuntos];
        private readonly Vector4[] _velocidad = new Vector4[MaxPuntos];
        private readonly int[] _salto = new int[3];

        private RenderTexture _velocidadA;
        private RenderTexture _velocidadB;
        private RenderTexture _rotacional;
        private RenderTexture _divergencia;
        private RenderTexture _presionA;
        private RenderTexture _presionB;

        private Vector3Int _esquina;
        private Vector3Int _esquinaPrevia;
        private float _enCalma;

        public AguaManos(ComputeShader compute, Ajustes ajustes)
        {
            _compute = compute;
            _ajustes = ajustes;
            _grupos = Mathf.Max(4, Mathf.RoundToInt(ajustes.resolucion / 4f));
            _resolucion = _grupos * 4;
            _celda = ajustes.lado / _resolucion;

            _kLimpiar = compute.FindKernel("LimpiarAgua");
            _kAdvectar = compute.FindKernel("Advectar");
            _kRotacional = compute.FindKernel("Rotacional");
            _kConfinar = compute.FindKernel("Confinar");
            _kDivergencia = compute.FindKernel("Divergencia");
            _kPresion = compute.FindKernel("Presion");
            _kProyectar = compute.FindKernel("Proyectar");

            _velocidadA = CrearTextura("Agua_VelocidadA", GraphicsFormat.R16G16B16A16_SFloat);
            _velocidadB = CrearTextura("Agua_VelocidadB", GraphicsFormat.R16G16B16A16_SFloat);
            _rotacional = CrearTextura("Agua_Rotacional", GraphicsFormat.R16G16B16A16_SFloat);
            _divergencia = CrearTextura("Agua_Divergencia", GraphicsFormat.R32_SFloat);
            _presionA = CrearTextura("Agua_PresionA", GraphicsFormat.R32_SFloat);
            _presionB = CrearTextura("Agua_PresionB", GraphicsFormat.R32_SFloat);
        }

        /// <summary>Avanza el agua un frame y deja en el compute lo que necesitan las partículas para leerla.</summary>
        public void Actualizar(PuntosMano puntos, Vector3 cabeza, float delta)
        {
            int numero = RecogerPuntos(puntos, out bool despiertan);
            if (despiertan)
            {
                if (!Activa)
                    Despertar(cabeza);
                _enCalma = 0f;
            }
            else
            {
                // Hasta que quede cerca del 1 % de la velocidad.
                _enCalma += delta;
                Activa &= _enCalma < 4.6f / _ajustes.amortiguacion;
            }

            _compute.SetInt(IdAguaActiva, Activa ? 1 : 0);
            _compute.SetInt(IdResolucion, _resolucion);
            _compute.SetFloat(IdCelda, _celda);
            if (Activa)
            {
                Recolocar(cabeza);
                Simular(numero, delta);
            }

            _compute.SetVector(IdOrigen, (Vector3)_esquina * _celda);
        }

        /// <summary>Deja el agua quieta de inmediato.</summary>
        public void Calmar()
        {
            Activa = false;
        }

        /// <summary>Asigna la velocidad del agua al kernel que la va a leer.</summary>
        public void Asignar(int kernel)
        {
            _compute.SetTexture(kernel, IdVelocidadLeer, _velocidadA);
        }

        public void Liberar()
        {
            foreach (RenderTexture textura in new[] { _velocidadA, _velocidadB, _rotacional, _divergencia, _presionA, _presionB })
            {
                textura.Release();
                UnityEngine.Object.Destroy(textura);
            }
        }

        private RenderTexture CrearTextura(string nombre, GraphicsFormat formato)
        {
            var textura = new RenderTexture(_resolucion, _resolucion, 0, formato)
            {
                name = nombre,
                dimension = TextureDimension.Tex3D,
                volumeDepth = _resolucion,
                enableRandomWrite = true,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            textura.Create();
            return textura;
        }

        private int RecogerPuntos(PuntosMano puntos, out bool despiertan)
        {
            despiertan = false;
            int numero = 0;
            float minima = _ajustes.velocidadMinima * _ajustes.velocidadMinima;
            for (int i = 0; i < puntos.Total && numero < MaxPuntos; i++)
            {
                if (!puntos.Activo[i])
                    continue;

                float radio = Mathf.Max(puntos.EsPalma(i) ? _ajustes.radioPalma : _ajustes.radioDedo, _celda);
                Vector3 velocidad = Vector3.ClampMagnitude(puntos.Velocidad[i] * _ajustes.fuerza, _ajustes.velocidadMaxima);
                Vector3 posicion = puntos.Posicion[i];
                _posicion[numero] = new Vector4(posicion.x, posicion.y, posicion.z, radio);
                _anterior[numero] = puntos.Anterior[i];
                _velocidad[numero] = velocidad;
                despiertan |= puntos.Velocidad[i].sqrMagnitude > minima;
                numero++;
            }

            return numero;
        }

        private void Despertar(Vector3 cabeza)
        {
            Activa = true;
            _esquina = _esquinaPrevia = EsquinaPara(cabeza);
            _compute.SetTexture(_kLimpiar, IdVelocidadEscribir, _velocidadA);
            _compute.SetTexture(_kLimpiar, IdPresionEscribir, _presionA);
            Lanzar(_kLimpiar);
        }

        private Vector3Int EsquinaPara(Vector3 cabeza)
        {
            Vector3 esquina = cabeza + _ajustes.desplazamiento - Vector3.one * (_ajustes.lado * 0.5f);
            return Vector3Int.RoundToInt(esquina / _celda);
        }

        // La rejilla se mueve en celdas enteras, y el agua ya revuelta se queda donde estaba en el mundo.
        private void Recolocar(Vector3 cabeza)
        {
            _esquinaPrevia = _esquina;
            Vector3Int ideal = EsquinaPara(cabeza);
            if ((ideal - _esquina).sqrMagnitude > MargenCentro * MargenCentro * _resolucion * _resolucion)
                _esquina = ideal;
        }

        private void Simular(int numero, float delta)
        {
            Vector3Int salto = _esquina - _esquinaPrevia;
            _salto[0] = salto.x;
            _salto[1] = salto.y;
            _salto[2] = salto.z;
            _compute.SetInts(IdSalto, _salto);
            _compute.SetVector(IdOrigen, (Vector3)_esquina * _celda);
            _compute.SetVector(IdOrigenPrevio, (Vector3)_esquinaPrevia * _celda);
            _compute.SetFloat(IdDelta, delta);
            _compute.SetFloat(IdAmortiguacion, _ajustes.amortiguacion);
            // El refuerzo añade energía: se retira al parar las manos, o el agua no llegaría a calmarse.
            _compute.SetFloat(IdRemolinos, _ajustes.remolinos * Mathf.Exp(-0.7f * _enCalma));
            _compute.SetFloat(IdVelocidadMaxima, _ajustes.velocidadMaxima);
            _compute.SetFloat(IdArrastre, _ajustes.arrastre);
            _compute.SetInt(IdNumPuntos, numero);
            _compute.SetVectorArray(IdPuntoPosicion, _posicion);
            _compute.SetVectorArray(IdPuntoAnterior, _anterior);
            _compute.SetVectorArray(IdPuntoVelocidad, _velocidad);

            _compute.SetTexture(_kAdvectar, IdVelocidadLeer, _velocidadA);
            _compute.SetTexture(_kAdvectar, IdVelocidadEscribir, _velocidadB);
            Lanzar(_kAdvectar);

            _compute.SetTexture(_kRotacional, IdVelocidadLeer, _velocidadB);
            _compute.SetTexture(_kRotacional, IdRotacionalEscribir, _rotacional);
            Lanzar(_kRotacional);

            _compute.SetTexture(_kConfinar, IdVelocidadLeer, _velocidadB);
            _compute.SetTexture(_kConfinar, IdRotacionalLeer, _rotacional);
            _compute.SetTexture(_kConfinar, IdVelocidadEscribir, _velocidadA);
            Lanzar(_kConfinar);

            _compute.SetTexture(_kDivergencia, IdVelocidadLeer, _velocidadA);
            _compute.SetTexture(_kDivergencia, IdPresionLeer, _presionA);
            _compute.SetTexture(_kDivergencia, IdDivergenciaEscribir, _divergencia);
            _compute.SetTexture(_kDivergencia, IdPresionEscribir, _presionB);
            Lanzar(_kDivergencia);
            (_presionA, _presionB) = (_presionB, _presionA);

            _compute.SetTexture(_kPresion, IdDivergenciaLeer, _divergencia);
            for (int i = 0; i < _ajustes.iteracionesPresion; i++)
            {
                _compute.SetTexture(_kPresion, IdPresionLeer, _presionA);
                _compute.SetTexture(_kPresion, IdPresionEscribir, _presionB);
                Lanzar(_kPresion);
                (_presionA, _presionB) = (_presionB, _presionA);
            }

            _compute.SetTexture(_kProyectar, IdVelocidadLeer, _velocidadA);
            _compute.SetTexture(_kProyectar, IdPresionLeer, _presionA);
            _compute.SetTexture(_kProyectar, IdVelocidadEscribir, _velocidadB);
            Lanzar(_kProyectar);
            (_velocidadA, _velocidadB) = (_velocidadB, _velocidadA);
        }

        private void Lanzar(int kernel)
        {
            _compute.Dispatch(kernel, _grupos, _grupos, _grupos);
        }
    }
}
