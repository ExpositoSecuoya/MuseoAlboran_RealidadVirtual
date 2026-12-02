using TMPro;
using UnityEngine;

namespace VR360
{
    /// <summary>Botón de un idioma, generado en runtime a partir de la base de datos.</summary>
    public class LanguageButton : MonoBehaviour
    {
        [Tooltip("Comportamiento de pulsación del botón.")]
        [SerializeField] private BotonPoke boton;

        [Tooltip("Texto con el nombre nativo del idioma.")]
        [SerializeField] private TMP_Text etiqueta;

        public LanguageEntry Entrada { get; private set; }

        public void Configurar(LanguageEntry entrada, LanguagePanel panel, SceneManager sceneManager)
        {
            Entrada = entrada;
            name = "Idioma_" + entrada.codigo;

            TMP_FontAsset fuente = sceneManager.idiomas.FuentePara(entrada);
            if (fuente != null)
                etiqueta.font = fuente;
            etiqueta.isRightToLeftText = entrada.derechaAIzquierda;
            etiqueta.text = entrada.derechaAIzquierda ? ArabicShaper.Preparar(entrada.nombreNativo) : entrada.nombreNativo;

            boton.Inicializar(panel);
            boton.OnPulsado += () => sceneManager.SeleccionarIdioma(entrada.codigo);
        }

        public void Resaltar(bool resaltado)
        {
            boton.Resaltar(resaltado);
        }
    }
}
