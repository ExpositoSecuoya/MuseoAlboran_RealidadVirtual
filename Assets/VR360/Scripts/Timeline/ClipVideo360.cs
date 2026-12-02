using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace VR360
{
    /// <summary>Clip que ocupa todo el vídeo 360 en su pista; solo marca el tramo de tiempo.</summary>
    public class ClipVideo360 : PlayableAsset, ITimelineClipAsset
    {
        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            return Playable.Create(graph);
        }
    }
}
