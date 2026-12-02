using UnityEditor;
using UnityEngine;

namespace VR360
{
    /// <summary>Inspector del SceneManager: muestra el estado en Play Mode y deshabilita lo que no aplica.</summary>
    [CustomEditor(typeof(SceneManager))]
    public class SceneManagerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            if (Application.isPlaying)
                DibujarEstado((SceneManager)target);

            bool incluidos = serializedObject.FindProperty(nameof(SceneManager.subtitulosIncluidosEnBuild)).boolValue;
            bool kiosco = serializedObject.FindProperty(nameof(SceneManager.modoKiosco)).boolValue;

            SerializedProperty propiedad = serializedObject.GetIterator();
            bool entrar = true;
            while (propiedad.NextVisible(entrar))
            {
                entrar = false;

                bool deshabilitado = propiedad.name == "m_Script" ||
                                     (!incluidos && propiedad.name == nameof(SceneManager.permitirEleccionUsuario)) ||
                                     (kiosco && (propiedad.name == nameof(SceneManager.modoDebug) ||
                                                 propiedad.name == nameof(SceneManager.teclaSimularGafas) ||
                                                 propiedad.name == nameof(SceneManager.permitirSaltoVideo)));

                using (new EditorGUI.DisabledScope(deshabilitado))
                    EditorGUILayout.PropertyField(propiedad, true);
            }

            serializedObject.ApplyModifiedProperties();
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        private static void DibujarEstado(SceneManager sceneManager)
        {
            VideoController video = sceneManager.videoController;
            string idioma = sceneManager.IdiomaActual != null ? sceneManager.IdiomaActual.nombreNativo : "-";
            string menu = sceneManager.MenuActual != null ? sceneManager.MenuActual.name : "-";

            EditorGUILayout.HelpBox(
                $"Estado actual: {sceneManager.EstadoActual}\n" +
                $"Menú: {menu}\n" +
                $"Idioma: {idioma}\n" +
                $"Subtítulos activos: {sceneManager.SubtitulosActivos}\n" +
                $"Tiempo: {(video != null ? video.TiempoActual : 0d):F2} s\n" +
                $"Desfase: {(video != null ? video.DesfaseActual * 1000d : 0d):F0} ms\n" +
                $"Ausencia: {sceneManager.SegundosAusencia:F1} s",
                MessageType.Info);

            if (video != null && sceneManager.SaltoVideoActivo)
                DibujarSaltos(video);
        }

        /// <summary>Herramienta de pruebas: barra de tiempo y botones para moverse por el vídeo.</summary>
        private static void DibujarSaltos(VideoController video)
        {
            double duracion = video.Duracion;
            if (duracion <= 0d)
                return;

            EditorGUILayout.LabelField("Ir a (pruebas)", EditorStyles.boldLabel);

            double actual = video.TiempoActual;
            EditorGUI.BeginChangeCheck();
            float elegido = EditorGUILayout.Slider(
                $"{SaltoVideoDebug.Formatear(actual)} / {SaltoVideoDebug.Formatear(duracion)}",
                (float)actual, 0f, (float)duracion);
            if (EditorGUI.EndChangeCheck())
                video.IrA(elegido);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("|<"))
                    SaltoVideoDebug.IrA(0d);
                if (GUILayout.Button("-60 s"))
                    SaltoVideoDebug.Saltar(-60d);
                if (GUILayout.Button("-10 s"))
                    SaltoVideoDebug.Saltar(-10d);
                if (GUILayout.Button("+10 s"))
                    SaltoVideoDebug.Saltar(10d);
                if (GUILayout.Button("+60 s"))
                    SaltoVideoDebug.Saltar(60d);
            }

            EditorGUILayout.Space();
        }
    }
}
