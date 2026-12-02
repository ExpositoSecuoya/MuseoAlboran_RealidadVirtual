using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace VR360
{
    /// <summary>
    /// Un tramo de locución en la Timeline. El principio y el final del clip son el primer y el último
    /// segundo con voz; aquí se ajusta cómo aparece y se va la pompa.
    /// </summary>
    public class ClipTramo : PlayableAsset, ITimelineClipAsset
    {
        public PompaPresentadora.Entrada entrada = PompaPresentadora.Entrada.Hinchar;

        [Tooltip("Segundos que dura la entrada (antes del principio del clip).")]
        [Min(0f)] public float duracionEntrada = 0.8f;

        [Tooltip("Punto desde el que llega volando, en metros alrededor del usuario (X derecha, Y arriba, Z frente del 360).")]
        public Vector3 desde = new Vector3(0f, 0.5f, 6f);

        public PompaPresentadora.Salida salida = PompaPresentadora.Salida.Estallar;

        [Tooltip("Segundos que dura la salida (después del final del clip).")]
        [Min(0f)] public float duracionSalida = 0.8f;

        [Tooltip("Punto hacia el que se va volando, en metros alrededor del usuario.")]
        public Vector3 hacia = new Vector3(0f, 0.5f, 6f);

        [Tooltip("Segundo del vídeo de la presentadora al empezar a hablar. -1 = el mismo segundo del 360.")]
        public float inicioVideoVoz = -1f;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            return Playable.Create(graph);
        }

        public void CopiarDe(PompaPresentadora.Tramo tramo)
        {
            entrada = tramo.entrada;
            duracionEntrada = tramo.duracionEntrada;
            desde = tramo.desde;
            salida = tramo.salida;
            duracionSalida = tramo.duracionSalida;
            hacia = tramo.hacia;
            inicioVideoVoz = tramo.inicioVideoVoz;
        }

        public PompaPresentadora.Tramo ATramo(string nombre, float inicioVoz, float finVoz)
        {
            return new PompaPresentadora.Tramo
            {
                nombre = nombre,
                inicioVoz = inicioVoz,
                finVoz = finVoz,
                entrada = entrada,
                duracionEntrada = duracionEntrada,
                desde = desde,
                salida = salida,
                duracionSalida = duracionSalida,
                hacia = hacia,
                inicioVideoVoz = inicioVideoVoz
            };
        }
    }
}
