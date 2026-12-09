using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[TrackColor(0.95f, 0.55f, 0.20f)]
[TrackClipType(typeof(SpaceshipHullShakeClip))]
[TrackBindingType(typeof(SpaceshipHullCameraShake))]
public class SpaceshipHullShakeTrack : TrackAsset
{
    public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
    {
        return ScriptPlayable<SpaceshipHullShakeMixerBehaviour>.Create(graph, inputCount);
    }

    public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
    {
        SpaceshipHullCameraShake binding = director.GetGenericBinding(this) as SpaceshipHullCameraShake;

        driver.AddFromName<SpaceshipHullCameraShake>(binding.gameObject, "enableShake");
        driver.AddFromName<SpaceshipHullCameraShake>(binding.gameObject, "thrust01");
        driver.AddFromName<SpaceshipHullCameraShake>(binding.gameObject, "atmosphereFactor");
        driver.AddFromName<SpaceshipHullCameraShake>(binding.gameObject, "forwardAccelerationG");
        driver.AddFromName<SpaceshipHullCameraShake>(binding.gameObject, "masterIntensity");

        base.GatherProperties(director, driver);
    }
}
