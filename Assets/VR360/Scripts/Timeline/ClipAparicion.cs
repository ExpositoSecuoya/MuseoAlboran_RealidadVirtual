using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace VR360
{
    /// <summary>
    /// Tiempo en pantalla de una aparición (una infografía…) en la Timeline: el principio del clip es cuándo
    /// empieza a aparecer y su final, cuándo ha terminado de irse. Recortar el clip por delante («Clip In»)
    /// salta el principio de su vídeo. El Editor lo copia a la <see cref="Aparicion"/>, que es lo que se usa en juego.
    /// </summary>
    public class ClipAparicion : PlayableAsset, ITimelineClipAsset
    {
        public ClipCaps clipCaps => ClipCaps.ClipIn;

        public override Playable CreatePlayable(PlayableGraph graph, UnityEngine.GameObject owner)
        {
            return Playable.Create(graph);
        }
    }
}
