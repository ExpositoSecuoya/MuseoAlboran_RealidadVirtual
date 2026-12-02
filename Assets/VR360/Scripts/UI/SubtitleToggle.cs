using UnityEngine;
using UnityEngine.UI;

namespace VR360
{
    /// <summary>Botón con el icono CC que alterna los subtítulos en cada toque.</summary>
    public class SubtitleToggle : MonoBehaviour
    {
        [Tooltip("Comportamiento de pulsación del botón.")]
        [SerializeField] private BotonPoke boton;

        [Tooltip("Icono CC.")]
        [SerializeField] private Image icono;

        [Tooltip("Color del icono con los subtítulos encendidos.")]
        [SerializeField] private Color iconoEncendido = Color.white;

        [Tooltip("Color del icono con los subtítulos apagados.")]
        [SerializeField] private Color iconoApagado = new Color(1f, 1f, 1f, 0.4f);

        private SceneManager _sm;

        public void Inicializar(SceneManager sceneManager, LanguagePanel panel)
        {
            _sm = sceneManager;
            gameObject.SetActive(_sm.subtitulosIncluidosEnBuild && _sm.permitirEleccionUsuario);

            boton.Inicializar(panel);
            boton.OnPulsado += () => _sm.EstablecerSubtitulos(!_sm.SubtitulosActivos);
            _sm.OnSubtitulosCambiados += Actualizar;
            Actualizar(_sm.SubtitulosActivos);
        }

        private void OnDestroy()
        {
            if (_sm != null)
                _sm.OnSubtitulosCambiados -= Actualizar;
        }

        private void Actualizar(bool activos)
        {
            boton.Resaltar(activos);
            icono.color = activos ? iconoEncendido : iconoApagado;
        }
    }
}
