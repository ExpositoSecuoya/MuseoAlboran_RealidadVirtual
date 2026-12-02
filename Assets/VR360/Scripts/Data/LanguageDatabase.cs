using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Video;

namespace VR360
{
    /// <summary>De dónde se carga el vídeo común.</summary>
    public enum OrigenVideo
    {
        VideoClip,
        StreamingAssets,
        RutaExterna
    }

    /// <summary>Vídeo común y lista de idiomas de la experiencia.</summary>
    [CreateAssetMenu(fileName = "LanguageDatabase", menuName = "VR360/Language Database")]
    public class LanguageDatabase : ScriptableObject
    {
        [Tooltip("VideoClip: dentro de la build. StreamingAssets: para pruebas. RutaExterna: para producción, copiado al Quest por ADB.")]
        public OrigenVideo origenVideo = OrigenVideo.StreamingAssets;

        [Tooltip("Vídeo 360 sin audio. Solo se usa si el origen es VideoClip.")]
        public VideoClip videoClip;

        [Tooltip("Con StreamingAssets, ruta relativa a esa carpeta. Con RutaExterna, ruta absoluta o relativa a la carpeta de datos de la app (Android/data/<paquete>/files), que no necesita permisos.")]
        public string rutaVideo = "videos/experiencia.mp4";

        [Tooltip("Fuente principal, con las demás como fallback. Si se deja vacía se usa la de los prefabs.")]
        public TMP_FontAsset fuenteBase;

        [Tooltip("Idiomas disponibles, en el orden de los botones del panel.")]
        public List<LanguageEntry> entradas = new List<LanguageEntry>();

        /// <summary>Devuelve el idioma con ese código, o null si no existe.</summary>
        public LanguageEntry Buscar(string codigo)
        {
            foreach (LanguageEntry entrada in entradas)
            {
                if (entrada.codigo == codigo)
                    return entrada;
            }

            return null;
        }

        /// <summary>Fuente con la que mostrar el texto de un idioma; null si hay que dejar la del prefab.</summary>
        public TMP_FontAsset FuentePara(LanguageEntry entrada)
        {
            return entrada != null && entrada.fuente != null ? entrada.fuente : fuenteBase;
        }

        /// <summary>URL del vídeo para el VideoPlayer según el origen elegido.</summary>
        public string ResolverUrlVideo()
        {
            if (origenVideo == OrigenVideo.StreamingAssets)
                return Path.Combine(Application.streamingAssetsPath, rutaVideo);

            return Path.IsPathRooted(rutaVideo)
                ? rutaVideo
                : Path.Combine(Application.persistentDataPath, rutaVideo);
        }
    }
}
