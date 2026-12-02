using UnityEngine.Timeline;

namespace VR360
{
    /// <summary>
    /// Pista de la Timeline con los tramos de locución de la presentadora: cada clip es un bloque en el que
    /// habla. Mover o estirar un clip cambia cuándo habla; su Inspector, cómo llega y cómo se va. El Editor
    /// copia los clips a <see cref="PompaPresentadora"/>, que es lo que se usa en juego.
    /// </summary>
    [TrackColor(0.95f, 0.75f, 0.3f)]
    [TrackBindingType(typeof(PompaPresentadora))]
    [TrackClipType(typeof(ClipTramo))]
    public class PistaLocucion : TrackAsset
    {
    }
}
