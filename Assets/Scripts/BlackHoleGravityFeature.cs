using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace BlackHolePhysics
{
    public class BlackHoleGravityFeature : ScriptableRendererFeature
    {
        public const uint NoCurveRenderingLayerBit = 1u << 16;
        public const uint NoStretchRenderingLayerBit = 1u << 17;

        public LayerMask additionalNoCurveLayers;
        public LayerMask additionalNoStretchLayers;

        private Material _maskMaterial;
        private BlackHoleImmunityPass _pass;

        public override void Create()
        {
            Shader maskShader = Shader.Find("Hidden/BlackHoleImmunityMask");
            _maskMaterial = CoreUtils.CreateEngineMaterial(maskShader);

            _pass = new BlackHoleImmunityPass
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (renderingData.cameraData.isPreviewCamera)
            {
                return;
            }

            _pass.Setup(_maskMaterial, additionalNoCurveLayers, additionalNoStretchLayers);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_maskMaterial);
        }

        private class BlackHoleImmunityPass : ScriptableRenderPass
        {
            private static readonly int ImmunityMaskId = Shader.PropertyToID("_BlackHoleImmunityMask");

            private readonly List<ShaderTagId> _shaderTags = new List<ShaderTagId>
            {
                new ShaderTagId("UniversalForward"),
                new ShaderTagId("UniversalForwardOnly"),
                new ShaderTagId("SRPDefaultUnlit"),
                new ShaderTagId("UniversalGBuffer")
            };

            private Material _maskMaterial;
            private LayerMask _extraNoCurveLayers;
            private LayerMask _extraNoStretchLayers;

            public void Setup(Material maskMaterial, LayerMask extraNoCurveLayers, LayerMask extraNoStretchLayers)
            {
                _maskMaterial = maskMaterial;
                _extraNoCurveLayers = extraNoCurveLayers;
                _extraNoStretchLayers = extraNoStretchLayers;
                profilingSampler = new ProfilingSampler("BlackHole Immunity Mask");
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
                UniversalLightData lightData = frameData.Get<UniversalLightData>();
                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

                TextureDesc maskDesc = resourceData.activeColorTexture.GetDescriptor(renderGraph);
                maskDesc.format = GraphicsFormat.R8G8B8A8_UNorm;
                maskDesc.depthBufferBits = DepthBits.None;
                maskDesc.clearBuffer = true;
                maskDesc.clearColor = Color.black;
                maskDesc.bindTextureMS = false;
                maskDesc.name = "_BlackHoleImmunityMask";

                TextureHandle maskTexture = renderGraph.CreateTexture(maskDesc);

                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(
                    "BlackHole Immunity Mask", out PassData passData, profilingSampler))
                {
                    passData.noCurveByBit = CreateMaskRendererList(
                        renderGraph, renderingData, cameraData, lightData,
                        0, -1, NoCurveRenderingLayerBit);

                    passData.noStretchByBit = CreateMaskRendererList(
                        renderGraph, renderingData, cameraData, lightData,
                        1, -1, NoStretchRenderingLayerBit);

                    passData.hasExtraNoCurveLayers = _extraNoCurveLayers.value != 0;
                    passData.noCurveByLayer = passData.hasExtraNoCurveLayers
                        ? CreateMaskRendererList(renderGraph, renderingData, cameraData, lightData, 0, _extraNoCurveLayers.value, uint.MaxValue)
                        : default;

                    passData.hasExtraNoStretchLayers = _extraNoStretchLayers.value != 0;
                    passData.noStretchByLayer = passData.hasExtraNoStretchLayers
                        ? CreateMaskRendererList(renderGraph, renderingData, cameraData, lightData, 1, _extraNoStretchLayers.value, uint.MaxValue)
                        : default;

                    builder.SetRenderAttachment(maskTexture, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);

                    builder.UseRendererList(passData.noCurveByBit);
                    builder.UseRendererList(passData.noStretchByBit);
                    if (passData.hasExtraNoCurveLayers)
                    {
                        builder.UseRendererList(passData.noCurveByLayer);
                    }
                    if (passData.hasExtraNoStretchLayers)
                    {
                        builder.UseRendererList(passData.noStretchByLayer);
                    }

                    builder.AllowGlobalStateModification(true);
                    builder.SetGlobalTextureAfterPass(maskTexture, ImmunityMaskId);

                    builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                    {
                        ExecutePass(data, context);
                    });
                }
            }

            private RendererListHandle CreateMaskRendererList(
                RenderGraph renderGraph,
                UniversalRenderingData renderingData,
                UniversalCameraData cameraData,
                UniversalLightData lightData,
                int passIndex,
                int layerMask,
                uint renderingLayerMask)
            {
                DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(
                    _shaderTags, renderingData, cameraData, lightData, cameraData.defaultOpaqueSortFlags);
                drawingSettings.overrideMaterial = _maskMaterial;
                drawingSettings.overrideMaterialPassIndex = passIndex;

                FilteringSettings filteringSettings = new FilteringSettings(
                    RenderQueueRange.opaque, layerMask, renderingLayerMask);

                RendererListParams listParams = new RendererListParams(
                    renderingData.cullResults, drawingSettings, filteringSettings);
                return renderGraph.CreateRendererList(listParams);
            }

            private static void ExecutePass(PassData data, RasterGraphContext context)
            {
                context.cmd.DrawRendererList(data.noCurveByBit);
                context.cmd.DrawRendererList(data.noStretchByBit);

                if (data.hasExtraNoCurveLayers)
                {
                    context.cmd.DrawRendererList(data.noCurveByLayer);
                }

                if (data.hasExtraNoStretchLayers)
                {
                    context.cmd.DrawRendererList(data.noStretchByLayer);
                }
            }

            private class PassData
            {
                public RendererListHandle noCurveByBit;
                public RendererListHandle noStretchByBit;
                public RendererListHandle noCurveByLayer;
                public RendererListHandle noStretchByLayer;
                public bool hasExtraNoCurveLayers;
                public bool hasExtraNoStretchLayers;
            }
        }
    }
}
