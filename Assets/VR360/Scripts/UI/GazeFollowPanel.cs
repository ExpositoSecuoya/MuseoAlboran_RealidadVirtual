using System;
using UnityEngine;
using UnityEngine.XR;

namespace VR360
{
    /// <summary>
    /// Mantiene un menú quieto mientras esté a la vista y solo lo recoloca delante cuando la
    /// mirada se aleja lo bastante como para dejar de verlo. Lo usan el panel y el menú de pompas.
    /// </summary>
    public class GazeFollowPanel : MonoBehaviour
    {
        [Tooltip("Si está desmarcado, el menú se coloca delante al aparecer y se queda fijo en ese sitio aunque se mire a otro lado.")]
        [SerializeField] private bool seguirMirada = true;

        [Tooltip("Coloca el menú hacia el frente de la experiencia (el +Z del mundo, donde está la pantalla inicial del vídeo 360) en vez de hacia donde mire el usuario. La vista se recentra al ponerse las gafas, así que el frente queda delante.")]
        [SerializeField] private bool colocarEnElFrente = false;

        [Tooltip("Distancia en metros del panel a la cabeza. Debe quedar al alcance del dedo con el brazo algo doblado: más de unos 0,6 m obliga a estirarse. Si se cambia, escalar el panel en proporción para que se vea igual de grande.")]
        [SerializeField, Min(0.1f)] private float distancia = 0.5f;

        [Tooltip("Desplazamiento vertical en metros respecto a los ojos.")]
        [SerializeField] private float alturaOffset = -0.15f;

        [Tooltip("Ángulo en grados entre cabeza y panel a partir del cual el panel se considera fuera de la vista.")]
        [SerializeField, Range(1f, 180f)] private float anguloSalidaVision = 40f;

        [Tooltip("Tiempo en segundos fuera de la vista antes de que el panel se mueva.")]
        [SerializeField, Min(0f)] private float retardoRecolocacion = 0.4f;

        [Tooltip("Duración en segundos del movimiento suave del panel hasta delante.")]
        [SerializeField, Min(0f)] private float duracionRecolocacion = 0.5f;

        private SceneManager _sm;
        private Func<bool> _dedoCerca;
        private float _tiempoFuera;
        private bool _moviendo;
        private float _tiempoMovimiento;
        private Vector3 _origen;
        private Vector3 _destino;
        private bool _esperandoSeguimiento;

        /// <summary>True mientras el panel va a moverse o se está moviendo; los botones no deben aceptar pulsaciones. Un menú fijo nunca se bloquea.</summary>
        public bool Bloqueado => seguirMirada && (_moviendo || _tiempoFuera > 0f);

        /// <param name="dedoCerca">Devuelve true mientras el usuario tenga el dedo sobre el menú; entonces no se mueve.</param>
        public void Inicializar(SceneManager sceneManager, Func<bool> dedoCerca)
        {
            _sm = sceneManager;
            _dedoCerca = dedoCerca;
        }

        /// <summary>Coloca el panel delante de la cabeza al instante, sin animación.</summary>
        public void ColocarDelante()
        {
            _moviendo = false;
            _tiempoFuera = 0f;
            transform.position = CalcularDestino();
            OrientarHaciaCabeza();

            // Al arrancar, la pose de la cabeza aún puede no ser real: se repite en cuanto haya seguimiento.
            _esperandoSeguimiento = !CabezaConSeguimiento();
        }

        private void LateUpdate()
        {
            if (_sm == null)
                return;

            if (_esperandoSeguimiento && CabezaConSeguimiento())
            {
                ColocarDelante();
                return;
            }

            // Fijo: se queda donde se colocó al aparecer, sin moverse ni girarse.
            if (!seguirMirada)
                return;

            if (_moviendo)
                AvanzarMovimiento();
            else
                EvaluarUmbral();

            OrientarHaciaCabeza();
        }

        private static bool CabezaConSeguimiento()
        {
            InputDevice cabeza = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            return cabeza.isValid && cabeza.TryGetFeatureValue(CommonUsages.isTracked, out bool rastreada) && rastreada;
        }

        private void EvaluarUmbral()
        {
            Transform cabeza = _sm.cabeza;
            float angulo = Vector3.Angle(cabeza.forward, transform.position - cabeza.position);

            // Histéresis: al volver por debajo del umbral, el contador vuelve a 0. Con un dedo sobre un
            // botón tampoco cuenta como fuera de la vista: al acercarse a un botón del borde, el centro
            // del panel puede quedar más allá del umbral y el panel no debe bloquearse ni escaparse.
            if (angulo <= anguloSalidaVision || (_dedoCerca != null && _dedoCerca()))
            {
                _tiempoFuera = 0f;
                return;
            }

            _tiempoFuera += Time.unscaledDeltaTime;
            if (_tiempoFuera > retardoRecolocacion)
            {
                _moviendo = true;
                _tiempoMovimiento = 0f;
                _origen = transform.position;
                _destino = CalcularDestino();
            }
        }

        private void AvanzarMovimiento()
        {
            _tiempoMovimiento += Time.unscaledDeltaTime;
            float progreso = duracionRecolocacion > 0f ? Mathf.Clamp01(_tiempoMovimiento / duracionRecolocacion) : 1f;
            transform.position = Vector3.Lerp(_origen, _destino, Mathf.SmoothStep(0f, 1f, progreso));

            if (progreso >= 1f)
            {
                _moviendo = false;
                _tiempoFuera = 0f;
            }
        }

        private Vector3 CalcularDestino()
        {
            Transform cabeza = _sm.cabeza;

            // Solo la componente horizontal, para que el panel no se meta en el suelo.
            Vector3 delante = colocarEnElFrente ? Vector3.forward : Vector3.ProjectOnPlane(cabeza.forward, Vector3.up);
            if (delante.sqrMagnitude < 0.0001f)
                delante = Vector3.ProjectOnPlane(cabeza.forward.y < 0f ? cabeza.up : -cabeza.up, Vector3.up);

            Vector3 destino = cabeza.position + delante.normalized * distancia;
            destino.y = cabeza.position.y + alturaOffset;
            return destino;
        }

        private void OrientarHaciaCabeza()
        {
            // Solo yaw: el canvas se ve de frente mirando hacia su eje +Z.
            Vector3 direccion = Vector3.ProjectOnPlane(transform.position - _sm.cabeza.position, Vector3.up);
            if (direccion.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(direccion, Vector3.up);
        }
    }
}
