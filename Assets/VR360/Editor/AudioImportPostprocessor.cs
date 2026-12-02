using UnityEditor;
using UnityEngine;

namespace VR360
{
    /// <summary>Aplica a los audios de la experiencia los ajustes de importación del proyecto.</summary>
    public class AudioImportPostprocessor : AssetPostprocessor
    {
        private const string CarpetaAudio = "Assets/VR360/Audio/";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(CarpetaAudio))
                return;

            var importador = (AudioImporter)assetImporter;
            AudioImporterSampleSettings ajustes = importador.defaultSampleSettings;
            ajustes.loadType = AudioClipLoadType.Streaming;
            ajustes.compressionFormat = AudioCompressionFormat.Vorbis;
            ajustes.preloadAudioData = false;
            importador.defaultSampleSettings = ajustes;
        }
    }
}
