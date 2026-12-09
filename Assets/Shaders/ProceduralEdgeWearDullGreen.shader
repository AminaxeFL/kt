Shader "Procedural/EdgeWearDullGreen"
{
    Properties
    {
        _PaintColor ("Dull Green Paint Albedo", Color) = (0.16, 0.22, 0.14, 1)
        _PrimerColor ("Chipped Primer Rim", Color) = (0.11, 0.12, 0.10, 1)
        _WearColor ("Bare Metal F0 Albedo", Color) = (0.54, 0.56, 0.53, 1)
        _DirtColor ("Crevice Dirt Albedo", Color) = (0.06, 0.06, 0.05, 1)

        _EdgeWearStrength ("Edge Wear Strength", Float) = 1.9
        _EdgeWearThreshold ("Edge Wear Threshold", Float) = 0.56
        _EdgeWearSharpness ("Chipping Crispness", Float) = 0.025
        _PaintThickness ("Paint Layer Bump Height", Float) = 0.045
        _ChipBreakupScale ("4K Chip Flake Detail", Float) = 2.4

        _ScratchScale ("Scratch Scale", Float) = 6.5
        _ScratchInfluence ("Scratch Influence", Float) = 0.5
        _ScratchDepth ("Scratch Bump Depth", Float) = 0.025
        _MicroScratchDensity ("4K Hairline Scratch Density", Float) = 1.0
        _GrungeScale ("Grunge Scale", Float) = 1.8
        _GrungeFactor ("Grunge Variation", Float) = 0.65
        _SmudgeScale ("Smudge Scale", Float) = 2.8

        _BaseMetallic ("Paint Metallic", Float) = 0.0
        _WearMetallic ("Bare Metal Metallic", Float) = 0.95
        _PaintRoughness ("Paint Roughness", Float) = 0.78
        _MetalRoughness ("Bare Metal Roughness", Float) = 0.28
        _SmudgeRoughnessDelta ("Smudge Roughness Delta", Float) = 0.22
        _BrushedMetalStrength ("Brushed Metal Grain", Float) = 1.0

        _CreviceStrength ("Crevice Dirt and AO", Float) = 0.7
        _CreviceGamma ("Crevice Gamma", Float) = 4.5
        _BumpScale ("Micro Grain Scale", Float) = 150.0
        _BumpStrength ("Micro Grain Bump", Float) = 0.035
        _CoatOrangePeel ("4K Paint Orange Peel", Float) = 1.0

        _TriplanarBlend ("Triplanar Blend", Float) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _PaintColor;
                half4 _PrimerColor;
                half4 _WearColor;
                half4 _DirtColor;
                float _EdgeWearStrength;
                float _EdgeWearThreshold;
                float _EdgeWearSharpness;
                float _PaintThickness;
                float _ChipBreakupScale;
                float _ScratchScale;
                float _ScratchInfluence;
                float _ScratchDepth;
                float _MicroScratchDensity;
                float _GrungeScale;
                float _GrungeFactor;
                float _SmudgeScale;
                float _BaseMetallic;
                float _WearMetallic;
                float _PaintRoughness;
                float _MetalRoughness;
                float _SmudgeRoughnessDelta;
                float _BrushedMetalStrength;
                float _CreviceStrength;
                float _CreviceGamma;
                float _BumpScale;
                float _BumpStrength;
                float _CoatOrangePeel;
                float _TriplanarBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uvLM : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float fogCoord : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 5);
            };

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float3 GradNoise2D_Deriv(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);

                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);

                float2 g00 = Hash22(i + float2(0.0, 0.0)) * 2.0 - 1.0;
                float2 g10 = Hash22(i + float2(1.0, 0.0)) * 2.0 - 1.0;
                float2 g01 = Hash22(i + float2(0.0, 1.0)) * 2.0 - 1.0;
                float2 g11 = Hash22(i + float2(1.0, 1.0)) * 2.0 - 1.0;

                float v00 = dot(g00, f - float2(0.0, 0.0));
                float v10 = dot(g10, f - float2(1.0, 0.0));
                float v01 = dot(g01, f - float2(0.0, 1.0));
                float v11 = dot(g11, f - float2(1.0, 1.0));

                float k0 = v00;
                float k1 = v10 - v00;
                float k2 = v01 - v00;
                float k4 = v00 - v10 - v01 + v11;

                float2 g0 = g00;
                float2 g1 = g10 - g00;
                float2 g2 = g01 - g00;
                float2 g4 = g00 - g10 - g01 + g11;

                float val = k0 + k1 * u.x + k2 * u.y + k4 * u.x * u.y;
                float2 dVal = (g0 + g1 * u.x + g2 * u.y + g4 * u.x * u.y)
                            + du * float2(k1 + k4 * u.y, k2 + k4 * u.x);

                return float3(val * 0.5 + 0.5, dVal * 0.5);
            }

            float3 Fbm2D_Deriv(float2 p, float filterWidth, int octaves)
            {
                float val = 0.0;
                float2 grad = float2(0.0, 0.0);
                float amp = 0.5;
                float norm = 0.0;

                const float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                const float2x2 rotT = float2x2(0.80, 0.60, -0.60, 0.80);
                float2x2 accumRot = float2x2(1.0, 0.0, 0.0, 1.0);
                float freq = 1.0;
                float2 q = p;

                for (int i = 0; i < octaves; i++)
                {
                    float aa = smoothstep(1.15, 0.25, filterWidth * freq);
                    if (aa > 0.001)
                    {
                        float3 n = GradNoise2D_Deriv(q);
                        val += amp * lerp(0.5, n.x, aa);
                        grad += mul(accumRot, n.yz) * (amp * freq * aa);
                    }
                    else
                    {
                        val += amp * 0.5;
                    }

                    norm += amp;
                    q = mul(rot, q) * 2.03 + float2(17.3, 9.7);
                    accumRot = mul(accumRot, rotT);
                    freq *= 2.03;
                    amp *= 0.5;
                }

                float invNorm = 1.0 / max(norm, 1e-4);
                return float3(val * invNorm, grad * invNorm);
            }

            float2 VoronoiChip2D(float2 p)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float f1 = 8.0;
                float f2 = 8.0;

                [unroll]
                for (int j = -1; j <= 1; j++)
                {
                    [unroll]
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j);
                        float2 o = Hash22(n + g);
                        float2 r = g + (0.12 + 0.76 * o) - f;
                        float d = dot(r, r);
                        if (d < f1)
                        {
                            f2 = f1;
                            f1 = d;
                        }
                        else if (d < f2)
                        {
                            f2 = d;
                        }
                    }
                }

                return float2(sqrt(f1), sqrt(f2) - sqrt(f1));
            }

            float3 ScratchLayer_Deriv(float2 uv, float2 dir, float densityThresh, float widthScale, float filterWidth)
            {
                float2 ortho = float2(-dir.y, dir.x);
                float2 p = float2(dot(uv, dir), dot(uv, ortho));
                float2 scaled = p * float2(0.32, 6.5);

                float aa = smoothstep(0.95, 0.15, filterWidth * 6.5);
                if (aa <= 0.001)
                    return float3(0, 0, 0);

                float2 cell = floor(scaled);
                float2 local = frac(scaled) - 0.5;

                float rnd = Hash21(cell);
                if (rnd < densityThresh)
                    return float3(0, 0, 0);

                float rnd2 = Hash21(cell + float2(41.7, 19.3));
                float curve = sin(local.x * 3.14159 + rnd2 * 6.28) * 0.12;
                float yOff = (rnd2 - 0.5) * 0.55 + curve;
                float dist = local.y - yOff;

                float halfLen = 0.25 + 0.23 * Hash21(cell + float2(7.1, 83.2));
                float endMask = smoothstep(halfLen, halfLen * 0.55, abs(local.x));

                float w = (0.045 + 0.055 * (1.0 - rnd)) * widthScale;
                float dNorm = dist / max(w, 1e-4);

                float groove = exp(-dNorm * dNorm * 2.4) * endMask * aa;
                float burr = (exp(-(dNorm - 1.5) * (dNorm - 1.5) * 2.2) + exp(-(dNorm + 1.5) * (dNorm + 1.5) * 2.2)) * 0.22 * endMask * aa;
                float height = burr - groove;

                float dGroove = (-2.0 * 2.4 * dNorm / max(w, 1e-4)) * groove;
                float dHeightOrtho = (-dGroove) * 6.5;

                return float3(groove, ortho * dHeightOrtho);
            }

            float3 Scratches2D_Deriv(float2 uv, float filterWidth)
            {
                float3 warp = Fbm2D_Deriv(uv * 0.85, filterWidth * 0.85, 2);
                float2 uvw = uv + (warp.x - 0.5) * 0.18;

                float3 s0 = ScratchLayer_Deriv(uvw, float2(0.96, 0.28), 0.62, 1.0, filterWidth);
                float3 s1 = ScratchLayer_Deriv(uvw + 11.4, float2(0.55, -0.83), 0.66, 0.9, filterWidth);

                float microThresh = lerp(0.92, 0.45, saturate(_MicroScratchDensity * 0.5));
                float3 m0 = ScratchLayer_Deriv(uvw * 3.2 + 23.1, float2(-0.78, 0.62), microThresh, 0.72, filterWidth * 3.2);
                float3 m1 = ScratchLayer_Deriv(uvw * 7.8 + 47.9, float2(0.24, 0.97), microThresh, 0.58, filterWidth * 7.8);

                float mask = saturate(max(max(s0.x, s1.x), max(m0.x, m1.x) * _MicroScratchDensity));
                float2 dH = s0.yz + s1.yz + (m0.yz * 3.2 + m1.yz * 7.8) * (0.45 * _MicroScratchDensity);
                return float3(mask, dH);
            }

            float3 GetTriplanarWeights(float3 normalOS, float blend)
            {
                float sharpness = lerp(18.0, 1.25, saturate(blend));
                float3 w = pow(abs(normalOS), sharpness);
                return w / max(w.x + w.y + w.z, 1e-5);
            }

            void EvaluateTriplanarDetail(
                float3 posOS,
                float3 triWeights,
                float footprintOS,
                float scale,
                int octaves,
                out float val,
                out float3 gradOS)
            {
                float fw = footprintOS * scale;
                float3 fx = Fbm2D_Deriv(posOS.zy * scale, fw, octaves);
                float3 fy = Fbm2D_Deriv(posOS.xz * scale, fw, octaves);
                float3 fz = Fbm2D_Deriv(posOS.xy * scale, fw, octaves);

                val = fx.x * triWeights.x + fy.x * triWeights.y + fz.x * triWeights.z;
                float3 gx = float3(0.0, fx.z, fx.y) * scale;
                float3 gy = float3(fy.y, 0.0, fy.z) * scale;
                float3 gz = float3(fz.y, fz.z, 0.0) * scale;
                gradOS = gx * triWeights.x + gy * triWeights.y + gz * triWeights.z;
            }

            void EvaluateTriplanarScratches(
                float3 posOS,
                float3 triWeights,
                float footprintOS,
                float scale,
                out float val,
                out float3 gradOS)
            {
                float fw = footprintOS * scale;
                float3 sx = Scratches2D_Deriv(posOS.zy * scale, fw);
                float3 sy = Scratches2D_Deriv(posOS.xz * scale, fw);
                float3 sz = Scratches2D_Deriv(posOS.xy * scale, fw);

                val = sx.x * triWeights.x + sy.x * triWeights.y + sz.x * triWeights.z;
                float3 gx = float3(0.0, sx.z, sx.y) * scale;
                float3 gy = float3(sy.y, 0.0, sy.z) * scale;
                float3 gz = float3(sz.y, sz.z, 0.0) * scale;
                gradOS = gx * triWeights.x + gy * triWeights.y + gz * triWeights.z;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                output.normalWS = normInputs.normalWS;
                output.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                OUTPUT_LIGHTMAP_UV(input.uvLM, unity_LightmapST, output.lightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 normalOS = normalize(input.normalOS);
                float3 posOS = input.positionOS;
                float3 faceNormalOS = normalize(cross(ddy(posOS), ddx(posOS)) + float3(1e-6, 1e-6, 1e-6));
                float3 triWeights = GetTriplanarWeights(faceNormalOS, _TriplanarBlend);

                float footprintOS = max(length(fwidth(posOS)), 1e-6);

                float scratchesVal;
                float3 scratchGradOS;
                EvaluateTriplanarScratches(posOS, triWeights, footprintOS, _ScratchScale, scratchesVal, scratchGradOS);

                float grungeVal;
                float3 grungeGradOS;
                EvaluateTriplanarDetail(posOS, triWeights, footprintOS, 0.5 * _GrungeScale, 6, grungeVal, grungeGradOS);

                float smudgeVal;
                float3 smudgeGradOS;
                EvaluateTriplanarDetail(posOS + 7.31, triWeights, footprintOS, 0.5 * _SmudgeScale, 5, smudgeVal, smudgeGradOS);

                float3 dNSmooth = fwidth(normalOS);
                float3 dNFace = fwidth(faceNormalOS);
                float dP = max(footprintOS, 1e-5);
                float smoothCurv = length(dNSmooth) / (dP * 14.0);
                float sharpCurv = length(dNFace) / (dP * 22.0);
                float rawCurvature = saturate(max(smoothCurv, sharpCurv * 0.85) * _EdgeWearStrength);

                float chipScale = max(_GrungeScale * 0.5 * _ChipBreakupScale, 0.1);
                float2 chipX = VoronoiChip2D(posOS.zy * chipScale + grungeVal * 1.4);
                float2 chipY = VoronoiChip2D(posOS.xz * chipScale + grungeVal * 1.4);
                float2 chipZ = VoronoiChip2D(posOS.xy * chipScale + grungeVal * 1.4);
                float2 chipVoronoi = chipX * triWeights.x + chipY * triWeights.y + chipZ * triWeights.z;
                float flakeJitter = (chipVoronoi.x - 0.35) * 0.48 + (1.0 - smoothstep(0.0, 0.18, chipVoronoi.y)) * 0.28;

                float scratchMapped = lerp(0.01, 0.55, scratchesVal);
                float chipBreakup = (grungeVal - 0.5) * 0.45 + (smudgeVal - 0.5) * 0.22 + flakeJitter * 0.35;
                float wearSignal = saturate(rawCurvature * lerp(1.0, scratchMapped * 2.0, _ScratchInfluence) + scratchesVal * _ScratchInfluence * 0.42 + chipBreakup);

                float bareMetalMask = smoothstep(_EdgeWearThreshold - _EdgeWearSharpness, _EdgeWearThreshold + _EdgeWearSharpness, wearSignal);
                float primerRimMask = saturate(smoothstep(_EdgeWearThreshold - _EdgeWearSharpness * 3.2, _EdgeWearThreshold, wearSignal) - bareMetalMask);
                float paintMask = saturate(1.0 - bareMetalMask - primerRimMask * 0.5);

                float chipBevelWidth = max(_EdgeWearSharpness * 2.0, 1e-3);
                float chipEdgeSlope = saturate(1.0 - abs(wearSignal - _EdgeWearThreshold) / chipBevelWidth);
                float3 chipGradOS = grungeGradOS * (chipEdgeSlope * 0.85);

                float speckleNoise;
                float3 speckleGradOS;
                EvaluateTriplanarDetail(posOS + 19.4, triWeights, footprintOS, _BumpScale * 0.45, 4, speckleNoise, speckleGradOS);
                float dustSpecks = pow(saturate(speckleNoise * 1.15), 4.0);

                float creviceBase = saturate(1.0 - grungeVal * 0.62 - rawCurvature * 0.28 - chipVoronoi.y * 0.15);
                float aoFactor = pow(creviceBase, _CreviceGamma);
                float creviceDirt = saturate((1.0 - aoFactor) * _CreviceStrength + dustSpecks * _CreviceStrength * 0.35);
                float occlusion = lerp(1.0, aoFactor, _CreviceStrength);

                float pigmentShift = (grungeVal - 0.5) * 0.35 + (smudgeVal - 0.5) * 0.18;
                half3 paintAlbedo = _PaintColor.rgb * lerp(1.0, saturate(0.75 + grungeVal * 0.6 + pigmentShift), _GrungeFactor);
                half3 metalAlbedo = _WearColor.rgb * lerp(0.84, 1.12, smudgeVal) * lerp(0.92, 1.04, speckleNoise);

                half3 baseCol = lerp(paintAlbedo, _PrimerColor.rgb, primerRimMask);
                baseCol = lerp(baseCol, metalAlbedo, bareMetalMask);
                baseCol = lerp(baseCol, _DirtColor.rgb, creviceDirt * 0.82);

                float metallic = lerp(_BaseMetallic, _WearMetallic, bareMetalMask);
                metallic *= (1.0 - creviceDirt * 0.88);

                float paintRough = saturate(_PaintRoughness + (smudgeVal - 0.5) * _SmudgeRoughnessDelta + (speckleNoise - 0.5) * 0.08);
                float metalRough = saturate(_MetalRoughness + (smudgeVal - 0.5) * _SmudgeRoughnessDelta * 0.6 + scratchesVal * 0.18);
                float roughness = lerp(paintRough, metalRough, bareMetalMask);
                roughness = lerp(roughness, 0.95, creviceDirt);
                float smoothness = 1.0 - roughness;

                float orangePeelVal;
                float3 orangePeelGradOS;
                EvaluateTriplanarDetail(posOS, triWeights, footprintOS, _BumpScale, 5, orangePeelVal, orangePeelGradOS);

                float3 brushedX = Fbm2D_Deriv(posOS.zy * float2(_BumpScale * 0.25, _BumpScale * 3.8), footprintOS * _BumpScale * 2.0, 4);
                float3 brushedY = Fbm2D_Deriv(posOS.xz * float2(_BumpScale * 0.25, _BumpScale * 3.8), footprintOS * _BumpScale * 2.0, 4);
                float3 brushedZ = Fbm2D_Deriv(posOS.xy * float2(_BumpScale * 0.25, _BumpScale * 3.8), footprintOS * _BumpScale * 2.0, 4);
                float3 brushedGradOS = (float3(0.0, brushedX.z * 3.8, brushedX.y * 0.25) * triWeights.x
                                      + float3(brushedY.y * 0.25, 0.0, brushedY.z * 3.8) * triWeights.y
                                      + float3(brushedZ.y * 0.25, brushedZ.z * 3.8, 0.0) * triWeights.z) * _BumpScale;

                float3 microGradOS = lerp(
                    orangePeelGradOS * (_BumpStrength * _CoatOrangePeel),
                    brushedGradOS * (_BumpStrength * 0.45 * _BrushedMetalStrength),
                    bareMetalMask);

                float3 totalGradOS = microGradOS
                                   + chipGradOS * _PaintThickness
                                   + scratchGradOS * (_ScratchDepth * lerp(0.5, 1.35, _ScratchInfluence))
                                   + speckleGradOS * (_BumpStrength * 0.5 * creviceDirt);

                float3 gradWS = TransformObjectToWorldNormal(totalGradOS, false);
                float3 bumpedNormalWS = normalize(normalWS - gradWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = bumpedNormalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogCoord;
                inputData.bakedGI = SAMPLE_GI(input.lightmapUV, input.vertexSH, bumpedNormalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = baseCol;
                surfaceData.metallic = metallic;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = occlusion;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "RayTracing"
            Tags { "LightMode" = "RayTracing" }

            HLSLPROGRAM
            #pragma raytracing surface_shader

            #include "UnityRayTracingMeshUtils.cginc"

            struct RayPayload
            {
                bool   hit;
                float  hitT;
                float3 worldPos;
                float3 smoothPos;
                float3 worldNormal;
                float3 geoNormal;
                float3 albedo;
                float  metallic;
                float  roughness;
                float3 emission;
                bool   occluded;
                int    layer;
            };

            struct AttributeData
            {
                float2 barycentrics;
            };

            float _RTXDetailMaxDist;

            cbuffer UnityPerMaterial
            {
                float4 _PaintColor;
                float4 _PrimerColor;
                float4 _WearColor;
                float4 _DirtColor;
                float _EdgeWearStrength;
                float _EdgeWearThreshold;
                float _EdgeWearSharpness;
                float _PaintThickness;
                float _ChipBreakupScale;
                float _ScratchScale;
                float _ScratchInfluence;
                float _ScratchDepth;
                float _MicroScratchDensity;
                float _GrungeScale;
                float _GrungeFactor;
                float _SmudgeScale;
                float _BaseMetallic;
                float _WearMetallic;
                float _PaintRoughness;
                float _MetalRoughness;
                float _SmudgeRoughnessDelta;
                float _BrushedMetalStrength;
                float _CreviceStrength;
                float _CreviceGamma;
                float _BumpScale;
                float _BumpStrength;
                float _CoatOrangePeel;
                float _TriplanarBlend;
            }

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float3 GradNoise2D_Deriv(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);

                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);

                float2 g00 = Hash22(i + float2(0.0, 0.0)) * 2.0 - 1.0;
                float2 g10 = Hash22(i + float2(1.0, 0.0)) * 2.0 - 1.0;
                float2 g01 = Hash22(i + float2(0.0, 1.0)) * 2.0 - 1.0;
                float2 g11 = Hash22(i + float2(1.0, 1.0)) * 2.0 - 1.0;

                float v00 = dot(g00, f - float2(0.0, 0.0));
                float v10 = dot(g10, f - float2(1.0, 0.0));
                float v01 = dot(g01, f - float2(0.0, 1.0));
                float v11 = dot(g11, f - float2(1.0, 1.0));

                float k0 = v00;
                float k1 = v10 - v00;
                float k2 = v01 - v00;
                float k4 = v00 - v10 - v01 + v11;

                float2 g0 = g00;
                float2 g1 = g10 - g00;
                float2 g2 = g01 - g00;
                float2 g4 = g00 - g10 - g01 + g11;

                float val = k0 + k1 * u.x + k2 * u.y + k4 * u.x * u.y;
                float2 dVal = (g0 + g1 * u.x + g2 * u.y + g4 * u.x * u.y)
                            + du * float2(k1 + k4 * u.y, k2 + k4 * u.x);

                return float3(val * 0.5 + 0.5, dVal * 0.5);
            }

            float3 Fbm2D_Deriv(float2 p, float filterWidth, int octaves)
            {
                float val = 0.0;
                float2 grad = float2(0.0, 0.0);
                float amp = 0.5;
                float norm = 0.0;

                const float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                const float2x2 rotT = float2x2(0.80, 0.60, -0.60, 0.80);
                float2x2 accumRot = float2x2(1.0, 0.0, 0.0, 1.0);
                float freq = 1.0;
                float2 q = p;

                for (int i = 0; i < octaves; i++)
                {
                    float aa = smoothstep(1.15, 0.25, filterWidth * freq);
                    if (aa > 0.001)
                    {
                        float3 n = GradNoise2D_Deriv(q);
                        val += amp * lerp(0.5, n.x, aa);
                        grad += mul(accumRot, n.yz) * (amp * freq * aa);
                    }
                    else
                    {
                        val += amp * 0.5;
                    }

                    norm += amp;
                    q = mul(rot, q) * 2.03 + float2(17.3, 9.7);
                    accumRot = mul(accumRot, rotT);
                    freq *= 2.03;
                    amp *= 0.5;
                }

                float invNorm = 1.0 / max(norm, 1e-4);
                return float3(val * invNorm, grad * invNorm);
            }

            float2 VoronoiChip2D(float2 p)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float f1 = 8.0;
                float f2 = 8.0;

                [unroll]
                for (int j = -1; j <= 1; j++)
                {
                    [unroll]
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j);
                        float2 o = Hash22(n + g);
                        float2 r = g + (0.12 + 0.76 * o) - f;
                        float d = dot(r, r);
                        if (d < f1)
                        {
                            f2 = f1;
                            f1 = d;
                        }
                        else if (d < f2)
                        {
                            f2 = d;
                        }
                    }
                }

                return float2(sqrt(f1), sqrt(f2) - sqrt(f1));
            }

            float3 ScratchLayer_Deriv(float2 uv, float2 dir, float densityThresh, float widthScale, float filterWidth)
            {
                float2 ortho = float2(-dir.y, dir.x);
                float2 p = float2(dot(uv, dir), dot(uv, ortho));
                float2 scaled = p * float2(0.32, 6.5);

                float aa = smoothstep(0.95, 0.15, filterWidth * 6.5);
                if (aa <= 0.001)
                    return float3(0, 0, 0);

                float2 cell = floor(scaled);
                float2 local = frac(scaled) - 0.5;

                float rnd = Hash21(cell);
                if (rnd < densityThresh)
                    return float3(0, 0, 0);

                float rnd2 = Hash21(cell + float2(41.7, 19.3));
                float curve = sin(local.x * 3.14159 + rnd2 * 6.28) * 0.12;
                float yOff = (rnd2 - 0.5) * 0.55 + curve;
                float dist = local.y - yOff;

                float halfLen = 0.25 + 0.23 * Hash21(cell + float2(7.1, 83.2));
                float endMask = smoothstep(halfLen, halfLen * 0.55, abs(local.x));

                float w = (0.045 + 0.055 * (1.0 - rnd)) * widthScale;
                float dNorm = dist / max(w, 1e-4);

                float groove = exp(-dNorm * dNorm * 2.4) * endMask * aa;
                float dGroove = (-2.0 * 2.4 * dNorm / max(w, 1e-4)) * groove;
                float dHeightOrtho = (-dGroove) * 6.5;

                return float3(groove, ortho * dHeightOrtho);
            }

            float3 Scratches2D_Deriv(float2 uv, float filterWidth)
            {
                float3 warp = Fbm2D_Deriv(uv * 0.85, filterWidth * 0.85, 2);
                float2 uvw = uv + (warp.x - 0.5) * 0.18;

                float3 s0 = ScratchLayer_Deriv(uvw, float2(0.96, 0.28), 0.62, 1.0, filterWidth);
                float3 s1 = ScratchLayer_Deriv(uvw + 11.4, float2(0.55, -0.83), 0.66, 0.9, filterWidth);

                float microThresh = lerp(0.92, 0.45, saturate(_MicroScratchDensity * 0.5));
                float3 m0 = ScratchLayer_Deriv(uvw * 3.2 + 23.1, float2(-0.78, 0.62), microThresh, 0.72, filterWidth * 3.2);
                float3 m1 = ScratchLayer_Deriv(uvw * 7.8 + 47.9, float2(0.24, 0.97), microThresh, 0.58, filterWidth * 7.8);

                float mask = saturate(max(max(s0.x, s1.x), max(m0.x, m1.x) * _MicroScratchDensity));
                float2 dH = s0.yz + s1.yz + (m0.yz * 3.2 + m1.yz * 7.8) * (0.45 * _MicroScratchDensity);
                return float3(mask, dH);
            }

            float3 GetTriplanarWeights(float3 normalOS, float blend)
            {
                float sharpness = lerp(18.0, 1.25, saturate(blend));
                float3 w = pow(abs(normalOS), sharpness);
                return w / max(w.x + w.y + w.z, 1e-5);
            }

            void EvaluateTriplanarDetail(float3 posOS, float3 triWeights, float footprintOS, float scale, int octaves, out float val, out float3 gradOS)
            {
                float fw = footprintOS * scale;
                float3 fx = Fbm2D_Deriv(posOS.zy * scale, fw, octaves);
                float3 fy = Fbm2D_Deriv(posOS.xz * scale, fw, octaves);
                float3 fz = Fbm2D_Deriv(posOS.xy * scale, fw, octaves);

                val = fx.x * triWeights.x + fy.x * triWeights.y + fz.x * triWeights.z;
                float3 gx = float3(0.0, fx.z, fx.y) * scale;
                float3 gy = float3(fy.y, 0.0, fy.z) * scale;
                float3 gz = float3(fz.y, fz.z, 0.0) * scale;
                gradOS = gx * triWeights.x + gy * triWeights.y + gz * triWeights.z;
            }

            void EvaluateTriplanarScratches(float3 posOS, float3 triWeights, float footprintOS, float scale, out float val, out float3 gradOS)
            {
                float fw = footprintOS * scale;
                float3 sx = Scratches2D_Deriv(posOS.zy * scale, fw);
                float3 sy = Scratches2D_Deriv(posOS.xz * scale, fw);
                float3 sz = Scratches2D_Deriv(posOS.xy * scale, fw);

                val = sx.x * triWeights.x + sy.x * triWeights.y + sz.x * triWeights.z;
                float3 gx = float3(0.0, sx.z, sx.y) * scale;
                float3 gy = float3(sy.y, 0.0, sy.z) * scale;
                float3 gz = float3(sz.y, sz.z, 0.0) * scale;
                gradOS = gx * triWeights.x + gy * triWeights.y + gz * triWeights.z;
            }

            [shader("closesthit")]
            void ClosestHitMain(inout RayPayload payload, AttributeData attribs : SV_IntersectionAttributes)
            {
                uint3 tri = UnityRayTracingFetchTriangleIndices(PrimitiveIndex());

                float3 p0 = UnityRayTracingFetchVertexAttribute3(tri.x, kVertexAttributePosition);
                float3 p1 = UnityRayTracingFetchVertexAttribute3(tri.y, kVertexAttributePosition);
                float3 p2 = UnityRayTracingFetchVertexAttribute3(tri.z, kVertexAttributePosition);

                float3 n0 = normalize(UnityRayTracingFetchVertexAttribute3(tri.x, kVertexAttributeNormal));
                float3 n1 = normalize(UnityRayTracingFetchVertexAttribute3(tri.y, kVertexAttributeNormal));
                float3 n2 = normalize(UnityRayTracingFetchVertexAttribute3(tri.z, kVertexAttributeNormal));

                float3 bary = float3(1.0 - attribs.barycentrics.x - attribs.barycentrics.y,
                                     attribs.barycentrics.x,
                                     attribs.barycentrics.y);

                float3 posOS = p0 * bary.x + p1 * bary.y + p2 * bary.z;
                float3 normalOS = normalize(n0 * bary.x + n1 * bary.y + n2 * bary.z);

                float d0 = dot(posOS - p0, n0);
                float d1 = dot(posOS - p1, n1);
                float d2 = dot(posOS - p2, n2);
                float smoothDisp = max(0.0, -(bary.x * d0 + bary.y * d1 + bary.z * d2));
                float3 smoothOS = posOS + normalOS * smoothDisp;

                float3 geoOS = cross(p1 - p0, p2 - p0);
                float3 faceNormalOS = (dot(geoOS, geoOS) > 1e-10) ? normalize(geoOS) : normalOS;

                float3x4 w2o = WorldToObject3x4();
                float3x4 o2w = ObjectToWorld3x4();
                float3 normalWS = normalize(mul(normalOS, (float3x3)w2o));
                float3 geoWS = normalize(mul(faceNormalOS, (float3x3)w2o));
                if (dot(geoWS, -WorldRayDirection()) < 0.0)
                    geoWS = -geoWS;
                if (dot(normalWS, geoWS) < 0.0)
                    normalWS = -normalWS;

                float3 smoothWS = mul(o2w, float4(smoothOS, 1.0));

                if (payload.occluded || (_RTXDetailMaxDist > 0.0 && RayTCurrent() > _RTXDetailMaxDist))
                {
                    float c0f = length(n0 - faceNormalOS);
                    float c1f = length(n1 - faceNormalOS);
                    float c2f = length(n2 - faceNormalOS);
                    float wearF = smoothstep(_EdgeWearThreshold - _EdgeWearSharpness, _EdgeWearThreshold + _EdgeWearSharpness, saturate((c0f * bary.x + c1f * bary.y + c2f * bary.z) * 1.8 * _EdgeWearStrength));
                    payload.hit = true;
                    payload.hitT = RayTCurrent();
                    payload.worldPos = WorldRayOrigin() + WorldRayDirection() * RayTCurrent();
                    payload.smoothPos = smoothWS;
                    payload.worldNormal = normalWS;
                    payload.geoNormal = geoWS;
                    payload.albedo = lerp(_PaintColor.rgb, _WearColor.rgb, wearF);
                    payload.metallic = lerp(_BaseMetallic, _WearMetallic, wearF);
                    payload.roughness = clamp(lerp(_PaintRoughness, _MetalRoughness, wearF), 0.04, 1.0);
                    payload.emission = float3(0.0, 0.0, 0.0);
                    payload.layer = (int)InstanceID();
                    return;
                }

                float3 triWeights = GetTriplanarWeights(faceNormalOS, _TriplanarBlend);
                float footprintOS = max(RayTCurrent() * 0.0015, 0.0005);

                float scratchesVal;
                float3 scratchGradOS;
                EvaluateTriplanarScratches(posOS, triWeights, footprintOS, _ScratchScale, scratchesVal, scratchGradOS);

                float grungeVal;
                float3 grungeGradOS;
                EvaluateTriplanarDetail(posOS, triWeights, footprintOS, 0.5 * _GrungeScale, 6, grungeVal, grungeGradOS);

                float smudgeVal;
                float3 smudgeGradOS;
                EvaluateTriplanarDetail(posOS + 7.31, triWeights, footprintOS, 0.5 * _SmudgeScale, 5, smudgeVal, smudgeGradOS);

                float c0 = length(n0 - faceNormalOS);
                float c1 = length(n1 - faceNormalOS);
                float c2 = length(n2 - faceNormalOS);
                float smoothCurv = c0 * bary.x + c1 * bary.y + c2 * bary.z;
                float rawCurvature = saturate(smoothCurv * 1.8 * _EdgeWearStrength);

                float chipScale = max(_GrungeScale * 0.5 * _ChipBreakupScale, 0.1);
                float2 chipX = VoronoiChip2D(posOS.zy * chipScale + grungeVal * 1.4);
                float2 chipY = VoronoiChip2D(posOS.xz * chipScale + grungeVal * 1.4);
                float2 chipZ = VoronoiChip2D(posOS.xy * chipScale + grungeVal * 1.4);
                float2 chipVoronoi = chipX * triWeights.x + chipY * triWeights.y + chipZ * triWeights.z;
                float flakeJitter = (chipVoronoi.x - 0.35) * 0.48 + (1.0 - smoothstep(0.0, 0.18, chipVoronoi.y)) * 0.28;

                float scratchMapped = lerp(0.01, 0.55, scratchesVal);
                float chipBreakup = (grungeVal - 0.5) * 0.45 + (smudgeVal - 0.5) * 0.22 + flakeJitter * 0.35;
                float wearSignal = saturate(rawCurvature * lerp(1.0, scratchMapped * 2.0, _ScratchInfluence) + scratchesVal * _ScratchInfluence * 0.42 + chipBreakup);

                float bareMetalMask = smoothstep(_EdgeWearThreshold - _EdgeWearSharpness, _EdgeWearThreshold + _EdgeWearSharpness, wearSignal);
                float primerRimMask = saturate(smoothstep(_EdgeWearThreshold - _EdgeWearSharpness * 3.2, _EdgeWearThreshold, wearSignal) - bareMetalMask);

                float chipBevelWidth = max(_EdgeWearSharpness * 2.0, 1e-3);
                float chipEdgeSlope = saturate(1.0 - abs(wearSignal - _EdgeWearThreshold) / chipBevelWidth);
                float3 chipGradOS = grungeGradOS * (chipEdgeSlope * 0.85);

                float speckleNoise;
                float3 speckleGradOS;
                EvaluateTriplanarDetail(posOS + 19.4, triWeights, footprintOS, _BumpScale * 0.45, 4, speckleNoise, speckleGradOS);
                float dustSpecks = pow(saturate(speckleNoise * 1.15), 4.0);

                float creviceBase = saturate(1.0 - grungeVal * 0.62 - rawCurvature * 0.28 - chipVoronoi.y * 0.15);
                float aoFactor = pow(creviceBase, _CreviceGamma);
                float creviceDirt = saturate((1.0 - aoFactor) * _CreviceStrength + dustSpecks * _CreviceStrength * 0.35);
                float occlusion = lerp(1.0, aoFactor, _CreviceStrength);

                float pigmentShift = (grungeVal - 0.5) * 0.35 + (smudgeVal - 0.5) * 0.18;
                float3 paintAlbedo = _PaintColor.rgb * lerp(1.0, saturate(0.75 + grungeVal * 0.6 + pigmentShift), _GrungeFactor);
                float3 metalAlbedo = _WearColor.rgb * lerp(0.84, 1.12, smudgeVal) * lerp(0.92, 1.04, speckleNoise);

                float3 baseCol = lerp(paintAlbedo, _PrimerColor.rgb, primerRimMask);
                baseCol = lerp(baseCol, metalAlbedo, bareMetalMask);
                baseCol = lerp(baseCol, _DirtColor.rgb, creviceDirt * 0.82);

                float metallic = lerp(_BaseMetallic, _WearMetallic, bareMetalMask);
                metallic *= (1.0 - creviceDirt * 0.88);

                float paintRough = saturate(_PaintRoughness + (smudgeVal - 0.5) * _SmudgeRoughnessDelta + (speckleNoise - 0.5) * 0.08);
                float metalRough = saturate(_MetalRoughness + (smudgeVal - 0.5) * _SmudgeRoughnessDelta * 0.6 + scratchesVal * 0.18);
                float roughness = lerp(paintRough, metalRough, bareMetalMask);
                roughness = lerp(roughness, 0.95, creviceDirt);

                float orangePeelVal;
                float3 orangePeelGradOS;
                EvaluateTriplanarDetail(posOS, triWeights, footprintOS, _BumpScale, 5, orangePeelVal, orangePeelGradOS);

                float3 brushedX = Fbm2D_Deriv(posOS.zy * float2(_BumpScale * 0.25, _BumpScale * 3.8), footprintOS * _BumpScale * 2.0, 4);
                float3 brushedY = Fbm2D_Deriv(posOS.xz * float2(_BumpScale * 0.25, _BumpScale * 3.8), footprintOS * _BumpScale * 2.0, 4);
                float3 brushedZ = Fbm2D_Deriv(posOS.xy * float2(_BumpScale * 0.25, _BumpScale * 3.8), footprintOS * _BumpScale * 2.0, 4);
                float3 brushedGradOS = (float3(0.0, brushedX.z * 3.8, brushedX.y * 0.25) * triWeights.x
                                      + float3(brushedY.y * 0.25, 0.0, brushedY.z * 3.8) * triWeights.y
                                      + float3(brushedZ.y * 0.25, brushedZ.z * 3.8, 0.0) * triWeights.z) * _BumpScale;

                float3 microGradOS = lerp(
                    orangePeelGradOS * (_BumpStrength * _CoatOrangePeel),
                    brushedGradOS * (_BumpStrength * 0.45 * _BrushedMetalStrength),
                    bareMetalMask);

                float3 totalGradOS = microGradOS
                                   + chipGradOS * _PaintThickness
                                   + scratchGradOS * (_ScratchDepth * lerp(0.5, 1.35, _ScratchInfluence))
                                   + speckleGradOS * (_BumpStrength * 0.5 * creviceDirt);

                float3 gradWS = mul(totalGradOS, (float3x3)w2o);
                float3 bumpedNormalWS = normalize(normalWS - gradWS);

                payload.hit = true;
                payload.hitT = RayTCurrent();
                payload.worldPos = WorldRayOrigin() + WorldRayDirection() * RayTCurrent();
                payload.smoothPos = smoothWS;
                payload.worldNormal = bumpedNormalWS;
                payload.geoNormal = geoWS;
                payload.albedo = baseCol * occlusion;
                payload.metallic = saturate(metallic);
                payload.roughness = clamp(roughness, 0.04, 1.0);
                payload.emission = float3(0.0, 0.0, 0.0);
                payload.layer = (int)InstanceID();
            }
            ENDHLSL
        }
    }
}
