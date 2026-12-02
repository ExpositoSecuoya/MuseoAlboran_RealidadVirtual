using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Importa los .srt como TextAsset, que Unity no hace por defecto, y avisa de las entradas
    /// demasiado largas para leerse bien.
    /// </summary>
    [ScriptedImporter(1, "srt")]
    public class SrtImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            string contenido = File.ReadAllText(ctx.assetPath, Encoding.UTF8);

            var asset = new TextAsset(contenido);
            ctx.AddObjectToAsset("srt", asset);
            ctx.SetMainObject(asset);

            foreach (string aviso in SrtParser.ComprobarLongitudes(SrtParser.Parsear(contenido)))
                ctx.LogImportWarning($"[VR360] {Path.GetFileName(ctx.assetPath)}: {aviso}");
        }
    }
}
