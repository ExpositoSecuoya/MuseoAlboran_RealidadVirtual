using UnityEditor;
using UnityEngine;

namespace VR360.EditorTools
{
    /// <summary>
    /// Solo en el Editor. Las miniaturas y el Inspector dibujan los materiales de los microplásticos en una esfera,
    /// donde nadie asigna _Particulas, y Unity avisa de que falta el buffer. Esto deja asignado uno mínimo con
    /// partículas sin mover ni girar. En Play, Microplasticos asigna el suyo.
    /// </summary>
    [InitializeOnLoad]
    internal static class BufferMicroplasticosPreview
    {
        // MicroplasticoDibujo (Microplasticos.hlsl): posición y lado, y cuaternión de giro.
        private const int FloatsPorParticula = 8;
        private const int Particulas = 2; // UV1.x va de 0 a 1 en las mallas normales.

        private static readonly int IdParticulas = Shader.PropertyToID("_Particulas");
        private static GraphicsBuffer s_buffer;

        static BufferMicroplasticosPreview()
        {
            Asignar();
            EditorApplication.playModeStateChanged += AlCambiarPlay;
            AssemblyReloadEvents.beforeAssemblyReload += Liberar;
            EditorApplication.quitting += Liberar;
        }

        // Al salir de Play, el buffer de Microplasticos ya está liberado.
        private static void AlCambiarPlay(PlayModeStateChange estado)
        {
            if (estado == PlayModeStateChange.EnteredEditMode)
                Asignar();
        }

        private static void Asignar()
        {
            if (s_buffer == null)
            {
                var datos = new float[Particulas * FloatsPorParticula];
                for (int i = 0; i < Particulas; i++)
                {
                    datos[i * FloatsPorParticula + 3] = 1f; // Lado
                    datos[i * FloatsPorParticula + 7] = 1f; // Giro: identidad
                }
                s_buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Particulas, FloatsPorParticula * sizeof(float));
                s_buffer.SetData(datos);
            }
            Shader.SetGlobalBuffer(IdParticulas, s_buffer);
        }

        private static void Liberar()
        {
            s_buffer?.Release();
            s_buffer = null;
        }
    }
}
