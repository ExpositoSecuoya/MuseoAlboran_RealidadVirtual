using System;
using UnityEngine;
using UnityEngine.XR;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace VR360
{
    /// <summary>
    /// Detecta si las gafas están puestas combinando el sensor de proximidad, el ciclo de vida
    /// de la app y, en el Editor, una tecla de simulación.
    /// </summary>
    public class HeadsetPresenceMonitor : MonoBehaviour
    {
        public bool GafasPuestas { get; private set; } = true;

        /// <summary>True mientras la app está suspendida; ya no habrá frames para fundidos.</summary>
        public bool AppPausada { get; private set; }

        public event Action OnGafasQuitadas;
        public event Action OnGafasPuestas;

        private SceneManager _sm;
        private float _tiempoSinPresencia;

#if UNITY_EDITOR
        private bool _simulacionPuestas = true;
        private Key _teclaSimulacion = Key.None;
#else
        private bool _appConFoco = true;
#endif

        public void Inicializar(SceneManager sceneManager)
        {
            _sm = sceneManager;

#if UNITY_EDITOR
            if (!Enum.TryParse(_sm.teclaSimularGafas.ToString(), out _teclaSimulacion))
                Debug.LogWarning($"[VR360] La tecla {_sm.teclaSimularGafas} no tiene equivalente en el Input System.", this);
#endif
        }

#if UNITY_EDITOR
        /// <summary>Alterna gafas puestas y quitadas sin dispositivo. Solo existe en el Editor.</summary>
        public void AlternarSimulacion()
        {
            _simulacionPuestas = !_simulacionPuestas;
        }
#endif

        private void Update()
        {
            if (_sm == null)
                return;

#if UNITY_EDITOR
            Keyboard teclado = Keyboard.current;
            if (!_sm.modoKiosco && teclado != null && _teclaSimulacion != Key.None &&
                teclado[_teclaSimulacion].wasPressedThisFrame)
            {
                AlternarSimulacion();
            }
#endif

            if (HayPresencia())
            {
                _tiempoSinPresencia = 0f;
                if (!GafasPuestas)
                {
                    GafasPuestas = true;
                    OnGafasPuestas?.Invoke();
                }

                return;
            }

            if (!GafasPuestas)
                return;

            // Debounce: un cambio a "quitadas" solo se confirma pasado un tiempo sin presencia.
            _tiempoSinPresencia += Time.unscaledDeltaTime;
            if (_tiempoSinPresencia >= _sm.segundosConfirmarRetirada)
                ConfirmarRetirada();
        }

#if !UNITY_EDITOR
        private void OnApplicationPause(bool pausada)
        {
            AppPausada = pausada;

            // Al suspenderse la app no habrá más frames para el debounce: se confirma ya.
            if (pausada && _sm != null && GafasPuestas)
                ConfirmarRetirada();
        }

        private void OnApplicationFocus(bool conFoco)
        {
            _appConFoco = conFoco;
        }
#endif

        private void ConfirmarRetirada()
        {
            GafasPuestas = false;
            _tiempoSinPresencia = 0f;
            OnGafasQuitadas?.Invoke();
        }

        private bool HayPresencia()
        {
#if UNITY_EDITOR
            return _simulacionPuestas;
#else
            if (AppPausada || !_appConFoco)
                return false;

            // Sin sensor disponible la detección depende solo de la pausa y el foco de la app.
            InputDevice cabeza = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            return !cabeza.isValid ||
                   !cabeza.TryGetFeatureValue(CommonUsages.userPresence, out bool presente) ||
                   presente;
#endif
        }
    }
}
