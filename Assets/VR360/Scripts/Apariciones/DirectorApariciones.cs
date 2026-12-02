using System.IO;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Hace aparecer y desaparecer las <see cref="Aparicion"/> hijas siguiendo el reloj del vídeo 360.
    /// Este objeto marca dónde están los ojos del usuario: las apariciones se colocan a su alrededor y,
    /// al empezar el vídeo, se lleva a la cabeza del usuario para que queden en su sitio respecto al 360.
    /// </summary>
    public class DirectorApariciones : MonoBehaviour
    {
        private static readonly int IdCentroUsuario = Shader.PropertyToID("_VR360_CentroUsuario");

        [Tooltip("Al empezar el vídeo, lleva este objeto a la cabeza del usuario (solo la posición; el 360 no gira).")]
        [SerializeField] private bool anclarALaCabeza = true;

        [Tooltip("Solo para el Editor: vídeo 360 con el que colocar las apariciones, por ejemplo el original que ya las lleva dibujadas. Ruta dentro de StreamingAssets o completa; vacío = el de la experiencia.")]
        [SerializeField] private string videoReferencia;

        private SceneManager _sm;
        // Sin serializar: si no, al recompilar en el Editor se queda como lista vacía y no se buscan las apariciones.
        [System.NonSerialized] private Aparicion[] _apariciones;

        public Aparicion[] Apariciones => _apariciones ?? GetComponentsInChildren<Aparicion>(true);

        /// <summary>Archivo del vídeo 360 que usa la herramienta del Editor para la vista previa.</summary>
        public string RutaVideoReferencia(SceneManager sceneManager)
        {
            if (!string.IsNullOrWhiteSpace(videoReferencia))
                return Path.IsPathRooted(videoReferencia) ? videoReferencia : Path.Combine(Application.streamingAssetsPath, videoReferencia);
            return sceneManager != null && sceneManager.idiomas != null ? sceneManager.idiomas.ResolverUrlVideo() : null;
        }

        /// <summary>
        /// Pasa a los shaders dónde están los ojos del usuario: desde ahí se mira lo que se dibuja en el
        /// infinito (la mira de las infografías), para que quede pegado al 360. Lo usa también el Editor.
        /// </summary>
        public void PublicarCentroUsuario()
        {
            Shader.SetGlobalVector(IdCentroUsuario, transform.position);
        }

        private void OnValidate()
        {
            PublicarCentroUsuario();
        }

        private void Start()
        {
            PublicarCentroUsuario();
            _sm = SceneManager.Instancia != null ? SceneManager.Instancia : FindFirstObjectByType<SceneManager>();
            _apariciones = GetComponentsInChildren<Aparicion>(true);
            foreach (Aparicion aparicion in _apariciones)
                aparicion.Inicializar();

            if (_sm == null)
            {
                Debug.LogWarning("[VR360] DirectorApariciones no encuentra el SceneManager; las apariciones no se mostrarán.", this);
                return;
            }

            _sm.OnEstadoCambiado += AlCambiarEstado;
            _sm.OnExperienciaReseteada += OcultarTodo;
        }

        private void OnDestroy()
        {
            if (_sm == null)
                return;

            _sm.OnEstadoCambiado -= AlCambiarEstado;
            _sm.OnExperienciaReseteada -= OcultarTodo;
        }

        private void LateUpdate()
        {
            if (_sm == null || _sm.videoController == null)
                return;

            VideoController video = _sm.videoController;
            bool activo = _sm.EstadoActual == Estado.Reproduciendo;
            bool reproduciendo = activo && video.EstaReproduciendo;
            double tiempo = video.TiempoActual;
            PublicarCentroUsuario();

            // Las desactivadas en la jerarquía no cuentan: así se pueden comparar dos versiones de una
            // misma aparición activando una u otra.
            foreach (Aparicion aparicion in _apariciones)
                if (aparicion.isActiveAndEnabled)
                    aparicion.Actualizar(tiempo, activo, reproduciendo, _sm.cabeza);
        }

        private void AlCambiarEstado(Estado anterior, Estado nuevo)
        {
            if (nuevo == Estado.Reproduciendo && anclarALaCabeza && _sm.cabeza != null)
                transform.position = _sm.cabeza.position;
        }

        private void OcultarTodo()
        {
            foreach (Aparicion aparicion in _apariciones)
                aparicion.OcultarYa();
        }
    }
}
