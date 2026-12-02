using UnityEngine;

namespace VR360
{
    /// <summary>Estilo de los subtítulos, editable para ajustarlo en el dispositivo sin tocar código.</summary>
    [CreateAssetMenu(fileName = "SubtitleStyle", menuName = "VR360/Subtitle Style")]
    public class SubtitleStyle : ScriptableObject
    {
        [Header("Posición")]
        [Tooltip("Distancia en metros de los subtítulos a la cabeza.")]
        [Min(0.1f)] public float distancia = 2f;

        [Tooltip("Grados por debajo de la línea de la mirada.")]
        [Range(0f, 45f)] public float anguloBajoMirada = 15f;

        [Tooltip("Rapidez con la que la rotación alcanza a la cabeza, por segundo. Valores bajos dan más retraso.")]
        [Min(0.1f)] public float factorSeguimiento = 5f;

        [Header("Bajo la pompa de la presentadora")]
        [Tooltip("Al mirar a la pompa de la presentadora, los subtítulos se colocan justo debajo de ella. Al dejar de mirarla vuelven a seguir a la cabeza.")]
        public bool debajoDeLaPompa = true;

        [Tooltip("Grados entre la mirada y el centro de la pompa por debajo de los cuales se considera que se la está mirando.")]
        [Range(1f, 60f)] public float anguloMirarPompa = 20f;

        [Tooltip("Grados a partir de los cuales se deja de considerar que se la mira. Mayor que el anterior, para que no salten al bajar la vista a leer.")]
        [Range(1f, 90f)] public float anguloDejarPompa = 32f;

        [Tooltip("Metros entre el borde inferior de la pompa y la caja de los subtítulos.")]
        [Min(0f)] public float separacionPompa = 0.04f;

        [Tooltip("Segundos que tardan en pasar de seguir a la cabeza a ponerse bajo la pompa, y al revés.")]
        [Min(0f)] public float duracionCambioPompa = 0.4f;

        [Header("Texto")]
        [Tooltip("Tamaño de fuente en unidades de canvas (1 unidad = 1 mm). 56 da una altura de mayúscula de unos 4 cm.")]
        [Min(1f)] public float tamanoFuente = 56f;

        [Tooltip("Ancho máximo del texto en milímetros antes de pasar a la línea siguiente.")]
        [Min(100f)] public float anchoMaximoTexto = 1200f;

        [Tooltip("Color del texto.")]
        public Color colorTexto = Color.white;

        [Tooltip("Color del contorno fino del texto.")]
        public Color colorContorno = new Color(0f, 0f, 0f, 0.9f);

        [Tooltip("Grosor del contorno del texto, de 0 a 1.")]
        [Range(0f, 1f)] public float grosorContorno = 0.12f;

        [Tooltip("Engrosa la letra para acercarla a un peso medio, de 0 a 1.")]
        [Range(0f, 1f)] public float engrosamiento = 0.05f;

        [Header("Caja de fondo")]
        [Tooltip("Color de la caja de fondo; la opacidad se ajusta en el campo siguiente.")]
        public Color colorFondo = Color.black;

        [Tooltip("Opacidad de la caja de fondo.")]
        [Range(0f, 1f)] public float opacidadFondo = 0.6f;

        [Tooltip("Margen horizontal de la caja en milímetros.")]
        [Min(0f)] public float margenHorizontal = 15f;

        [Tooltip("Margen vertical de la caja en milímetros.")]
        [Min(0f)] public float margenVertical = 8f;

        [Header("Fundidos")]
        [Tooltip("Duración en segundos de la aparición y desaparición de cada subtítulo.")]
        [Min(0f)] public float duracionFundido = 0.15f;
    }
}
