using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace VR360
{
    /// <summary>
    /// Pasa de la realidad mixta al mundo del vídeo 360. En la elección de idioma la esfera del mundo
    /// es transparente y el passthrough deja ver la sala real; al elegir, el vídeo se abre desde la
    /// pompa elegida y se extiende alrededor hasta cubrirlo todo, y entonces se apaga el passthrough
    /// para ahorrar batería y GPU. El SceneManager decide cuándo; aquí solo se ejecuta.
    /// </summary>
    public class TransicionRealidad : MonoBehaviour
    {
        private static readonly int IdRevelado = Shader.PropertyToID("_Revelado");
        private static readonly int IdOrigen = Shader.PropertyToID("_Origen");

        [Tooltip("Esfera con el material MundoVR, donde se ve el vídeo 360.")]
        [SerializeField] private MeshRenderer esferaMundo;

        [Tooltip("ARCameraManager de la cámara del rig: encendido, el passthrough está activo.")]
        [SerializeField] private ARCameraManager camaraAR;

        [Tooltip("Duración en segundos de la transición de la realidad mixta al vídeo.")]
        [SerializeField, Min(0.1f)] private float duracion = 2f;

        [Tooltip("Forma del avance: por encima de 1, el vídeo se abre despacio al principio (delante del usuario, donde se ve) y más rápido al final (a su espalda).")]
        [SerializeField, Range(1f, 3f)] private float curvaApertura = 1.6f;

        private MaterialPropertyBlock _bloque;
        private bool _animando;
        private float _progreso;

        /// <summary>True mientras se ve la sala real, también durante la transición.</summary>
        public bool EnRealidadMixta { get; private set; }

        /// <summary>Realidad mixta al instante: se ve la sala real y la esfera del mundo no se dibuja.</summary>
        public void PonerRealidadMixta()
        {
            EnRealidadMixta = true;
            _animando = false;
            AplicarRevelado(0f);
            esferaMundo.enabled = false;
            ActivarPassthrough(true);
        }

        /// <summary>Vídeo al instante, sin transición ni passthrough.</summary>
        public void PonerVirtual()
        {
            EnRealidadMixta = false;
            _animando = false;
            esferaMundo.enabled = true;
            AplicarRevelado(1f);
            ActivarPassthrough(false);
        }

        /// <summary>
        /// Empieza la transición al vídeo, que se abre desde <paramref name="direccionOrigen"/> (la
        /// dirección desde la cabeza hacia la pompa elegida). Si ya se está en el vídeo, no hace nada.
        /// </summary>
        public void PasarAVirtual(Vector3 direccionOrigen)
        {
            if (!EnRealidadMixta)
            {
                PonerVirtual();
                return;
            }

            Bloque().SetVector(IdOrigen, direccionOrigen.sqrMagnitude > 0.0001f ? direccionOrigen.normalized : Vector3.forward);
            _animando = true;
            _progreso = 0f;
            esferaMundo.enabled = true;
            AplicarRevelado(0f);
        }

        private void Update()
        {
            if (!_animando)
                return;

            _progreso = Mathf.Clamp01(_progreso + Time.unscaledDeltaTime / duracion);
            AplicarRevelado(Mathf.Pow(Mathf.SmoothStep(0f, 1f, _progreso), curvaApertura));

            if (_progreso >= 1f)
            {
                _animando = false;
                EnRealidadMixta = false;
                ActivarPassthrough(false);
            }
        }

        private void AplicarRevelado(float revelado)
        {
            MaterialPropertyBlock bloque = Bloque();
            bloque.SetFloat(IdRevelado, revelado);
            esferaMundo.SetPropertyBlock(bloque);
        }

        private MaterialPropertyBlock Bloque()
        {
            return _bloque ??= new MaterialPropertyBlock();
        }

        private void ActivarPassthrough(bool activo)
        {
            if (camaraAR != null)
                camaraAR.enabled = activo;
        }
    }
}
