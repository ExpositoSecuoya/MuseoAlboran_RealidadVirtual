using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VR360.EditorTools
{
    /// <summary>
    /// Acceso a ffmpeg y ffprobe desde el Editor para sacar fotogramas de los vídeos (vista previa de las
    /// apariciones) y leer su duración y tamaño. Solo se usa en el Editor; la experiencia no lo necesita.
    /// </summary>
    internal static class Ffmpeg
    {
        private const string ClaveRuta = "VR360.RutaFfmpeg";
        private const int EsperaMaxima = 60000;

        private static readonly Dictionary<string, (double duracion, int ancho, int alto)> s_info = new();

        /// <summary>Ruta de ffmpeg.exe, o null si no se encuentra.</summary>
        public static string Ruta
        {
            get
            {
                string ruta = EditorPrefs.GetString(ClaveRuta, "");
                if (File.Exists(ruta))
                    return ruta;

                ruta = Buscar();
                if (ruta != null)
                    EditorPrefs.SetString(ClaveRuta, ruta);
                return ruta;
            }
            set => EditorPrefs.SetString(ClaveRuta, value ?? "");
        }

        private static string RutaFfprobe
        {
            get
            {
                string ffmpeg = Ruta;
                if (ffmpeg == null)
                    return null;
                string ffprobe = Path.Combine(Path.GetDirectoryName(ffmpeg) ?? "", "ffprobe.exe");
                return File.Exists(ffprobe) ? ffprobe : null;
            }
        }

        private static string Buscar()
        {
            foreach (string carpeta in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                try
                {
                    string candidato = Path.Combine(carpeta.Trim('"'), "ffmpeg.exe");
                    if (File.Exists(candidato))
                        return candidato;
                }
                catch (ArgumentException)
                {
                    // Entrada del PATH con caracteres no válidos: se ignora.
                }
            }

            // winget lo instala por usuario y el PATH de Unity no lo ve hasta reiniciar.
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string paquetes = Path.Combine(local, "Microsoft", "WinGet", "Packages");
            if (Directory.Exists(paquetes))
            {
                foreach (string carpeta in Directory.GetDirectories(paquetes, "*FFmpeg*"))
                {
                    string[] encontrados = Directory.GetFiles(carpeta, "ffmpeg.exe", SearchOption.AllDirectories);
                    if (encontrados.Length > 0)
                        return encontrados[0];
                }
            }

            return null;
        }

        /// <summary>Saca el fotograma de un segundo del vídeo como textura sRGB del ancho indicado.</summary>
        public static Texture2D ExtraerFotograma(string archivo, double segundo, int ancho, out string error)
        {
            error = null;
            string ffmpeg = Ruta;
            if (ffmpeg == null)
            {
                error = "No se encuentra ffmpeg.";
                return null;
            }

            if (!File.Exists(archivo))
            {
                error = "No existe el vídeo " + archivo;
                return null;
            }

            string salida = Path.Combine(Path.GetTempPath(), "VR360_fotograma_" + Guid.NewGuid().ToString("N") + ".png");
            string tiempo = Math.Max(0d, segundo).ToString("0.###", CultureInfo.InvariantCulture);
            string argumentos = $"-v error -y -ss {tiempo} -i \"{archivo}\" -frames:v 1 -vf scale={ancho}:-2:flags=bicubic \"{salida}\"";

            string mensajes = Ejecutar(ffmpeg, argumentos, out _);
            try
            {
                if (!File.Exists(salida))
                {
                    error = string.IsNullOrWhiteSpace(mensajes) ? "ffmpeg no ha generado el fotograma." : mensajes.Trim();
                    return null;
                }

                var textura = new Texture2D(2, 2, TextureFormat.RGBA32, false, false)
                {
                    name = "Fotograma " + Path.GetFileName(archivo) + " " + tiempo,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                textura.LoadImage(File.ReadAllBytes(salida));
                return textura;
            }
            finally
            {
                if (File.Exists(salida))
                    File.Delete(salida);
            }
        }

        /// <summary>Duración en segundos y tamaño en píxeles del vídeo, o false si no se pueden leer.</summary>
        public static bool LeerInformacion(string archivo, out double duracion, out int ancho, out int alto)
        {
            duracion = 0d;
            ancho = alto = 0;
            if (string.IsNullOrEmpty(archivo) || !File.Exists(archivo))
                return false;

            string clave = archivo + "|" + File.GetLastWriteTimeUtc(archivo).Ticks;
            if (s_info.TryGetValue(clave, out var guardada))
            {
                (duracion, ancho, alto) = guardada;
                return true;
            }

            string ffprobe = RutaFfprobe;
            if (ffprobe == null)
                return false;

            Ejecutar(ffprobe, $"-v error -select_streams v:0 -show_entries stream=width,height:format=duration -of default=noprint_wrappers=1 \"{archivo}\"", out string texto);
            foreach (string linea in texto.Split('\n'))
            {
                string[] partes = linea.Trim().Split('=');
                if (partes.Length != 2)
                    continue;
                if (partes[0] == "width")
                    int.TryParse(partes[1], out ancho);
                else if (partes[0] == "height")
                    int.TryParse(partes[1], out alto);
                else if (partes[0] == "duration")
                    double.TryParse(partes[1], NumberStyles.Float, CultureInfo.InvariantCulture, out duracion);
            }

            if (duracion <= 0d || ancho <= 0 || alto <= 0)
                return false;

            s_info[clave] = (duracion, ancho, alto);
            return true;
        }

        private static string Ejecutar(string programa, string argumentos, out string salidaEstandar)
        {
            var info = new ProcessStartInfo(programa, argumentos)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };

            using Process proceso = Process.Start(info);
            if (proceso == null)
            {
                salidaEstandar = "";
                return "No se ha podido arrancar " + programa;
            }

            var lecturaSalida = proceso.StandardOutput.ReadToEndAsync();
            string errores = proceso.StandardError.ReadToEnd();
            if (!proceso.WaitForExit(EsperaMaxima))
            {
                proceso.Kill();
                salidaEstandar = "";
                return "ffmpeg ha tardado demasiado.";
            }

            salidaEstandar = lecturaSalida.Result;
            return errores;
        }
    }
}
