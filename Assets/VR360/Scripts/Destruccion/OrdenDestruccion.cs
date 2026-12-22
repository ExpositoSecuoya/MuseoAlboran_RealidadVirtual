using System.Collections.Generic;

namespace VR360
{
    /// <summary>
    /// Decide en qué orden se rompen solos los hexágonos y con qué valor de destrucción. Con la misma
    /// semilla el resultado es siempre el mismo, así que la Timeline se puede recorrer adelante y atrás.
    /// </summary>
    public static class OrdenDestruccion
    {
        // El primero no se rompe justo en 0, para que con destrucción 0 la esfera esté siempre entera.
        private const float PrimerUmbral = 0.01f;

        /// <summary>
        /// Rellena <paramref name="orden"/> con los hexágonos en orden de rotura y <paramref name="umbrales"/>
        /// con el valor de destrucción (0-1) en el que se rompe cada hexágono.
        /// </summary>
        public static void Calcular(HexagonDestroyData datos, int semilla, int iniciales, float proporcionSueltos,
            float proporcionProgresiva, float inicioDerrumbe, int[] orden, float[] umbrales)
        {
            int total = datos.centros.Length;
            var azar = new System.Random(semilla);
            var elegido = new bool[total];
            var frontera = new List<int>(total);
            int hechos = 0;

            void Elegir(int hexagono)
            {
                elegido[hexagono] = true;
                orden[hechos++] = hexagono;
                frontera.Remove(hexagono);
                for (int i = datos.inicioVecinos[hexagono]; i < datos.inicioVecinos[hexagono + 1]; i++)
                {
                    int vecino = datos.vecinos[i];
                    if (!elegido[vecino] && !frontera.Contains(vecino))
                        frontera.Add(vecino);
                }
            }

            int SueltoAlAzar()
            {
                int salto = azar.Next(total - hechos);
                for (int i = 0; i < total; i++)
                    if (!elegido[i] && salto-- == 0)
                        return i;
                return 0;
            }

            while (hechos < total)
            {
                bool suelto = hechos < iniciales || frontera.Count == 0 || azar.NextDouble() < proporcionSueltos;
                Elegir(suelto ? SueltoAlAzar() : frontera[azar.Next(frontera.Count)]);
            }

            // La mayoría cae poco a poco; el resto se derrumba en el tramo final.
            int progresivos = (int)(total * proporcionProgresiva);
            for (int i = 0; i < total; i++)
            {
                float umbral = i < progresivos
                    ? Mezclar(PrimerUmbral, inicioDerrumbe, i / (float)progresivos)
                    : Mezclar(inicioDerrumbe, 1f, (i - progresivos + 1) / (float)(total - progresivos));
                umbrales[orden[i]] = umbral;
            }
        }

        private static float Mezclar(float a, float b, float t) => t >= 1f ? b : a + (b - a) * t;
    }
}
