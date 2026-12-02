using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace VR360
{
    /// <summary>
    /// Pista de la Timeline con el reloj del vídeo 360. Al mover el cursor o reproducir la Timeline en el
    /// Editor (sin Play), muestra el fotograma del 360 y las apariciones del <see cref="DirectorApariciones"/>
    /// tal como estarán en ese segundo. En juego no hace nada: allí manda el vídeo.
    /// </summary>
    [TrackColor(0.25f, 0.55f, 0.95f)]
    [TrackBindingType(typeof(DirectorApariciones))]
    [TrackClipType(typeof(ClipVideo360))]
    public class PistaVideo360 : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<MezcladorVideo360>.Create(graph, inputCount);
        }
    }

    /// <summary>Avisa al Editor del segundo de la Timeline para que actualice la vista previa.</summary>
    public class MezcladorVideo360 : PlayableBehaviour
    {
        /// <summary>Lo rellena el Editor: (director de la Timeline, director de apariciones, segundo).</summary>
        public static Action<PlayableDirector, DirectorApariciones, double> AlEvaluar;

        /// <summary>Lo rellena el Editor: la Timeline ha dejado de previsualizarse.</summary>
        public static Action<DirectorApariciones> AlTerminar;

        private DirectorApariciones _director;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (Application.isPlaying)
                return;

            _director = playerData as DirectorApariciones;
            var timeline = playable.GetGraph().GetResolver() as PlayableDirector;
            if (_director != null && timeline != null)
                AlEvaluar?.Invoke(timeline, _director, timeline.time);
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            if (!Application.isPlaying && _director != null)
                AlTerminar?.Invoke(_director);
        }
    }
}
