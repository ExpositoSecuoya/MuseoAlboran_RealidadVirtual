using TMPro;
using UnityEngine;

namespace VR360
{
    /// <summary>Muestra estado, tiempo de ausencia y desfase vídeo-audio cuando modoDebug está activo.</summary>
    public class DebugOverlay : MonoBehaviour
    {
        // Colocación fija: es una ayuda de desarrollo, no forma parte de la experiencia.
        private const float Distancia = 1.5f;
        private static readonly Vector3 Angulos = new Vector3(-20f, -20f, 0f);

        [Tooltip("Texto donde se escribe la información.")]
        [SerializeField] private TMP_Text texto;

        private SceneManager _sm;
        private int _framesVentana;
        private float _tiempoVentana;
        private float _peorFrameVentana;
        private float _fps;
        private float _peorFrame;

        public void Inicializar(SceneManager sceneManager)
        {
            _sm = sceneManager;
        }

        private void LateUpdate()
        {
            if (_sm == null)
                return;

            Quaternion rotacion = _sm.cabeza.rotation * Quaternion.Euler(Angulos);
            transform.SetPositionAndRotation(_sm.cabeza.position + rotacion * Vector3.forward * Distancia, rotacion);

            MedirRendimiento();

            VideoController video = _sm.videoController;
            string idioma = _sm.IdiomaActual != null ? _sm.IdiomaActual.codigo : "-";
            texto.text =
                $"Estado: {_sm.EstadoActual}\n" +
                $"Idioma: {idioma}  Subtítulos: {_sm.SubtitulosActivos}\n" +
                $"Tiempo: {video.TiempoActual:F2} s  Desfase: {video.DesfaseActual * 1000d:F0} ms\n" +
                $"FPS: {_fps:F0}  Peor frame: {_peorFrame * 1000f:F0} ms\n" +
                $"Frames perdidos: {video.FramesPerdidos}  Saltos: {video.SaltosForzados}\n" +
                $"Ausencia: {_sm.SegundosAusencia:F1} s";
        }

        /// <summary>Resume cada segundo los FPS y el frame más lento, que es donde se notan los tirones.</summary>
        private void MedirRendimiento()
        {
            float delta = Time.unscaledDeltaTime;
            _framesVentana++;
            _tiempoVentana += delta;
            _peorFrameVentana = Mathf.Max(_peorFrameVentana, delta);

            if (_tiempoVentana < 1f)
                return;

            _fps = _framesVentana / _tiempoVentana;
            _peorFrame = _peorFrameVentana;
            _framesVentana = 0;
            _tiempoVentana = 0f;
            _peorFrameVentana = 0f;
        }
    }
}
