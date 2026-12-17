using System;
using System.Collections.Generic;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Pompa de jabón en 3D con la presentadora dentro, en vídeo con transparencia. Está en pantalla
    /// siempre que hay locución: un tramo por cada bloque del guion en el que habla. En cada tramo aparece
    /// (hinchándose o llegando volando), flota mientras habla y se va (estallando o volando hacia donde
    /// sigue el viaje, como en los transportes del guion).
    /// La pompa se dibuja encima de la presentadora: su centro casi no tapa y el borde, los reflejos y los
    /// brillos quedan por delante, como en una pompa de verdad.
    /// </summary>
    public class PompaPresentadora : Aparicion
    {
        private static readonly int IdOpacidad = Shader.PropertyToID("_Opacidad");
        private static readonly int IdFase = Shader.PropertyToID("_Fase");

        public enum Entrada
        {
            [Tooltip("Aparece en su sitio hinchándose con un pequeño rebote.")]
            Hinchar,
            [Tooltip("Llega volando desde el punto «Desde» y frena en su sitio.")]
            LlegarVolando
        }

        public enum Salida
        {
            [Tooltip("Crece de golpe y se desvanece en su sitio.")]
            Estallar,
            [Tooltip("Acelera hacia el punto «Hacia» y se desvanece al alejarse.")]
            IrseVolando
        }

        /// <summary>Un bloque del guion con locución. Los segundos son del vídeo 360.</summary>
        [Serializable]
        public class Tramo
        {
            [Tooltip("Sección del guion, solo para orientarse.")]
            public string nombre;

            [Tooltip("Primer segundo con voz en cualquiera de los idiomas de referencia. La pompa ya está entera entonces.")]
            [Min(0f)] public float inicioVoz;

            [Tooltip("Último segundo con voz en cualquiera de los idiomas de referencia. La pompa sigue entera hasta entonces.")]
            [Min(0f)] public float finVoz;

            public Entrada entrada = Entrada.Hinchar;

            [Tooltip("Segundos que dura la entrada.")]
            [Min(0f)] public float duracionEntrada = 0.8f;

            [Tooltip("Punto desde el que llega volando, en el espacio del director (los ojos del usuario; +Z es el frente del 360).")]
            public Vector3 desde = new Vector3(0f, 0.5f, 6f);

            public Salida salida = Salida.Estallar;

            [Tooltip("Segundos que dura la salida.")]
            [Min(0f)] public float duracionSalida = 0.8f;

            [Tooltip("Punto hacia el que se va volando, en el espacio del director.")]
            public Vector3 hacia = new Vector3(0f, 0.5f, 6f);

            [Tooltip("Segundo del vídeo de la presentadora que se ve cuando empieza a hablar en este tramo. Con -1, el mismo segundo del 360 (un vídeo de la presentadora tan largo como el 360).")]
            public float inicioVideoVoz = -1f;
        }

        /// <summary>Tramos de locución de un idioma, copiados de su pista de locución en la Timeline.</summary>
        [Serializable]
        public class TramosIdioma
        {
            [Tooltip("Código del idioma, como en la base de datos de idiomas.")]
            public string codigo;

            public List<Tramo> tramos = new List<Tramo>();
        }

        [Header("Locución")]
        [Tooltip("Tramos en los que habla, en orden: los de la vista previa del Editor y los que se usan si el idioma elegido no tiene los suyos. Si está vacío se usa el único tramo de arriba (Inicio y Duración).")]
        [SerializeField] private List<Tramo> tramos = new List<Tramo>();

        [Tooltip("Tramos de cada idioma. Los rellena la Timeline del Editor (grupo Locuciones); en juego se usan los del idioma elegido.")]
        [SerializeField] private List<TramosIdioma> tramosPorIdioma = new List<TramosIdioma>();

        [Tooltip("Segundos que la pompa ya está entera antes de que empiece la voz.")]
        [SerializeField, Min(0f)] private float margenAntesVoz = 0.3f;

        [Tooltip("Segundos que la pompa sigue entera después de la voz.")]
        [SerializeField, Min(0f)] private float margenDespuesVoz = 0.5f;

        [Tooltip("Duración del vídeo 360 en segundos: ningún tramo pasa de ahí y, si hace falta, la salida del último empieza antes. 0 = sin límite. La rellena el botón del Inspector.")]
        [SerializeField, Min(0f)] private float finVideo360 = 0f;

        [Tooltip("Idiomas con subtítulos reales para calcular los tramos con el botón del Inspector. Los subtítulos de prueba (una frase cada pocos segundos) no sirven.")]
        [SerializeField] private string[] idiomasReferencia = { "es", "en" };

        [Header("Pompa")]
        [Tooltip("Esfera de la pompa (malla de radio 0,5).")]
        [SerializeField] private Renderer pompa;

        [Tooltip("Superficie (un quad) con el vídeo de la presentadora.")]
        [SerializeField] private Transform presentadora;

        [Tooltip("Diámetro de la pompa en metros.")]
        [SerializeField, Min(0.05f)] private float diametro = 0.6f;

        [Tooltip("Ancho de la presentadora respecto al diámetro de la pompa.")]
        [SerializeField, Range(0.3f, 1.2f)] private float tamanoPresentadora = 0.92f;

        [Tooltip("Alto entre ancho de la imagen visible del vídeo de la presentadora. La rellena la herramienta del Editor.")]
        [SerializeField, Min(0.05f)] private float proporcion = 1f;

        [Tooltip("Cuánto crece la pompa al estallar, respecto a su tamaño.")]
        [SerializeField, Range(0f, 1f)] private float crecimientoEstallido = 0.25f;

        [Tooltip("Metros que sube y baja mientras flota.")]
        [SerializeField, Min(0f)] private float amplitudFlotar = 0.012f;

        [Tooltip("Segundos de cada vaivén.")]
        [SerializeField, Min(0.5f)] private float periodoFlotar = 4.5f;

        [Tooltip("Metros que se curva hacia arriba la trayectoria al volar, para que no sea una línea recta.")]
        [SerializeField, Min(0f)] private float curvaVuelo = 0.25f;

        [Tooltip("Cuánto se estira la pompa en la dirección del vuelo a toda velocidad.")]
        [SerializeField, Range(0f, 0.5f)] private float estiramientoVuelo = 0.12f;

        [Header("Estela (opcional)")]
        [Tooltip("Partículas que dejan una estela de gotitas mientras vuela. Se emiten solo durante los vuelos.")]
        [SerializeField] private ParticleSystem estela;

        [Header("Sonido (opcional)")]
        [SerializeField] private AudioSource fuenteSonido;
        [SerializeField] private AudioClip sonidoAparecer;
        [SerializeField] private AudioClip sonidoEstallido;
        [SerializeField] private AudioClip sonidoVuelo;

        private MaterialPropertyBlock _bloque;
        private Transform _cabeza;
        private int _frameEnSuSitio = -10;
        private float _fase;
        private int _tramoSonoEntrada = -1;
        private int _tramoSonoSalida = -1;
        private SceneManager _sm;
        [NonSerialized] private List<Tramo> _tramosEnUso;

        /// <summary>Tramos que se están usando: los del idioma elegido en juego, o los de la vista previa.</summary>
        private List<Tramo> TramosEnUso => _tramosEnUso ?? tramos;

        public float Proporcion
        {
            get => proporcion;
            set => proporcion = value;
        }

        public IReadOnlyList<Tramo> Tramos => tramos;
        public IReadOnlyList<TramosIdioma> TramosPorIdioma => tramosPorIdioma;
        public string[] IdiomasReferencia => idiomasReferencia;

        /// <summary>
        /// Centro (sin el vaivén de flotar) y radio de la pompa en el mundo. Devuelve true solo si está entera
        /// en su sitio, ni entrando ni saliendo. Lo usan los subtítulos para colocarse debajo.
        /// </summary>
        public bool EstaEnSuSitio(out Vector3 centro, out float radio)
        {
            centro = transform.position;
            radio = diametro * 0.5f * transform.lossyScale.x;
            return Application.isPlaying && Time.frameCount - _frameEnSuSitio <= 1;
        }

        protected override int NumeroVentanas => TramosEnUso.Count > 0 ? TramosEnUso.Count : base.NumeroVentanas;

        protected override Ventana ObtenerVentana(int indice)
        {
            List<Tramo> enUso = TramosEnUso;
            if (enUso.Count == 0)
                return base.ObtenerVentana(indice);

            Tramo tramo = enUso[indice];
            float inicioVentana = Mathf.Max(0f, tramo.inicioVoz - margenAntesVoz - tramo.duracionEntrada);
            float inicioVideoVoz = tramo.inicioVideoVoz >= 0f ? tramo.inicioVideoVoz : tramo.inicioVoz;
            float finVentana = tramo.finVoz + margenDespuesVoz + tramo.duracionSalida;
            if (finVideo360 > 0f)
                finVentana = Mathf.Min(finVentana, finVideo360 - 0.05f);
            return new Ventana
            {
                indice = indice,
                inicio = inicioVentana,
                fin = Mathf.Max(finVentana, inicioVentana + tramo.duracionEntrada + 0.1f),
                entrada = tramo.duracionEntrada,
                salida = tramo.duracionSalida,
                inicioVideo = Mathf.Max(0f, inicioVideoVoz - (tramo.inicioVoz - inicioVentana))
            };
        }

        public override void Inicializar()
        {
            _fase = UnityEngine.Random.value * 50f;
            _tramoSonoEntrada = -1;
            _tramoSonoSalida = -1;
            Emitir(false);

            if (Application.isPlaying && _sm == null)
            {
                _sm = SceneManager.Instancia;
                if (_sm != null)
                {
                    _sm.OnIdiomaCambiado += UsarIdioma;
                    _sm.OnEstadoCambiado += AlCambiarEstado;
                    UsarIdioma(_sm.IdiomaActual);
                }
            }

            base.Inicializar();
        }

        private void OnDestroy()
        {
            if (_sm == null)
                return;

            _sm.OnIdiomaCambiado -= UsarIdioma;
            _sm.OnEstadoCambiado -= AlCambiarEstado;
        }

        private void AlCambiarEstado(Estado anterior, Estado nuevo)
        {
            if (nuevo == Estado.Reproduciendo)
                UsarIdioma(_sm.IdiomaActual);
        }

        /// <summary>Usa los tramos de ese idioma; si no los tiene, los de «es» y, si tampoco, la lista general.</summary>
        private void UsarIdioma(LanguageEntry idioma)
        {
            List<Tramo> elegidos = BuscarTramos(idioma != null ? idioma.codigo : null) ?? BuscarTramos("es");
            if (elegidos == _tramosEnUso)
                return;

            _tramosEnUso = elegidos;
            _tramoSonoEntrada = -1;
            _tramoSonoSalida = -1;
        }

        private List<Tramo> BuscarTramos(string codigo)
        {
            if (string.IsNullOrEmpty(codigo))
                return null;
            foreach (TramosIdioma idioma in tramosPorIdioma)
                if (idioma.codigo == codigo && idioma.tramos.Count > 0)
                    return idioma.tramos;
            return null;
        }

        /// <summary>
        /// Sustituye los tramos enteros (lo usa la Timeline del Editor, donde cada tramo es un clip). Devuelve
        /// true si ha cambiado algo.
        /// </summary>
        public bool EstablecerTramos(IList<Tramo> nuevos)
        {
            bool igual = nuevos.Count == tramos.Count;
            for (int i = 0; igual && i < nuevos.Count; i++)
                igual = JsonUtility.ToJson(nuevos[i]) == JsonUtility.ToJson(tramos[i]);
            if (igual)
                return false;

            tramos = new List<Tramo>(nuevos);
            tramos.Sort((a, b) => a.inicioVoz.CompareTo(b.inicioVoz));
            return true;
        }

        /// <summary>
        /// Sustituye los tramos de un idioma (lo usa la Timeline del Editor, con la pista de locución de cada
        /// subgrupo de idioma). Devuelve true si ha cambiado algo.
        /// </summary>
        public bool EstablecerTramos(string codigo, IList<Tramo> nuevos)
        {
            TramosIdioma idioma = tramosPorIdioma.Find(t => t.codigo == codigo);
            if (idioma == null)
            {
                idioma = new TramosIdioma { codigo = codigo };
                tramosPorIdioma.Add(idioma);
            }
            else
            {
                bool igual = nuevos.Count == idioma.tramos.Count;
                for (int i = 0; igual && i < nuevos.Count; i++)
                    igual = JsonUtility.ToJson(nuevos[i]) == JsonUtility.ToJson(idioma.tramos[i]);
                if (igual)
                    return false;
            }

            idioma.tramos = new List<Tramo>(nuevos);
            idioma.tramos.Sort((a, b) => a.inicioVoz.CompareTo(b.inicioVoz));
            return true;
        }

        /// <summary>Quita los tramos de los idiomas que ya no están en la lista. Devuelve true si ha quitado alguno.</summary>
        public bool QuitarIdiomasSalvo(ICollection<string> codigos)
        {
            return tramosPorIdioma.RemoveAll(t => !codigos.Contains(t.codigo)) > 0;
        }

        /// <summary>
        /// Sustituye los tramos por bloques de voz (inicio y fin en segundos del 360). Si el número de
        /// bloques no cambia, conserva las animaciones de cada tramo y solo actualiza los tiempos.
        /// Acorta entradas y salidas donde el hueco entre dos bloques no da para las dos.
        /// </summary>
        public void AjustarTramos(IList<Vector2> bloques, float duracion360 = 0f)
        {
            if (duracion360 > 0f)
                finVideo360 = duracion360;

            bool conservar = bloques.Count == tramos.Count;
            var nuevos = new List<Tramo>(bloques.Count);
            for (int i = 0; i < bloques.Count; i++)
            {
                Tramo tramo = conservar ? tramos[i] : new Tramo { nombre = $"Locución {i + 1}" };
                tramo.inicioVoz = bloques[i].x;
                tramo.finVoz = bloques[i].y;
                nuevos.Add(tramo);
            }

            for (int i = 0; i + 1 < nuevos.Count; i++)
            {
                Tramo actual = nuevos[i];
                Tramo siguiente = nuevos[i + 1];
                float disponible = siguiente.inicioVoz - margenAntesVoz - (actual.finVoz + margenDespuesVoz);
                float necesario = actual.duracionSalida + siguiente.duracionEntrada;
                if (necesario <= disponible || necesario <= 0f)
                    continue;

                float factor = Mathf.Max(0f, disponible - 0.05f) / necesario;
                actual.duracionSalida *= factor;
                siguiente.duracionEntrada *= factor;
            }

            tramos = nuevos;
        }

        /// <summary>
        /// Agrupa subtítulos de varios idiomas en bloques de voz: une lo que se solapa entre idiomas y
        /// separa donde nadie habla durante al menos <paramref name="huecoMinimo"/> segundos.
        /// </summary>
        public static List<Vector2> CalcularBloquesDeVoz(IEnumerable<List<EntradaSubtitulo>> idiomas, float huecoMinimo)
        {
            var frases = new List<Vector2>();
            foreach (List<EntradaSubtitulo> entradas in idiomas)
                foreach (EntradaSubtitulo entrada in entradas)
                    frases.Add(new Vector2((float)entrada.inicio, (float)entrada.fin));

            frases.Sort((a, b) => a.x.CompareTo(b.x));
            var bloques = new List<Vector2>();
            foreach (Vector2 frase in frases)
            {
                if (bloques.Count > 0 && frase.x - bloques[^1].y < huecoMinimo)
                    bloques[^1] = new Vector2(bloques[^1].x, Mathf.Max(bloques[^1].y, frase.y));
                else
                    bloques.Add(frase);
            }
            return bloques;
        }

        protected override void AplicarAparicion(float visible, bool saliendo, bool reproduciendo)
        {
            List<Tramo> enUso = TramosEnUso;
            Tramo tramo = enUso.Count > 0 ? enUso[VentanaActual.indice] : null;
            Entrada entrada = tramo != null ? tramo.entrada : Entrada.Hinchar;
            Salida salida = tramo != null ? tramo.salida : Salida.Estallar;

            float escala = 1f;
            float opacidadPompa = 1f;
            float opacidadPresentadora = 1f;
            Vector3 desplazamiento = Vector3.zero;
            Vector3 direccionVuelo = Vector3.zero;
            float velocidad = 0f;

            if (!saliendo)
            {
                if (entrada == Entrada.LlegarVolando)
                {
                    // Frena al llegar y se pasa un poco de su sitio antes de asentarse.
                    float avance = RebotarAlFinal(visible, 1.2f);
                    Vector3 origen = DesplazamientoHasta(tramo.desde);
                    desplazamiento = Trayectoria(origen, 1f - avance);
                    direccionVuelo = -origen;
                    velocidad = 1f - visible;
                    opacidadPompa = Mathf.Clamp01(visible * 4f);
                    opacidadPresentadora = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.9f, visible));
                }
                else
                {
                    // Se hincha con un pequeño rebote; la presentadora aparece cuando la pompa ya casi está.
                    escala = RebotarAlFinal(visible, 1.70158f);
                    opacidadPompa = Mathf.Clamp01(visible * 2f);
                    opacidadPresentadora = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, visible));
                }

                if (reproduciendo && _tramoSonoEntrada != VentanaActual.indice && visible < 0.5f)
                    Sonar(entrada == Entrada.LlegarVolando && sonidoVuelo != null ? sonidoVuelo : sonidoAparecer);
                _tramoSonoEntrada = VentanaActual.indice;
                if (visible >= 1f)
                {
                    _tramoSonoSalida = -1;
                    _frameEnSuSitio = Time.frameCount;
                }
            }
            else
            {
                float progreso = 1f - visible;
                if (salida == Salida.IrseVolando)
                {
                    // Arranca despacio y acelera; se desvanece en el último tramo del vuelo.
                    Vector3 destino = DesplazamientoHasta(tramo.hacia);
                    desplazamiento = Trayectoria(destino, progreso * progreso * progreso);
                    direccionVuelo = destino;
                    velocidad = progreso;
                    opacidadPompa = Mathf.Clamp01(visible * 3f);
                    opacidadPresentadora = opacidadPompa;
                }
                else
                {
                    // Estalla: crece de golpe y se desvanece, y la presentadora con ella.
                    escala = 1f + crecimientoEstallido * progreso;
                    opacidadPompa = visible * visible;
                    opacidadPresentadora = visible;
                }

                if (reproduciendo && _tramoSonoSalida != VentanaActual.indice)
                    Sonar(salida == Salida.IrseVolando && sonidoVuelo != null ? sonidoVuelo : sonidoEstallido);
                _tramoSonoSalida = VentanaActual.indice;
                _tramoSonoEntrada = -1;
            }

            Emitir(Application.isPlaying && velocidad > 0.05f && opacidadPompa > 0.2f);

            float altura = Application.isPlaying ? Mathf.Sin(Time.time * 2f * Mathf.PI / periodoFlotar) * amplitudFlotar : 0f;
            Vector3 posicion = desplazamiento + new Vector3(0f, altura, 0f);
            FijarPosicion(pompa != null ? pompa.transform : null, posicion);
            FijarPosicion(presentadora, posicion);
            if (estela != null)
                FijarPosicion(estela.transform, posicion);

            AplicarTamano(escala, direccionVuelo, velocidad);
            OrientarPresentadora();

            if (pompa != null)
            {
                _bloque ??= new MaterialPropertyBlock();
                pompa.GetPropertyBlock(_bloque);
                _bloque.SetFloat(IdOpacidad, opacidadPompa);
                _bloque.SetFloat(IdFase, _fase);
                pompa.SetPropertyBlock(_bloque);
            }

            if (video != null)
                video.FijarOpacidad(opacidadPresentadora);
        }

        /// <summary>Desplazamiento local desde su sitio hasta un punto del espacio del director.</summary>
        private Vector3 DesplazamientoHasta(Vector3 puntoDirector)
        {
            Transform director = transform.parent;
            Vector3 mundo = director != null ? director.TransformPoint(puntoDirector) : puntoDirector;
            return transform.InverseTransformPoint(mundo);
        }

        /// <summary>
        /// Punto del vuelo: con <paramref name="fraccion"/> 0 está en su sitio y con 1 en el extremo. Valores
        /// algo negativos la pasan un poco de su sitio (el rebote de la llegada). La curva la eleva a mitad de camino.
        /// </summary>
        private Vector3 Trayectoria(Vector3 extremo, float fraccion)
        {
            float curva = Mathf.Sin(Mathf.Clamp01(fraccion) * Mathf.PI) * curvaVuelo / Mathf.Max(0.01f, transform.lossyScale.y);
            return extremo * fraccion + Vector3.up * curva;
        }

        private void AplicarTamano(float escala, Vector3 direccionVuelo, float velocidad)
        {
            Vector3 tamano = Vector3.one * (diametro * escala);
            if (pompa != null)
            {
                // Se estira un poco en la dirección del vuelo, como una gota que avanza.
                float estirar = estiramientoVuelo * Mathf.Clamp01(velocidad) * (direccionVuelo.sqrMagnitude > 0.0001f ? 1f : 0f);
                if (estirar > 0.001f)
                {
                    Quaternion giro = Quaternion.FromToRotation(Vector3.forward, direccionVuelo.normalized);
                    pompa.transform.localRotation = giro;
                    tamano = new Vector3(diametro * escala * (1f - estirar * 0.5f), diametro * escala * (1f - estirar * 0.5f), diametro * escala * (1f + estirar));
                }
                else if (pompa.transform.localRotation != Quaternion.identity)
                {
                    pompa.transform.localRotation = Quaternion.identity;
                }
                FijarEscala(pompa.transform, tamano);
            }

            float anchoPresentadora = diametro * tamanoPresentadora * escala;
            FijarEscala(presentadora, new Vector3(anchoPresentadora, anchoPresentadora * proporcion, 1f));
        }

        /// <summary>
        /// La presentadora mira siempre a la cabeza del usuario desde donde esté en ese momento, también en
        /// pleno vuelo. Sin cabeza (vista previa del Editor), mira a los ojos que marca el director.
        /// </summary>
        private void OrientarPresentadora()
        {
            if (presentadora == null)
                return;

            Vector3? ojos = _cabeza != null ? _cabeza.position : transform.parent != null ? transform.parent.position : (Vector3?)null;
            if (ojos == null)
                return;

            Vector3 direccion = presentadora.position - ojos.Value;
            if (direccion.sqrMagnitude > 0.0001f)
                presentadora.rotation = Quaternion.LookRotation(direccion, Vector3.up);
        }

        protected override Vector3 OjosParaOrientar(Transform cabeza)
        {
            _cabeza = cabeza;
            return base.OjosParaOrientar(cabeza);
        }

        private void OnEnable()
        {
            Application.onBeforeRender += AlIrADibujar;
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= AlIrADibujar;
        }

        // Justo antes de dibujar, con la pose más reciente de las gafas: así no se queda un fotograma atrás al girar la cabeza.
        private void AlIrADibujar()
        {
            if (_cabeza != null && presentadora != null && Application.isPlaying)
                OrientarPresentadora();
        }

        private void Emitir(bool emitir)
        {
            if (estela == null)
                return;

            ParticleSystem.EmissionModule emision = estela.emission;
            if (emision.enabled != emitir)
                emision.enabled = emitir;
        }

        private void Sonar(AudioClip sonido)
        {
            if (fuenteSonido != null && sonido != null)
                fuenteSonido.PlayOneShot(sonido);
        }

        // Curva que pasa un poco de 1 antes de asentarse; cuanto mayor el rebote, más se pasa.
        private static float RebotarAlFinal(float t, float rebote)
        {
            float c3 = rebote + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + rebote * u * u;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            AplicarTamano(1f, Vector3.zero, 0f);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.7f, 0.86f, 1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, diametro * 0.5f * transform.lossyScale.x);
        }

        protected override void OnDrawGizmosSelected()
        {
            base.OnDrawGizmosSelected();
            Transform director = transform.parent;
            if (director == null)
                return;

            // Trayectorias de los vuelos: verde la llegada, naranja la salida.
            foreach (Tramo tramo in TramosEnUso)
            {
                if (tramo.entrada == Entrada.LlegarVolando)
                {
                    Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.8f);
                    Vector3 desde = director.TransformPoint(tramo.desde);
                    Gizmos.DrawLine(desde, transform.position);
                    Gizmos.DrawWireSphere(desde, 0.08f);
                }

                if (tramo.salida == Salida.IrseVolando)
                {
                    Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.8f);
                    Vector3 hacia = director.TransformPoint(tramo.hacia);
                    Gizmos.DrawLine(transform.position, hacia);
                    Gizmos.DrawWireSphere(hacia, 0.08f);
                }
            }
        }
    }
}
