using System.IO;
using UnityEditor;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Aplica a los audios de la experiencia los ajustes de importación del proyecto. Las voces (largas, una por
    /// idioma, en la Timeline) van en Streaming sin precarga: en memoria solo está el búfer del idioma que suena.
    /// Los efectos cortos (prefijo SFX_) van comprimidos en memoria y precargados, para sonar sin retraso.
    /// </summary>
    public class AudioImportPostprocessor : AssetPostprocessor
    {
        private const string CarpetaAudio = "Assets/VR360/Audio/";
        private const string PrefijoEfecto = "SFX_";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(CarpetaAudio))
                return;

            bool esEfecto = Path.GetFileName(assetPath).StartsWith(PrefijoEfecto);
            var importador = (AudioImporter)assetImporter;
            AudioImporterSampleSettings ajustes = importador.defaultSampleSettings;
            ajustes.loadType = esEfecto ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming;
            ajustes.compressionFormat = AudioCompressionFormat.Vorbis;
            ajustes.preloadAudioData = esEfecto;
            importador.defaultSampleSettings = ajustes;
        }
    }
}
