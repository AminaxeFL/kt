using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CinematicCamera
{
    [Serializable]
    public class CinematicCameraClip : PlayableAsset, ITimelineClipAsset
    {
        public CinematicLookPreset preset = CinematicLookPreset.Custom;
        public CinematicCameraBehaviour template = new CinematicCameraBehaviour();

        private CinematicLookPreset _lastPreset = CinematicLookPreset.Custom;

        public ClipCaps clipCaps
        {
            get { return ClipCaps.Blending; }
        }

        private void OnValidate()
        {
            if (preset != _lastPreset && preset != CinematicLookPreset.Custom)
            {
                template.ApplyPreset(preset);
            }

            _lastPreset = preset;
        }

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            return ScriptPlayable<CinematicCameraBehaviour>.Create(graph, template);
        }
    }
}
