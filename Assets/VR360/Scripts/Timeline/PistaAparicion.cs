using UnityEngine.Timeline;

namespace VR360
{
    /// <summary>
    /// Pista de la Timeline de una aparición con un único tramo, como una infografía: su clip
    /// (<see cref="ClipAparicion"/>) marca cuándo se ve. Como pista de recorrido, admite además marcadores
    /// de posición si se quiere que se mueva; sin marcadores se queda donde está el objeto en la escena.
    /// </summary>
    [TrackColor(0.55f, 0.85f, 0.45f)]
    [TrackBindingType(typeof(Aparicion))]
    [TrackClipType(typeof(ClipAparicion))]
    public class PistaAparicion : PistaRecorrido
    {
    }
}
