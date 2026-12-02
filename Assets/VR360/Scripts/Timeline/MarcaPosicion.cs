using System.ComponentModel;
using UnityEngine;
using UnityEngine.Timeline;

namespace VR360
{
    /// <summary>
    /// Keyframe del recorrido en la Timeline: en este segundo la aparición ya está aquí. Llega desde la
    /// posición anterior rodeando al usuario durante los «duración» segundos de antes. Se añade con clic
    /// derecho en la pista de recorrido o con el botón de la aparición.
    /// </summary>
    [DisplayName("Posición alrededor del usuario")]
    public class MarcaPosicion : Marker
    {
        [Tooltip("Grados alrededor del usuario: 0 = frente del 360, positivo a la derecha, negativo a la izquierda, ±180 detrás.")]
        [Range(-180f, 180f)] public float angulo;

        [Tooltip("Metros por encima (+) o por debajo (−) de los ojos.")]
        public float altura;

        [Tooltip("Metros desde el usuario, en horizontal.")]
        [Min(0.2f)] public float distancia = 1.7f;

        [Tooltip("Segundos que tarda en llegar aquí desde la posición anterior; el movimiento acaba en este segundo. 0 = cambia de golpe.")]
        [Min(0f)] public float duracion = 1.5f;

        public Aparicion.Posicion APosicion()
        {
            return new Aparicion.Posicion
            {
                segundo = (float)time,
                angulo = angulo,
                altura = altura,
                distancia = distancia,
                duracion = duracion
            };
        }

        public void CopiarDe(Aparicion.Posicion posicion)
        {
            angulo = posicion.angulo;
            altura = posicion.altura;
            distancia = posicion.distancia;
            duracion = posicion.duracion;
        }

        /// <summary>Toma ángulo, altura y distancia de un punto en el espacio del director (los ojos del usuario).</summary>
        public void TomarPunto(Vector3 puntoDirector)
        {
            angulo = Mathf.Atan2(puntoDirector.x, puntoDirector.z) * Mathf.Rad2Deg;
            altura = puntoDirector.y;
            distancia = Mathf.Max(0.2f, new Vector2(puntoDirector.x, puntoDirector.z).magnitude);
        }
    }
}
