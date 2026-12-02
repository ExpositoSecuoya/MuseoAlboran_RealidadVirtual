using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Menús de build con y sin subtítulos. El check del Inspector sigue siendo la fuente de
    /// verdad; esto solo evita olvidos y restaura el valor original al terminar.
    /// </summary>
    public static class BuildVariants
    {
        private const string RutaEscena = "Assets/VR360/Scenes/Main.unity";
        private const string CarpetaBuilds = "Builds";

        [MenuItem("VR360/Build/Con subtítulos")]
        public static void ConstruirConSubtitulos()
        {
            Construir(true, "VR360_ConSubs.apk");
        }

        [MenuItem("VR360/Build/Sin subtítulos")]
        public static void ConstruirSinSubtitulos()
        {
            Construir(false, "VR360_SinSubs.apk");
        }

        /// <summary>Build con el panel de depuración y el salto de vídeo activos, para probar en las gafas.</summary>
        [MenuItem("VR360/Build/Prueba en gafas (con depuración)")]
        public static void ConstruirPrueba()
        {
            Construir(true, "VR360_Prueba.apk", true);
        }

        private static void Construir(bool conSubtitulos, string nombreApk, bool depuracion = false)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EditorSceneManager.OpenScene(RutaEscena, OpenSceneMode.Single);
            SceneManager sceneManager = Object.FindFirstObjectByType<SceneManager>();
            if (sceneManager == null)
            {
                Debug.LogError($"[VR360] {RutaEscena} no tiene SceneManager; no se construye nada.");
                return;
            }

            bool subtitulosOriginal = sceneManager.subtitulosIncluidosEnBuild;
            bool depuracionOriginal = sceneManager.modoDebug;
            bool saltoOriginal = sceneManager.permitirSaltoVideo;

            // La build de prueba lleva siempre el salto de vídeo; las demás respetan el check del Inspector.
            bool salto = depuracion || saltoOriginal;
            FijarChecks(sceneManager, conSubtitulos, depuracion, salto);
            if (salto && !depuracion && !sceneManager.modoKiosco)
                Debug.LogWarning($"[VR360] {nombreApk} incluye el panel de salto de vídeo de pruebas. Para la build final, desmarca 'Permitir Salto Video' en el SceneManager.");

            try
            {
                Directory.CreateDirectory(CarpetaBuilds);
                string rutaApk = Path.Combine(CarpetaBuilds, nombreApk);
                BuildReport informe = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { RutaEscena },
                    locationPathName = rutaApk,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                });

                if (informe.summary.result == BuildResult.Succeeded)
                    Debug.Log($"[VR360] Build correcta: {rutaApk} ({new FileInfo(rutaApk).Length / (1024 * 1024)} MB).");
                else
                    Debug.LogError($"[VR360] La build {nombreApk} ha fallado con {informe.summary.totalErrors} errores.");
            }
            finally
            {
                // La build recarga la escena e invalida la referencia anterior: se vuelve a buscar.
                EditorSceneManager.OpenScene(RutaEscena, OpenSceneMode.Single);
                FijarChecks(Object.FindFirstObjectByType<SceneManager>(), subtitulosOriginal, depuracionOriginal, saltoOriginal);
            }
        }

        private static void FijarChecks(SceneManager sceneManager, bool subtitulos, bool depuracion, bool saltoVideo)
        {
            var serializado = new SerializedObject(sceneManager);
            serializado.FindProperty(nameof(SceneManager.subtitulosIncluidosEnBuild)).boolValue = subtitulos;
            serializado.FindProperty(nameof(SceneManager.modoDebug)).boolValue = depuracion;
            serializado.FindProperty(nameof(SceneManager.permitirSaltoVideo)).boolValue = saltoVideo;
            serializado.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(sceneManager.gameObject.scene);
        }
    }
}
