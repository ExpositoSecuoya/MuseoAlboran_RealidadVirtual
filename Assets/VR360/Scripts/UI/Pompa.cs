using TMPro;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Una pompa del menú de pompas: muestra la bandera y el nombre de un idioma y flota con un vaivén
    /// suave. Sabe estallar, aplastarse un poco cuando la pulsa la mano guía y desvanecerse; el
    /// MenuPompas decide cuándo pasa cada cosa.
    /// </summary>
    public class Pompa : MonoBehaviour
    {
        private static readonly int IdOpacidad = Shader.PropertyToID("_Opacidad");
        private static readonly int IdTextura = Shader.PropertyToID("_MainTex");
        private static readonly int IdAspecto = Shader.PropertyToID("_Aspecto");
        private static readonly int IdIntensidadBorde = Shader.PropertyToID("_IntensidadBorde");
        private static readonly int IdFase = Shader.PropertyToID("_Fase");
        private static readonly int IdTamano = Shader.PropertyToID("_Tamano");
        private static readonly int IdPuntoDedo = Shader.PropertyToID("_PuntoDedo");
        private static readonly int IdColor = Shader.PropertyToID("_Color");

        [Tooltip("Malla de la pompa con el material Pompa. Su escala marca el tamaño de la pompa.")]
        [SerializeField] private MeshRenderer cuerpo;

        [Tooltip("Círculo con la bandera del idioma.")]
        [SerializeField] private MeshRenderer bandera;

        [Tooltip("Nombre del idioma en su propia lengua.")]
        [SerializeField] private TMP_Text nombre;

        [Tooltip("Opcional: pastilla oscura detrás del nombre para que se lea sobre cualquier fondo. Su ancho se ajusta al nombre.")]
        [SerializeField] private MeshRenderer etiqueta;

        [Tooltip("Espacio en metros entre el texto y los extremos de la etiqueta.")]
        [SerializeField, Min(0f)] private float margenEtiqueta = 0.008f;

        [Tooltip("Alto en metros de la etiqueta.")]
        [SerializeField, Min(0.001f)] private float altoEtiqueta = 0.024f;

        [Header("Movimiento")]
        [Tooltip("Altura en metros del vaivén al flotar.")]
        [SerializeField, Min(0f)] private float amplitudFlotar = 0.005f;

        [Tooltip("Segundos que tarda un vaivén completo.")]
        [SerializeField, Min(0.1f)] private float periodoFlotar = 3.5f;

        [Tooltip("Duración en segundos del estallido.")]
        [SerializeField, Min(0.01f)] private float duracionEstallido = 0.18f;

        [Tooltip("Cuánto crece la pompa al estallar, en proporción a su tamaño.")]
        [SerializeField, Min(0f)] private float crecimientoEstallido = 0.4f;

        [Tooltip("Cuánto se aplasta la pompa cuando la pulsa la mano guía.")]
        [SerializeField, Range(0f, 0.3f)] private float aplastamiento = 0.08f;

        [Header("Dedo cerca")]
        [Tooltip("Cuánto crece la pompa con el dedo a punto de tocarla, en proporción a su tamaño.")]
        [SerializeField, Range(0f, 0.3f)] private float crecimientoCerca = 0.08f;

        [Tooltip("Cuánto se aviva el borde con el dedo a punto de tocarla (1 = el doble).")]
        [SerializeField, Min(0f)] private float brilloCerca = 0.6f;

        [Tooltip("Color de la etiqueta del nombre con el dedo a punto de tocar la pompa.")]
        [SerializeField] private Color colorEtiquetaCerca = new Color(0.12f, 0.42f, 0.85f, 0.85f);

        private enum EstadoPompa { Flotando, Estallando, Desvaneciendo, Oculta }

        private EstadoPompa _estado;
        private MaterialPropertyBlock _bloqueCuerpo;
        private MaterialPropertyBlock _bloqueBandera;
        private MaterialPropertyBlock _bloqueEtiqueta;
        private Vector3 _posicionBase;
        private Vector3 _escalaCuerpo;
        private float _fase;
        private float _tiempoEstado;
        private float _duracionDesvanecer;
        private float _empuje;
        private float _cercania;
        private float _cercaniaSuave;
        private Vector3 _puntoDedo;
        private float _intensidadBordeBase = 1f;
        private Color _colorEtiquetaBase = new Color(0.03f, 0.07f, 0.14f, 0.62f);

        public LanguageEntry Entrada { get; private set; }

        /// <summary>True mientras la pompa flota entera; false si ya ha estallado o se está desvaneciendo.</summary>
        public bool Disponible => _estado == EstadoPompa.Flotando;

        /// <summary>Centro de la pompa en el mundo.</summary>
        public Vector3 Centro => cuerpo.transform.position;

        /// <summary>Punto de la superficie de la pompa que mira al usuario.</summary>
        public Vector3 PuntoDelantero => cuerpo.transform.TransformPoint(new Vector3(0f, 0f, -0.5f));

        public void Configurar(LanguageEntry entrada, LanguageDatabase idiomas, Vector3 posicionLocal, Color colorNombre)
        {
            nombre.color = colorNombre;
            Entrada = entrada;
            name = "Pompa_" + entrada.codigo;
            _posicionBase = posicionLocal;
            transform.localPosition = posicionLocal;
            _escalaCuerpo = cuerpo.transform.localScale;
            _fase = Random.value * Mathf.PI * 2f;
            _bloqueCuerpo = new MaterialPropertyBlock();
            _bloqueBandera = new MaterialPropertyBlock();
            _bloqueEtiqueta = new MaterialPropertyBlock();
            if (cuerpo.sharedMaterial != null && cuerpo.sharedMaterial.HasProperty(IdIntensidadBorde))
                _intensidadBordeBase = cuerpo.sharedMaterial.GetFloat(IdIntensidadBorde);
            if (etiqueta != null && etiqueta.sharedMaterial != null && etiqueta.sharedMaterial.HasProperty(IdColor))
                _colorEtiquetaBase = etiqueta.sharedMaterial.GetColor(IdColor);

            // Desfase fijo de la animación del shader, distinto en cada pompa.
            _bloqueCuerpo.SetFloat(IdFase, Random.value * 50f);

            TMP_FontAsset fuente = idiomas.FuentePara(entrada);
            if (fuente != null)
                nombre.font = fuente;
            nombre.isRightToLeftText = entrada.derechaAIzquierda;
            nombre.text = entrada.derechaAIzquierda ? ArabicShaper.Preparar(entrada.nombreNativo) : entrada.nombreNativo;

            if (entrada.bandera != null)
            {
                _bloqueBandera.SetTexture(IdTextura, entrada.bandera);
                _bloqueBandera.SetFloat(IdAspecto, (float)entrada.bandera.width / entrada.bandera.height);
            }
            else
            {
                // Sin bandera, el nombre ocupa el centro.
                bandera.gameObject.SetActive(false);
                Vector3 posicion = nombre.transform.localPosition;
                posicion.x = 0f;
                nombre.transform.localPosition = posicion;
            }

            AjustarEtiqueta();
            Reiniciar();
        }

        /// <summary>Ajusta el ancho de la etiqueta al nombre ya maquetado y la coloca justo detrás.</summary>
        private void AjustarEtiqueta()
        {
            if (etiqueta == null)
                return;

            nombre.ForceMeshUpdate();
            Bounds limites = nombre.textBounds;
            if (limites.size.x <= 0f)
            {
                etiqueta.gameObject.SetActive(false);
                return;
            }

            float ancho = Mathf.Max(limites.size.x + 2f * margenEtiqueta, altoEtiqueta);
            Transform t = etiqueta.transform;
            t.localPosition = nombre.transform.localPosition + new Vector3(limites.center.x, 0f, 0.002f);
            t.localRotation = nombre.transform.localRotation;
            t.localScale = new Vector3(ancho, altoEtiqueta, 1f);
            _bloqueEtiqueta.SetVector(IdTamano, new Vector4(ancho, altoEtiqueta, 0f, 0f));
        }

        /// <summary>Deja la pompa otra vez entera, visible y flotando.</summary>
        public void Reiniciar()
        {
            _estado = EstadoPompa.Flotando;
            _tiempoEstado = 0f;
            _empuje = 0f;
            _cercania = 0f;
            _cercaniaSuave = 0f;
            cuerpo.enabled = true;
            bandera.enabled = true;
            nombre.enabled = true;
            if (etiqueta != null)
                etiqueta.enabled = true;
            cuerpo.transform.localScale = _escalaCuerpo;
            AplicarOpacidad(1f);
        }

        /// <summary>
        /// Indica lo cerca que está el dedo, de 0 (lejos) a 1 (tocándola), y dónde está: la pompa crece,
        /// se le aviva el borde, se hunde un poco y brilla justo donde va a tocar, y su etiqueta se ilumina.
        /// </summary>
        public void Acercar(float cercania, Vector3 puntoDedo)
        {
            _cercania = Mathf.Clamp01(cercania);
            if (_cercania > 0f)
                _puntoDedo = puntoDedo;
        }

        /// <summary>Aplasta un poco la pompa, como si la tocaran sin llegar a romperla.</summary>
        public void Empujar()
        {
            _empuje = 1f;
        }

        public void Estallar()
        {
            if (_estado != EstadoPompa.Flotando)
                return;

            _estado = EstadoPompa.Estallando;
            _tiempoEstado = 0f;
        }

        public void Desvanecer(float duracion)
        {
            if (_estado != EstadoPompa.Flotando)
                return;

            _estado = EstadoPompa.Desvaneciendo;
            _tiempoEstado = 0f;
            _duracionDesvanecer = Mathf.Max(0.01f, duracion);
        }

        /// <summary>True si el punto está dentro de la pompa o a menos de <paramref name="margen"/> metros de su superficie.</summary>
        public bool Contiene(Vector3 puntoMundo, float margen)
        {
            Vector3 local = cuerpo.transform.InverseTransformPoint(puntoMundo);
            return local.magnitude * 2f <= 1f + margen / RadioMedio();
        }

        /// <summary>
        /// True si el punto está claramente detrás de la pompa, en el lado contrario al usuario. Entrar
        /// de frente o de lado vale; desde detrás no, para que no estalle al atravesarla sin querer.
        /// </summary>
        public bool VieneDeDetras(Vector3 puntoMundo)
        {
            return cuerpo.transform.InverseTransformPoint(puntoMundo).z * 2f > 0.3f;
        }

        public float Distancia(Vector3 puntoMundo)
        {
            return Vector3.Distance(Centro, puntoMundo);
        }

        /// <summary>Distancia aproximada en metros del punto a la superficie de la pompa; 0 si está dentro.</summary>
        public float DistanciaASuperficie(Vector3 puntoMundo)
        {
            return Mathf.Max(0f, Distancia(puntoMundo) - RadioMedio());
        }

        private float RadioMedio()
        {
            Vector3 escala = cuerpo.transform.lossyScale;
            return (Mathf.Abs(escala.x) + Mathf.Abs(escala.y) + Mathf.Abs(escala.z)) / 6f;
        }

        private void Update()
        {
            if (_estado == EstadoPompa.Oculta)
                return;

            float dt = Time.unscaledDeltaTime;
            _tiempoEstado += dt;

            // Vaivén suave, cada pompa con su propia fase.
            float t = Time.unscaledTime * (2f * Mathf.PI / periodoFlotar) + _fase;
            transform.localPosition = _posicionBase +
                new Vector3(Mathf.Sin(t * 0.7f) * amplitudFlotar * 0.4f, Mathf.Sin(t) * amplitudFlotar, 0f);

            // Al pulsarla, se encoge en profundidad y se ensancha un poco, y vuelve.
            _empuje = Mathf.MoveTowards(_empuje, 0f, dt * 2.5f);
            float aplastar = Mathf.Sin(_empuje * Mathf.PI) * aplastamiento;
            Vector3 escala = Vector3.Scale(_escalaCuerpo, new Vector3(1f + aplastar * 0.5f, 1f + aplastar * 0.5f, 1f - aplastar));

            // Con el dedo cerca crece y se le aviva el borde, para que se note que está a punto de tocarse.
            _cercaniaSuave = Mathf.MoveTowards(_cercaniaSuave, _estado == EstadoPompa.Flotando ? _cercania : 0f, dt * 6f);
            escala *= 1f + crecimientoCerca * _cercaniaSuave;
            if (_bloqueCuerpo != null)
            {
                _bloqueCuerpo.SetFloat(IdIntensidadBorde, _intensidadBordeBase * (1f + brilloCerca * _cercaniaSuave));
                _bloqueCuerpo.SetVector(IdPuntoDedo, new Vector4(_puntoDedo.x, _puntoDedo.y, _puntoDedo.z, _cercaniaSuave));
                cuerpo.SetPropertyBlock(_bloqueCuerpo);
            }

            if (etiqueta != null && _bloqueEtiqueta != null)
            {
                _bloqueEtiqueta.SetColor(IdColor, Color.Lerp(_colorEtiquetaBase, colorEtiquetaCerca, _cercaniaSuave));
                etiqueta.SetPropertyBlock(_bloqueEtiqueta);
            }

            if (_estado == EstadoPompa.Estallando)
            {
                float k = Mathf.Clamp01(_tiempoEstado / duracionEstallido);
                escala *= 1f + crecimientoEstallido * k;
                AplicarOpacidad(1f - k);
                if (k >= 1f)
                {
                    Esconder();
                    return;
                }
            }
            else if (_estado == EstadoPompa.Desvaneciendo)
            {
                float k = Mathf.Clamp01(_tiempoEstado / _duracionDesvanecer);
                escala *= 1f - 0.25f * k;
                AplicarOpacidad(1f - k);
                if (k >= 1f)
                {
                    Esconder();
                    return;
                }
            }

            cuerpo.transform.localScale = escala;
        }

        private void Esconder()
        {
            _estado = EstadoPompa.Oculta;
            cuerpo.enabled = false;
            bandera.enabled = false;
            nombre.enabled = false;
            if (etiqueta != null)
                etiqueta.enabled = false;
        }

        private void AplicarOpacidad(float opacidad)
        {
            if (_bloqueCuerpo == null)
                return;

            _bloqueCuerpo.SetFloat(IdOpacidad, opacidad);
            cuerpo.SetPropertyBlock(_bloqueCuerpo);
            _bloqueBandera.SetFloat(IdOpacidad, opacidad);
            bandera.SetPropertyBlock(_bloqueBandera);
            nombre.alpha = opacidad;
            if (etiqueta != null)
            {
                _bloqueEtiqueta.SetFloat(IdOpacidad, opacidad);
                etiqueta.SetPropertyBlock(_bloqueEtiqueta);
            }
        }
    }
}
