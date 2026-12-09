using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CinematicCamera
{
    [TrackColor(0.24f, 0.62f, 0.94f)]
    [TrackClipType(typeof(CinematicCameraClip))]
    [TrackBindingType(typeof(CinematicCameraController))]
    public class CinematicCameraTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<CinematicCameraMixerBehaviour>.Create(graph, inputCount);
        }

        public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
        {
            CinematicCameraController binding = director.GetGenericBinding(this) as CinematicCameraController;

            driver.AddFromName<CinematicCameraController>(binding.gameObject, "enableCinematicGrade");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "tonemapMode");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "preset");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "exposureEV");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "temperature");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "tint");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "contrast");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "contrastPivot");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "saturation");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "vibrance");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "lift");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "gamma");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "gain");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "shadowTint");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "highlightTint");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "splitBalance");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "filmEmulationStrength");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "lensDistortion");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "chromaticAberration");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "vignetteIntensity");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "vignetteSmoothness");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "halationIntensity");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "halationThreshold");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "halationSpread");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "anamorphicStreak");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "anamorphicTint");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "microSharpness");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "filmGrainIntensity");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "filmGrainSize");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "filmGrainResponse");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "letterboxAmount");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "focalLengthMm");
            driver.AddFromName<CinematicCameraController>(binding.gameObject, "apertureFStop");

            base.GatherProperties(director, driver);
        }
    }
}
