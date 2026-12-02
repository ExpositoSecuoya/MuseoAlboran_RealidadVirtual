using System;
using System.IO;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Genera medios provisionales para probar la experiencia sin el montaje final: vídeo con
    /// colores por orientación, un tono por idioma y subtítulos cortos. No sobrescribe nada que
    /// ya exista, así que los medios reales que se copien a estas rutas quedan a salvo.
    /// </summary>
    public static class TestMediaGenerator
    {
        private const int Ancho = 1920;
        private const int Alto = 960;
        private const int Fps = 30;
        private const int Segundos = 20;
        private const int FrecuenciaAudio = 48000;

        // Los tonos no necesitan más calidad y así un vídeo largo no llena el proyecto de audio.
        private const int FrecuenciaAudioLarga = 16000;

        private const string RutaVideo = "Assets/StreamingAssets/videos/experiencia.mp4";
        private const string CarpetaAudio = "Assets/VR360/Audio";
        private const string CarpetaSubtitulos = "Assets/VR360/Subtitles";
        private const string RutaClic = "Assets/VR360/UI/clic.wav";

        private static readonly string[] Codigos = { "es", "en", "fr", "ru", "zh", "ja", "ko", "ar" };

        private static readonly string[][] Frases =
        {
            new[] { "Bienvenido a esta experiencia.", "Mira a tu alrededor con calma.", "Este es un subtítulo de prueba.", "El vídeo volverá a empezar." },
            new[] { "Welcome to this experience.", "Take your time and look around.", "This is a test subtitle.", "The video will start again." },
            new[] { "Bienvenue dans cette expérience.", "Regardez autour de vous.", "Ceci est un sous-titre de test.", "La vidéo va recommencer." },
            new[] { "Добро пожаловать.", "Спокойно осмотритесь вокруг.", "Это тестовый субтитр.", "Видео начнётся снова." },
            new[] { "欢迎来到这段体验。", "请慢慢环顾四周。", "这是一条测试字幕。", "视频将重新开始。" },
            new[] { "この体験へようこそ。", "ゆっくり周りを見てください。", "これはテスト字幕です。", "動画はもう一度始まります。" },
            new[] { "이 체험에 오신 것을 환영합니다.", "천천히 주위를 둘러보세요.", "테스트 자막입니다.", "영상이 다시 시작됩니다." },
            new[] { "مرحبا بكم في هذه التجربة.", "انظروا حولكم بهدوء.", "هذه ترجمة تجريبية.", "سيبدأ الفيديو من جديد." }
        };

        [MenuItem("VR360/Pruebas/Generar medios de prueba")]
        public static void Generar()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RutaVideo));
            Directory.CreateDirectory(CarpetaAudio);
            Directory.CreateDirectory(CarpetaSubtitulos);
            Directory.CreateDirectory(Path.GetDirectoryName(RutaClic));

            if (!File.Exists(RutaVideo))
                GenerarVideo();

            for (int i = 0; i < Codigos.Length; i++)
            {
                string rutaAudio = $"{CarpetaAudio}/experiencia_{Codigos[i]}.wav";
                if (!File.Exists(rutaAudio))
                    File.WriteAllBytes(rutaAudio, CrearWavTono(i, Segundos, FrecuenciaAudio));

                string rutaSrt = $"{CarpetaSubtitulos}/experiencia_{Codigos[i]}.srt";
                if (!File.Exists(rutaSrt))
                    File.WriteAllText(rutaSrt, CrearSrt(Frases[i], Segundos), new UTF8Encoding(false));
            }

            if (!File.Exists(RutaClic))
                File.WriteAllBytes(RutaClic, CrearWavClic());

            AssetDatabase.Refresh();
            Debug.Log("[VR360] Medios de prueba listos.");
        }

        /// <summary>
        /// Adapta los audios y subtítulos de prueba a la duración de un vídeo real. Sobrescribe lo
        /// que haya en sus rutas, por eso no tiene menú: los medios reales nunca deben pasar por aquí.
        /// </summary>
        public static void AdaptarPruebasADuracion(double segundos)
        {
            for (int i = 0; i < Codigos.Length; i++)
            {
                File.WriteAllBytes($"{CarpetaAudio}/experiencia_{Codigos[i]}.wav", CrearWavTono(i, segundos, FrecuenciaAudioLarga));
                File.WriteAllText($"{CarpetaSubtitulos}/experiencia_{Codigos[i]}.srt", CrearSrt(Frases[i], segundos), new UTF8Encoding(false));
            }

            AssetDatabase.Refresh();
            Debug.Log($"[VR360] Audios y subtítulos de prueba adaptados a {segundos:F2} s.");
        }

        private static void GenerarVideo()
        {
            var atributos = new VideoTrackAttributes
            {
                frameRate = new MediaRational(Fps),
                width = Ancho,
                height = Alto,
                includeAlpha = false,
                bitRateMode = VideoBitrateMode.High
            };

            var textura = new Texture2D(Ancho, Alto, TextureFormat.RGBA32, false);
            var fondo = new Color32[Ancho * Alto];
            DibujarFondo(fondo);

            try
            {
                using (var codificador = new MediaEncoder(RutaVideo, atributos))
                {
                    int totalFrames = Fps * Segundos;
                    for (int frame = 0; frame < totalFrames; frame++)
                    {
                        NativeArray<Color32> pixeles = textura.GetRawTextureData<Color32>();
                        pixeles.CopyFrom(fondo);
                        DibujarProgreso(pixeles, (float)frame / totalFrames);
                        codificador.AddFrame(textura);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(textura);
            }
        }

        // Cuatro colores según la orientación, con el centro de la imagen en verde (frente),
        // y una rejilla cada 30 grados para comprobar la proyección en las gafas.
        private static void DibujarFondo(Color32[] pixeles)
        {
            var colores = new[]
            {
                new Color32(20, 110, 60, 255),
                new Color32(30, 60, 140, 255),
                new Color32(140, 40, 40, 255),
                new Color32(150, 120, 20, 255)
            };

            int celda = Ancho / 12;
            for (int y = 0; y < Alto; y++)
            {
                for (int x = 0; x < Ancho; x++)
                {
                    // Sector centrado en la mitad de la imagen: frente, derecha, detrás, izquierda.
                    float grados = ((float)x / Ancho * 360f + 180f + 45f) % 360f;
                    Color32 color = colores[(int)(grados / 90f) % 4];
                    if (x % celda < 3 || y % celda < 3)
                        color = new Color32(235, 235, 235, 255);
                    pixeles[y * Ancho + x] = color;
                }
            }
        }

        // Barra blanca que recorre el horizonte una vez por bucle.
        private static void DibujarProgreso(NativeArray<Color32> pixeles, float progreso)
        {
            int centro = (int)(progreso * Ancho);
            for (int y = Alto / 2 - 60; y < Alto / 2 + 60; y++)
            {
                for (int x = centro - 12; x < centro + 12; x++)
                    pixeles[y * Ancho + (x + Ancho) % Ancho] = new Color32(255, 255, 255, 255);
            }
        }

        // Las frases se repiten cada 5 segundos hasta cubrir toda la duración.
        private static string CrearSrt(string[] frases, double segundos)
        {
            var texto = new StringBuilder();
            int total = (int)((segundos - 4.5d) / 5d);
            for (int i = 0; i < total; i++)
            {
                int inicio = 1 + i * 5;
                texto.Append(i + 1).Append('\n');
                texto.Append($"{MarcaTiempo(inicio)} --> {MarcaTiempo(inicio + 3.5d)}\n");
                texto.Append(frases[i % frases.Length]).Append("\n\n");
            }

            return texto.ToString();
        }

        private static string MarcaTiempo(double segundos)
        {
            TimeSpan tiempo = TimeSpan.FromSeconds(segundos);
            return $"{(int)tiempo.TotalHours:00}:{tiempo.Minutes:00}:{tiempo.Seconds:00},{tiempo.Milliseconds:000}";
        }

        // Un tono distinto por idioma con un pitido cada segundo para notar el avance.
        private static byte[] CrearWavTono(int indiceIdioma, double segundos, int frecuenciaMuestreo)
        {
            double frecuencia = 196d * Math.Pow(2d, indiceIdioma * 2d / 12d);
            var muestras = new float[(int)Math.Round(segundos * frecuenciaMuestreo)];
            for (int i = 0; i < muestras.Length; i++)
            {
                double t = (double)i / frecuenciaMuestreo;
                double fraccion = t - Math.Floor(t);
                double pitido = fraccion < 0.04d ? 0.25d * Math.Sin(2d * Math.PI * 1000d * t) : 0d;
                muestras[i] = (float)(0.18d * Math.Sin(2d * Math.PI * frecuencia * t) + pitido);
            }

            return CrearWav(muestras, frecuenciaMuestreo);
        }

        private static byte[] CrearWavClic()
        {
            var muestras = new float[FrecuenciaAudio * 40 / 1000];
            for (int i = 0; i < muestras.Length; i++)
            {
                float t = (float)i / FrecuenciaAudio;
                muestras[i] = 0.5f * Mathf.Exp(-t * 150f) * Mathf.Sin(2f * Mathf.PI * 1400f * t);
            }

            return CrearWav(muestras, FrecuenciaAudio);
        }

        private static byte[] CrearWav(float[] muestras, int frecuenciaMuestreo)
        {
            using (var memoria = new MemoryStream())
            using (var escritor = new BinaryWriter(memoria))
            {
                int bytesDatos = muestras.Length * 2;
                escritor.Write(Encoding.ASCII.GetBytes("RIFF"));
                escritor.Write(36 + bytesDatos);
                escritor.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                escritor.Write(16);
                escritor.Write((short)1);
                escritor.Write((short)1);
                escritor.Write(frecuenciaMuestreo);
                escritor.Write(frecuenciaMuestreo * 2);
                escritor.Write((short)2);
                escritor.Write((short)16);
                escritor.Write(Encoding.ASCII.GetBytes("data"));
                escritor.Write(bytesDatos);
                foreach (float muestra in muestras)
                    escritor.Write((short)(Mathf.Clamp(muestra, -1f, 1f) * short.MaxValue));
                escritor.Flush();
                return memoria.ToArray();
            }
        }
    }
}
