using UnityEngine;

namespace VR360
{
    /// <summary>Quad negro delante de la cámara para los fundidos de escena.</summary>
    public class Fader : MonoBehaviour
    {
        // Distancia a la cámara, por delante de todo lo demás y más allá del plano cercano.
        private const float Distancia = 0.1f;

        [Tooltip("Quad negro con material transparente.")]
        [SerializeField] private Renderer quad;

        private SceneManager _sm;
        private Material _material;
        private float _opacidad;
        private float _objetivo;
        private float _duracionANegro;

        /// <summary>True cuando la vista está completamente en negro.</summary>
        public bool EnNegro => _opacidad >= 1f;

        public void Inicializar(SceneManager sceneManager)
        {
            _sm = sceneManager;
            _material = quad.material;
            AplicarOpacidad(0f);
        }

        /// <summary>Pone la vista en negro y la va descubriendo.</summary>
        public void FundirDesdeNegro()
        {
            _objetivo = 0f;
            AplicarOpacidad(1f);
        }

        /// <summary>Va cubriendo la vista hasta dejarla en negro en <paramref name="duracion"/> segundos.</summary>
        public void FundirANegro(float duracion)
        {
            _objetivo = 1f;
            _duracionANegro = duracion;
            if (duracion <= 0f)
                AplicarOpacidad(1f);
        }

        private void OnDestroy()
        {
            if (_material != null)
                Destroy(_material);
        }

        private void LateUpdate()
        {
            if (_sm == null || (_opacidad <= 0f && _objetivo <= 0f))
                return;

            Transform cabeza = _sm.cabeza;
            transform.SetPositionAndRotation(cabeza.position + cabeza.forward * Distancia, cabeza.rotation);

            if (Mathf.Approximately(_opacidad, _objetivo))
                return;

            float duracion = _objetivo > _opacidad ? _duracionANegro : _sm.duracionFundidoEscena;
            AplicarOpacidad(duracion > 0f ? Mathf.MoveTowards(_opacidad, _objetivo, Time.unscaledDeltaTime / duracion) : _objetivo);
        }

        private void AplicarOpacidad(float opacidad)
        {
            _opacidad = opacidad;
            quad.enabled = opacidad > 0f;
            _material.color = new Color(0f, 0f, 0f, opacidad);
        }
    }
}
