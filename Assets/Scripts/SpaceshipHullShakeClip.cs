using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[Serializable]
public class SpaceshipHullShakeClip : PlayableAsset, ITimelineClipAsset
{
    public SpaceshipHullShakeBehaviour template = new SpaceshipHullShakeBehaviour();

    public ClipCaps clipCaps
    {
        get { return ClipCaps.Blending; }
    }

    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
    {
        return ScriptPlayable<SpaceshipHullShakeBehaviour>.Create(graph, template);
    }
}
