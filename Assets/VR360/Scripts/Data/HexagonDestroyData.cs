using System;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Datos horneados de la esfera de hexágonos que se destruye: centros, vecinos y palos. Los genera el
    /// Editor al importar las mallas (menú VR360/Hexágonos/Regenerar datos de destrucción); no se editan a mano.
    /// Todo está en el espacio de la malla, sin la rotación ni la escala del objeto.
    /// </summary>
    public class HexagonDestroyData : ScriptableObject
    {
        public const int NumeroHexagonos = 162;
        public const int NumeroPalos = 480;

        /// <summary>Un palo de la estructura y los dos hexágonos que lo sujetan.</summary>
        [Serializable]
        public struct Palo
        {
            public Vector3 centro;
            [Tooltip("Z a lo largo del palo, Y hacia fuera de la esfera.")]
            public Quaternion rotacion;
            [Tooltip("Ancho, alto y largo (X, Y, Z de la rotación).")]
            public Vector3 tamano;
            public int hexagonoA;
            public int hexagonoB;
        }

        public Vector3[] centros = Array.Empty<Vector3>();

        [Tooltip("Distancia del centro de la esfera a la mitad del grosor de los hexágonos.")]
        public float radioEsfera;

        [Tooltip("Mitad del grosor de la capa de hexágonos.")]
        public float semigrosor;

        [Tooltip("Mitad de la distancia media entre hexágonos vecinos.")]
        public float radioHexagono;

        [Tooltip("Los vecinos del hexágono i están en vecinos, desde inicioVecinos[i] hasta inicioVecinos[i + 1].")]
        public int[] inicioVecinos = Array.Empty<int>();
        public int[] vecinos = Array.Empty<int>();

        public Palo[] palos = Array.Empty<Palo>();

        public bool EsValido =>
            centros.Length == NumeroHexagonos && palos.Length == NumeroPalos && inicioVecinos.Length == NumeroHexagonos + 1;
    }
}
