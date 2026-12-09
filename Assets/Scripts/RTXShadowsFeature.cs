using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Jobs;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public class RTXShadowsFeature : ScriptableRendererFeature
{
    public static int OverrideSamplesPerPixel = 0;
    public static bool SkipSpatialAndComposite = false;
    public static bool FreezeRTASForAccumulation = false;

    public enum DebugViewMode
    {
        None = 0,
        CombinedShadows = 1,
        DirectionalShadow = 2,
        PointShadows = 3,
        LightBounce = 4
    }

    [System.Serializable]
    public class Settings
    {
        public bool enableCyclesPathTracer = true;
        public RayTracingShader cyclesRayTracer;
        public ComputeShader dlssCompute;
        public float renderScale = 1.0f;
        public int samplesPerPixel = 4;
        public float noiseThreshold = 0.1f;
        public float lightThreshold = 0.005f;
        public float minThroughput = 0.02f;
        public float indirectClamp = 4.0f;
        public float causticsCutoff = 0.1f;
        public float detailMaxDistance = 25.0f;
        public float blackHoleTransmittanceThreshold = 0.01f;
        public int maxBounces = 8;
        public float bounceIntensity = 2.0f;
        public float maxLuminance = 16.0f;

        public bool enableDenoiser = true;
        public int denoisePasses = 6;
        public float normalWeight = 64.0f;
        public float depthWeight = 2.0f;
        public float albedoWeight = 16.0f;
        public float lumaWeight = 0.25f;
        public float temporalBlend = 0.1f;
        public float sharpness = 0.65f;

        public float rayBias = 0.0f;
        public float directionalRadius = 0.02f;
        public float pointLightRadius = 0.3f;
        public LayerMask rayTracingLayers = -1;

        public bool enableBlackHoleLight = true;
        public float blackHoleLightIntensity = 50000000.0f;
        public Color blackHoleFallbackColor = new Color(1.0f, 0.77979183f, 0.60691816f, 1.0f);

        public ComputeShader rtxShadowsCompute;
        public int samples = 32;
        public float blurSmoothness = 1.4f;
        public bool enableBounce = true;
        public int bounceSamples = 32;
        public float bounceMaxDistance = 32.0f;

        public DebugViewMode debugView = DebugViewMode.None;
    }

    public Settings settings = new Settings();
    private RTXCyclesPass _cyclesPass;
    private RTXShadowsPass _pass;
    private RTXDebugViewPass _debugPass;

    private int _lastPointLightCount;

    public override void Create()
    {
        _cyclesPass?.Dispose();
        _pass?.Dispose();
        _debugPass?.Dispose();

        _cyclesPass = new RTXCyclesPass(this);
        _pass = new RTXShadowsPass(this);
        _debugPass = new RTXDebugViewPass(this);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.isPreviewCamera)
            return;

        if (settings.enableCyclesPathTracer && SystemInfo.supportsRayTracing)
        {
            renderer.EnqueuePass(_cyclesPass);
            return;
        }

        if (!SystemInfo.supportsInlineRayTracing)
            return;

        renderer.EnqueuePass(_pass);

        if (settings.debugView != DebugViewMode.None)
            renderer.EnqueuePass(_debugPass);
    }

    protected override void Dispose(bool disposing)
    {
        _cyclesPass?.Dispose();
        _pass?.Dispose();
        _debugPass?.Dispose();
    }

    private class RTXCyclesPass : ScriptableRenderPass
    {
        private readonly RTXShadowsFeature _owner;
        private RayTracingAccelerationStructure _rtas;
        private readonly RTHandle[] _historyLight = new RTHandle[2];
        private RTHandle _historyNormalDepth;
        private readonly RTHandle[] _rawAccumBuffer = new RTHandle[2];
        private int _rawAccumIdx;
        private int _rawSampleIndex;
        private Vector3 _prevCamPos;
        private int _histIdx;
        private bool _hasHistory;
        private Material _compositeMat;
        private Shader _proxyShader;
        private readonly Dictionary<Material, Material> _proxyCache = new Dictionary<Material, Material>();

        private int _frameIndex;
        private Matrix4x4 _prevViewProj = Matrix4x4.identity;
        private int _prevSceneHash;
        private int _prevGeometryHash;
        private int _cachedMatHash;
        private bool _rtasNeedsBuild = true;
        private MeshRenderer[] _cachedRenderers;
        private MeshFilter[] _cachedFilters;
        private SkinnedMeshRenderer[] _cachedSkinned;
        private readonly Dictionary<SkinnedMeshRenderer, Mesh> _bakedSkinnedMeshes = new Dictionary<SkinnedMeshRenderer, Mesh>();
        private Light[] _cachedLights;
        private readonly List<Material> _matScratch = new List<Material>(8);
        private int _lastCacheFrame = -100;
        private int _cachedActivePointCount;
        private bool _cachedHasBH;
        private Vector3 _cachedBhPos;
        private Vector3 _cachedBhNormal;
        private Vector4 _cachedBhRadii;
        private Vector3 _cachedBhColor;
        private bool _cachedHasExp;
        private Vector3 _cachedExpPos;
        private Vector4 _cachedExpParams;
        private Vector3 _cachedExpColor;
        private int _cachedSceneHash;
        private TransformAccessArray _transformAccess;
        private NativeArray<int> _transformHashes;
        private int _prevScaledW;
        private int _prevScaledH;
        private ComputeShader _cachedDlssCs;
        private int _kTemporal = -1;
        private int _kSpatial = -1;
        private int _kUpscale = -1;
        private int _kAccumRaw = -1;

        private struct TransformHashJob : IJobParallelForTransform
        {
            public NativeArray<int> hashes;

            public void Execute(int index, TransformAccess transform)
            {
                unchecked
                {
                    int h = transform.position.GetHashCode();
                    h = h * 31 + transform.rotation.GetHashCode();
                    h = h * 31 + transform.localScale.GetHashCode();
                    hashes[index] = h;
                }
            }
        }

        public RTXCyclesPass(RTXShadowsFeature owner)
        {
            _owner = owner;
            renderPassEvent = RenderPassEvent.AfterRenderingOpaques;

            if (SystemInfo.supportsRayTracing)
            {
                var rtasSettings = new RayTracingAccelerationStructure.Settings
                {
                    rayTracingModeMask = RayTracingAccelerationStructure.RayTracingModeMask.Everything,
                    managementMode = RayTracingAccelerationStructure.ManagementMode.Manual,
                    layerMask = _owner.settings.rayTracingLayers
                };
                _rtas = new RayTracingAccelerationStructure(rtasSettings);
            }
        }

        private class CyclesPassData
        {
            public RayTracingShader rtShader;
            public RayTracingAccelerationStructure rtas;
            public TextureHandle rawRadianceTex;
            public TextureHandle albedoTex;
            public TextureHandle normalDepthTex;
            public int renderW;
            public int renderH;
            public Matrix4x4 invViewProj;
            public Vector3 cameraWorldPos;
            public Vector3 cameraForward;
            public Vector3 cameraRight;
            public Vector3 cameraUp;
            public Vector4 camParams;
            public Vector2 jitter;
            public float rayBias;
            public int frameIndex;
            public int samplesPerPixel;
            public float noiseThreshold;
            public float lightThreshold;
            public float minThroughput;
            public float indirectClamp;
            public float causticsCutoff;
            public float detailMaxDistance;
            public float bhTransmittanceThreshold;
            public int maxBounces;
            public float bounceIntensity;
            public float maxLuminance;
            public int debugView;

            public int hasDirLight;
            public Vector3 dirLightDir;
            public Vector3 dirLightColor;
            public float dirRadius;
            public int dirLightMask;
            public bool buildRtas;

            public int pointLightCount;
            public Vector4[] pointLights = new Vector4[4];
            public Vector4[] pointLightColors = new Vector4[4];
            public Vector4 pointLightMasks;
            public int[] pointLightMasksInt = new int[] { -1, -1, -1, -1 };
            public float pointRadius;

            public int hasBlackHoleLight;
            public Vector3 bhPos;
            public Vector3 bhNormal;
            public Vector4 bhRadii;
            public Vector3 bhColor;

            public int hasExplosionLight;
            public Vector3 expPos;
            public Vector4 expParams;
            public Vector3 expColor;
        }

        private class DlssTemporalData
        {
            public ComputeShader cs;
            public int kernel;
            public TextureHandle rawRadianceTex;
            public TextureHandle albedoTex;
            public TextureHandle normalDepthTex;
            public TextureHandle historyLightIn;
            public TextureHandle historyNDIn;
            public TextureHandle lightOut;
            public TextureHandle historyLightOut;
            public int renderW;
            public int renderH;
            public Matrix4x4 invViewProj;
            public Matrix4x4 prevViewProj;
            public Vector3 cameraWorldPos;
            public Vector3 cameraForward;
            public Vector3 cameraRight;
            public Vector3 cameraUp;
            public Vector4 camParams;
            public float temporalBlend;
            public int hasHistory;
        }

        private class CopyNDData
        {
            public TextureHandle src;
            public TextureHandle dst;
        }

        private class DlssSpatialData
        {
            public ComputeShader cs;
            public int kernel;
            public TextureHandle normalDepthTex;
            public TextureHandle albedoTex;
            public TextureHandle inputTex;
            public TextureHandle outputTex;
            public int renderW;
            public int renderH;
            public int stepSize;
            public float normalWeight;
            public float depthWeight;
            public float albedoWeight;
            public float lumaWeight;
        }

        private class DlssUpscaleData
        {
            public ComputeShader cs;
            public int kernel;
            public TextureHandle normalDepthTex;
            public TextureHandle albedoTex;
            public TextureHandle inputTex;
            public TextureHandle outputTex;
            public int renderW;
            public int renderH;
            public int nativeW;
            public int nativeH;
            public float sharpness;
        }

        private class RawAccumData
        {
            public ComputeShader cs;
            public int kernel;
            public TextureHandle rawRadianceTex;
            public TextureHandle rawAccumIn;
            public TextureHandle rawAccumTex;
            public TextureHandle outputTex;
            public int renderW;
            public int renderH;
            public int nativeW;
            public int nativeH;
            public int sampleIndex;
        }

        private class CompositePassData
        {
            public TextureHandle src;
            public Material mat;
        }

        private static float Halton(int index, int radix)
        {
            float result = 0f;
            float fraction = 1f / radix;
            while (index > 0)
            {
                result += (index % radix) * fraction;
                index /= radix;
                fraction /= radix;
            }
            return result;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (_rtas == null) return;

            var settings = _owner.settings;
            var resourceData = frameData.Get<UniversalResourceData>();
            var cameraData   = frameData.Get<UniversalCameraData>();
            var lightData    = frameData.Get<UniversalLightData>();

            if (!resourceData.activeColorTexture.IsValid())
                return;

            int nativeW = cameraData.cameraTargetDescriptor.width;
            int nativeH = cameraData.cameraTargetDescriptor.height;
            float scale = Mathf.Clamp(settings.renderScale, 0.25f, 1.0f);
            int renderW = Mathf.Max(64, Mathf.RoundToInt(nativeW * scale));
            int renderH = Mathf.Max(64, Mathf.RoundToInt(nativeH * scale));

            if (_historyLight[0] == null || _prevScaledW != renderW || _prevScaledH != renderH)
            {
                _historyLight[0]?.Release();
                _historyLight[1]?.Release();
                _historyNormalDepth?.Release();

                var hDesc = new RenderTextureDescriptor(renderW, renderH, GraphicsFormat.R16G16B16A16_SFloat, 0)
                {
                    enableRandomWrite = true,
                    msaaSamples = 1
                };
                _historyLight[0] = RTHandles.Alloc(hDesc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_RTXHistLight0");
                _historyLight[1] = RTHandles.Alloc(hDesc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_RTXHistLight1");
                _historyNormalDepth = RTHandles.Alloc(hDesc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_RTXHistND");
                _hasHistory = false;
                _histIdx = 0;
                _prevScaledW = renderW;
                _prevScaledH = renderH;
            }

            if (_rawAccumBuffer[0] == null || _rawAccumBuffer[0].rt.width != nativeW || _rawAccumBuffer[0].rt.height != nativeH)
            {
                _rawAccumBuffer[0]?.Release();
                _rawAccumBuffer[1]?.Release();
                var aDesc = new RenderTextureDescriptor(nativeW, nativeH, GraphicsFormat.R32G32B32A32_SFloat, 0)
                {
                    enableRandomWrite = true,
                    msaaSamples = 1
                };
                _rawAccumBuffer[0] = RTHandles.Alloc(aDesc, FilterMode.Point, TextureWrapMode.Clamp, name: "_RTXRawAccum0");
                _rawAccumBuffer[1] = RTHandles.Alloc(aDesc, FilterMode.Point, TextureWrapMode.Clamp, name: "_RTXRawAccum1");
                _rawAccumIdx = 0;
                _rawSampleIndex = 0;
            }

            Matrix4x4 gpuProj = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(), false);
            Matrix4x4 viewProj = gpuProj * cameraData.GetViewMatrix();
            Vector3 camPos = cameraData.worldSpaceCameraPos;

            var rDesc = new TextureDesc(renderW, renderH)
            {
                name = "_RTXRawRadiance",
                colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                enableRandomWrite = true,
                clearBuffer = false
            };
            TextureHandle rawRadianceTex = renderGraph.CreateTexture(rDesc);
            rDesc.name = "_RTXAlbedo";
            TextureHandle albedoTex = renderGraph.CreateTexture(rDesc);
            rDesc.name = "_RTXNormalDepth";
            TextureHandle normalDepthTex = renderGraph.CreateTexture(rDesc);

            int jitterIdx = (_frameIndex % 16) + 1;
            Vector2 jitter = new Vector2(Halton(jitterIdx, 2) - 0.5f, Halton(jitterIdx, 3) - 0.5f);

            int sceneHash = PopulateCyclesRTASAndHash(lightData, settings, out Light[] activePointLights, out int activePointCount, out bool buildRtasNow, out bool hasBH, out Vector3 bhPos, out Vector3 bhNormal, out Vector4 bhRadii, out Vector3 bhColor, out bool hasExp, out Vector3 expPos, out Vector4 expParams, out Vector3 expColor);
            bool sceneOrLightChanged = sceneHash != _prevSceneHash;
            if (sceneOrLightChanged)
            {
                _hasHistory = false;
                _rawSampleIndex = 0;
                _prevSceneHash = sceneHash;
            }

            using (var builder = renderGraph.AddUnsafePass<CyclesPassData>("RTX Cycles Path Tracer", out var passData))
            {
                passData.rtShader        = settings.cyclesRayTracer;
                passData.rtas            = _rtas;
                passData.buildRtas       = buildRtasNow;
                passData.rawRadianceTex  = rawRadianceTex;
                passData.albedoTex       = albedoTex;
                passData.normalDepthTex  = normalDepthTex;
                passData.renderW         = renderW;
                passData.renderH         = renderH;
                passData.invViewProj     = viewProj.inverse;
                passData.cameraWorldPos  = camPos;
                Transform camTr = cameraData.camera.transform;
                float tanHalfFov = Mathf.Tan(cameraData.camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float aspect = (float)nativeW / Mathf.Max(1, nativeH);
                passData.cameraForward = camTr.forward;
                passData.cameraRight   = camTr.right;
                passData.cameraUp      = camTr.up;
                passData.camParams     = new Vector4(tanHalfFov * aspect, tanHalfFov, 0f, 0f);
                passData.jitter          = jitter;
                passData.rayBias         = settings.rayBias;
                passData.frameIndex               = _frameIndex;
                passData.samplesPerPixel          = OverrideSamplesPerPixel > 0 ? OverrideSamplesPerPixel : Mathf.Max(1, settings.samplesPerPixel);
                passData.noiseThreshold           = Mathf.Max(0.0f, settings.noiseThreshold);
                passData.lightThreshold           = Mathf.Max(0.0f, settings.lightThreshold);
                passData.minThroughput            = Mathf.Max(0.001f, settings.minThroughput);
                passData.indirectClamp            = Mathf.Max(0.0f, settings.indirectClamp);
                passData.causticsCutoff           = Mathf.Clamp(settings.causticsCutoff, 0.0f, 1.0f);
                passData.detailMaxDistance        = Mathf.Max(1.0f, settings.detailMaxDistance);
                passData.bhTransmittanceThreshold = Mathf.Clamp(settings.blackHoleTransmittanceThreshold, 0.002f, 0.1f);
                passData.maxBounces               = settings.maxBounces;
                passData.bounceIntensity = settings.bounceIntensity;
                passData.maxLuminance    = settings.maxLuminance;
                passData.debugView       = (int)settings.debugView;
                passData.dirRadius       = settings.directionalRadius;
                passData.pointRadius     = settings.pointLightRadius;

                passData.hasDirLight = 0;
                passData.dirLightMask = -1;
                if (lightData.mainLightIndex >= 0 && lightData.mainLightIndex < lightData.visibleLights.Length)
                {
                    VisibleLight mainLight = lightData.visibleLights[lightData.mainLightIndex];
                    passData.hasDirLight = 1;
                    passData.dirLightDir = -(Vector3)mainLight.localToWorldMatrix.GetColumn(2);
                    Color dc = mainLight.finalColor;
                    passData.dirLightColor = new Vector3(dc.r, dc.g, dc.b);
                    if (mainLight.light)
                        passData.dirLightMask = mainLight.light.cullingMask;
                }

                passData.pointLightMasksInt[0] = -1;
                passData.pointLightMasksInt[1] = -1;
                passData.pointLightMasksInt[2] = -1;
                passData.pointLightMasksInt[3] = -1;
                for (int i = 0; i < activePointCount; i++)
                {
                    Light pl = activePointLights[i];
                    Vector3 pos = pl.transform.position;
                    Color pc = pl.color.linear * pl.intensity;
                    passData.pointLights[i] = new Vector4(pos.x, pos.y, pos.z, pl.range);
                    passData.pointLightColors[i] = new Vector4(pc.r, pc.g, pc.b, 1.0f);
                    passData.pointLightMasksInt[i] = pl.cullingMask;
                }
                passData.pointLightMasks = new Vector4(passData.pointLightMasksInt[0], passData.pointLightMasksInt[1], passData.pointLightMasksInt[2], passData.pointLightMasksInt[3]);
                passData.pointLightCount = activePointCount;
                passData.hasBlackHoleLight = hasBH ? 1 : 0;
                passData.bhPos = bhPos;
                passData.bhNormal = bhNormal;
                passData.bhRadii = bhRadii;
                passData.bhColor = bhColor;
                passData.hasExplosionLight = hasExp ? 1 : 0;
                passData.expPos = expPos;
                passData.expParams = expParams;
                passData.expColor = expColor;

                builder.UseTexture(passData.rawRadianceTex, AccessFlags.Write);
                builder.UseTexture(passData.albedoTex, AccessFlags.Write);
                builder.UseTexture(passData.normalDepthTex, AccessFlags.Write);
                builder.AllowPassCulling(false);

                builder.SetRenderFunc((CyclesPassData data, UnsafeGraphContext ctx) =>
                {
                    CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(ctx.cmd);
                    if (data.buildRtas)
                        cmd.BuildRayTracingAccelerationStructure(data.rtas);
                    cmd.SetRayTracingShaderPass(data.rtShader, "RayTracing");
                    cmd.SetRayTracingAccelerationStructure(data.rtShader, "_RTAS", data.rtas);
                    cmd.SetRayTracingTextureParam(data.rtShader, "_RawRadianceTex", data.rawRadianceTex);
                    cmd.SetRayTracingTextureParam(data.rtShader, "_AlbedoTex", data.albedoTex);
                    cmd.SetRayTracingTextureParam(data.rtShader, "_NormalDepthTex", data.normalDepthTex);

                    cmd.SetRayTracingMatrixParam(data.rtShader, "_InvViewProj", data.invViewProj);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_CameraWorldPos", data.cameraWorldPos);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_CameraForward", data.cameraForward);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_CameraRight", data.cameraRight);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_CameraUp", data.cameraUp);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_CamParams", data.camParams);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_RenderRes", new Vector4(data.renderW, data.renderH, 0, 0));
                    cmd.SetRayTracingVectorParam(data.rtShader, "_Jitter", new Vector4(data.jitter.x, data.jitter.y, 0, 0));
                    cmd.SetRayTracingFloatParam(data.rtShader, "_RayBias", data.rayBias);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_UvFlipY", 0.0f);

                    cmd.SetRayTracingIntParam(data.rtShader, "_FrameIndex", data.frameIndex);
                    cmd.SetRayTracingIntParam(data.rtShader, "_SamplesPerPixel", data.samplesPerPixel);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_NoiseThreshold", data.noiseThreshold);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_LightThreshold", data.lightThreshold);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_MinThroughput", data.minThroughput);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_IndirectClamp", data.indirectClamp);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_CausticsCutoff", data.causticsCutoff);
                    cmd.SetGlobalFloat("_RTXDetailMaxDist", data.detailMaxDistance);
                    cmd.SetGlobalFloat("_BHTransmittanceThreshold", data.bhTransmittanceThreshold);
                    cmd.SetRayTracingIntParam(data.rtShader, "_MaxBounces", data.maxBounces);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_BounceIntensity", data.bounceIntensity);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_MaxLuminance", data.maxLuminance);
                    cmd.SetRayTracingIntParam(data.rtShader, "_DebugView", data.debugView);

                    cmd.SetRayTracingIntParam(data.rtShader, "_HasDirLight", data.hasDirLight);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_DirLightDir", data.dirLightDir);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_DirLightColor", data.dirLightColor);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_DirLightRadius", data.dirRadius);
                    cmd.SetRayTracingIntParam(data.rtShader, "_DirLightMask", data.dirLightMask);

                    cmd.SetRayTracingIntParam(data.rtShader, "_PointLightCount", data.pointLightCount);
                    cmd.SetRayTracingVectorArrayParam(data.rtShader, "_PointLights", data.pointLights);
                    cmd.SetRayTracingVectorArrayParam(data.rtShader, "_PointLightColors", data.pointLightColors);
                    cmd.SetRayTracingIntParams(data.rtShader, "_PointLightMasks", data.pointLightMasksInt);
                    cmd.SetRayTracingFloatParam(data.rtShader, "_PointLightRadius", data.pointRadius);

                    cmd.SetRayTracingIntParam(data.rtShader, "_HasBlackHoleLight", data.hasBlackHoleLight);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_BHPos", data.bhPos);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_BHNormal", data.bhNormal);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_BHRadii", data.bhRadii);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_BHColor", data.bhColor);

                    cmd.SetRayTracingIntParam(data.rtShader, "_HasExplosionLight", data.hasExplosionLight);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_ExpPos", data.expPos);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_ExpParams", data.expParams);
                    cmd.SetRayTracingVectorParam(data.rtShader, "_ExpColor", data.expColor);

                    cmd.DispatchRays(data.rtShader, "RayGenMain", (uint)data.renderW, (uint)data.renderH, 1);
                });
            }

            TextureHandle finalOutput = rawRadianceTex;

            if (settings.enableDenoiser)
            {
                if (_cachedDlssCs != settings.dlssCompute)
                {
                    _cachedDlssCs = settings.dlssCompute;
                    _kTemporal = _cachedDlssCs.FindKernel("CSTemporalAccum");
                    _kSpatial  = _cachedDlssCs.FindKernel("CSSpatialDenoise");
                    _kUpscale  = _cachedDlssCs.FindKernel("CSUpscaleCAS");
                    _kAccumRaw = _cachedDlssCs.FindKernel("CSAccumRaw");
                }

                int readIdx = _histIdx;
                int writeIdx = 1 - _histIdx;
                TextureHandle histIn = renderGraph.ImportTexture(_historyLight[readIdx]);
                TextureHandle histOut = renderGraph.ImportTexture(_historyLight[writeIdx]);
                TextureHandle histND = renderGraph.ImportTexture(_historyNormalDepth);

                rDesc.name = "_RTXLightA";
                TextureHandle lightA = renderGraph.CreateTexture(rDesc);

                using (var builder = renderGraph.AddComputePass<DlssTemporalData>("RTX DLSS Temporal", out var tData))
                {
                    tData.cs              = settings.dlssCompute;
                    tData.kernel          = _kTemporal;
                    tData.rawRadianceTex  = rawRadianceTex;
                    tData.albedoTex       = albedoTex;
                    tData.normalDepthTex  = normalDepthTex;
                    tData.historyLightIn  = histIn;
                    tData.historyNDIn     = histND;
                    tData.lightOut        = lightA;
                    tData.historyLightOut = histOut;
                    tData.renderW         = renderW;
                    tData.renderH         = renderH;
                    tData.invViewProj     = viewProj.inverse;
                    tData.prevViewProj    = _prevViewProj;
                    tData.cameraWorldPos  = camPos;
                    Transform camTrT      = cameraData.camera.transform;
                    float tanHalfFovT     = Mathf.Tan(cameraData.camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    float aspectT         = (float)nativeW / Mathf.Max(1, nativeH);
                    tData.cameraForward   = camTrT.forward;
                    tData.cameraRight     = camTrT.right;
                    tData.cameraUp        = camTrT.up;
                    tData.camParams       = new Vector4(tanHalfFovT * aspectT, tanHalfFovT, 0f, 0f);
                    tData.temporalBlend   = Mathf.Clamp(settings.temporalBlend, 0.0f, 1.0f);
                    tData.hasHistory      = _hasHistory ? 1 : 0;

                    builder.UseTexture(tData.rawRadianceTex, AccessFlags.Read);
                    builder.UseTexture(tData.albedoTex, AccessFlags.Read);
                    builder.UseTexture(tData.normalDepthTex, AccessFlags.Read);
                    builder.UseTexture(tData.historyLightIn, AccessFlags.Read);
                    builder.UseTexture(tData.historyNDIn, AccessFlags.Read);
                    builder.UseTexture(tData.lightOut, AccessFlags.Write);
                    builder.UseTexture(tData.historyLightOut, AccessFlags.Write);
                    builder.AllowPassCulling(false);

                    builder.SetRenderFunc((DlssTemporalData data, ComputeGraphContext ctx) =>
                    {
                        var cmd = ctx.cmd;
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_RawRadianceTex", data.rawRadianceTex);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_AlbedoTex", data.albedoTex);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_NormalDepthTex", data.normalDepthTex);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_HistoryLightTex", data.historyLightIn);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_HistoryNormalDepthTex", data.historyNDIn);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_LightOutTex", data.lightOut);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_HistoryLightOutTex", data.historyLightOut);
                        cmd.SetComputeMatrixParam(data.cs, "_InvViewProj", data.invViewProj);
                        cmd.SetComputeMatrixParam(data.cs, "_PrevViewProj", data.prevViewProj);
                        cmd.SetComputeVectorParam(data.cs, "_CameraWorldPos", data.cameraWorldPos);
                        cmd.SetComputeVectorParam(data.cs, "_CameraForward", data.cameraForward);
                        cmd.SetComputeVectorParam(data.cs, "_CameraRight", data.cameraRight);
                        cmd.SetComputeVectorParam(data.cs, "_CameraUp", data.cameraUp);
                        cmd.SetComputeVectorParam(data.cs, "_CamParams", data.camParams);
                        cmd.SetComputeVectorParam(data.cs, "_RenderRes", new Vector4(data.renderW, data.renderH, 0, 0));
                        cmd.SetComputeFloatParam(data.cs, "_UvFlipY", 0.0f);
                        cmd.SetComputeFloatParam(data.cs, "_TemporalBlend", data.temporalBlend);
                        cmd.SetComputeIntParam(data.cs, "_HasHistory", data.hasHistory);

                        int gx = Mathf.CeilToInt(data.renderW / 16.0f);
                        int gy = Mathf.CeilToInt(data.renderH / 16.0f);
                        cmd.DispatchCompute(data.cs, data.kernel, gx, gy, 1);
                    });
                }

                using (var builder = renderGraph.AddUnsafePass<CopyNDData>("RTX DLSS Copy ND History", out var cData))
                {
                    cData.src = normalDepthTex;
                    cData.dst = histND;
                    builder.UseTexture(cData.src, AccessFlags.Read);
                    builder.UseTexture(cData.dst, AccessFlags.Write);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((CopyNDData data, UnsafeGraphContext ctx) =>
                    {
                        CommandBufferHelpers.GetNativeCommandBuffer(ctx.cmd).CopyTexture(data.src, data.dst);
                    });
                }

                if (SkipSpatialAndComposite)
                {
                    _histIdx = writeIdx;
                    _hasHistory = true;
                    _prevViewProj = viewProj;
                    _frameIndex++;
                    return;
                }

                rDesc.name = "_RTXLightB";
                TextureHandle lightB = renderGraph.CreateTexture(rDesc);

                var outDesc = new TextureDesc(nativeW, nativeH)
                {
                    name = "_RTXDLSSOutput",
                    colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                    enableRandomWrite = true,
                    clearBuffer = false
                };
                TextureHandle upscaledTex = renderGraph.CreateTexture(outDesc);

                int dPasses = Mathf.Clamp(settings.denoisePasses, 0, 5);
                TextureHandle curIn = lightA;
                TextureHandle curOut = lightB;
                for (int p = 0; p < dPasses; p++)
                {
                    int step = 1 << p;
                    AddSpatialPass(renderGraph, settings.dlssCompute, normalDepthTex, albedoTex, curIn, curOut, renderW, renderH, step, settings, $"RTX OpenDenoiser {p + 1}");
                    TextureHandle tmp = curIn;
                    curIn = curOut;
                    curOut = tmp;
                }

                using (var builder = renderGraph.AddComputePass<DlssUpscaleData>("RTX DLSS Upscale CAS", out var uData))
                {
                    uData.cs             = settings.dlssCompute;
                    uData.kernel         = _kUpscale;
                    uData.normalDepthTex = normalDepthTex;
                    uData.albedoTex      = albedoTex;
                    uData.inputTex       = curIn;
                    uData.outputTex      = upscaledTex;
                    uData.renderW        = renderW;
                    uData.renderH        = renderH;
                    uData.nativeW        = nativeW;
                    uData.nativeH        = nativeH;
                    uData.sharpness      = settings.sharpness;

                    builder.UseTexture(uData.normalDepthTex, AccessFlags.Read);
                    builder.UseTexture(uData.albedoTex, AccessFlags.Read);
                    builder.UseTexture(uData.inputTex, AccessFlags.Read);
                    builder.UseTexture(uData.outputTex, AccessFlags.Write);
                    builder.AllowPassCulling(false);

                    builder.SetRenderFunc((DlssUpscaleData data, ComputeGraphContext ctx) =>
                    {
                        var cmd = ctx.cmd;
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_NormalDepthTex", data.normalDepthTex);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_AlbedoTex", data.albedoTex);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_DenoiseInputTex", data.inputTex);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_OutputTex", data.outputTex);
                        cmd.SetComputeVectorParam(data.cs, "_RenderRes", new Vector4(data.renderW, data.renderH, 0, 0));
                        cmd.SetComputeVectorParam(data.cs, "_NativeRes", new Vector4(data.nativeW, data.nativeH, 0, 0));
                        cmd.SetComputeFloatParam(data.cs, "_Sharpness", data.sharpness);

                        int gx = Mathf.CeilToInt(data.nativeW / 16.0f);
                        int gy = Mathf.CeilToInt(data.nativeH / 16.0f);
                        cmd.DispatchCompute(data.cs, data.kernel, gx, gy, 1);
                    });
                }

                finalOutput = upscaledTex;
                _histIdx = writeIdx;
                _hasHistory = true;
            }
            else
            {
                bool moved = viewProj != _prevViewProj
                          || Vector3.SqrMagnitude(camPos - _prevCamPos) > 1e-6f;

                if (moved)
                {
                    _rawSampleIndex = 0;
                    _prevCamPos = camPos;
                }

                int rRead = _rawAccumIdx;
                int rWrite = 1 - _rawAccumIdx;
                TextureHandle rawAccumInHandle = renderGraph.ImportTexture(_rawAccumBuffer[rRead]);
                TextureHandle rawAccumOutHandle = renderGraph.ImportTexture(_rawAccumBuffer[rWrite]);
                var rawOutDesc = new TextureDesc(nativeW, nativeH)
                {
                    name = "_RTXRawAccumOut",
                    colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                    enableRandomWrite = true,
                    clearBuffer = false
                };
                TextureHandle rawOutTex = renderGraph.CreateTexture(rawOutDesc);

                using (var builder = renderGraph.AddComputePass<RawAccumData>("RTX Cycles Raw Accum", out var rData))
                {
                    rData.cs             = settings.dlssCompute;
                    rData.kernel         = _kAccumRaw != -1 ? _kAccumRaw : settings.dlssCompute.FindKernel("CSAccumRaw");
                    rData.rawRadianceTex = rawRadianceTex;
                    rData.rawAccumIn     = rawAccumInHandle;
                    rData.rawAccumTex    = rawAccumOutHandle;
                    rData.outputTex      = rawOutTex;
                    rData.renderW        = renderW;
                    rData.renderH        = renderH;
                    rData.nativeW        = nativeW;
                    rData.nativeH        = nativeH;
                    rData.sampleIndex    = _rawSampleIndex;

                    builder.UseTexture(rData.rawRadianceTex, AccessFlags.Read);
                    builder.UseTexture(rData.rawAccumIn, AccessFlags.Read);
                    builder.UseTexture(rData.rawAccumTex, AccessFlags.Write);
                    builder.UseTexture(rData.outputTex, AccessFlags.Write);
                    builder.AllowPassCulling(false);

                    builder.SetRenderFunc((RawAccumData data, ComputeGraphContext ctx) =>
                    {
                        var cmd = ctx.cmd;
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_RawRadianceTex", data.rawRadianceTex);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_RawAccumInTex", data.rawAccumIn);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_RawAccumTex", data.rawAccumTex);
                        cmd.SetComputeTextureParam(data.cs, data.kernel, "_OutputTex", data.outputTex);
                        cmd.SetComputeVectorParam(data.cs, "_RenderRes", new Vector4(data.renderW, data.renderH, 0, 0));
                        cmd.SetComputeVectorParam(data.cs, "_NativeRes", new Vector4(data.nativeW, data.nativeH, 0, 0));
                        cmd.SetComputeIntParam(data.cs, "_RawSampleIndex", data.sampleIndex);

                        int gx = Mathf.CeilToInt(data.nativeW / 16.0f);
                        int gy = Mathf.CeilToInt(data.nativeH / 16.0f);
                        cmd.DispatchCompute(data.cs, data.kernel, gx, gy, 1);
                    });
                }

                finalOutput = rawOutTex;
                _rawAccumIdx = rWrite;
                _rawSampleIndex++;

                if (SkipSpatialAndComposite)
                {
                    _prevViewProj = viewProj;
                    _frameIndex++;
                    return;
                }
            }

            _prevViewProj = viewProj;
            _frameIndex++;

            if (_compositeMat == null)
            {
                Shader s = Shader.Find("Hidden/RTXShadowsDebug");
                _compositeMat = CoreUtils.CreateEngineMaterial(s);
            }

            if (_compositeMat != null)
            {
                using (var builder = renderGraph.AddRasterRenderPass<CompositePassData>("RTX Cycles Composite", out var compData))
                {
                    compData.src = finalOutput;
                    compData.mat = _compositeMat;
                    builder.UseTexture(compData.src, AccessFlags.Read);
                    builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.AllowPassCulling(false);

                    builder.SetRenderFunc((CompositePassData data, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, data.src, new Vector4(1, 1, 0, 0), data.mat, 1);
                    });
                }
            }
        }

        private void AddSpatialPass(
            RenderGraph renderGraph,
            ComputeShader cs,
            TextureHandle normalDepthTex,
            TextureHandle albedoTex,
            TextureHandle inputTex,
            TextureHandle outputTex,
            int renderW,
            int renderH,
            int stepSize,
            Settings settings,
            string passName)
        {
            using (var builder = renderGraph.AddComputePass<DlssSpatialData>(passName, out var sData))
            {
                sData.cs             = cs;
                sData.kernel         = _kSpatial;
                sData.normalDepthTex = normalDepthTex;
                sData.albedoTex      = albedoTex;
                sData.inputTex       = inputTex;
                sData.outputTex      = outputTex;
                sData.renderW        = renderW;
                sData.renderH        = renderH;
                sData.stepSize       = stepSize;
                sData.normalWeight   = settings.normalWeight;
                sData.depthWeight    = settings.depthWeight;
                sData.albedoWeight   = settings.albedoWeight;
                sData.lumaWeight     = settings.lumaWeight;

                builder.UseTexture(sData.normalDepthTex, AccessFlags.Read);
                builder.UseTexture(sData.albedoTex, AccessFlags.Read);
                builder.UseTexture(sData.inputTex, AccessFlags.Read);
                builder.UseTexture(sData.outputTex, AccessFlags.Write);
                builder.AllowPassCulling(false);

                builder.SetRenderFunc((DlssSpatialData data, ComputeGraphContext ctx) =>
                {
                    var cmd = ctx.cmd;
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_NormalDepthTex", data.normalDepthTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_AlbedoTex", data.albedoTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_DenoiseInputTex", data.inputTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_LightOutTex", data.outputTex);
                    cmd.SetComputeVectorParam(data.cs, "_RenderRes", new Vector4(data.renderW, data.renderH, 0, 0));
                    cmd.SetComputeFloatParam(data.cs, "_NormalWeight", data.normalWeight);
                    cmd.SetComputeFloatParam(data.cs, "_DepthWeight", data.depthWeight);
                    cmd.SetComputeFloatParam(data.cs, "_AlbedoWeight", data.albedoWeight);
                    cmd.SetComputeFloatParam(data.cs, "_LumaWeight", data.lumaWeight);
                    cmd.SetComputeIntParam(data.cs, "_StepSize", data.stepSize);

                    int gx = Mathf.CeilToInt(data.renderW / 16.0f);
                    int gy = Mathf.CeilToInt(data.renderH / 16.0f);
                    cmd.DispatchCompute(data.cs, data.kernel, gx, gy, 1);
                });
            }
        }

        private Material GetCyclesProxyMaterial(Material srcMat)
        {
            if (srcMat.FindPass("RayTracing") >= 0)
                return srcMat;

            if (_proxyShader == null)
                _proxyShader = Shader.Find("Hidden/RTXCyclesProxy");

            if (_proxyShader == null)
                return srcMat;

            if (!_proxyCache.TryGetValue(srcMat, out Material proxy) || proxy == null)
            {
                proxy = new Material(_proxyShader) { hideFlags = HideFlags.HideAndDontSave };
                _proxyCache[srcMat] = proxy;
            }

            Color baseCol = srcMat.HasProperty("_BaseColor") ? srcMat.GetColor("_BaseColor")
                          : (srcMat.HasProperty("_Color") ? srcMat.GetColor("_Color") : new Color(0.7f, 0.7f, 0.7f, 1f));
            proxy.SetColor("_BaseColor", baseCol);

            Texture baseMap = srcMat.HasProperty("_BaseMap") ? srcMat.GetTexture("_BaseMap")
                            : (srcMat.HasProperty("_MainTex") ? srcMat.GetTexture("_MainTex") : null);
            proxy.SetTexture("_BaseMap", baseMap != null ? baseMap : Texture2D.whiteTexture);

            if (srcMat.HasProperty("_BaseMap"))
            {
                proxy.SetTextureScale("_BaseMap", srcMat.GetTextureScale("_BaseMap"));
                proxy.SetTextureOffset("_BaseMap", srcMat.GetTextureOffset("_BaseMap"));
            }

            float metallic = srcMat.HasProperty("_Metallic") ? srcMat.GetFloat("_Metallic") : 0f;
            float smoothness = srcMat.HasProperty("_Smoothness") ? srcMat.GetFloat("_Smoothness")
                             : (srcMat.HasProperty("_Glossiness") ? srcMat.GetFloat("_Glossiness") : 0.4f);
            Color emission = srcMat.HasProperty("_EmissionColor") ? srcMat.GetColor("_EmissionColor") : Color.black;

            Texture metMap = srcMat.HasProperty("_MetallicGlossMap") ? srcMat.GetTexture("_MetallicGlossMap") : null;
            proxy.SetFloat("_UseMetallicMap", metMap != null ? 1f : 0f);
            proxy.SetTexture("_MetallicGlossMap", metMap != null ? metMap : Texture2D.whiteTexture);

            proxy.SetFloat("_Metallic", metallic);
            proxy.SetFloat("_Smoothness", smoothness);
            proxy.SetColor("_EmissionColor", emission);

            return proxy;
        }

        private readonly Light[] _pointLightScratch = new Light[4];

        private int PopulateCyclesRTASAndHash(
            UniversalLightData lightData,
            Settings settings,
            out Light[] pointLights,
            out int pCount,
            out bool buildRtasNow,
            out bool hasBH,
            out Vector3 bhPos,
            out Vector3 bhNormal,
            out Vector4 bhRadii,
            out Vector3 bhColor,
            out bool hasExp,
            out Vector3 expPos,
            out Vector4 expParams,
            out Vector3 expColor)
        {
            if (FreezeRTASForAccumulation && _cachedRenderers != null && _rtas != null && !_rtasNeedsBuild)
            {
                pointLights = _pointLightScratch;
                pCount = _cachedActivePointCount;
                buildRtasNow = false;
                hasBH = _cachedHasBH;
                bhPos = _cachedBhPos;
                bhNormal = _cachedBhNormal;
                bhRadii = _cachedBhRadii;
                bhColor = _cachedBhColor;
                hasExp = _cachedHasExp;
                expPos = _cachedExpPos;
                expParams = _cachedExpParams;
                expColor = _cachedExpColor;
                return _cachedSceneHash;
            }

            hasBH = false;
            bhPos = Vector3.zero;
            bhNormal = Vector3.up;
            bhRadii = Vector4.zero;
            bhColor = Vector3.zero;
            hasExp = false;
            expPos = Vector3.zero;
            expParams = Vector4.zero;
            expColor = Vector3.zero;
            int frame = Time.frameCount;
            if (_cachedRenderers == null || _cachedLights == null || Mathf.Abs(frame - _lastCacheFrame) >= 120)
            {
                int prevLen = _cachedRenderers != null ? _cachedRenderers.Length : -1;
                _cachedRenderers = Object.FindObjectsByType<MeshRenderer>();
                _cachedFilters = new MeshFilter[_cachedRenderers.Length];
                _cachedSkinned = Object.FindObjectsByType<SkinnedMeshRenderer>();
                _cachedLights = Object.FindObjectsByType<Light>();
                _lastCacheFrame = frame;

                if (_transformAccess.isCreated) _transformAccess.Dispose();
                if (_transformHashes.IsCreated) _transformHashes.Dispose();

                var trs = new Transform[_cachedRenderers.Length];
                for (int i = 0; i < _cachedRenderers.Length; i++)
                {
                    if (_cachedRenderers[i])
                    {
                        trs[i] = _cachedRenderers[i].transform;
                        _cachedFilters[i] = _cachedRenderers[i].GetComponent<MeshFilter>();
                    }
                }

                _transformAccess = new TransformAccessArray(trs);
                _transformHashes = new NativeArray<int>(_cachedRenderers.Length, Allocator.Persistent);
                if (prevLen != _cachedRenderers.Length)
                    _rtasNeedsBuild = true;
            }

            if (_cachedRenderers.Length > 0)
            {
                var job = new TransformHashJob { hashes = _transformHashes };
                job.Schedule(_transformAccess).Complete();
            }

            int layerMask = settings.rayTracingLayers.value;
            pointLights = _pointLightScratch;
            pCount = 0;

            unchecked
            {
                int geoHash = 17;
                bool checkMats = (frame % 15 == 0) || _rtasNeedsBuild;
                int matHash = checkMats ? 17 : _cachedMatHash;
                for (int i = 0; i < _cachedRenderers.Length; i++)
                {
                    MeshRenderer mr = _cachedRenderers[i];
                    if (!mr || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                    if ((layerMask & (1 << mr.gameObject.layer)) == 0) continue;
                    if (mr.shadowCastingMode == ShadowCastingMode.Off) continue;

                    geoHash = geoHash * 31 + _transformHashes[i];
                    if (checkMats)
                    {
                        _matScratch.Clear();
                        mr.GetSharedMaterials(_matScratch);
                        for (int s = 0; s < _matScratch.Count; s++)
                        {
                            Material mat = _matScratch[s];
                            if (!mat) continue;
                            if (mat.HasProperty("_BaseColor")) matHash = matHash * 31 + mat.GetColor("_BaseColor").GetHashCode();
                            if (mat.HasProperty("_Metallic")) matHash = matHash * 31 + mat.GetFloat("_Metallic").GetHashCode();
                            if (mat.HasProperty("_Smoothness")) matHash = matHash * 31 + mat.GetFloat("_Smoothness").GetHashCode();
                            if (mat.HasProperty("_EmissionColor")) matHash = matHash * 31 + mat.GetColor("_EmissionColor").GetHashCode();
                        }
                    }
                }
                if (checkMats) _cachedMatHash = matHash;
                geoHash = geoHash * 31 + _cachedMatHash;

                for (int i = 0; i < _cachedSkinned.Length; i++)
                {
                    SkinnedMeshRenderer smr = _cachedSkinned[i];
                    if (!smr || !smr.enabled || !smr.gameObject.activeInHierarchy || !smr.sharedMesh) continue;
                    if ((layerMask & (1 << smr.gameObject.layer)) == 0) continue;
                    if (smr.shadowCastingMode == ShadowCastingMode.Off) continue;

                    geoHash = geoHash * 31 + smr.transform.position.GetHashCode();
                    geoHash = geoHash * 31 + smr.transform.rotation.GetHashCode();
                    geoHash = geoHash * 31 + smr.transform.lossyScale.GetHashCode();
                    geoHash = geoHash * 31 + smr.bounds.center.GetHashCode();
                    if (Application.isPlaying)
                        geoHash = geoHash * 31 + frame;
                }

                buildRtasNow = _rtasNeedsBuild || geoHash != _prevGeometryHash;
                if (buildRtasNow)
                {
                    _rtas.ClearInstances();
                    for (int i = 0; i < _cachedRenderers.Length; i++)
                    {
                        MeshRenderer mr = _cachedRenderers[i];
                        if (!mr || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                        if ((layerMask & (1 << mr.gameObject.layer)) == 0) continue;
                        if (mr.shadowCastingMode == ShadowCastingMode.Off) continue;

                        MeshFilter mf = _cachedFilters[i];
                        if (!mf || !mf.sharedMesh) continue;

                        _matScratch.Clear();
                        mr.GetSharedMaterials(_matScratch);
                        if (_matScratch.Count > 0 && _matScratch[0] && _matScratch[0].renderQueue >= 3000)
                            continue;

                        Mesh mesh = mf.sharedMesh;
                        int subCount = mesh.subMeshCount;
                        Matrix4x4 l2w = mr.localToWorldMatrix;
                        for (int s = 0; s < subCount; s++)
                        {
                            if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                            Material mat = (s < _matScratch.Count && _matScratch[s]) ? _matScratch[s] : mr.sharedMaterial;
                            if (!mat) continue;

                            Material rtMat = GetCyclesProxyMaterial(mat);
                            RayTracingMeshInstanceConfig cfg = new RayTracingMeshInstanceConfig(mesh, (uint)s, rtMat);
                            _rtas.AddInstance(in cfg, l2w, id: (uint)mr.gameObject.layer);
                        }
                    }

                    for (int i = 0; i < _cachedSkinned.Length; i++)
                    {
                        SkinnedMeshRenderer smr = _cachedSkinned[i];
                        if (!smr || !smr.enabled || !smr.gameObject.activeInHierarchy || !smr.sharedMesh) continue;
                        if ((layerMask & (1 << smr.gameObject.layer)) == 0) continue;
                        if (smr.shadowCastingMode == ShadowCastingMode.Off) continue;

                        if (!_bakedSkinnedMeshes.TryGetValue(smr, out Mesh bakedMesh) || bakedMesh == null)
                        {
                            bakedMesh = new Mesh { hideFlags = HideFlags.DontSave };
                            _bakedSkinnedMeshes[smr] = bakedMesh;
                        }
                        smr.BakeMesh(bakedMesh, false);

                        _matScratch.Clear();
                        smr.GetSharedMaterials(_matScratch);
                        if (_matScratch.Count > 0 && _matScratch[0] && _matScratch[0].renderQueue >= 3000)
                            continue;

                        int subCount = bakedMesh.subMeshCount;
                        Matrix4x4 l2w = smr.localToWorldMatrix;
                        for (int s = 0; s < subCount; s++)
                        {
                            if (bakedMesh.GetTopology(s) != MeshTopology.Triangles) continue;
                            Material mat = (s < _matScratch.Count && _matScratch[s]) ? _matScratch[s] : smr.sharedMaterial;
                            if (!mat) continue;

                            Material rtMat = GetCyclesProxyMaterial(mat);
                            RayTracingMeshInstanceConfig cfg = new RayTracingMeshInstanceConfig(bakedMesh, (uint)s, rtMat);
                            _rtas.AddInstance(in cfg, l2w, id: (uint)smr.gameObject.layer);
                        }
                    }

                    _prevGeometryHash = geoHash;
                    _rtasNeedsBuild = false;
                }

                int hash = geoHash;
                hash = hash * 31 + settings.maxBounces;
                hash = hash * 31 + settings.bounceIntensity.GetHashCode();
                hash = hash * 31 + settings.directionalRadius.GetHashCode();
                hash = hash * 31 + settings.pointLightRadius.GetHashCode();
                hash = hash * 31 + (int)settings.debugView;

                if (lightData.mainLightIndex >= 0 && lightData.mainLightIndex < lightData.visibleLights.Length)
                {
                    VisibleLight ml = lightData.visibleLights[lightData.mainLightIndex];
                    hash = hash * 31 + ml.localToWorldMatrix.GetColumn(2).GetHashCode();
                    hash = hash * 31 + ml.finalColor.GetHashCode();
                }

                for (int i = 0; i < _cachedLights.Length && pCount < 4; i++)
                {
                    Light pl = _cachedLights[i];
                    if (!pl || !pl.enabled || !pl.gameObject.activeInHierarchy) continue;
                    if (pl.type != LightType.Point || pl.intensity <= 0f) continue;

                    _pointLightScratch[pCount] = pl;
                    hash = hash * 31 + pl.transform.position.GetHashCode();
                    hash = hash * 31 + pl.range.GetHashCode();
                    hash = hash * 31 + (pl.color.linear * pl.intensity).GetHashCode();
                    pCount++;
                }
                hash = hash * 31 + pCount;

                if (settings.enableBlackHoleLight)
                {
                    for (int i = 0; i < _cachedRenderers.Length; i++)
                    {
                        MeshRenderer mr = _cachedRenderers[i];
                        if (!mr || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                        Material m = mr.sharedMaterial;
                        if (!m || !m.shader || m.shader.name != "Procedural/BlackHole") continue;

                        float worldHalfExtent = Mathf.Max(mr.bounds.extents.x, Mathf.Max(mr.bounds.extents.y, mr.bounds.extents.z));
                        float bhScale = m.HasProperty("_BlackHoleScale") ? m.GetFloat("_BlackHoleScale") : 1.0f;
                        float rs = m.HasProperty("_SchwarzschildRadius") ? m.GetFloat("_SchwarzschildRadius") : 0.068f;
                        float rOutFrac = m.HasProperty("_DiskOuterRadius") ? m.GetFloat("_DiskOuterRadius") : 0.44f;
                        float tilt = m.HasProperty("_DiskTilt") ? m.GetFloat("_DiskTilt") : 11.0f;
                        float orbitSpeed = m.HasProperty("_OrbitSpeed") ? m.GetFloat("_OrbitSpeed") : 1.0f;
                        Color tint = m.HasProperty("_DiskTint") ? m.GetColor("_DiskTint") : settings.blackHoleFallbackColor;

                        float rOut = worldHalfExtent * Mathf.Clamp(rOutFrac * 2.0f, 0.2f, 1.0f);
                        float rHor = worldHalfExtent * Mathf.Clamp(rs * 2.0f * bhScale, 0.05f, 0.45f);
                        float rIn  = Mathf.Min(rHor * 2.2f, rOut * 0.7f);

                        float phase = (Application.isPlaying ? Time.time : 0f) * orbitSpeed;
                        Quaternion diskRot = mr.transform.rotation * Quaternion.Euler(tilt, phase * Mathf.Rad2Deg * 0.5f, 0f);

                        hasBH = true;
                        bhPos = mr.transform.position;
                        bhNormal = (diskRot * Vector3.up).normalized;
                        bhRadii = new Vector4(rIn, rOut, rHor, settings.blackHoleLightIntensity);
                        bhColor = new Vector3(tint.r * settings.blackHoleFallbackColor.r, tint.g * settings.blackHoleFallbackColor.g, tint.b * settings.blackHoleFallbackColor.b);

                        hash = hash * 31 + bhPos.GetHashCode();
                        hash = hash * 31 + mr.transform.rotation.GetHashCode();
                        hash = hash * 31 + mr.transform.lossyScale.GetHashCode();
                        hash = hash * 31 + bhRadii.GetHashCode();
                        hash = hash * 31 + bhColor.GetHashCode();
                        break;
                    }
                }

                for (int i = 0; i < _cachedRenderers.Length; i++)
                {
                    MeshRenderer mr = _cachedRenderers[i];
                    if (!mr || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                    Material m = mr.sharedMaterial;
                    if (!m || !m.shader || m.shader.name != "Procedural/VolumetricExplosion") continue;

                    float p = m.HasProperty("_Progress") ? Mathf.Clamp01(m.GetFloat("_Progress")) : 0.25f;
                    if (p >= 0.99f) continue;

                    float worldHalfExtent = Mathf.Max(mr.bounds.extents.x, Mathf.Max(mr.bounds.extents.y, mr.bounds.extents.z));
                    float fromBottom = m.HasProperty("_FromBottom") ? m.GetFloat("_FromBottom") : 0.0f;
                    float fireRadius = worldHalfExtent * Mathf.Lerp(0.22f, 0.72f, Mathf.Pow(p, 0.44f));
                    float hdr = m.HasProperty("_EmissionHDR") ? m.GetFloat("_EmissionHDR") : 28.0f;
                    float flashCurve = Mathf.Exp(-p * 3.2f) * (1.0f - p);

                    hasExp = true;
                    expPos = mr.transform.position + (fromBottom > 0.5f ? mr.transform.up * (-worldHalfExtent * 0.45f) : Vector3.zero);
                    expParams = new Vector4(fireRadius, hdr * 3.5f * flashCurve, p, 0f);
                    expColor = new Vector3(1.0f, 0.52f, 0.16f);

                    hash = hash * 31 + expPos.GetHashCode();
                    hash = hash * 31 + expParams.GetHashCode();
                    break;
                }

                _cachedActivePointCount = pCount;
                _cachedHasBH = hasBH;
                _cachedBhPos = bhPos;
                _cachedBhNormal = bhNormal;
                _cachedBhRadii = bhRadii;
                _cachedBhColor = bhColor;
                _cachedHasExp = hasExp;
                _cachedExpPos = expPos;
                _cachedExpParams = expParams;
                _cachedExpColor = expColor;
                _cachedSceneHash = hash;

                return hash;
            }
        }

        public void Dispose()
        {
            _rtas?.Release();
            _rtas = null;
            _historyLight[0]?.Release();
            _historyLight[1]?.Release();
            _historyLight[0] = null;
            _historyLight[1] = null;
            _historyNormalDepth?.Release();
            _historyNormalDepth = null;
            _rawAccumBuffer[0]?.Release();
            _rawAccumBuffer[1]?.Release();
            _rawAccumBuffer[0] = null;
            _rawAccumBuffer[1] = null;
            if (_transformAccess.isCreated) _transformAccess.Dispose();
            if (_transformHashes.IsCreated) _transformHashes.Dispose();
            if (_compositeMat != null)
            {
                CoreUtils.Destroy(_compositeMat);
                _compositeMat = null;
            }
            foreach (var kv in _bakedSkinnedMeshes)
            {
                if (kv.Value)
                    CoreUtils.Destroy(kv.Value);
            }
            _bakedSkinnedMeshes.Clear();
            foreach (var kv in _proxyCache)
            {
                if (kv.Value)
                    CoreUtils.Destroy(kv.Value);
            }
            _proxyCache.Clear();
        }
    }

    private class RTXShadowsPass : ScriptableRenderPass
    {
        private readonly RTXShadowsFeature _owner;
        private RayTracingAccelerationStructure _rtas;
        private static readonly int s_ShadowMaskId = Shader.PropertyToID("_RTXShadowMask");
        private static readonly int s_PointShadowMaskId = Shader.PropertyToID("_RTXPointShadowMask");
        private static readonly int s_BounceMaskId = Shader.PropertyToID("_RTXBounceMask");

        public RTXShadowsPass(RTXShadowsFeature owner)
        {
            _owner = owner;
            renderPassEvent = RenderPassEvent.AfterRenderingPrePasses;

            ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);

            if (SystemInfo.supportsInlineRayTracing)
            {
                var rtasSettings = new RayTracingAccelerationStructure.Settings
                {
                    rayTracingModeMask = RayTracingAccelerationStructure.RayTracingModeMask.Everything,
                    managementMode = RayTracingAccelerationStructure.ManagementMode.Manual,
                    layerMask = _owner.settings.rayTracingLayers
                };
                _rtas = new RayTracingAccelerationStructure(rtasSettings);
            }
        }

        private class PassData
        {
            public ComputeShader cs;
            public RayTracingAccelerationStructure rtas;
            public TextureHandle depthTex;
            public TextureHandle normalsTex;
            public TextureHandle outputMask;
            public TextureHandle outputPointMask;
            public TextureHandle outputBounceMask;

            public int width;
            public int height;
            public Matrix4x4 invViewProj;
            public Vector3 cameraWorldPos;
            public float uvFlipY;
            public float rayBias;
            public int samples;
            public float blurStrength;

            public int hasDirLight;
            public Vector3 dirLightDir;
            public Vector3 dirLightColor;
            public float dirRadius;
            public int dirLightMask;
            public bool buildRtas;

            public int pointLightCount;
            public Vector4[] pointLights = new Vector4[4];
            public Vector4[] pointLightColors = new Vector4[4];
            public Vector4 pointLightMasks;
            public int[] pointLightMasksInt = new int[] { -1, -1, -1, -1 };
            public float pointRadius;

            public int enableBounce;
            public int bounceSamples;
            public int bounceDepth;
            public float bounceIntensity;
            public float bounceMaxDist;
        }

        private class FilterPassData
        {
            public ComputeShader cs;
            public int kernel;
            public TextureHandle depthTex;
            public TextureHandle normalsTex;
            public TextureHandle inputMainTex;
            public TextureHandle inputPointTex;
            public TextureHandle inputBounceTex;
            public TextureHandle outputMainTex;
            public TextureHandle outputPointTex;
            public TextureHandle outputBounceTex;
            public int width;
            public int height;
            public Vector2 nearFarClip;
            public float dirRadius;
            public float pointRadius;
            public float blurStrength;
            public int enableBounce;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (_rtas == null) return;

            var settings = _owner.settings;
            var resourceData = frameData.Get<UniversalResourceData>();
            var cameraData   = frameData.Get<UniversalCameraData>();
            var lightData    = frameData.Get<UniversalLightData>();

            if (!resourceData.cameraDepthTexture.IsValid() || !resourceData.cameraNormalsTexture.IsValid())
                return;

            int width  = cameraData.cameraTargetDescriptor.width;
            int height = cameraData.cameraTargetDescriptor.height;

            bool needsBlur = ((settings.directionalRadius > 0.0001f || settings.pointLightRadius > 0.0001f) || settings.enableBounce)
                          && settings.blurSmoothness > 0.001f;

            var desc = new TextureDesc(width, height)
            {
                name = "_RTXShadowMask",
                colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                enableRandomWrite = true,
                clearBuffer = false
            };
            TextureHandle rawMask = renderGraph.CreateTexture(desc);
            desc.name = "_RTXPointShadowMask";
            TextureHandle rawPointMask = renderGraph.CreateTexture(desc);
            desc.name = "_RTXBounceMask";
            TextureHandle rawBounceMask = renderGraph.CreateTexture(desc);

            Matrix4x4 gpuProj = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(), false);
            Matrix4x4 viewProj = gpuProj * cameraData.GetViewMatrix();

            using (var builder = renderGraph.AddComputePass<PassData>("RTX Shadows Pass", out var passData))
            {
                passData.cs               = settings.rtxShadowsCompute;
                passData.rtas             = _rtas;
                passData.depthTex         = resourceData.cameraDepthTexture;
                passData.normalsTex       = resourceData.cameraNormalsTexture;
                passData.outputMask       = rawMask;
                passData.outputPointMask  = rawPointMask;
                passData.outputBounceMask = rawBounceMask;
                passData.width            = width;
                passData.height           = height;
                passData.rayBias          = settings.rayBias;
                passData.samples          = settings.samples;
                passData.blurStrength     = settings.blurSmoothness;
                passData.dirRadius        = settings.directionalRadius;
                passData.pointRadius      = settings.pointLightRadius;

                passData.invViewProj    = viewProj.inverse;
                passData.cameraWorldPos = cameraData.worldSpaceCameraPos;
                passData.uvFlipY        = 0.0f;

                passData.enableBounce    = settings.enableBounce ? 1 : 0;
                passData.bounceSamples   = settings.bounceSamples;
                passData.bounceDepth     = settings.maxBounces;
                passData.bounceIntensity = settings.bounceIntensity;
                passData.bounceMaxDist   = settings.bounceMaxDistance;

                passData.hasDirLight = 0;
                if (lightData.mainLightIndex >= 0 && lightData.mainLightIndex < lightData.visibleLights.Length)
                {
                    VisibleLight mainLight = lightData.visibleLights[lightData.mainLightIndex];
                    passData.hasDirLight = 1;
                    passData.dirLightDir = -(Vector3)mainLight.localToWorldMatrix.GetColumn(2);
                    Color dc = mainLight.finalColor;
                    passData.dirLightColor = new Vector3(dc.r, dc.g, dc.b);
                }

                int pCount = 0;
                for (int i = 0; i < lightData.visibleLights.Length && pCount < 4; i++)
                {
                    if (i == lightData.mainLightIndex)
                        continue;

                    VisibleLight vl = lightData.visibleLights[i];
                    if (vl.lightType == LightType.Point)
                    {
                        Vector3 pos = (Vector3)vl.localToWorldMatrix.GetColumn(3);
                        Color pc = vl.finalColor;
                        passData.pointLights[pCount] = new Vector4(pos.x, pos.y, pos.z, vl.range);
                        passData.pointLightColors[pCount] = new Vector4(pc.r, pc.g, pc.b, 1.0f);
                        pCount++;
                    }
                }
                passData.pointLightCount = pCount;
                _owner._lastPointLightCount = pCount;

                builder.UseTexture(passData.depthTex, AccessFlags.Read);
                builder.UseTexture(passData.normalsTex, AccessFlags.Read);
                builder.UseTexture(passData.outputMask, AccessFlags.Write);
                builder.UseTexture(passData.outputPointMask, AccessFlags.Write);
                builder.UseTexture(passData.outputBounceMask, AccessFlags.Write);
                builder.AllowPassCulling(false);

                if (!needsBlur)
                {
                    builder.AllowGlobalStateModification(true);
                    builder.SetGlobalTextureAfterPass(passData.outputMask, s_ShadowMaskId);
                    builder.SetGlobalTextureAfterPass(passData.outputPointMask, s_PointShadowMaskId);
                    builder.SetGlobalTextureAfterPass(passData.outputBounceMask, s_BounceMaskId);
                }

                PopulateManualRTAS();

                builder.SetRenderFunc((PassData data, ComputeGraphContext ctx) =>
                {
                    var cmd = ctx.cmd;
                    int kernel = data.cs.FindKernel("CSMain");

                    cmd.BuildRayTracingAccelerationStructure(data.rtas);

                    cmd.SetRayTracingAccelerationStructure(data.cs, kernel, "_RTAS", data.rtas);
                    cmd.SetComputeTextureParam(data.cs, kernel, "_CameraDepthTexture", data.depthTex);
                    cmd.SetComputeTextureParam(data.cs, kernel, "_CameraNormalsTexture", data.normalsTex);

                    cmd.SetComputeTextureParam(data.cs, kernel, "_RTXShadowMask", data.outputMask);
                    cmd.SetComputeTextureParam(data.cs, kernel, "_RTXPointShadowMask", data.outputPointMask);
                    cmd.SetComputeTextureParam(data.cs, kernel, "_RTXBounceMask", data.outputBounceMask);

                    cmd.SetComputeMatrixParam(data.cs, "_InvViewProj", data.invViewProj);
                    cmd.SetComputeVectorParam(data.cs, "_CameraWorldPos", data.cameraWorldPos);
                    cmd.SetComputeVectorParam(data.cs, "_ScreenRes", new Vector4(data.width, data.height, 0, 0));
                    cmd.SetComputeFloatParam(data.cs, "_RayBias", data.rayBias);
                    cmd.SetComputeFloatParam(data.cs, "_UvFlipY", data.uvFlipY);
                    cmd.SetComputeIntParam(data.cs, "_Samples", data.samples);
                    cmd.SetComputeFloatParam(data.cs, "_BlurStrength", data.blurStrength);

                    cmd.SetComputeIntParam(data.cs, "_HasDirLight", data.hasDirLight);
                    cmd.SetComputeVectorParam(data.cs, "_DirLightDir", data.dirLightDir);
                    cmd.SetComputeVectorParam(data.cs, "_DirLightColor", data.dirLightColor);
                    cmd.SetComputeFloatParam(data.cs, "_DirLightRadius", data.dirRadius);

                    cmd.SetComputeIntParam(data.cs, "_PointLightCount", data.pointLightCount);
                    cmd.SetComputeVectorArrayParam(data.cs, "_PointLights", data.pointLights);
                    cmd.SetComputeVectorArrayParam(data.cs, "_PointLightColors", data.pointLightColors);
                    cmd.SetComputeFloatParam(data.cs, "_PointLightRadius", data.pointRadius);

                    cmd.SetComputeIntParam(data.cs, "_EnableBounce", data.enableBounce);
                    cmd.SetComputeIntParam(data.cs, "_BounceSamples", data.bounceSamples);
                    cmd.SetComputeIntParam(data.cs, "_BounceDepth", data.bounceDepth);
                    cmd.SetComputeFloatParam(data.cs, "_BounceIntensity", data.bounceIntensity);
                    cmd.SetComputeFloatParam(data.cs, "_BounceMaxDist", data.bounceMaxDist);

                    int gx = Mathf.CeilToInt(data.width / 8.0f);
                    int gy = Mathf.CeilToInt(data.height / 8.0f);
                    cmd.DispatchCompute(data.cs, kernel, gx, gy, 1);
                });
            }

            if (needsBlur)
            {
                desc.name = "_RTXShadowTemp";
                TextureHandle tempMain = renderGraph.CreateTexture(desc);
                desc.name = "_RTXPointShadowTemp";
                TextureHandle tempPoint = renderGraph.CreateTexture(desc);
                desc.name = "_RTXBounceTemp";
                TextureHandle tempBounce = renderGraph.CreateTexture(desc);

                desc.name = "_RTXShadowMaskFiltered";
                TextureHandle finalMain = renderGraph.CreateTexture(desc);
                desc.name = "_RTXPointShadowMaskFiltered";
                TextureHandle finalPoint = renderGraph.CreateTexture(desc);
                desc.name = "_RTXBounceMaskFiltered";
                TextureHandle finalBounce = renderGraph.CreateTexture(desc);

                AddFilterPass(renderGraph, resourceData, cameraData, rawMask, rawPointMask, rawBounceMask, tempMain, tempPoint, tempBounce, width, height, "CSFilterH", "RTX Shadow Blur H", false);
                AddFilterPass(renderGraph, resourceData, cameraData, tempMain, tempPoint, tempBounce, finalMain, finalPoint, finalBounce, width, height, "CSFilterV", "RTX Shadow Blur V", true);
            }
        }

        private void AddFilterPass(
            RenderGraph renderGraph,
            UniversalResourceData resourceData,
            UniversalCameraData cameraData,
            TextureHandle inputMain,
            TextureHandle inputPoint,
            TextureHandle inputBounce,
            TextureHandle outputMain,
            TextureHandle outputPoint,
            TextureHandle outputBounce,
            int width,
            int height,
            string kernelName,
            string passName,
            bool setGlobal)
        {
            var settings = _owner.settings;
            using (var builder = renderGraph.AddComputePass<FilterPassData>(passName, out var passData))
            {
                passData.cs              = settings.rtxShadowsCompute;
                passData.kernel          = settings.rtxShadowsCompute.FindKernel(kernelName);
                passData.depthTex        = resourceData.cameraDepthTexture;
                passData.normalsTex      = resourceData.cameraNormalsTexture;
                passData.inputMainTex    = inputMain;
                passData.inputPointTex   = inputPoint;
                passData.inputBounceTex  = inputBounce;
                passData.outputMainTex   = outputMain;
                passData.outputPointTex  = outputPoint;
                passData.outputBounceTex = outputBounce;
                passData.width           = width;
                passData.height          = height;
                passData.nearFarClip     = new Vector2(cameraData.camera.nearClipPlane, cameraData.camera.farClipPlane);
                passData.dirRadius       = settings.directionalRadius;
                passData.pointRadius     = settings.pointLightRadius;
                passData.blurStrength    = settings.blurSmoothness;
                passData.enableBounce    = settings.enableBounce ? 1 : 0;

                builder.UseTexture(passData.depthTex, AccessFlags.Read);
                builder.UseTexture(passData.normalsTex, AccessFlags.Read);
                builder.UseTexture(passData.inputMainTex, AccessFlags.Read);
                builder.UseTexture(passData.inputPointTex, AccessFlags.Read);
                builder.UseTexture(passData.inputBounceTex, AccessFlags.Read);
                builder.UseTexture(passData.outputMainTex, AccessFlags.Write);
                builder.UseTexture(passData.outputPointTex, AccessFlags.Write);
                builder.UseTexture(passData.outputBounceTex, AccessFlags.Write);
                builder.AllowPassCulling(false);

                if (setGlobal)
                {
                    builder.AllowGlobalStateModification(true);
                    builder.SetGlobalTextureAfterPass(passData.outputMainTex, s_ShadowMaskId);
                    builder.SetGlobalTextureAfterPass(passData.outputPointTex, s_PointShadowMaskId);
                    builder.SetGlobalTextureAfterPass(passData.outputBounceTex, s_BounceMaskId);
                }

                builder.SetRenderFunc((FilterPassData data, ComputeGraphContext ctx) =>
                {
                    var cmd = ctx.cmd;
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_CameraDepthTexture", data.depthTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_CameraNormalsTexture", data.normalsTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_RTXShadowInput", data.inputMainTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_RTXPointShadowInput", data.inputPointTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_RTXBounceInput", data.inputBounceTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_RTXShadowMask", data.outputMainTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_RTXPointShadowMask", data.outputPointTex);
                    cmd.SetComputeTextureParam(data.cs, data.kernel, "_RTXBounceMask", data.outputBounceTex);
                    cmd.SetComputeVectorParam(data.cs, "_ScreenRes", new Vector4(data.width, data.height, 0, 0));
                    cmd.SetComputeVectorParam(data.cs, "_NearFarClip", new Vector4(data.nearFarClip.x, data.nearFarClip.y, 0, 0));
                    cmd.SetComputeFloatParam(data.cs, "_DirLightRadius", data.dirRadius);
                    cmd.SetComputeFloatParam(data.cs, "_PointLightRadius", data.pointRadius);
                    cmd.SetComputeFloatParam(data.cs, "_BlurStrength", data.blurStrength);
                    cmd.SetComputeIntParam(data.cs, "_EnableBounce", data.enableBounce);

                    int gx = Mathf.CeilToInt(data.width / 8.0f);
                    int gy = Mathf.CeilToInt(data.height / 8.0f);
                    cmd.DispatchCompute(data.cs, data.kernel, gx, gy, 1);
                });
            }
        }

        private void PopulateManualRTAS()
        {
            _rtas.ClearInstances();
            MeshRenderer[] renderers = Object.FindObjectsByType<MeshRenderer>();
            int layerMask = _owner.settings.rayTracingLayers.value;

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (!mr.enabled || !mr.gameObject.activeInHierarchy)
                    continue;
                if ((layerMask & (1 << mr.gameObject.layer)) == 0)
                    continue;
                if (mr.shadowCastingMode == ShadowCastingMode.Off)
                    continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh)
                    continue;

                Material[] mats = mr.sharedMaterials;
                if (mats.Length > 0 && mats[0].renderQueue >= 3000)
                    continue;

                Mesh mesh = mf.sharedMesh;
                int subCount = mesh.subMeshCount;
                for (int s = 0; s < subCount; s++)
                {
                    Material mat = (s < mats.Length && mats[s]) ? mats[s] : mr.sharedMaterial;
                    if (!mat)
                        continue;

                    RayTracingMeshInstanceConfig cfg = new RayTracingMeshInstanceConfig(mesh, (uint)s, mat);
                    _rtas.AddInstance(in cfg, mr.localToWorldMatrix);
                }
            }
        }

        public void Dispose()
        {
            _rtas?.Release();
            _rtas = null;
        }
    }

    private class RTXDebugViewPass : ScriptableRenderPass
    {
        private readonly RTXShadowsFeature _owner;
        private Material _debugMat;

        public RTXDebugViewPass(RTXShadowsFeature owner)
        {
            _owner = owner;
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        }

        private class DebugPassData
        {
            public TextureHandle src;
            public Material mat;
            public int mode;
            public int pointCount;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            var cameraData = frameData.Get<UniversalCameraData>();
            if (!resourceData.activeColorTexture.IsValid())
                return;

            if (_debugMat == null)
            {
                Shader s = Shader.Find("Hidden/RTXShadowsDebug");
                
                _debugMat = CoreUtils.CreateEngineMaterial(s);
            }

            var desc = cameraData.cameraTargetDescriptor;
            desc.depthBufferBits = 0;
            TextureHandle tempColor = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_RTXDebugTemp", false);

            using (var builder = renderGraph.AddRasterRenderPass<DebugPassData>("RTX Shadows Debug Overlay", out var passData))
            {
                passData.src = resourceData.activeColorTexture;
                passData.mat = _debugMat;
                passData.mode = (int)_owner.settings.debugView;
                passData.pointCount = _owner._lastPointLightCount;

                builder.UseTexture(passData.src, AccessFlags.Read);
                builder.SetRenderAttachment(tempColor, 0, AccessFlags.Write);
                builder.AllowPassCulling(false);

                builder.SetRenderFunc((DebugPassData data, RasterGraphContext ctx) =>
                {
                    data.mat.SetInt("_RTXDebugMode", data.mode);
                    data.mat.SetInt("_RTXDebugPointCount", data.pointCount);
                    Blitter.BlitTexture(ctx.cmd, data.src, new Vector4(1, 1, 0, 0), data.mat, 0);
                });
            }

            using (var builder = renderGraph.AddRasterRenderPass<DebugPassData>("RTX Shadows Debug CopyBack", out var passData))
            {
                passData.src = tempColor;
                builder.UseTexture(passData.src, AccessFlags.Read);
                builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.Write);
                builder.AllowPassCulling(false);

                builder.SetRenderFunc((DebugPassData data, RasterGraphContext ctx) =>
                {
                    Blitter.BlitTexture(ctx.cmd, data.src, new Vector4(1, 1, 0, 0), 0.0f, false);
                });
            }
        }

        public void Dispose()
        {
            if (_debugMat != null)
            {
                CoreUtils.Destroy(_debugMat);
                _debugMat = null;
            }
        }
    }
}
