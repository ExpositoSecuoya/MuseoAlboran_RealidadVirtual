using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace VR360
{
    /// <summary>
    /// Botón del panel pensado para pulsar con el dedo: se aclara al acercarse, se hunde y cambia
    /// de color al pulsar. Se activa en cuanto el dedo lo hunde, sin esperar a soltarlo. La lógica
    /// de cada botón se suscribe a OnPulsado.
    /// </summary>
    public class BotonPoke : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        [Tooltip("Imagen de fondo del botón, dentro del objeto visual.")]
        [SerializeField] private Image fondo;

        [Tooltip("Parte visible del botón, la que se hunde al pulsar. El área táctil se queda en su sitio.")]
        [SerializeField] private RectTransform visual;

        [Tooltip("Color en reposo.")]
        [SerializeField] private Color colorNormal = new Color(1f, 1f, 1f, 0.14f);

        [Tooltip("Color con el dedo cerca.")]
        [SerializeField] private Color colorHover = new Color(1f, 1f, 1f, 0.3f);

        [Tooltip("Color al pulsar.")]
        [SerializeField] private Color colorPulsado = new Color(0.45f, 0.75f, 1f, 1f);

        [Tooltip("Color de la opción elegida.")]
        [SerializeField] private Color colorResaltado = new Color(0.12f, 0.47f, 0.95f, 0.95f);

        [Tooltip("Color de la opción elegida con el dedo cerca.")]
        [SerializeField] private Color colorResaltadoHover = new Color(0.28f, 0.6f, 1f, 1f);

        public event Action OnPulsado;

        private LanguagePanel _panel;
        private bool _hover;
        private bool _pulsado;
        private bool _resaltado;

        public void Inicializar(LanguagePanel panel)
        {
            _panel = panel;
            AplicarAspecto();
        }

        /// <summary>Marca el botón como opción elegida.</summary>
        public void Resaltar(bool resaltado)
        {
            _resaltado = resaltado;
            AplicarAspecto();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hover = true;
            if (_panel != null)
                _panel.NotificarDedoEncima(this, true);
            AplicarAspecto();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hover = false;
            _pulsado = false;
            if (_panel != null)
                _panel.NotificarDedoEncima(this, false);
            AplicarAspecto();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_panel == null || !_panel.AceptaPulsaciones)
                return;

            _pulsado = true;
            AplicarAspecto();

            // Se activa al hundirse y no al soltar: con el dedo es fácil quedarse dentro del botón o
            // atravesarlo de más, y en los dos casos el clic de soltar no llega nunca.
            if (_panel.RegistrarPulsacion())
                OnPulsado?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pulsado = false;
            AplicarAspecto();
        }

        private void OnDisable()
        {
            _hover = false;
            _pulsado = false;
            if (_panel != null)
                _panel.NotificarDedoEncima(this, false);
            AplicarAspecto();
        }

        private void AplicarAspecto()
        {
            if (fondo == null)
                return;

            if (_pulsado)
                fondo.color = colorPulsado;
            else if (_resaltado)
                fondo.color = _hover ? colorResaltadoHover : colorResaltado;
            else
                fondo.color = _hover ? colorHover : colorNormal;

            if (visual != null && _panel != null)
                visual.localPosition = new Vector3(0f, 0f, _pulsado ? _panel.HundimientoLocal : 0f);
        }
    }
}
