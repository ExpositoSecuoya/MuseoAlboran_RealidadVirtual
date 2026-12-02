using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VR360
{
    /// <summary>
    /// Prepara texto árabe para TextMeshPro, que ni enlaza las letras ni ordena el texto bidireccional.
    /// Cambia cada letra por su forma de presentación (aislada, final, inicial o media) y deja las
    /// cifras y palabras latinas listas para leerse de izquierda a derecha. El resultado debe
    /// mostrarse con isRightToLeftText activo, que coloca los caracteres de derecha a izquierda.
    /// </summary>
    public static class ArabicShaper
    {
        private const char PrimeraLetra = 'ء';
        private const char UltimaLetra = 'ي';
        private const char Lam = 'ل';
        private const char Tatweel = 'ـ';
        private const char UnionAnchoCero = '‍';

        // Formas de presentación de U+0621 a U+064A en el bloque U+FE70-U+FEFC: 1 si no se enlaza,
        // 2 si solo se enlaza con la letra anterior, 4 si con las dos y 0 si no está en el bloque.
        private static readonly byte[] NumeroFormas =
        {
            1, 2, 2, 2, 2, 4, 2, 4, 2, 4, 4, 4, 4, 4, 2, 2, 2, 2, 4, 4, 4, 4, 4, 4, 4, 4, // U+0621-U+063A
            0, 0, 0, 0, 0, 0,                                                             // U+063B-U+0640
            4, 4, 4, 4, 4, 4, 4, 2, 2, 4                                                  // U+0641-U+064A
        };

        // Forma aislada de cada letra. Las siguientes son, por orden, final, inicial y media.
        private static readonly char[] FormaAislada = CalcularFormasAisladas();

        private static readonly Dictionary<char, char> Espejo = new Dictionary<char, char>
        {
            { '(', ')' }, { ')', '(' }, { '[', ']' }, { ']', '[' }, { '{', '}' }, { '}', '{' },
            { '«', '»' }, { '»', '«' }
        };

        private enum Tipo { Derecha, Izquierda, Numero, Separador, Terminador, Neutro, Marca, Etiqueta }

        /// <summary>Devuelve el texto con las letras enlazadas y los tramos de izquierda a derecha ya invertidos.</summary>
        public static string Preparar(string texto)
        {
            if (string.IsNullOrEmpty(texto))
                return texto;

            string[] lineas = Conformar(texto).Split('\n');
            for (int i = 0; i < lineas.Length; i++)
                lineas[i] = Reordenar(lineas[i]);

            return string.Join("\n", lineas);
        }

        private static char[] CalcularFormasAisladas()
        {
            var formas = new char[NumeroFormas.Length];
            int siguiente = 0xFE80;

            for (int i = 0; i < NumeroFormas.Length; i++)
            {
                if (NumeroFormas[i] == 0)
                    continue;

                formas[i] = (char)siguiente;
                siguiente += NumeroFormas[i];
            }

            return formas;
        }

        #region Conformado

        private static string Conformar(string texto)
        {
            var resultado = new StringBuilder(texto.Length);

            for (int i = 0; i < texto.Length; i++)
            {
                char c = texto[i];
                int formas = Formas(c);
                if (formas == 0)
                {
                    resultado.Append(c);
                    continue;
                }

                int anterior = Vecino(texto, i, -1);
                int siguiente = Vecino(texto, i, 1);
                bool conAnterior = anterior >= 0 && EnlazaConSiguiente(texto[anterior]);

                // Lam seguida de alif se escribe siempre con una ligadura, que no se enlaza con lo que sigue.
                char ligadura = siguiente >= 0 && c == Lam ? LigaduraLamAlif(texto[siguiente]) : '\0';
                if (ligadura != '\0')
                {
                    resultado.Append((char)(ligadura + (conAnterior ? 1 : 0)));
                    resultado.Append(texto, i + 1, siguiente - i - 1);
                    i = siguiente;
                    continue;
                }

                bool conSiguiente = formas == 4 && siguiente >= 0 && EnlazaConAnterior(texto[siguiente]);
                int forma = formas == 1 ? 0 : conAnterior ? (conSiguiente ? 3 : 1) : (conSiguiente ? 2 : 0);
                resultado.Append((char)(FormaAislada[c - PrimeraLetra] + forma));
            }

            return resultado.ToString();
        }

        private static int Formas(char c)
        {
            return c >= PrimeraLetra && c <= UltimaLetra ? NumeroFormas[c - PrimeraLetra] : 0;
        }

        private static bool EnlazaConSiguiente(char c)
        {
            return Formas(c) == 4 || c == Tatweel || c == UnionAnchoCero;
        }

        private static bool EnlazaConAnterior(char c)
        {
            return Formas(c) >= 2 || c == Tatweel || c == UnionAnchoCero;
        }

        private static char LigaduraLamAlif(char alif)
        {
            switch (alif)
            {
                case 'آ': return 'ﻵ';
                case 'أ': return 'ﻷ';
                case 'إ': return 'ﻹ';
                case 'ا': return 'ﻻ';
                default: return '\0';
            }
        }

        /// <summary>Índice del carácter vecino saltando las vocales y otras marcas, o -1 si no hay.</summary>
        private static int Vecino(string texto, int indice, int paso)
        {
            for (int j = indice + paso; j >= 0 && j < texto.Length; j += paso)
            {
                if (!EsMarca(texto[j]))
                    return j;
            }

            return -1;
        }

        private static bool EsMarca(char c)
        {
            UnicodeCategory categoria = CharUnicodeInfo.GetUnicodeCategory(c);
            return categoria == UnicodeCategory.NonSpacingMark || categoria == UnicodeCategory.EnclosingMark;
        }

        #endregion

        #region Orden bidireccional

        /// <summary>
        /// Versión reducida del algoritmo bidireccional de Unicode para una línea en árabe. Invierte
        /// cada tramo de izquierda a derecha (cifras, palabras latinas) porque TextMeshPro, en modo
        /// derecha a izquierda, coloca todos los caracteres en orden inverso. Las etiquetas de
        /// formato no se mueven y cortan los tramos.
        /// </summary>
        private static string Reordenar(string linea)
        {
            List<string> unidades = Trocear(linea);
            int n = unidades.Count;
            var tipos = new Tipo[n];

            for (int i = 0; i < n; i++)
            {
                tipos[i] = Clasificar(unidades[i]);
                if (tipos[i] == Tipo.Marca)
                    tipos[i] = i > 0 && tipos[i - 1] != Tipo.Etiqueta ? tipos[i - 1] : Tipo.Neutro;
            }

            // Un separador entre dos cifras y los terminadores pegados a una cifra son parte del número.
            for (int i = 1; i + 1 < n; i++)
            {
                if (tipos[i] == Tipo.Separador && tipos[i - 1] == Tipo.Numero && tipos[i + 1] == Tipo.Numero)
                    tipos[i] = Tipo.Numero;
            }

            for (int i = 0; i < n; i++)
            {
                if (tipos[i] != Tipo.Terminador)
                    continue;

                int fin = i;
                while (fin < n && tipos[fin] == Tipo.Terminador)
                    fin++;

                bool junto = (i > 0 && tipos[i - 1] == Tipo.Numero) || (fin < n && tipos[fin] == Tipo.Numero);
                for (int k = i; k < fin; k++)
                    tipos[k] = junto ? Tipo.Numero : Tipo.Neutro;
                i = fin - 1;
            }

            // Las cifras que siguen a texto latino van con él.
            Tipo ultimoFuerte = Tipo.Derecha;
            for (int i = 0; i < n; i++)
            {
                if (tipos[i] == Tipo.Separador)
                    tipos[i] = Tipo.Neutro;
                else if (tipos[i] == Tipo.Izquierda || tipos[i] == Tipo.Derecha)
                    ultimoFuerte = tipos[i];
                else if (tipos[i] == Tipo.Numero && ultimoFuerte == Tipo.Izquierda)
                    tipos[i] = Tipo.Izquierda;
            }

            // Nivel 2: de izquierda a derecha. Nivel 1: de derecha a izquierda. 0: etiqueta.
            var niveles = new int[n];
            for (int i = 0; i < n; i++)
            {
                if (tipos[i] != Tipo.Neutro && tipos[i] != Tipo.Etiqueta)
                {
                    niveles[i] = tipos[i] == Tipo.Derecha ? 1 : 2;
                    continue;
                }

                // Los neutros solo van de izquierda a derecha si están entre texto latino por los dos lados.
                int fin = i;
                while (fin < n && (tipos[fin] == Tipo.Neutro || tipos[fin] == Tipo.Etiqueta))
                    fin++;

                bool izquierda = i > 0 && tipos[i - 1] == Tipo.Izquierda && fin < n && tipos[fin] == Tipo.Izquierda;
                for (int k = i; k < fin; k++)
                    niveles[k] = tipos[k] == Tipo.Etiqueta ? 0 : izquierda ? 2 : 1;
                i = fin - 1;
            }

            var resultado = new StringBuilder(linea.Length);
            for (int i = 0; i < n; i++)
            {
                if (niveles[i] == 2)
                {
                    int fin = i;
                    while (fin < n && niveles[fin] == 2)
                        fin++;

                    for (int k = fin - 1; k >= i; k--)
                        resultado.Append(unidades[k]);
                    i = fin - 1;
                }
                else if (niveles[i] == 1 && unidades[i].Length == 1 && Espejo.TryGetValue(unidades[i][0], out char espejo))
                {
                    resultado.Append(espejo);
                }
                else
                {
                    resultado.Append(unidades[i]);
                }
            }

            return resultado.ToString();
        }

        /// <summary>Divide la línea en caracteres, pares sustitutos y etiquetas de formato completas.</summary>
        private static List<string> Trocear(string linea)
        {
            var unidades = new List<string>(linea.Length);

            for (int i = 0; i < linea.Length; i++)
            {
                int cierre = linea[i] == '<' ? linea.IndexOf('>', i + 1) : -1;
                if (cierre > i + 1 && linea.IndexOf('<', i + 1, cierre - i - 1) < 0)
                {
                    unidades.Add(linea.Substring(i, cierre - i + 1));
                    i = cierre;
                }
                else if (char.IsHighSurrogate(linea[i]) && i + 1 < linea.Length && char.IsLowSurrogate(linea[i + 1]))
                {
                    unidades.Add(linea.Substring(i, 2));
                    i++;
                }
                else
                {
                    unidades.Add(linea[i].ToString());
                }
            }

            return unidades;
        }

        private static Tipo Clasificar(string unidad)
        {
            char c = unidad[0];
            if (unidad.Length > 1)
                return c == '<' ? Tipo.Etiqueta : Tipo.Neutro;

            if ((c >= '0' && c <= '9') || (c >= '٠' && c <= '٩') || (c >= '۰' && c <= '۹'))
                return Tipo.Numero;

            switch (c)
            {
                case '.': case ',': case ':': case '/': case '+': case '-':
                case '،': case '٫': case '٬':
                    return Tipo.Separador;
                case '%': case '#': case '$': case '€': case '£': case '°': case '٪':
                    return Tipo.Terminador;
            }

            if (EsMarca(c))
                return Tipo.Marca;

            if ((c >= '֐' && c <= 'ࣿ') || (c >= 'יִ' && c <= '﷿') || (c >= 'ﹰ' && c <= '﻾'))
                return Tipo.Derecha;

            return char.IsLetter(c) ? Tipo.Izquierda : Tipo.Neutro;
        }

        #endregion
    }
}
