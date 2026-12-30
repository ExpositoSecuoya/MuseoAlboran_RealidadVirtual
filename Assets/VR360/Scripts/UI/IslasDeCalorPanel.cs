using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Leyenda de las islas de calor. Se coloca igual que los subtítulos: sigue a la cabeza con un ligero
    /// retraso y, mientras se mira a la pompa de la presentadora, se pone a su lado.
    /// La rotación y la escala que tenga el objeto en la escena se toman como base.
    /// </summary>
    [DisallowMultipleComponent]
    public class IslasDeCalorPanel : MonoBehaviour
    {
        [Header("Posición siguiendo la mirada")]
        [Tooltip("Distancia en metros de la leyenda a la cabeza. La escala del objeto es la que tiene a esta distancia.")]
        [SerializeField, Min(0.1f)] private float distancia = 3.3f;

        [Tooltip("Grados por debajo de la línea de la mirada. En negativo, por encima.")]
        [SerializeField, Range(-45f, 45f)] private float anguloBajoMirada = 15f;

        [Tooltip("Rapidez con la que la rotación alcanza a la cabeza, por segundo. Valores bajos dan más retraso.")]
        [SerializeField, Min(0.1f)] private float factorSeguimiento = 5f;

        [Header("Junto a la pompa de la presentadora")]
        [Tooltip("Al mirar a la pompa de la presentadora, la leyenda se coloca junto a ella. Al dejar de mirarla vuelve a seguir a la cabeza.")]
        [SerializeField] private bool juntoALaPompa = true;

        [Tooltip("Metros desde el centro de la pompa hasta el centro de la leyenda, vistos por el usuario: X derecha (negativo, izquierda), Y arriba, Z más lejos (negativo, más cerca).")]
        [SerializeField] private Vector3 offsetPompa = new Vector3(-0.9f, 0f, 0f);

        [Tooltip("Grados entre la mirada y el centro de la pompa por debajo de los cuales se considera que se la está mirando.")]
        [SerializeField, Range(1f, 60f)] private float anguloMirarPompa = 20f;

        [Tooltip("Grados a partir de los cuales se deja de considerar que se la mira. Tiene que cubrir la leyenda entera, para que no se mueva al apartar la vista de la pompa para leerla.")]
        [SerializeField, Range(1f, 90f)] private float anguloDejarPompa = 45f;

        [Tooltip("Segundos que tarda en pasar de seguir a la cabeza a ponerse junto a la pompa, y al revés.")]
        [SerializeField, Min(0f)] private float duracionCambioPompa = 0.4f;

        private Transform _cabeza;
        private PompaPresentadora _pompa;
        private Quaternion _rotacionBase;
        private Vector3 _escalaNormal;
        private Quaternion _rotacionSeguimiento;
        private bool _seguimientoIniciado;

        // 0 = siguiendo a la cabeza, 1 = junto a la pompa.
        private float _pesoPompa;
        private bool _mirandoPompa;
        private Vector3 _centroPompa;

        private void Awake()
        {
            _rotacionBase = transform.localRotation;
            _escalaNormal = transform.localScale;
        }

        private void Start()
        {
            SceneManager sm = SceneManager.Instancia;
            if (sm == null || sm.cabeza == null)
            {
                Debug.LogError("[VR360] IslasDeCalorPanel necesita un SceneManager con la cabeza asignada.", this);
                enabled = false;
                return;
            }

            _cabeza = sm.cabeza;
            _pompa = FindFirstObjectByType<PompaPresentadora>();
        }

        // Al volver a activarse aparece ya delante, sin barrer la vista desde la última posición.
        private void OnEnable()
        {
            _seguimientoIniciado = false;
            _pesoPompa = 0f;
            _mirandoPompa = false;
        }

        private void LateUpdate()
        {
            if (_cabeza == null)
                return;

            // Lazy follow: la posición va con la cabeza y la rotación la alcanza con un ligero retraso.
            float interpolacion = _seguimientoIniciado ? 1f - Mathf.Exp(-factorSeguimiento * Time.unscaledDeltaTime) : 1f;
            _rotacionSeguimiento = Quaternion.Slerp(_rotacionSeguimiento, _cabeza.rotation, interpolacion);
            _seguimientoIniciado = true;

            Quaternion orientacion = _rotacionSeguimiento * Quaternion.Euler(anguloBajoMirada, 0f, 0f);
            Vector3 posicion = _cabeza.position + orientacion * Vector3.forward * distancia;
            Vector3 escala = _escalaNormal;

            ColocarJuntoALaPompa(ref posicion, ref orientacion, ref escala);

            transform.SetPositionAndRotation(posicion, orientacion * _rotacionBase);
            transform.localScale = escala;
        }

        /// <summary>
        /// Mientras se mira a la pompa (entera y en su sitio), lleva la leyenda a su lado, de cara al usuario
        /// y con el mismo tamaño aparente. El cambio es un fundido de posición en los dos sentidos.
        /// </summary>
        private void ColocarJuntoALaPompa(ref Vector3 posicion, ref Quaternion orientacion, ref Vector3 escala)
        {
            Vector3 centroPompa = Vector3.zero;
            bool enSuSitio = juntoALaPompa && _pompa != null && _pompa.EstaEnSuSitio(out centroPompa, out _);
            if (enSuSitio)
            {
                float angulo = Vector3.Angle(_cabeza.forward, centroPompa - _cabeza.position);
                _mirandoPompa = angulo < (_mirandoPompa ? Mathf.Max(anguloMirarPompa, anguloDejarPompa) : anguloMirarPompa);
            }
            else
            {
                _mirandoPompa = false;
            }

            float paso = duracionCambioPompa > 0f ? Time.unscaledDeltaTime / duracionCambioPompa : 1f;
            _pesoPompa = Mathf.MoveTowards(_pesoPompa, _mirandoPompa ? 1f : 0f, paso);
            if (_pesoPompa <= 0f)
                return;

            // Mientras se aleja, la pompa puede haberse ido ya: se usa su último centro en su sitio.
            if (enSuSitio)
                _centroPompa = centroPompa;

            Vector3 haciaPompa = _centroPompa - _cabeza.position;
            if (haciaPompa.sqrMagnitude < 0.0001f)
                return;

            Vector3 posicionPompa = _centroPompa + Quaternion.LookRotation(haciaPompa, Vector3.up) * offsetPompa;
            Quaternion orientacionPompa = Quaternion.LookRotation(posicionPompa - _cabeza.position, Vector3.up);
            Vector3 escalaPompa = _escalaNormal * (Mathf.Max(0.2f, haciaPompa.magnitude) / distancia);

            float t = Mathf.SmoothStep(0f, 1f, _pesoPompa);
            posicion = Vector3.Lerp(posicion, posicionPompa, t);
            orientacion = Quaternion.Slerp(orientacion, orientacionPompa, t);
            escala = Vector3.Lerp(escala, escalaPompa, t);
        }
    }
}
