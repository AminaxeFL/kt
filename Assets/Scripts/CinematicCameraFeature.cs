using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace CinematicCamera
{
    public class CinematicCameraFeature : ScriptableRendererFeature
    {
        private Material _material;
        private CinematicCameraPass _pass;

        public override void Create()
        {
            Shader shader = Shader.Find("Hidden/CinematicPhotorealismCamera");
            _material = CoreUtils.CreateEngineMaterial(shader);

            _pass = new CinematicCameraPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing,
                requiresIntermediateTexture = true
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType camType = renderingData.cameraData.cameraType;
            if (camType == CameraType.Preview || camType == CameraType.Reflection)
            {
                return;
            }

            CinematicCameraController controller = CinematicCameraController.ResolveForCamera(
                renderingData.cameraData.camera, camType);
            if (!controller || !_material)
            {
                return;
            }

            controller.ApplyToMaterial(_material);
            _pass.Setup(_material);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
        }

        private class CinematicCameraPass : ScriptableRenderPass
        {
            private Material _material;

            public void Setup(Material material)
            {
                _material = material;
                profilingSampler = new ProfilingSampler("Cinematic Photorealism Camera");
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer)
                {
                    return;
                }

                TextureHandle source = resourceData.activeColorTexture;
                if (!source.IsValid())
                {
                    return;
                }

                TextureDesc tempDesc = source.GetDescriptor(renderGraph);
                tempDesc.depthBufferBits = DepthBits.None;
                tempDesc.msaaSamples = MSAASamples.None;
                tempDesc.clearBuffer = false;
                tempDesc.name = "_CinematicCameraTemp";

                TextureHandle tempTexture = renderGraph.CreateTexture(tempDesc);

                renderGraph.AddBlitPass(
                    source, tempTexture, Vector2.one, Vector2.zero,
                    passName: "Cinematic Camera Copy");

                RenderGraphUtils.BlitMaterialParameters blitParams = new RenderGraphUtils.BlitMaterialParameters(
                    tempTexture, source, _material, 0);
                renderGraph.AddBlitPass(blitParams, "Cinematic Photorealism Grade");
            }
        }
    }
}
