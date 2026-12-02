using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Anillo de flechas alrededor del usuario, a la altura de la cintura, que señala hacia el menú.
    /// Se coloca al aparecer el menú donde está el usuario, con las puntas de las flechas hacia las pompas,
    /// y se queda fijo (o le sigue, si se marca «Seguir al usuario»). Aparece cuando el usuario mira hacia
    /// otro lado y se desvanece cuando ya tiene el menú a la vista.
    /// El modelo debe ser un anillo centrado en su eje vertical y con las puntas de las flechas hacia su eje Z;
    /// el script lo escala al radio elegido y lo baja para que el anillo quede a la altura de este objeto.
    /// </summary>
    public class FlechasGuia : MonoBehaviour
    {
        private static readonly int IdOpacidad = Shader.PropertyToID("_Opacity");

        [Tooltip("Modelo del anillo de flechas, hijo de este objeto.")]
        [SerializeField] private Transform modelo;

        [Tooltip("Radio del anillo en metros (el modelo original mide 2,27 m).")]
        [SerializeField, Min(0.1f)] private float radio = 1f;

        [Tooltip("Renderers del modelo para el fundido. Si se deja vacío se usan todos los del modelo.")]
        [SerializeField] private Renderer[] renderers;

        [Header("Colocación")]
        [Tooltip("Desmarcado, el anillo se queda fijo donde estaba el usuario al aparecer el menú. Marcado, le acompaña cuando se mueve.")]
        [SerializeField] private bool seguirUsuario = false;

        [Tooltip("Metros por debajo de los ojos a los que va el anillo. Unos 0,6 m queda a la altura de la cintura de pie.")]
        [SerializeField] private float alturaBajoCabeza = 0.6f;

        [Tooltip("Solo si sigue al usuario: rapidez con la que el anillo sigue la altura de la cabeza; más bajo, más suave.")]
        [SerializeField, Min(0.1f)] private float suavizadoAltura = 3f;

        [Tooltip("Solo si sigue al usuario: rapidez con la que el anillo gira para seguir apuntando al menú; más bajo, más suave.")]
        [SerializeField, Min(0.1f)] private float suavizadoGiro = 6f;

        [Header("Cuándo")]
        [Tooltip("Ángulo en grados entre la mirada y el menú a partir del cual aparecen las flechas.")]
        [SerializeField, Range(5f, 180f)] private float anguloActivar = 35f;

        [Tooltip("Ángulo en grados por debajo del cual se desvanecen, porque el menú ya está a la vista.")]
        [SerializeField, Range(0f, 180f)] private float anguloDesactivar = 20f;

        [Tooltip("Segundos tras aparecer el menú antes de que puedan aparecer las flechas, por si ya se está mirando.")]
        [SerializeField, Min(0f)] private float esperaInicial = 1f;

        [Tooltip("Duración en segundos de la aparición y desaparición.")]
        [SerializeField, Min(0.01f)] private float duracionFundido = 0.5f;

        [Tooltip("Opacidad de las flechas cuando están del todo visibles.")]
        [SerializeField, Range(0f, 1f)] private float opacidadMaxima = 1f;

        private MaterialPropertyBlock _bloque;
        private Transform _cabeza;
        private Transform _objetivo;
        private bool _encendido;
        private bool _visible;
        private bool _colocado;
        private float _opacidad;
        private float _tiempoEncendido;
        private float _altura;
        private Vector3 _posicionPadre;
        private Quaternion _giroPadre;

        /// <param name="cabeza">Cámara del usuario.</param>
        /// <param name="objetivo">Centro de la zona a la que tienen que señalar las flechas.</param>
        public void Inicializar(Transform cabeza, Transform objetivo)
        {
            _cabeza = cabeza;
            _objetivo = objetivo;
            _bloque = new MaterialPropertyBlock();
            if ((renderers == null || renderers.Length == 0) && modelo != null)
                renderers = modelo.GetComponentsInChildren<Renderer>(true);

            AjustarModelo();
            _opacidad = 0f;
            AplicarOpacidad();
        }

        /// <summary>Escala el modelo al radio elegido y lo centra en este objeto, con el anillo a su altura.</summary>
        public void AjustarModelo()
        {
            if (modelo == null)
                return;

            MeshFilter filtro = modelo.GetComponentInChildren<MeshFilter>();
            if (filtro == null || filtro.sharedMesh == null)
                return;

            Bounds limites = filtro.sharedMesh.bounds;
            float escala = radio / Mathf.Max(limites.extents.x, 0.001f);
            Vector3 posicion = new Vector3(0f, -limites.center.y * escala, 0f);

            // Solo se toca si cambia, para no marcar la escena o el prefab como modificados sin motivo.
            if (modelo.localRotation != Quaternion.identity)
                modelo.localRotation = Quaternion.identity;
            if ((modelo.localScale - Vector3.one * escala).sqrMagnitude > 1e-10f)
                modelo.localScale = Vector3.one * escala;
            if ((modelo.localPosition - posicion).sqrMagnitude > 1e-10f)
                modelo.localPosition = posicion;
        }

        private void OnValidate()
        {
            AjustarModelo();
        }

        /// <summary>Coloca el anillo donde está el usuario y empieza a vigilar la mirada. Lo llama el menú al aparecer, ya colocado.</summary>
        public void Encender()
        {
            _encendido = true;
            _visible = false;
            _colocado = false;
            _tiempoEncendido = 0f;
            _opacidad = 0f;
            AplicarOpacidad();
            if (!seguirUsuario)
                Anclar();
        }

        /// <summary>Desvanece las flechas. Lo llama el menú al ocultarse.</summary>
        public void Apagar()
        {
            _encendido = false;
        }

        /// <summary>Avanza el indicador. En juego lo llama LateUpdate; en el Editor sirve para vistas previas.</summary>
        public void Paso(float dt)
        {
            if (_cabeza == null || _objetivo == null)
                return;

            _tiempoEncendido += dt;
            Vector3 cabeza = _cabeza.position;
            Vector3 haciaMenu = _objetivo.position - cabeza;
            float angulo = Vector3.Angle(_cabeza.forward, haciaMenu);

            // Histéresis: aparece por encima de un ángulo y se va por debajo de otro más pequeño.
            if (!_encendido || _tiempoEncendido < esperaInicial)
                _visible = false;
            else if (angulo >= anguloActivar)
                _visible = true;
            else if (angulo <= anguloDesactivar)
                _visible = false;

            _opacidad = Mathf.MoveTowards(_opacidad, _visible ? opacidadMaxima : 0f, dt / duracionFundido);
            AplicarOpacidad();

            if (!seguirUsuario)
            {
                // Fijo. Solo se vuelve a colocar si el menú se ha recolocado (cuando llega el seguimiento
                // de la cabeza al arrancar), para que el anillo siga rodeando al usuario y apuntando a las pompas.
                if (!_colocado || MenuRecolocado())
                    Anclar();
                return;
            }

            if (_opacidad <= 0f)
            {
                // Oculto: al volver a aparecer se coloca de golpe, sin venir desde donde estaba.
                _colocado = false;
                return;
            }

            float alturaObjetivo = cabeza.y - alturaBajoCabeza;
            Vector3 horizontal = Vector3.ProjectOnPlane(haciaMenu, Vector3.up);
            Quaternion giroObjetivo = horizontal.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(horizontal, Vector3.up) : transform.rotation;

            if (!_colocado)
            {
                _altura = alturaObjetivo;
                transform.rotation = giroObjetivo;
                _colocado = true;
            }
            else
            {
                _altura = Mathf.Lerp(_altura, alturaObjetivo, 1f - Mathf.Exp(-suavizadoAltura * dt));
                transform.rotation = Quaternion.Slerp(transform.rotation, giroObjetivo, 1f - Mathf.Exp(-suavizadoGiro * dt));
            }

            transform.position = new Vector3(cabeza.x, _altura, cabeza.z);
        }

        private void LateUpdate()
        {
            Paso(Time.unscaledDeltaTime);
        }

        /// <summary>Pone el anillo alrededor del usuario, a la altura de la cintura y con las puntas hacia las pompas.</summary>
        private void Anclar()
        {
            if (_cabeza == null || _objetivo == null)
                return;

            Vector3 cabeza = _cabeza.position;
            Vector3 horizontal = Vector3.ProjectOnPlane(_objetivo.position - cabeza, Vector3.up);
            Quaternion giro = horizontal.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(horizontal, Vector3.up) : transform.rotation;
            transform.SetPositionAndRotation(new Vector3(cabeza.x, cabeza.y - alturaBajoCabeza, cabeza.z), giro);
            _colocado = true;

            if (transform.parent != null)
            {
                _posicionPadre = transform.parent.position;
                _giroPadre = transform.parent.rotation;
            }
        }

        private bool MenuRecolocado()
        {
            Transform padre = transform.parent;
            return padre != null && ((padre.position - _posicionPadre).sqrMagnitude > 1e-6f || Quaternion.Angle(padre.rotation, _giroPadre) > 0.1f);
        }

        private void AplicarOpacidad()
        {
            if (_bloque == null)
                return;

            bool visible = _opacidad > 0.001f;
            foreach (Renderer render in renderers)
            {
                if (render == null)
                    continue;

                render.enabled = visible;
                render.GetPropertyBlock(_bloque);
                _bloque.SetFloat(IdOpacidad, _opacidad);
                render.SetPropertyBlock(_bloque);
            }
        }
    }
}
