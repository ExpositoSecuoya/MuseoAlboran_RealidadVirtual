using System.Collections.Generic;
using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Atrae la mirada hacia el menú. Si el usuario mira hacia otro lado, nacen pompitas de luz
    /// delante de sus ojos y lo rodean en horizontal, como un anillo, hasta llegar al menú, para que
    /// la vista las siga. Si el menú está casi detrás, se reparten por los dos lados. Cuando el menú
    /// ya está a la vista dejan de salir. Este script calcula el recorrido de cada partícula; el
    /// ParticleSystem solo las dibuja y lleva la cuenta de su vida.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class AtractorMirada : MonoBehaviour
    {
        [Header("Cuándo")]
        [Tooltip("Ángulo en grados entre la mirada y el menú a partir del cual empiezan a salir partículas.")]
        [SerializeField, Range(5f, 180f)] private float anguloActivar = 35f;

        [Tooltip("Ángulo en grados por debajo del cual dejan de salir, porque el menú ya está a la vista.")]
        [SerializeField, Range(0f, 180f)] private float anguloDesactivar = 20f;

        [Tooltip("Segundos tras aparecer el menú antes de que puedan empezar a salir, por si ya se está mirando.")]
        [SerializeField, Min(0f)] private float esperaInicial = 1f;

        [Header("Emisión")]
        [Tooltip("Partículas que nacen por segundo mientras el menú está fuera de la vista.")]
        [SerializeField, Min(0f)] private float particulasPorSegundo = 90f;

        [Tooltip("Apertura en grados del cono, centrado en la mirada, donde nacen las partículas.")]
        [SerializeField, Range(0f, 45f)] private float dispersion = 10f;

        [Tooltip("Tamaño mínimo y máximo de las partículas, en metros.")]
        [SerializeField] private Vector2 tamano = new Vector2(0.008f, 0.02f);

        [Header("Recorrido")]
        [Tooltip("Distancia en metros a la cabeza a la que nacen las partículas.")]
        [SerializeField, Min(0.1f)] private float distanciaInicio = 1f;

        [Tooltip("Velocidad del recorrido en grados por segundo alrededor de la cabeza.")]
        [SerializeField, Min(1f)] private float velocidadAngular = 50f;

        [Tooltip("Giro horizontal en grados a partir del cual el menú se considera detrás: las partículas se reparten y rodean al usuario por los dos lados.")]
        [SerializeField, Range(90f, 180f)] private float anguloRodear = 150f;

        [Tooltip("Parte del recorrido a partir de la cual las partículas se acercan al menú. Antes dan la vuelta a la distancia inicial, para no pasar cerca de la cara.")]
        [SerializeField, Range(0f, 1f)] private float inicioAcercamiento = 0.6f;

        [Tooltip("Duración mínima y máxima del recorrido de una partícula, en segundos.")]
        [SerializeField] private Vector2 duracionRecorrido = new Vector2(1.6f, 5f);

        [Tooltip("Amplitud en metros de la ondulación del recorrido.")]
        [SerializeField, Min(0f)] private float ondulacion = 0.04f;

        [Tooltip("Medio ancho y medio alto en metros de la zona del menú sobre la que se reparten al llegar.")]
        [SerializeField] private Vector2 zonaLlegada = new Vector2(0.25f, 0.1f);

        [Header("Aspecto")]
        [Tooltip("Color y opacidad máxima de las partículas.")]
        [SerializeField] private Color color = new Color(0.75f, 0.9f, 1f, 1f);

        [Tooltip("Parte del recorrido, al principio, en la que la partícula aparece.")]
        [SerializeField, Range(0.01f, 1f)] private float aparicion = 0.15f;

        [Tooltip("Parte del recorrido, al final, en la que la partícula se apaga.")]
        [SerializeField, Range(0.01f, 1f)] private float desaparicion = 0.25f;

        [Tooltip("Cuánto varía el tamaño al parpadear.")]
        [SerializeField, Range(0f, 1f)] private float parpadeo = 0.25f;

        [Tooltip("Segundos que tardan en apagarse las partículas que quedan cuando se oculta el menú.")]
        [SerializeField, Min(0.01f)] private float duracionApagado = 0.4f;

        private struct DatosParticula
        {
            public float rumboInicio;
            public float elevacionInicio;
            public float sentido;
            public Vector3 desplazamientoLlegada;
            public float fase;
            public float tamano;
        }

        private readonly Dictionary<uint, DatosParticula> _datos = new Dictionary<uint, DatosParticula>();
        private readonly HashSet<uint> _vivas = new HashSet<uint>();
        private readonly List<uint> _muertas = new List<uint>();
        private ParticleSystem _sistema;
        private ParticleSystem.Particle[] _particulas = new ParticleSystem.Particle[0];
        private Transform _cabeza;
        private Transform _objetivo;
        private bool _encendido;
        private bool _emitiendo;
        private float _tiempoEncendido;
        private float _acumulado;
        private float _reloj;
        private float _intensidad;
        private uint _siguienteSemilla = 1;

        /// <summary>True mientras salen partículas nuevas.</summary>
        public bool Emitiendo => _emitiendo;

        /// <param name="cabeza">Cámara del usuario.</param>
        /// <param name="objetivo">Centro de la zona a la que hay que mirar; su orientación reparte las llegadas.</param>
        public void Inicializar(Transform cabeza, Transform objetivo)
        {
            _sistema = GetComponent<ParticleSystem>();
            _cabeza = cabeza;
            _objetivo = objetivo;
        }

        /// <summary>Empieza a vigilar la mirada. Lo llama el menú al aparecer.</summary>
        public void Encender()
        {
            _encendido = true;
            _emitiendo = false;
            _tiempoEncendido = 0f;
            _intensidad = 1f;
            _sistema.Clear();
            _datos.Clear();
            _sistema.Play();
        }

        /// <summary>Deja de emitir y apaga en poco tiempo las partículas que quedan. Lo llama el menú al ocultarse.</summary>
        public void Apagar()
        {
            _encendido = false;
            _emitiendo = false;
        }

        /// <summary>Avanza el atractor. En juego lo llama LateUpdate; en el Editor sirve para vistas previas.</summary>
        public void Paso(float dt)
        {
            if (_sistema == null || _cabeza == null || _objetivo == null)
                return;

            _reloj += dt;
            _tiempoEncendido += dt;
            _intensidad = Mathf.MoveTowards(_intensidad, _encendido ? 1f : 0f, dt / duracionApagado);

            Vector3 cabeza = _cabeza.position;
            float angulo = Vector3.Angle(_cabeza.forward, _objetivo.position - cabeza);

            // Histéresis: empieza por encima de un ángulo y para por debajo de otro más pequeño.
            if (!_encendido || _tiempoEncendido < esperaInicial)
                _emitiendo = false;
            else if (angulo >= anguloActivar)
                _emitiendo = true;
            else if (angulo <= anguloDesactivar)
                _emitiendo = false;

            if (_emitiendo)
            {
                _acumulado += particulasPorSegundo * dt;
                while (_acumulado >= 1f)
                {
                    _acumulado -= 1f;
                    EmitirUna(cabeza, angulo);
                }
            }
            else
            {
                _acumulado = 0f;
            }

            MoverParticulas(cabeza);
        }

        private void LateUpdate()
        {
            Paso(Time.unscaledDeltaTime);
        }

        private void EmitirUna(Vector3 cabeza, float angulo)
        {
            // Dirección al azar dentro de un cono pequeño alrededor de la mirada.
            Vector3 adelante = _cabeza.forward;
            Vector3 eje = Quaternion.AngleAxis(Random.Range(0f, 360f), adelante) * _cabeza.right;
            Vector3 direccion = (Quaternion.AngleAxis(Random.Range(0f, dispersion), eje) * adelante).normalized;
            ARumboYElevacion(direccion, out float rumbo, out float elevacion);

            Vector3 desplazamiento = new Vector3(Random.Range(-zonaLlegada.x, zonaLlegada.x), Random.Range(-zonaLlegada.y, zonaLlegada.y), 0f);
            ARumboYElevacion(_objetivo.position + _objetivo.rotation * desplazamiento - cabeza, out float rumboFin, out _);

            // Gira por el lado más corto; si el menú está casi detrás, cada partícula elige un lado.
            float giro = Mathf.DeltaAngle(rumbo, rumboFin);
            float sentido = Mathf.Abs(giro) >= anguloRodear ? (Random.value < 0.5f ? -1f : 1f) : Mathf.Sign(giro);
            float recorrido = Mathf.Abs(GiroEnSentido(giro, sentido));

            var datos = new DatosParticula
            {
                rumboInicio = rumbo,
                elevacionInicio = elevacion,
                sentido = sentido,
                desplazamientoLlegada = desplazamiento,
                fase = Random.value * Mathf.PI * 2f,
                tamano = Random.Range(tamano.x, tamano.y)
            };

            // Cada partícula se reconoce por su semilla, para recuperar sus datos en cada frame.
            uint semilla = _siguienteSemilla++;
            if (_siguienteSemilla == 0)
                _siguienteSemilla = 1;
            _datos[semilla] = datos;

            var parametros = new ParticleSystem.EmitParams
            {
                position = cabeza + direccion * distanciaInicio,
                velocity = Vector3.zero,
                startLifetime = Mathf.Clamp(Mathf.Max(recorrido, angulo) / velocidadAngular, duracionRecorrido.x, duracionRecorrido.y),
                startSize = datos.tamano,
                startColor = new Color(color.r, color.g, color.b, 0f),
                randomSeed = semilla,
                applyShapeToPosition = false
            };
            _sistema.Emit(parametros, 1);
        }

        /// <summary>
        /// Coloca cada partícula en su recorrido alrededor de la cabeza: gira en horizontal desde donde
        /// nació hasta el menú, por el lado que eligió al nacer, mientras su altura pasa poco a poco
        /// de la inicial a la del menú. Da la vuelta a la distancia inicial y solo se acerca al menú
        /// en el último tramo. Se calcula desde la posición actual de la cabeza, así que sigue
        /// valiendo aunque el usuario se mueva.
        /// </summary>
        private void MoverParticulas(Vector3 cabeza)
        {
            int maximo = _sistema.main.maxParticles;
            if (_particulas.Length < maximo)
                _particulas = new ParticleSystem.Particle[maximo];

            int cantidad = _sistema.GetParticles(_particulas);
            _vivas.Clear();
            Vector3 centroObjetivo = _objetivo.position;
            Quaternion orientacionObjetivo = _objetivo.rotation;

            for (int i = 0; i < cantidad; i++)
            {
                ParticleSystem.Particle p = _particulas[i];
                if (!_datos.TryGetValue(p.randomSeed, out DatosParticula d))
                {
                    p.remainingLifetime = 0f;
                    _particulas[i] = p;
                    continue;
                }

                _vivas.Add(p.randomSeed);
                float t = Mathf.Clamp01(1f - p.remainingLifetime / Mathf.Max(0.001f, p.startLifetime));
                float k = t * t * (3f - 2f * t);

                Vector3 llegada = centroObjetivo + orientacionObjetivo * d.desplazamientoLlegada - cabeza;
                float distanciaFin = Mathf.Max(0.05f, llegada.magnitude);
                ARumboYElevacion(llegada, out float rumboFin, out float elevacionFin);
                float giro = GiroEnSentido(Mathf.DeltaAngle(d.rumboInicio, rumboFin), d.sentido);
                Vector3 direccion = DesdeRumboYElevacion(d.rumboInicio + giro * k, Mathf.Lerp(d.elevacionInicio, elevacionFin, k));

                float acercamiento = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inicioAcercamiento, 1f, t));
                float distancia = Mathf.Lerp(distanciaInicio, distanciaFin, acercamiento);

                // Ondulación perpendicular al recorrido, nula al nacer y al llegar.
                Vector3 lateral = Vector3.Cross(direccion, Vector3.up);
                lateral = lateral.sqrMagnitude < 0.0001f ? Vector3.right : lateral.normalized;
                Vector3 vertical = Vector3.Cross(lateral, direccion);
                float envolvente = Mathf.Sin(t * Mathf.PI);
                Vector3 ola = (lateral * Mathf.Sin(t * 9f + d.fase) + vertical * Mathf.Cos(t * 7f + d.fase)) * (ondulacion * envolvente);
                p.position = cabeza + direccion * distancia + ola;

                // Aparece al nacer, parpadea un poco y se apaga al llegar.
                float alfa = Mathf.Clamp01(t / aparicion) * Mathf.Clamp01((1f - t) / desaparicion) * _intensidad;
                p.startColor = new Color(color.r, color.g, color.b, color.a * alfa);
                p.startSize = d.tamano * (1f + parpadeo * Mathf.Sin(_reloj * 8f + d.fase));
                _particulas[i] = p;
            }

            _sistema.SetParticles(_particulas, cantidad);

            // Olvida los datos de las partículas que ya han muerto.
            _muertas.Clear();
            foreach (uint semilla in _datos.Keys)
            {
                if (!_vivas.Contains(semilla))
                    _muertas.Add(semilla);
            }

            foreach (uint semilla in _muertas)
                _datos.Remove(semilla);
        }

        /// <summary>Rumbo (giro horizontal, en grados) y elevación (en grados) de una dirección vista desde la cabeza.</summary>
        private static void ARumboYElevacion(Vector3 direccion, out float rumbo, out float elevacion)
        {
            rumbo = Mathf.Atan2(direccion.x, direccion.z) * Mathf.Rad2Deg;
            float longitud = direccion.magnitude;
            elevacion = longitud > 0.0001f ? Mathf.Asin(Mathf.Clamp(direccion.y / longitud, -1f, 1f)) * Mathf.Rad2Deg : 0f;
        }

        private static Vector3 DesdeRumboYElevacion(float rumbo, float elevacion)
        {
            float r = rumbo * Mathf.Deg2Rad;
            float e = elevacion * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(r) * Mathf.Cos(e));
        }

        /// <summary>Convierte un giro de -180 a 180 grados en el giro equivalente en el sentido indicado (+1 o -1).</summary>
        private static float GiroEnSentido(float giro, float sentido)
        {
            if (sentido > 0f && giro < 0f)
                return giro + 360f;
            if (sentido < 0f && giro > 0f)
                return giro - 360f;
            return giro;
        }
    }
}
