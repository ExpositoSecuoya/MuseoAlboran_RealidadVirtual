using UnityEngine.Timeline;

namespace VR360
{
    /// <summary>
    /// Pista de la Timeline con el recorrido de una aparición: cada marcador (<see cref="MarcaPosicion"/>) es
    /// un sitio alrededor del usuario al que se mueve en ese segundo. El Editor copia los marcadores al
    /// recorrido de la aparición, que es lo que se usa en juego.
    /// </summary>
    [TrackColor(0.4f, 0.8f, 1f)]
    [TrackBindingType(typeof(Aparicion))]
    public class PistaRecorrido : TrackAsset
    {
    }
}
