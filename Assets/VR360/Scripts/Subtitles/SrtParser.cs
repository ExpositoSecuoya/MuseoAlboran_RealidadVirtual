using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace VR360
{
    /// <summary>Una entrada de subtítulos con sus tiempos en segundos.</summary>
    public struct EntradaSubtitulo
    {
        public double inicio;
        public double fin;
        public string texto;
    }

    /// <summary>Convierte el contenido de un fichero SRT en una lista ordenada de entradas.</summary>
    public static class SrtParser
    {
        // Límites de legibilidad: solo generan avisos al importar, nunca se corta en runtime.
        public const int MaxLineas = 2;
        public const int MaxCaracteresLatino = 40;
        public const int MaxCaracteresCJK = 18;

        private static readonly Regex LineaTiempos = new Regex(
            @"(\d+):(\d+):(\d+)[,.](\d+)\s*-->\s*(\d+):(\d+):(\d+)[,.](\d+)",
            RegexOptions.Compiled);

        private static readonly Regex Etiquetas = new Regex(@"<[^>]+>", RegexOptions.Compiled);

        /// <summary>Parsea un SRT en UTF-8. Admite saltos de línea y etiquetas como &lt;i&gt;, que TextMeshPro entiende.</summary>
        public static List<EntradaSubtitulo> Parsear(string contenido)
        {
            var entradas = new List<EntradaSubtitulo>();
            if (string.IsNullOrEmpty(contenido))
                return entradas;

            string[] lineas = contenido.TrimStart('﻿').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            for (int i = 0; i < lineas.Length; i++)
            {
                Match tiempos = LineaTiempos.Match(lineas[i]);
                if (!tiempos.Success)
                    continue;

                var texto = new List<string>();
                int j = i + 1;
                while (j < lineas.Length && !string.IsNullOrWhiteSpace(lineas[j]))
                {
                    texto.Add(lineas[j].Trim());
                    j++;
                }

                entradas.Add(new EntradaSubtitulo
                {
                    inicio = Segundos(tiempos, 1),
                    fin = Segundos(tiempos, 5),
                    texto = string.Join("\n", texto)
                });

                i = j;
            }

            entradas.Sort((a, b) => a.inicio.CompareTo(b.inicio));
            return entradas;
        }

        /// <summary>Devuelve un aviso por cada entrada que supera el número de líneas o de caracteres por línea.</summary>
        public static List<string> ComprobarLongitudes(List<EntradaSubtitulo> entradas)
        {
            var avisos = new List<string>();

            for (int i = 0; i < entradas.Count; i++)
            {
                string[] lineas = Etiquetas.Replace(entradas[i].texto, string.Empty).Split('\n');
                if (lineas.Length > MaxLineas)
                    avisos.Add($"la entrada {i + 1} tiene {lineas.Length} líneas (máximo {MaxLineas}).");

                foreach (string linea in lineas)
                {
                    int maximo = ContieneCJK(linea) ? MaxCaracteresCJK : MaxCaracteresLatino;
                    if (linea.Length > maximo)
                        avisos.Add($"la entrada {i + 1} tiene una línea de {linea.Length} caracteres (máximo {maximo}).");
                }
            }

            return avisos;
        }

        /// <summary>True si el texto contiene caracteres chinos, japoneses o coreanos.</summary>
        public static bool ContieneCJK(string texto)
        {
            foreach (char c in texto)
            {
                if ((c >= '぀' && c <= 'ヿ') || (c >= '㐀' && c <= '鿿') || (c >= '가' && c <= '힯'))
                    return true;
            }

            return false;
        }

        private static double Segundos(Match m, int grupo)
        {
            int horas = int.Parse(m.Groups[grupo].Value, CultureInfo.InvariantCulture);
            int minutos = int.Parse(m.Groups[grupo + 1].Value, CultureInfo.InvariantCulture);
            int segundos = int.Parse(m.Groups[grupo + 2].Value, CultureInfo.InvariantCulture);
            string fraccion = m.Groups[grupo + 3].Value;
            double milisegundos = int.Parse(fraccion, CultureInfo.InvariantCulture) / Math.Pow(10d, fraccion.Length);
            return horas * 3600d + minutos * 60d + segundos + milisegundos;
        }
    }
}
