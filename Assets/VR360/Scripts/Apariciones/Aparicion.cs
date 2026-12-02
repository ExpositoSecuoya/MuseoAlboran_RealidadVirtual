using System;
using System.Collections.Generic;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Algo que aparece en 3D en un momento del vídeo 360 y desaparece después: un panel de infografía,
    /// la pompa de la presentadora... Lo mueve el <see cref="DirectorApariciones"/> con el reloj del 360,
    /// así que funciona igual al saltar, pausar o volver a empezar el vídeo.
    /// Se coloca respecto al director, que marca dónde están los ojos del usuario.
    /// Por defecto se ve en un único tramo de tiempo; una aparición puede definir varios (ver
    /// <see cref="NumeroVentanas"/>), como la presentadora, que sale cada vez que habla.
    /// </summary>
    public abstract class Aparicion : MonoBehaviour
    {
        /// <summary>Un tramo de tiempo del vídeo 360 en el que se ve la aparición.</summary>
        protected struct Ventana
        {
            public int indice;
            public float inicio;
            public float fin;
            public float entrada;
            public float salida;
            public float inicioVideo;
        }

        [Header("Cuándo (segundos del vídeo 360)")]
        [Tooltip("Segundo del vídeo 360 en el que empieza a aparecer.")]
        [SerializeField, Min(0f)] protected float inicio = 10f;

        [Tooltip("Segundos que está en pantalla. Con 0 dura lo que su vídeo.")]
        [SerializeField, Min(0f)] protected float duracion = 0f;

        [Tooltip("Segundos que tarda en aparecer.")]
        [SerializeField, Min(0f)] protected float duracionEntrada = 0.5f;

        [Tooltip("Segundos que tarda en desaparecer, al final de su tiempo.")]
        [SerializeField, Min(0f)] protected float duracionSalida = 0.4f;

        [Tooltip("Segundos antes de aparecer en los que se empieza a preparar su vídeo, para que el primer fotograma esté listo a tiempo.")]
        [SerializeField, Min(0f)] private float anticipacion = 2f;

        [Header("Vídeo propio")]
        [Tooltip("Vídeo con transparencia que muestra (opcional).")]
        [SerializeField] protected VideoTransparente video;

        [Tooltip("Segundo de su propio vídeo que se ve justo al aparecer.")]
        [SerializeField, Min(0f)] private float inicioVideo = 0f;

        [Tooltip("Duración de su vídeo en segundos, para cuando la duración está a 0. La rellena la herramienta del Editor; en juego se usa la real en cuanto el vídeo se prepara.")]
        [SerializeField, Min(0f)] private float duracionVideo = 10f;

        [Tooltip("Si su vídeo es más corto que el tiempo en pantalla, vuelve a empezar en vez de quedarse en el último fotograma. Útil con vídeos de prueba.")]
        [SerializeField] private bool repetirVideo = false;

        /// <summary>Un sitio alrededor del usuario al que se mueve en un segundo del vídeo 360.</summary>
        [Serializable]
        public class Posicion
        {
            [Tooltip("Segundo del vídeo 360 en el que ya está aquí.")]
            [Min(0f)] public float segundo;

            [Tooltip("Grados alrededor del usuario: 0 = frente del 360, positivo a la derecha, negativo a la izquierda, ±180 detrás.")]
            [Range(-180f, 180f)] public float angulo;

            [Tooltip("Metros por encima (+) o por debajo (−) de los ojos.")]
            public float altura;

            [Tooltip("Metros desde el usuario, en horizontal.")]
            [Min(0.2f)] public float distancia = 1.7f;

            [Tooltip("Segundos que tarda en llegar aquí desde la posición anterior, rodeando al usuario; el movimiento acaba en su segundo. 0 = cambia de golpe.")]
            [Min(0f)] public float duracion = 1.5f;
        }

        [Header("Recorrido (dónde está en cada momento)")]
        [Tooltip("Posiciones alrededor del usuario a lo largo del vídeo 360. La primera vale desde el principio; cada una empieza a moverse en su segundo. Vacío = se queda donde está el objeto en la escena. Se editan con los botones del Inspector.")]
        [SerializeField] private List<Posicion> recorrido = new List<Posicion>();

        [Header("Orientación")]
        [Tooltip("Gira para quedar siempre de frente al usuario.")]
        [SerializeField] private bool mirarAlUsuario = true;

        // Sin serializar: al recompilar en el Editor la caché quedaría vacía y ya no se escondería nada.
        [NonSerialized] private Renderer[] _renderers;
        [NonSerialized] private bool _visible = true;

        /// <summary>Primer segundo en el que se ve, contando todos sus tramos.</summary>
        public float Inicio => NumeroVentanas > 0 ? ObtenerVentana(0).inicio : inicio;

        /// <summary>Último segundo en el que se ve, contando todos sus tramos.</summary>
        public float Fin => NumeroVentanas > 0 ? ObtenerVentana(NumeroVentanas - 1).fin : Inicio;

        public float InicioVideo => inicioVideo;
        public VideoTransparente Video => video;

        public float DuracionEfectiva
        {
            get
            {
                if (duracion > 0f)
                    return duracion;
                float delVideo = video != null && video.Preparado ? (float)video.Duracion : duracionVideo;
                return Mathf.Max(0.1f, delVideo - inicioVideo);
            }
        }

        /// <summary>Número de tramos en los que se ve. Ordenados por tiempo y sin solaparse.</summary>
        protected virtual int NumeroVentanas => 1;

        /// <summary>Tramo número <paramref name="indice"/>. Por defecto, el único definido por inicio y duración.</summary>
        protected virtual Ventana ObtenerVentana(int indice)
        {
            return new Ventana
            {
                indice = 0,
                inicio = inicio,
                fin = inicio + DuracionEfectiva,
                entrada = duracionEntrada,
                salida = duracionSalida,
                inicioVideo = inicioVideo
            };
        }

        /// <summary>Tramo en el que se está mostrando ahora; válido dentro de <see cref="AplicarAparicion"/>.</summary>
        protected Ventana VentanaActual { get; private set; }

        /// <summary>Segundos desde el inicio del tramo actual; válido dentro de <see cref="AplicarAparicion"/>.</summary>
        protected float TiempoEnVentana { get; private set; }

        public IReadOnlyList<Posicion> Recorrido => recorrido;
        public bool TieneRecorrido => recorrido.Count > 0;

        /// <summary>
        /// Punto (en el espacio del director, los ojos del usuario) donde está en ese segundo según el recorrido.
        /// Al pasar de una posición a otra rodea al usuario: interpola el ángulo, la altura y la distancia.
        /// </summary>
        public Vector3 PosicionEn(double tiempo)
        {
            if (recorrido.Count == 0)
                return transform.localPosition;

            // Cada posición es un keyframe: en su segundo ya está ahí. El movimiento desde la anterior
            // ocupa los «duración» segundos de justo antes (sin empezar antes que la anterior).
            int anterior = 0;
            for (int i = 1; i < recorrido.Count; i++)
                if (tiempo >= recorrido[i].segundo)
                    anterior = i;

            Posicion origen = recorrido[anterior];
            if (anterior + 1 >= recorrido.Count)
                return APunto(origen.angulo, origen.altura, origen.distancia);

            Posicion destino = recorrido[anterior + 1];
            float empieza = Mathf.Max(origen.segundo, destino.segundo - destino.duracion);
            if (tiempo < empieza || destino.segundo - empieza <= 0f)
                return APunto(origen.angulo, origen.altura, origen.distancia);

            float t = Mathf.SmoothStep(0f, 1f, (float)((tiempo - empieza) / (destino.segundo - empieza)));
            return APunto(Mathf.LerpAngle(origen.angulo, destino.angulo, t),
                Mathf.Lerp(origen.altura, destino.altura, t),
                Mathf.Lerp(origen.distancia, destino.distancia, t));
        }

        /// <summary>
        /// Guarda un punto del espacio del director como posición del recorrido en ese segundo. Si ya hay una
        /// a menos de medio segundo, la sustituye (conservando su duración).
        /// </summary>
        public void GuardarPosicion(float segundo, Vector3 puntoDirector)
        {
            Vector2 horizontal = new Vector2(puntoDirector.x, puntoDirector.z);
            var nueva = new Posicion
            {
                segundo = Mathf.Max(0f, segundo),
                angulo = Mathf.Atan2(puntoDirector.x, puntoDirector.z) * Mathf.Rad2Deg,
                altura = puntoDirector.y,
                distancia = Mathf.Max(0.2f, horizontal.magnitude)
            };

            int existente = recorrido.FindIndex(p => Mathf.Abs(p.segundo - segundo) < 0.5f);
            if (existente >= 0)
            {
                nueva.segundo = recorrido[existente].segundo;
                nueva.duracion = recorrido[existente].duracion;
                recorrido[existente] = nueva;
            }
            else
            {
                recorrido.Add(nueva);
            }
            OrdenarRecorrido();
        }

        /// <summary>
        /// Sustituye el recorrido entero (lo usa la Timeline del Editor, que es donde se edita). Devuelve true
        /// si ha cambiado algo.
        /// </summary>
        public bool EstablecerRecorrido(IList<Posicion> posiciones)
        {
            bool igual = posiciones.Count == recorrido.Count;
            for (int i = 0; igual && i < posiciones.Count; i++)
            {
                Posicion a = posiciones[i];
                Posicion b = recorrido[i];
                igual = Mathf.Approximately(a.segundo, b.segundo) && Mathf.Approximately(a.angulo, b.angulo) &&
                        Mathf.Approximately(a.altura, b.altura) && Mathf.Approximately(a.distancia, b.distancia) &&
                        Mathf.Approximately(a.duracion, b.duracion);
            }

            if (igual)
                return false;

            recorrido = new List<Posicion>(posiciones);
            OrdenarRecorrido();
            return true;
        }

        /// <summary>
        /// Fija cuándo se ve (lo usa la Timeline del Editor, que es donde se edita): segundo del 360 en el que
        /// empieza, segundos en pantalla y segundo de su vídeo al aparecer. Devuelve true si ha cambiado algo.
        /// </summary>
        public bool EstablecerTiempos(float nuevoInicio, float nuevaDuracion, float nuevoInicioVideo)
        {
            nuevoInicio = Mathf.Max(0f, nuevoInicio);
            nuevaDuracion = Mathf.Max(0f, nuevaDuracion);
            nuevoInicioVideo = Mathf.Max(0f, nuevoInicioVideo);
            if (Mathf.Approximately(inicio, nuevoInicio) && Mathf.Approximately(duracion, nuevaDuracion) &&
                Mathf.Approximately(inicioVideo, nuevoInicioVideo))
                return false;

            inicio = nuevoInicio;
            duracion = nuevaDuracion;
            inicioVideo = nuevoInicioVideo;
            return true;
        }

        /// <summary>
        /// Vista previa del Editor en un segundo del 360, con la animación de ese momento (entrando, entera,
        /// saliendo o escondida) y en su sitio del recorrido. No toca su vídeo propio. La usa la Timeline.
        /// </summary>
        public void PrevisualizarEn(double tiempo, Vector3 ojos)
        {
            if (recorrido.Count > 0)
                transform.localPosition = PosicionEn(tiempo);
            if (mirarAlUsuario)
                MirarA(ojos);

            if (!BuscarVentana(tiempo, 0f, 0f, out Ventana ventana) || Visibilidad(ventana, tiempo) <= 0f)
            {
                MostrarRenderers(false);
                return;
            }

            VentanaActual = ventana;
            TiempoEnVentana = (float)(tiempo - ventana.inicio);
            MostrarRenderers(true);
            AplicarAparicion(Visibilidad(ventana, tiempo), Saliendo(ventana, tiempo), false);
        }

        /// <summary>Quita la posición que haya a menos de medio segundo. Devuelve false si no había ninguna.</summary>
        public bool BorrarPosicion(float segundo)
        {
            return recorrido.RemoveAll(p => Mathf.Abs(p.segundo - segundo) < 0.5f) > 0;
        }

        private static Vector3 APunto(float angulo, float altura, float distancia)
        {
            float radianes = angulo * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radianes) * distancia, altura, Mathf.Cos(radianes) * distancia);
        }

        private void OrdenarRecorrido()
        {
            recorrido.Sort((a, b) => a.segundo.CompareTo(b.segundo));
        }

        protected virtual void OnValidate()
        {
            OrdenarRecorrido();
        }

        /// <summary>True si en ese segundo del 360 se ve (en cualquiera de sus tramos).</summary>
        public bool SeVeEn(double tiempo)
        {
            return BuscarVentana(tiempo, 0f, 0f, out _);
        }

        /// <summary>Segundo de su propio vídeo que corresponde a un segundo del 360.</summary>
        public double TiempoVideoEn(double tiempo)
        {
            Ventana ventana = BuscarVentana(tiempo, 0f, 0f, out Ventana encontrada) ? encontrada : ObtenerVentana(0);
            double tiempoVideo = tiempo - ventana.inicio + ventana.inicioVideo;
            if (repetirVideo)
            {
                double largo = video != null && video.Preparado ? video.Duracion : duracionVideo;
                if (largo > 0.1d && tiempoVideo >= largo)
                    tiempoVideo %= largo;
            }
            return Math.Max(0d, tiempoVideo);
        }

        /// <summary>Visibilidad (0 a 1) en un segundo del vídeo 360, con la entrada y la salida.</summary>
        public float VisibilidadEn(double tiempo)
        {
            return BuscarVentana(tiempo, 0f, 0f, out Ventana ventana) ? Visibilidad(ventana, tiempo) : 0f;
        }

        /// <summary>True si en ese segundo ya está desapareciendo.</summary>
        public bool SaliendoEn(double tiempo)
        {
            return BuscarVentana(tiempo, 0f, 0f, out Ventana ventana) && Saliendo(ventana, tiempo);
        }

        public virtual void Inicializar()
        {
            OcultarYa();
        }

        /// <summary>Lo llama el director cada frame con el tiempo del vídeo 360.</summary>
        /// <param name="activo">False fuera de la reproducción (menú, transición, ausencia): todo oculto.</param>
        public void Actualizar(double tiempo, bool activo, bool reproduciendo, Transform cabeza)
        {
            bool cerca = activo && BuscarVentana(tiempo, anticipacion, 0.25f, out _);
            if (video != null)
            {
                if (cerca)
                    video.Preparar();
                else
                    video.Detener();
            }

            if (!activo || !BuscarVentana(tiempo, 0f, 0f, out Ventana ventana))
            {
                MostrarRenderers(false);
                return;
            }

            float visible = Visibilidad(ventana, tiempo);
            if (visible <= 0f)
            {
                MostrarRenderers(false);
                return;
            }

            if (video != null)
                video.Sincronizar(TiempoVideoEn(tiempo), reproduciendo);
            if (recorrido.Count > 0)
                transform.localPosition = PosicionEn(tiempo);
            if (mirarAlUsuario && cabeza != null)
                MirarA(OjosParaOrientar(cabeza));

            VentanaActual = ventana;
            TiempoEnVentana = (float)(tiempo - ventana.inicio);
            MostrarRenderers(true);
            AplicarAparicion(visible, Saliendo(ventana, tiempo), reproduciendo);
        }

        /// <summary>Oculta al instante, sin animación, y detiene el vídeo.</summary>
        public void OcultarYa()
        {
            if (video != null)
                video.Detener();
            MostrarRenderers(false);
        }

        /// <summary>
        /// Vista previa del Editor: lo muestra entero y de frente al usuario. Siempre a su tamaño final, para
        /// colocarlo, y para no dejar guardada en la escena la escala a medio aparecer.
        /// </summary>
        public void VistaPrevia(Vector3 ojos)
        {
            MostrarRenderers(true);
            if (mirarAlUsuario)
                MirarA(ojos);
            VentanaActual = ObtenerVentana(0);
            TiempoEnVentana = VentanaActual.entrada + 0.01f;
            AplicarAparicion(1f, false, false);
        }

        /// <summary>Gira el objeto para que su eje Z apunte hacia fuera desde el usuario: su cara queda de frente.</summary>
        public void MirarA(Vector3 ojos)
        {
            Vector3 direccion = transform.position - ojos;
            if (direccion.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(direccion, Vector3.up);
        }

        /// <summary>Punto hacia el que se gira para quedar de frente. Por defecto, la cabeza del usuario.</summary>
        protected virtual Vector3 OjosParaOrientar(Transform cabeza)
        {
            return cabeza.position;
        }

        /// <summary>Aplica el aspecto para una visibilidad de 0 a 1.</summary>
        /// <param name="saliendo">True durante la salida, para animarla distinta de la entrada.</param>
        /// <param name="reproduciendo">False en la vista previa del Editor y con el vídeo en pausa.</param>
        protected abstract void AplicarAparicion(float visible, bool saliendo, bool reproduciendo);

        /// <summary>Busca el tramo que contiene ese segundo, ampliado por delante y por detrás con los márgenes.</summary>
        private bool BuscarVentana(double tiempo, float margenAntes, float margenDespues, out Ventana ventana)
        {
            int numero = NumeroVentanas;
            for (int i = 0; i < numero; i++)
            {
                Ventana candidata = ObtenerVentana(i);
                if (tiempo >= candidata.inicio - margenAntes && tiempo <= candidata.fin + margenDespues)
                {
                    ventana = candidata;
                    return true;
                }
            }

            ventana = default;
            return false;
        }

        private static float Visibilidad(Ventana ventana, double tiempo)
        {
            if (tiempo < ventana.inicio || tiempo > ventana.fin)
                return 0f;

            float entrada = ventana.entrada > 0f ? (float)((tiempo - ventana.inicio) / ventana.entrada) : 1f;
            float salida = ventana.salida > 0f ? (float)((ventana.fin - tiempo) / ventana.salida) : 1f;
            return Mathf.Clamp01(Mathf.Min(entrada, salida));
        }

        private static bool Saliendo(Ventana ventana, double tiempo)
        {
            return ventana.salida > 0f && tiempo > ventana.fin - ventana.salida &&
                   tiempo - ventana.inicio > ventana.entrada * 0.5f;
        }

        private void MostrarRenderers(bool visible)
        {
            if (visible == _visible && _renderers != null)
                return;

            _visible = visible;
            _renderers ??= GetComponentsInChildren<Renderer>(true);
            foreach (Renderer render in _renderers)
                render.enabled = visible;
        }

        protected static void FijarEscala(Transform objeto, Vector3 escala)
        {
            if (objeto != null && (objeto.localScale - escala).sqrMagnitude > 1e-10f)
                objeto.localScale = escala;
        }

        protected static void FijarPosicion(Transform objeto, Vector3 posicion)
        {
            if (objeto != null && (objeto.localPosition - posicion).sqrMagnitude > 1e-10f)
                objeto.localPosition = posicion;
        }

        protected virtual void OnDrawGizmosSelected()
        {
            if (transform.parent == null)
                return;

            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.6f);
            Gizmos.DrawLine(transform.parent.position, transform.position);

            // Recorrido: un punto por posición y el camino alrededor del usuario entre ellas.
            if (recorrido.Count == 0)
                return;

            Transform director = transform.parent;
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.9f);
            Vector3 anterior = director.TransformPoint(APunto(recorrido[0].angulo, recorrido[0].altura, recorrido[0].distancia));
            Gizmos.DrawWireSphere(anterior, 0.05f);
            for (int i = 1; i < recorrido.Count; i++)
            {
                Posicion origen = recorrido[i - 1];
                Posicion destino = recorrido[i];
                for (int paso = 1; paso <= 12; paso++)
                {
                    float t = paso / 12f;
                    Vector3 punto = director.TransformPoint(APunto(Mathf.LerpAngle(origen.angulo, destino.angulo, t),
                        Mathf.Lerp(origen.altura, destino.altura, t), Mathf.Lerp(origen.distancia, destino.distancia, t)));
                    Gizmos.DrawLine(anterior, punto);
                    anterior = punto;
                }
                Gizmos.DrawWireSphere(anterior, 0.05f);
            }
        }
    }
}
