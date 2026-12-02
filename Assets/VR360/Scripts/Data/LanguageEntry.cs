using System;
using TMPro;
using UnityEngine;

namespace VR360
{
    /// <summary>Audio, subtítulos y tipografía de un idioma.</summary>
    [Serializable]
    public class LanguageEntry
    {
        [Tooltip("Código corto del idioma, por ejemplo es, en o zh.")]
        public string codigo;

        [Tooltip("Nombre del idioma en su propia lengua, tal como aparece en el botón.")]
        public string nombreNativo;

        [Tooltip("Pista de audio de este idioma. Debe durar exactamente lo mismo que el vídeo.")]
        public AudioClip audio;

        [Tooltip("Fichero .srt con los subtítulos de este idioma.")]
        public TextAsset subtitulos;

        [Tooltip("Bandera que se muestra en el menú de pompas.")]
        public Texture2D bandera;

        [Tooltip("Frase «Selecciona un idioma» escrita en este idioma, para el menú de pompas. Tras cambiarla, regenerar los atlas de fuentes.")]
        public string textoElegir;

        [Tooltip("Opcional: fuerza una fuente para este idioma, por ejemplo para no mezclar glifos chinos y japoneses.")]
        public TMP_FontAsset fuente;

        [Tooltip("Marcar solo en árabe: enlaza las letras, escribe de derecha a izquierda y alinea el subtítulo a la derecha.")]
        public bool derechaAIzquierda;
    }
}
