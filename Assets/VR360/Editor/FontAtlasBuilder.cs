using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace VR360
{
    /// <summary>
    /// Genera los atlas estáticos de TextMeshPro solo con los caracteres de los subtítulos y de
    /// los nombres de los botones, para no generar miles de glifos CJK que no se usan.
    /// </summary>
    public static class FontAtlasBuilder
    {
        private const string CarpetaFuentes = "Assets/VR360/Fuentes";
        private const string RutaBaseDatos = "Assets/VR360/Data/LanguageDatabase.asset";
        private const int TamanoMuestreo = 64;
        private const int Margen = 6;
        private const int TamanoAtlas = 2048;

        // Caracteres que siempre deben existir en la fuente principal.
        private const string CaracteresBase =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "¡¿«»…–—‘’“”ÁÉÍÓÚÜÑáéíóúüñÀÂÆÇÈÊËÎÏÔŒÙÛŸàâæçèêëîïôœùûÿ";

        private class Definicion
        {
            public string archivo;
            public string[] codigos;
            public bool esPrincipal;
        }

        // El orden es el de fallback tras la fuente principal.
        private static readonly Definicion[] Definiciones =
        {
            new Definicion { archivo = "NotoSans", codigos = new[] { "es", "en", "fr", "ru" }, esPrincipal = true },
            new Definicion { archivo = "NotoSansSC", codigos = new[] { "zh" } },
            new Definicion { archivo = "NotoSansJP", codigos = new[] { "ja" } },
            new Definicion { archivo = "NotoSansKR", codigos = new[] { "ko" } },
            new Definicion { archivo = "NotoSansArabic", codigos = new[] { "ar" } }
        };

        [MenuItem("VR360/Fuentes/Regenerar atlas")]
        public static void RegenerarAtlas()
        {
            var baseDatos = AssetDatabase.LoadAssetAtPath<LanguageDatabase>(RutaBaseDatos);
            if (baseDatos == null)
            {
                Debug.LogError($"[VR360] No se encuentra {RutaBaseDatos}.");
                return;
            }

            TMP_FontAsset principal = null;
            var secundarias = new List<TMP_FontAsset>();

            foreach (Definicion definicion in Definiciones)
            {
                Font fuente = BuscarFuente(definicion.archivo);
                if (fuente == null)
                {
                    Debug.LogWarning($"[VR360] Falta la fuente {definicion.archivo} en {CarpetaFuentes}; sus idiomas no tendrán glifos.");
                    continue;
                }

                TMP_FontAsset asset = GenerarAtlas(fuente, definicion, baseDatos);
                if (definicion.esPrincipal)
                {
                    principal = asset;
                }
                else
                {
                    secundarias.Add(asset);
                    AsignarFuenteForzada(baseDatos, definicion, asset);
                }
            }

            if (principal != null)
            {
                principal.fallbackFontAssetTable = secundarias;
                EditorUtility.SetDirty(principal);
                baseDatos.fuenteBase = principal;
            }

            EditorUtility.SetDirty(baseDatos);
            AssetDatabase.SaveAssets();
            Debug.Log("[VR360] Atlas de fuentes regenerados.");
        }

        private static TMP_FontAsset GenerarAtlas(Font fuente, Definicion definicion, LanguageDatabase baseDatos)
        {
            string ruta = $"{CarpetaFuentes}/{definicion.archivo} SDF.asset";
            string caracteres = ReunirCaracteres(definicion, baseDatos);

            // Se regenera desde cero: un atlas estático no admite añadir glifos.
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ruta) != null)
                AssetDatabase.DeleteAsset(ruta);

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(
                fuente, TamanoMuestreo, Margen, GlyphRenderMode.SDFAA, TamanoAtlas, TamanoAtlas,
                AtlasPopulationMode.Dynamic, true);
            asset.name = $"{definicion.archivo} SDF";

            asset.TryAddCharacters(caracteres, out string faltan);
            if (!string.IsNullOrEmpty(faltan))
                Debug.LogWarning($"[VR360] A {definicion.archivo} le faltan glifos: {faltan}");

            AssetDatabase.CreateAsset(asset, ruta);
            foreach (Texture2D textura in asset.atlasTextures)
            {
                textura.name = $"{asset.name} Atlas";
                AssetDatabase.AddObjectToAsset(textura, asset);
            }

            asset.material.name = $"{asset.name} Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);

            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static string ReunirCaracteres(Definicion definicion, LanguageDatabase baseDatos)
        {
            var texto = new StringBuilder(CaracteresBase);

            foreach (LanguageEntry entrada in baseDatos.entradas)
            {
                if (!definicion.codigos.Contains(entrada.codigo))
                    continue;

                texto.Append(entrada.nombreNativo);
                texto.Append(entrada.textoElegir);
                if (entrada.subtitulos != null)
                {
                    foreach (EntradaSubtitulo subtitulo in SrtParser.Parsear(entrada.subtitulos.text))
                        texto.Append(subtitulo.texto);
                }
            }

            // Las letras árabes enlazadas se dibujan con las formas de presentación (ArabicShaper).
            // La puntuación y las cifras árabes se añaden siempre para que no falten en subtítulos nuevos.
            if (definicion.codigos.Contains("ar"))
            {
                for (int c = 0xFE70; c <= 0xFEFC; c++)
                    texto.Append((char)c);
                texto.Append("،؛؟ـ");
                for (int c = 0x0660; c <= 0x066C; c++)
                    texto.Append((char)c);
            }

            return new string(texto.ToString().Where(c => !char.IsControl(c)).Distinct().ToArray());
        }

        private static void AsignarFuenteForzada(LanguageDatabase baseDatos, Definicion definicion, TMP_FontAsset asset)
        {
            // Se fuerza la fuente para no mezclar glifos de chino y japonés, que comparten caracteres.
            foreach (LanguageEntry entrada in baseDatos.entradas)
            {
                if (definicion.codigos.Contains(entrada.codigo))
                    entrada.fuente = asset;
            }
        }

        private static Font BuscarFuente(string nombre)
        {
            if (!AssetDatabase.IsValidFolder(CarpetaFuentes))
                return null;

            var patron = new Regex("^" + nombre + @"($|[-_\[])");
            foreach (string guid in AssetDatabase.FindAssets("t:Font", new[] { CarpetaFuentes }))
            {
                string ruta = AssetDatabase.GUIDToAssetPath(guid);
                if (patron.IsMatch(Path.GetFileNameWithoutExtension(ruta)))
                    return AssetDatabase.LoadAssetAtPath<Font>(ruta);
            }

            return null;
        }
    }
}
