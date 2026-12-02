using UnityEngine;
using UnityEngine.Serialization;

namespace VR360
{
    /// <summary>
    /// Infografía con lupa partida en tres capas de un mismo vídeo, que comparten decodificador:
    /// la mira se dibuja en el infinito, pegada al vídeo 360, para que se quede anclada al elemento que
    /// señala; el círculo con el contenido flota en 3D donde está este objeto; y la línea es elástica: su
    /// extremo de la mira va en el infinito y el del círculo en 3D, así que sigue uniéndolos al mover la
    /// cabeza. Desde los ojos del usuario las tres encajan como en el vídeo original.
    /// </summary>
    public class PanelLupa : Aparicion
    {
        private static readonly int IdRect = Shader.PropertyToID("_RectUV");
        private static readonly int IdCentroMascara = Shader.PropertyToID("_CentroMascara");
        private static readonly int IdRadioMascara = Shader.PropertyToID("_RadioMascara");
        private static readonly int IdSuavidadMascara = Shader.PropertyToID("_SuavidadMascara");
        private static readonly int IdAspectoMascara = Shader.PropertyToID("_AspectoMascara");
        private static readonly int IdInvertir = Shader.PropertyToID("_InvertirMascara");

        private static readonly int IdLineaInicio = Shader.PropertyToID("_LineaInicio");
        private static readonly int IdLineaFin = Shader.PropertyToID("_LineaFin");
        private static readonly int IdMedioAncho = Shader.PropertyToID("_MedioAncho");
        private static readonly int IdAspecto = Shader.PropertyToID("_Aspecto");
        private static readonly int IdPlanoCentro = Shader.PropertyToID("_PlanoCentro");
        private static readonly int IdPlanoDerecha = Shader.PropertyToID("_PlanoDerecha");
        private static readonly int IdPlanoArriba = Shader.PropertyToID("_PlanoArriba");
        private static readonly int IdCirculoBase = Shader.PropertyToID("_CirculoBase");
        private static readonly int IdCirculoActual = Shader.PropertyToID("_CirculoActual");
        private static readonly int IdCirculoEscala = Shader.PropertyToID("_CirculoEscala");
        private static readonly int IdCentroMira = Shader.PropertyToID("_CentroMira");
        private static readonly int IdRadioMira = Shader.PropertyToID("_RadioMira");
        private static readonly int IdCentroCirculo = Shader.PropertyToID("_CentroCirculo");
        private static readonly int IdRadioCirculo = Shader.PropertyToID("_RadioCirculo");
        private static readonly int IdSuavidad = Shader.PropertyToID("_Suavidad");

        [Header("Capas")]
        [Tooltip("Capa de la mira, con un material que dibuja en el infinito (VideoPunteroInfinito).")]
        [FormerlySerializedAs("puntero")]
        [SerializeField] private Renderer mira;

        [Tooltip("Capa de la línea, con el material VideoLineaElastica.")]
        [SerializeField] private Renderer linea;

        [Tooltip("Capa del círculo, que flota en 3D.")]
        [SerializeField] private Renderer circulo;

        [Header("Tamaño")]
        [Tooltip("Ancho en metros que ocuparía la imagen entera del vídeo a la distancia de este objeto.")]
        [SerializeField, Min(0.05f)] private float ancho = 1.4f;

        [Tooltip("Alto entre ancho de la imagen visible (sin la mitad del alfa). La rellena la herramienta del Editor.")]
        [SerializeField, Min(0.05f)] private float proporcion = 0.695f;

        [Header("Medidas en la imagen del vídeo (de 0 a 1; x a la derecha, y hacia arriba)")]
        [Tooltip("Centro de la mira.")]
        [SerializeField] private Vector2 centroMira = new Vector2(0.1618f, 0.1324f);

        [Tooltip("Radio de la mira, en fracción del alto de la imagen. Por ahí empieza la línea.")]
        [SerializeField, Range(0.01f, 0.3f)] private float radioMira = 0.07f;

        [Tooltip("Centro del círculo.")]
        [SerializeField] private Vector2 centroCirculo = new Vector2(0.6044f, 0.7565f);

        [Tooltip("Radio del círculo con su brillo, en fracción del alto de la imagen. Por ahí acaba la línea.")]
        [SerializeField, Range(0.01f, 0.5f)] private float radioCirculo = 0.236f;

        [Tooltip("Medio ancho de la franja de la línea (con su brillo), en fracción del alto de la imagen.")]
        [SerializeField, Range(0.005f, 0.2f)] private float medioAnchoLinea = 0.045f;

        [Tooltip("Suavidad de los cortes entre capas, en fracción del alto de la imagen.")]
        [SerializeField, Range(0.001f, 0.05f)] private float suavidadCorte = 0.004f;

        [Header("Movimiento del círculo")]
        [Tooltip("Tamaño relativo con el que empieza a aparecer el círculo. A 1 solo se ve la animación del propio vídeo, que ya dibuja la mira, la línea y el aro.")]
        [SerializeField, Range(0.5f, 1f)] private float escalaAlAparecer = 1f;

        [Tooltip("Metros que sube y baja el círculo mientras flota. A 0 el círculo está quieto respecto a la línea.")]
        [SerializeField, Min(0f)] private float amplitudFlotar = 0f;

        [Tooltip("Segundos de cada vaivén.")]
        [SerializeField, Min(0.5f)] private float periodoFlotar = 5f;

        private static readonly Bounds LimitesSinDescartar = new Bounds(Vector3.zero, Vector3.one * 2000f);

        private MaterialPropertyBlock _bloque;

        public float Proporcion
        {
            get => proporcion;
            set => proporcion = value;
        }

        protected override void AplicarAparicion(float visible, bool saliendo, bool reproduciendo)
        {
            float suave = Mathf.SmoothStep(0f, 1f, visible);
            float escala = saliendo ? 1f : Mathf.Lerp(escalaAlAparecer, 1f, suave);
            float altura = Application.isPlaying ? Mathf.Sin(Time.time * 2f * Mathf.PI / periodoFlotar) * amplitudFlotar : 0f;
            Colocar(escala, altura);

            if (video != null)
                video.FijarOpacidad(suave);
        }

        // Se gira hacia los ojos de referencia (el director), no hacia la cabeza: si se girase al mover
        // la cabeza, la mira se deslizaría sobre el fondo.
        protected override Vector3 OjosParaOrientar(Transform cabeza)
        {
            return transform.parent != null ? transform.parent.position : cabeza.position;
        }

        private void Colocar(float escalaCirculo, float altura)
        {
            float alto = ancho * proporcion;
            float aspecto = 1f / proporcion;

            // Posición en este objeto de un punto de la imagen.
            Vector3 EnPlano(Vector2 uv) => new Vector3((uv.x - 0.5f) * ancho, (uv.y - 0.5f) * alto, 0f);

            // Cuadrado de la imagen alrededor de un círculo de ese radio (en fracción del alto).
            Vector4 Cuadrado(Vector2 centro, float radio) =>
                new Vector4(centro.x - radio * proporcion, centro.y - radio, radio * proporcion * 2f, radio * 2f);

            // La mira y la línea se dibujan lejos de donde están sus quads. Unity descarta un objeto si
            // su sitio real se sale de la vista, aunque lo que dibuja aún se vea: con unos límites
            // enormes no se descartan nunca.
            if (mira != null)
                mira.localBounds = LimitesSinDescartar;
            if (linea != null)
                linea.localBounds = LimitesSinDescartar;

            if (mira != null)
            {
                Vector4 rect = Cuadrado(centroMira, radioMira);
                FijarEscala(mira.transform, new Vector3(ancho * rect.z, alto * rect.w, 1f));
                FijarPosicion(mira.transform, EnPlano(centroMira));
                AplicarCapa(mira, rect, centroMira, radioMira, aspecto);
            }

            Vector3 circuloBase = EnPlano(centroCirculo);
            if (circulo != null)
            {
                Vector4 rect = Cuadrado(centroCirculo, radioCirculo);
                FijarEscala(circulo.transform, new Vector3(ancho * rect.z, alto * rect.w, 1f) * escalaCirculo);
                FijarPosicion(circulo.transform, circuloBase + new Vector3(0f, altura, 0f));
                AplicarCapa(circulo, rect, centroCirculo, radioCirculo, aspecto);
            }

            if (linea != null)
            {
                // El quad solo sirve para que Unity sepa dónde está; la forma la calcula el shader.
                FijarEscala(linea.transform, new Vector3(ancho, alto, 1f));
                FijarPosicion(linea.transform, Vector3.zero);

                // La franja empieza justo en el corte con la mira y acaba en el corte con el círculo. Así su
                // extremo en el infinito cae exactamente donde acaba la capa de la mira y los dos se tocan
                // aunque se mueva la cabeza (si empezase en el centro de la mira, en el corte ya estaría un
                // poco hacia el círculo y se vería un salto). El borde de la franja es recto y el corte es
                // redondo: se mete en cada círculo lo bastante para cubrir también los lados de la franja.
                Vector2 eje = new Vector2((centroCirculo.x - centroMira.x) * aspecto, centroCirculo.y - centroMira.y);
                Vector2 direccion = eje.normalized;
                float ancho2 = medioAnchoLinea * medioAnchoLinea;
                float corteMira = Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, radioMira * radioMira - ancho2)) - suavidadCorte);
                float corteCirculo = Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, radioCirculo * radioCirculo - ancho2)) - suavidadCorte);
                Vector2 inicio = new Vector2(centroMira.x + direccion.x * corteMira / aspecto, centroMira.y + direccion.y * corteMira);
                Vector2 fin = new Vector2(centroCirculo.x - direccion.x * corteCirculo / aspecto, centroCirculo.y - direccion.y * corteCirculo);

                _bloque ??= new MaterialPropertyBlock();
                linea.GetPropertyBlock(_bloque);
                _bloque.SetVector(IdLineaInicio, inicio);
                _bloque.SetVector(IdLineaFin, fin);
                _bloque.SetFloat(IdMedioAncho, medioAnchoLinea);
                _bloque.SetFloat(IdAspecto, aspecto);
                _bloque.SetVector(IdPlanoCentro, transform.position);
                _bloque.SetVector(IdPlanoDerecha, transform.right * (ancho * transform.lossyScale.x));
                _bloque.SetVector(IdPlanoArriba, transform.up * (alto * transform.lossyScale.y));
                _bloque.SetVector(IdCirculoBase, transform.TransformPoint(circuloBase));
                _bloque.SetVector(IdCirculoActual, circulo != null ? circulo.transform.position : transform.TransformPoint(circuloBase));
                _bloque.SetFloat(IdCirculoEscala, escalaCirculo);
                _bloque.SetVector(IdCentroMira, centroMira);
                _bloque.SetFloat(IdRadioMira, radioMira);
                _bloque.SetVector(IdCentroCirculo, centroCirculo);
                _bloque.SetFloat(IdRadioCirculo, radioCirculo);
                _bloque.SetFloat(IdSuavidad, suavidadCorte);
                linea.SetPropertyBlock(_bloque);
            }
        }

        private void AplicarCapa(Renderer render, Vector4 rect, Vector2 centro, float radio, float aspecto)
        {
            _bloque ??= new MaterialPropertyBlock();
            render.GetPropertyBlock(_bloque);
            _bloque.SetVector(IdRect, rect);
            _bloque.SetVector(IdCentroMascara, centro);
            _bloque.SetFloat(IdRadioMascara, radio);
            _bloque.SetFloat(IdSuavidadMascara, suavidadCorte);
            _bloque.SetFloat(IdAspectoMascara, aspecto);
            _bloque.SetFloat(IdInvertir, 0f);
            render.SetPropertyBlock(_bloque);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            Colocar(1f, 0f);
        }

        private void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.55f, 0.85f, 1f, 0.35f);
            float alto = ancho * proporcion;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(ancho, alto, 0.001f));

            Gizmos.color = new Color(0.55f, 0.85f, 1f, 0.9f);
            var centro = new Vector3((centroCirculo.x - 0.5f) * ancho, (centroCirculo.y - 0.5f) * alto, 0f);
            var puntoMira = new Vector3((centroMira.x - 0.5f) * ancho, (centroMira.y - 0.5f) * alto, 0f);
            DibujarCirculo(centro, radioCirculo * alto);
            DibujarCirculo(puntoMira, radioMira * alto);
            Gizmos.DrawLine(puntoMira, centro);
            Gizmos.matrix = Matrix4x4.identity;
        }

        private static void DibujarCirculo(Vector3 centro, float radio)
        {
            const int lados = 40;
            for (int i = 0; i < lados; i++)
            {
                float a0 = i * Mathf.PI * 2f / lados;
                float a1 = (i + 1) * Mathf.PI * 2f / lados;
                Gizmos.DrawLine(centro + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * radio, centro + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * radio);
            }
        }
    }
}
