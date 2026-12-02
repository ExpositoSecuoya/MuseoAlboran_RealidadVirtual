using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace VR360
{
    /// <summary>
    /// Mano 3D que recorre las pompas haciendo el gesto de pulsar, para enseñar qué hay que hacer.
    /// Avisa con OnSenalar en el momento en que el índice toca cada pompa. La animación se maneja
    /// desde aquí fotograma a fotograma, así que el Animator del modelo no necesita controlador.
    /// </summary>
    public class ManoGuia : MonoBehaviour
    {
        private static readonly int IdOpacidad = Shader.PropertyToID("_Opacidad");

        [Tooltip("Animator del modelo de la mano.")]
        [SerializeField] private Animator animador;

        [Tooltip("Animación de pulsar con el índice.")]
        [SerializeField] private AnimationClip animacionPulsar;

        [Tooltip("Renderers de la mano, para el fundido.")]
        [SerializeField] private Renderer[] renderers;

        [Header("Animación")]
        [Tooltip("Segundo de la animación en el que ya está formado el gesto de señalar. La mano viaja con esta pose.")]
        [SerializeField, Min(0f)] private float tiempoInicio = 0.73f;

        [Tooltip("Segundo de la animación en el que el índice llega más lejos: ahí toca la pompa.")]
        [SerializeField, Min(0f)] private float tiempoPulsacion = 1.96f;

        [Tooltip("Segundo de la animación en el que la mano pasa a la siguiente pompa.")]
        [SerializeField, Min(0f)] private float tiempoFin = 2.44f;

        [Tooltip("Punta del índice en el espacio del modelo en el segundo de pulsación. Sirve para colocar la mano de forma que toque la pompa.")]
        [SerializeField] private Vector3 puntaEnPulsacion = new Vector3(0.001f, 0.843f, 0.564f);

        [Tooltip("Velocidad de la animación de pulsar.")]
        [SerializeField, Min(0.1f)] private float velocidad = 1.2f;

        [Tooltip("Segundos que tarda la mano en ir de una pompa a la siguiente.")]
        [SerializeField, Min(0.05f)] private float duracionViaje = 0.6f;

        [Tooltip("Cuánto entra la punta del índice en la pompa al pulsar, en metros.")]
        [SerializeField] private float profundidadPulsacion = 0.008f;

        [Tooltip("Duración en segundos de la aparición y desaparición de la mano.")]
        [SerializeField, Min(0.01f)] private float duracionFundido = 0.35f;

        /// <summary>Se emite cuando el índice toca una pompa.</summary>
        public event Action<Pompa> OnSenalar;

        private PlayableGraph _grafo;
        private AnimationClipPlayable _clip;
        private MaterialPropertyBlock _bloque;
        private IReadOnlyList<Pompa> _pompas;
        private int _indice;
        private bool _activa;
        private bool _visible;
        private float _opacidad;
        private bool _viajando;
        private float _progresoViaje;
        private Vector3 _origen;
        private float _tiempoClip;

        public void Inicializar(IReadOnlyList<Pompa> pompas)
        {
            _pompas = pompas;
            _bloque = new MaterialPropertyBlock();
            animador.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (!_grafo.IsValid())
            {
                _grafo = PlayableGraph.Create("ManoGuia");
                _grafo.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput salida = AnimationPlayableOutput.Create(_grafo, "Mano", animador);
                _clip = AnimationClipPlayable.Create(_grafo, animacionPulsar);
                salida.SetSourcePlayable(_clip);
                _grafo.Play();
            }

            _opacidad = 0f;
            AplicarOpacidad();
        }

        /// <summary>Empieza el recorrido desde la primera pompa, con la mano apareciendo.</summary>
        public void Empezar()
        {
            _activa = true;
            _visible = true;
            _opacidad = 0f;
            _indice = 0;
            ColocarEn(_indice, tiempoInicio);
            AplicarOpacidad();
        }

        /// <summary>Detiene el recorrido y oculta la mano con un fundido.</summary>
        public void Detener()
        {
            _activa = false;
            _visible = false;
        }

        /// <summary>Muestra u oculta la mano sin perder el recorrido.</summary>
        public void Mostrar(bool visible)
        {
            if (!_activa || _visible == visible)
                return;

            _visible = visible;

            // Al reaparecer sigue en la siguiente pompa, sin viajar desde donde se quedó.
            if (visible && _opacidad <= 0f)
            {
                _indice = (_indice + 1) % _pompas.Count;
                ColocarEn(_indice, tiempoInicio);
            }
        }

        /// <summary>Coloca la mano delante de una pompa en un instante de la animación. Sirve también para vistas previas.</summary>
        public void ColocarEn(int indice, float tiempoAnimacion)
        {
            if (_pompas == null || _pompas.Count == 0)
                return;

            _indice = indice;
            _viajando = false;
            _tiempoClip = tiempoAnimacion;
            transform.position = PosicionPara(_pompas[indice]);
            EvaluarAnimacion(tiempoAnimacion);
        }

        private void OnDestroy()
        {
            if (_grafo.IsValid())
                _grafo.Destroy();
        }

        private void Update()
        {
            if (_pompas == null || _pompas.Count == 0)
                return;

            float dt = Time.unscaledDeltaTime;
            _opacidad = Mathf.MoveTowards(_opacidad, _visible ? 1f : 0f, dt / duracionFundido);
            AplicarOpacidad();

            // Oculta del todo, la mano se queda quieta hasta que vuelva.
            if (!_activa || _opacidad <= 0f)
                return;

            if (_viajando)
            {
                _progresoViaje += dt / duracionViaje;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_progresoViaje));
                transform.position = Vector3.Lerp(_origen, PosicionPara(_pompas[_indice]), k);

                // Durante el viaje la animación vuelve hacia atrás: la mano se retira y avanza a la vez.
                EvaluarAnimacion(Mathf.Lerp(tiempoFin, tiempoInicio, k));
                if (_progresoViaje >= 1f)
                {
                    _viajando = false;
                    _tiempoClip = tiempoInicio;
                }

                return;
            }

            float anterior = _tiempoClip;
            _tiempoClip += dt * velocidad;
            if (anterior < tiempoPulsacion && _tiempoClip >= tiempoPulsacion)
            {
                Pompa pompa = _pompas[_indice];
                if (pompa.Disponible)
                {
                    pompa.Empujar();
                    OnSenalar?.Invoke(pompa);
                }
            }

            transform.position = PosicionPara(_pompas[_indice]);
            EvaluarAnimacion(Mathf.Min(_tiempoClip, tiempoFin));

            if (_tiempoClip >= tiempoFin)
            {
                _origen = transform.position;
                _indice = (_indice + 1) % _pompas.Count;
                _viajando = true;
                _progresoViaje = 0f;
            }
        }

        /// <summary>
        /// La mano mira hacia donde mira el menú. Se coloca para que la punta del índice, en el
        /// segundo de pulsación, entre un poco en la parte delantera de la pompa.
        /// </summary>
        private Vector3 PosicionPara(Pompa pompa)
        {
            Vector3 objetivo = pompa.PuntoDelantero + transform.forward * profundidadPulsacion;
            return objetivo - transform.TransformVector(puntaEnPulsacion);
        }

        private void EvaluarAnimacion(float tiempo)
        {
            if (!_grafo.IsValid())
                return;

            _clip.SetTime(tiempo);
            _grafo.Evaluate(0f);
        }

        private void AplicarOpacidad()
        {
            if (_bloque == null)
                return;

            bool visible = _opacidad > 0.001f;
            foreach (Renderer render in renderers)
            {
                if (render == null)
                    continue;

                render.enabled = visible;
                render.GetPropertyBlock(_bloque);
                _bloque.SetFloat(IdOpacidad, _opacidad);
                render.SetPropertyBlock(_bloque);
            }
        }
    }
}
