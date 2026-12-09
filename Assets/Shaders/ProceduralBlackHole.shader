Shader "Procedural/BlackHole"
{
    Properties
    {
        _BlackHoleScale ("Black Hole Scale", Float) = 1.0
        _SchwarzschildRadius ("Base Schwarzschild Radius (rs)", Float) = 0.068
        _Spin ("Kerr Spin (Frame Dragging)", Float) = 0.55
        _MaxSteps ("Raymarch Steps", Float) = 240
        _StepSize ("Base Step Size", Float) = 0.007
        _LensingStrength ("Gravitational Lensing Scale", Float) = 1.0

        _DiskOuterRadius ("Disk Outer Radius", Float) = 0.44
        _DiskThickness ("Base Disk Thickness", Float) = 0.0042
        _DiskIntensity ("Disk HDR Intensity", Float) = 11.5
        _DiskOpacity ("Disk Optical Depth", Float) = 3.4
        _PeakTempKelvin ("Peak Disk Temp (K)", Float) = 6400.0
        _MinTempKelvin ("Outer/Plunging Temp (K)", Float) = 1150.0
        _OrbitSpeed ("Keplerian Time Scale", Float) = 1.0
        _BeamingStrength ("Relativistic Beaming (g^n)", Float) = 3.4
        _DopplerColorShift ("Doppler Color Shift", Float) = 1.0
        _DiskTilt ("Disk Tilt (Degrees)", Float) = 11.0
        _TurbulenceScale ("Plasma Filament Detail", Float) = 1.35
        _DustAbsorption ("Dark Dust Lane Absorption", Float) = 1.25

        [HDR] _DiskTint ("Disk Color Tint", Color) = (1, 1, 1, 1)
        _InnerGlowBoost ("Inner ISCO Light Boost", Float) = 1.0
        _PhotonRingBoost ("Multi-Orbit Photon Ring Boost", Float) = 1.15
        _CoronaIntensity ("Ionized Plasma Corona", Float) = 0.18
        [HDR] _CoronaTint ("Corona Color Tint", Color) = (1, 1, 1, 1)
        _CoronaHeight ("Corona Vertical Spread", Float) = 3.4
        _RimLightIntensity ("Photon Sphere Rim Light", Float) = 0.0
        [HDR] _RimLightColor ("Photon Sphere Rim Color", Color) = (1.0, 0.78, 0.48, 1.0)
        _RimLightWidth ("Photon Sphere Rim Sharpness", Float) = 12.0

        _OpticalGlare ("Camera Lens Veiling Glare", Float) = 0.16
        _OpticalGlareSpread ("Glare Falloff Sharpness", Float) = 2.8
        [HDR] _OpticalGlareTint ("Glare Color Tint", Color) = (1, 1, 1, 1)
        _FilmicExposure ("Filmic Exposure", Float) = 1.0
        _Contrast ("Light Contrast", Float) = 1.0
        _Saturation ("Light Saturation", Float) = 1.0
        [Toggle] _EnableInternalTonemap ("Internal AgX Tonemap (Off for URP PostFX)", Float) = 1.0

        _SceneLightInfluence ("URP Main Light Scatter", Float) = 0.0
        _AmbientLightInfluence ("URP Ambient Light Scatter", Float) = 0.0
        _SceneLensingIntensity ("Lensed Scene Intensity", Float) = 1.0
        _EnvFallbackIntensity ("Offscreen Environment Intensity", Float) = 1.0
        _StarfieldIntensity ("Procedural Lensed Starfield", Float) = 0.45

        _ScreenTidalStretch ("Optical Scene Tidal Stretch", Float) = 1.25
        _ShadowSoftness ("Horizon Edge Softness (x rH)", Float) = 1.45
        _HorizonBlackoutStart ("Gravity Blackout Start (x rH)", Float) = 2.2
        _HorizonBlackoutEnd ("Total Blackout Radius (x rH)", Float) = 0.85
        _HorizonRedshiftStrength ("Horizon Redshift Strength", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "BlackHoleGeodesic"
            Tags { "LightMode" = "UniversalForward" }

            Cull Front
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D_X(_BlackHoleImmunityMask);

            CBUFFER_START(UnityPerMaterial)
                float _BlackHoleScale;
                float _SchwarzschildRadius;
                float _Spin;
                float _MaxSteps;
                float _StepSize;
                float _LensingStrength;
                float _DiskOuterRadius;
                float _DiskThickness;
                float _DiskIntensity;
                float _DiskOpacity;
                float _PeakTempKelvin;
                float _MinTempKelvin;
                float _OrbitSpeed;
                float _BeamingStrength;
                float _DopplerColorShift;
                float _DiskTilt;
                float _TurbulenceScale;
                float _DustAbsorption;
                half4 _DiskTint;
                float _InnerGlowBoost;
                float _PhotonRingBoost;
                float _CoronaIntensity;
                half4 _CoronaTint;
                float _CoronaHeight;
                float _RimLightIntensity;
                half4 _RimLightColor;
                float _RimLightWidth;
                float _OpticalGlare;
                float _OpticalGlareSpread;
                half4 _OpticalGlareTint;
                float _FilmicExposure;
                float _Contrast;
                float _Saturation;
                float _EnableInternalTonemap;
                float _SceneLightInfluence;
                float _AmbientLightInfluence;
                float _SceneLensingIntensity;
                float _EnvFallbackIntensity;
                float _StarfieldIntensity;
                float _ScreenTidalStretch;
                float _ShadowSoftness;
                float _HorizonBlackoutStart;
                float _HorizonBlackoutEnd;
                float _HorizonRedshiftStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            float InterleavedGradientNoise(float2 pixelPos)
            {
                float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
                return frac(magic.z * frac(dot(pixelPos, magic.xy)));
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float GradNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

                float3 g000 = Hash33(i + float3(0, 0, 0)) * 2.0 - 1.0;
                float3 g100 = Hash33(i + float3(1, 0, 0)) * 2.0 - 1.0;
                float3 g010 = Hash33(i + float3(0, 1, 0)) * 2.0 - 1.0;
                float3 g110 = Hash33(i + float3(1, 1, 0)) * 2.0 - 1.0;
                float3 g001 = Hash33(i + float3(0, 0, 1)) * 2.0 - 1.0;
                float3 g101 = Hash33(i + float3(1, 0, 1)) * 2.0 - 1.0;
                float3 g011 = Hash33(i + float3(0, 1, 1)) * 2.0 - 1.0;
                float3 g111 = Hash33(i + float3(1, 1, 1)) * 2.0 - 1.0;

                float n000 = dot(g000, f - float3(0, 0, 0));
                float n100 = dot(g100, f - float3(1, 0, 0));
                float n010 = dot(g010, f - float3(0, 1, 0));
                float n110 = dot(g110, f - float3(1, 1, 0));
                float n001 = dot(g001, f - float3(0, 0, 1));
                float n101 = dot(g101, f - float3(1, 0, 1));
                float n011 = dot(g011, f - float3(0, 1, 1));
                float n111 = dot(g111, f - float3(1, 1, 1));

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);

                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);

                return lerp(nxy0, nxy1, u.z) * 0.5 + 0.5;
            }

            static const float3x3 FBM_ROT = float3x3(
                 0.00,  0.80,  0.60,
                -0.80,  0.36, -0.48,
                -0.60, -0.48,  0.64
            );

            float FbmGrad3D(float3 p, int octaves)
            {
                float v = 0.0;
                float a = 0.5;
                float norm = 0.0;
                for (int i = 0; i < octaves; i++)
                {
                    v += a * GradNoise3D(p);
                    norm += a;
                    p = mul(FBM_ROT, p) * 2.07 + float3(13.1, 7.7, 5.3);
                    a *= 0.5;
                }
                return v / max(norm, 1e-4);
            }

            half3 PlanckBlackbody(float kelvin)
            {
                float T = clamp(kelvin, 800.0, 35000.0);
                const float3 c2OverLambda = float3(22837.7, 27044.7, 30941.4);
                const float3 ref6500 = float3(0.030706, 0.015843, 0.008638);

                float3 radiance = 1.0 / max(exp(c2OverLambda / T) - 1.0, 1e-6);
                float3 col = radiance / ref6500;
                float maxComp = max(col.r, max(col.g, col.b));
                col /= max(maxComp, 1e-5);
                return (half3)col;
            }

            float3 AgXContrastApprox(float3 x)
            {
                float3 x2 = x * x;
                float3 x4 = x2 * x2;
                return  15.5    * x4 * x2
                      - 40.14   * x4 * x
                      + 31.96   * x4
                      - 6.868   * x2 * x
                      + 0.4298  * x2
                      + 0.1191  * x
                      - 0.00232;
            }

            half3 AgXTonemapLinear(half3 linearCol)
            {
                const float3x3 agxMat = float3x3(
                    0.842479062253094,  0.0784335999999992, 0.0792237451477643,
                    0.0423282422610123, 0.878468636469772,  0.0791661274605434,
                    0.0423756549057051, 0.0784336,          0.879142973793104
                );
                const float3x3 agxMatInv = float3x3(
                     1.19687900512017,  -0.0980208811401368, -0.0990297440797205,
                    -0.0528968517574562, 1.15190312990417,   -0.0989611768448433,
                    -0.0529716355144438, -0.0980434501171241, 1.15107367264116
                );
                const float minEv = -12.47393;
                const float maxEv =  4.026069;

                float3 c = max((float3)linearCol, 1e-6);
                c = mul(agxMat, c);
                c = clamp(log2(c), minEv, maxEv);
                c = (c - minEv) / (maxEv - minEv);
                c = AgXContrastApprox(c);
                c = mul(agxMatInv, c);
                c = saturate(c);
                return (half3)pow(c, 2.2);
            }

            float3 RotateX(float3 v, float rad)
            {
                float s = sin(rad);
                float c = cos(rad);
                return float3(v.x, v.y * c - v.z * s, v.y * s + v.z * c);
            }

            float ErfApprox(float x)
            {
                float s = (x < 0.0) ? -1.0 : 1.0;
                float x2 = x * x;
                float a = 0.147;
                float ratio = (1.273239544735 + a * x2) / (1.0 + a * x2);
                return s * sqrt(max(1.0 - exp(-x2 * x2 * 0.0 - x2 * ratio), 0.0));
            }

            float GaussianSlabPath(float y0, float y1, float segLen, float H)
            {
                float invH = 1.0 / max(H, 1e-5);
                float dy = abs(y1 - y0);
                if (dy < 1e-4 * H)
                {
                    float yMid = 0.5 * (y0 + y1) * invH;
                    return exp(-yMid * yMid) * segLen;
                }
                float e0 = ErfApprox(y0 * invH);
                float e1 = ErfApprox(y1 * invH);
                return 0.88622692545 * H * (segLen / dy) * abs(e1 - e0);
            }

            float3 ComputeGeodesicAccel(float3 pos, float3 dir, float rs)
            {
                float r2 = max(dot(pos, pos), 1e-7);
                float r = sqrt(r2);
                float r5 = r2 * r2 * r;

                float3 hVec = cross(pos, dir);
                float h2 = dot(hVec, hVec);

                float3 accel = (-1.5 * rs * _LensingStrength * h2 / r5) * pos;

                if (_Spin > 0.001)
                {
                    float3 rHat = pos / r;
                    float3 J = float3(0.0, -1.0, 0.0) * (_Spin * 0.5 * rs * rs);
                    float3 Bg = (3.0 * dot(J, rHat) * rHat - J) / (r2 * r);
                    accel += cross(dir, Bg) * (1.8 * _LensingStrength);
                }

                float rWindow = smoothstep(0.50, 0.37, r);
                return accel * rWindow;
            }

            float _BHTransmittanceThreshold;

            half3 SampleDeepSpaceStars(float3 dir)
            {
                if (_StarfieldIntensity <= 0.001)
                    return half3(0, 0, 0);

                half3 stars = half3(0, 0, 0);
                [unroll]
                for (int layer = 0; layer < 2; layer++)
                {
                    float gridScale = (layer == 0) ? 165.0 : 340.0;
                    float3 p = dir * gridScale;
                    float3 cell = floor(p);
                    float3 local = frac(p) - 0.5;

                    float3 rnd = Hash33(cell + layer * 71.3);
                    float densityThresh = (layer == 0) ? 0.992 : 0.986;

                    if (rnd.x > densityThresh)
                    {
                        float3 offset = (Hash33(cell + 19.1) - 0.5) * 0.68;
                        float d = length(local - offset);
                        float mag = pow(saturate((rnd.x - densityThresh) / (1.0 - densityThresh)), 2.2);
                        float core = exp(-d * d * (layer == 0 ? 110.0 : 180.0));
                        float starTemp = lerp(3100.0, 13500.0, pow(rnd.y, 1.4));
                        float brightness = (layer == 0 ? 3.2 : 1.1) * (0.15 + mag * 3.5);
                        stars += PlanckBlackbody(starTemp) * (core * brightness);
                    }
                }

                return stars * _StarfieldIntensity;
            }

            half3 SampleSceneFiltered(float2 uv, float spread)
            {
                float2 texel = _CameraOpaqueTexture_TexelSize.xy * spread;
                half3 c0 = SampleSceneColor(clamp(uv + float2(-texel.x, -texel.y), 0.001, 0.999));
                half3 c1 = SampleSceneColor(clamp(uv + float2( texel.x, -texel.y), 0.001, 0.999));
                half3 c2 = SampleSceneColor(clamp(uv + float2(-texel.x,  texel.y), 0.001, 0.999));
                half3 c3 = SampleSceneColor(clamp(uv + float2( texel.x,  texel.y), 0.001, 0.999));
                return (c0 + c1 + c2 + c3) * 0.25;
            }

            float2 SampleImmunityAtUV(float2 uv)
            {
                float2 clamped = clamp(uv, 0.001, 0.999);
                return SAMPLE_TEXTURE2D_X(_BlackHoleImmunityMask, sampler_PointClamp, UnityStereoTransformScreenSpaceTex(clamped)).rg;
            }

            half3 SampleLensedScene(
                float2 baseScreenUV,
                float3 worldOrigDir,
                float3 worldBentDir,
                float edgeFade,
                float rs,
                bool pixelNoStretch)
            {
                float3 lensedDir = normalize(lerp(worldOrigDir, worldBentDir, edgeFade));
                float bendAmount = saturate(1.0 - dot(worldOrigDir, lensedDir));

                float4 bentClip = TransformWorldToHClip(_WorldSpaceCameraPos + lensedDir * 100.0);
                float4 bentScreen = ComputeScreenPos(bentClip);
                float2 bentUV = bentScreen.xy / max(bentScreen.w, 1e-5);

                float2 finalUV = lerp(baseScreenUV, bentUV, edgeFade);

                if (!pixelNoStretch && _ScreenTidalStretch > 0.001)
                {
                    float4 bhClip = TransformObjectToHClip(float3(0.0, 0.0, 0.0));
                    if (bhClip.w > 0.1)
                    {
                        float4 bhScreen = ComputeScreenPos(bhClip);
                        float2 bhUV = bhScreen.xy / bhScreen.w;
                        float2 deltaFromBH = finalUV - bhUV;
                        float distUV = length(deltaFromBH);
                        float2 radialDirUV = deltaFromBH / max(distUV, 1e-4);
                        float angularRs = max(rs * 1.45, 0.02);
                        float tidalField = _ScreenTidalStretch * pow(angularRs / max(distUV, angularRs * 0.45), 1.5);
                        float stretchOffset = min(tidalField * 0.028, distUV * 0.65) * edgeFade;
                        finalUV += radialDirUV * stretchOffset;
                    }
                }

                half3 sceneCol = half3(0, 0, 0);
                float onScreen = 0.0;
                if (bentClip.w > 0.0)
                {
                    float filterSpread = lerp(0.35, 0.95, saturate(bendAmount * 3.0));
                    float2 immTexel = _CameraOpaqueTexture_TexelSize.xy * filterSpread;
                    float targetNoCurve = max(
                        max(SampleImmunityAtUV(finalUV).r, SampleImmunityAtUV(finalUV + float2(immTexel.x, immTexel.y)).r),
                        max(SampleImmunityAtUV(finalUV - float2(immTexel.x, immTexel.y)).r,
                            max(SampleImmunityAtUV(finalUV + float2(-immTexel.x, immTexel.y)).r, SampleImmunityAtUV(finalUV + float2(immTexel.x, -immTexel.y)).r))
                    );
                    if (targetNoCurve < 0.5)
                    {
                        float2 border = min(finalUV, 1.0 - finalUV);
                        onScreen = smoothstep(0.0, 0.045, min(border.x, border.y));
                        sceneCol = SampleSceneFiltered(finalUV, filterSpread) * _SceneLensingIntensity;
                    }
                }

                half4 encodedEnv = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, lensedDir, 0);
                half3 envCol = DecodeHDREnvironment(encodedEnv, unity_SpecCube0_HDR) * _EnvFallbackIntensity;
                envCol += SampleDeepSpaceStars(lensedDir);

                half3 combined = lerp(envCol, sceneCol, onScreen);
                combined += SampleDeepSpaceStars(lensedDir) * (onScreen * smoothstep(0.02, 0.18, bendAmount) * edgeFade);
                return combined;
            }

            float DiskHalfHeight(float r, float rIn, float rOut)
            {
                float rNorm = saturate((r - rIn) / max(rOut - rIn, 1e-4));
                return _DiskThickness * (0.72 + 1.95 * pow(rNorm, 1.35));
            }

            void EvaluateTurbulentPhase(
                float r, float rNorm, float rIn, float rawAngle, float phase,
                float baseRot, float diffOmega,
                out float filaments, out float clumps, out float dust)
            {
                float spiralTwist = log(max(r / max(rIn, 1e-4), 0.25)) * 2.75;
                float a = rawAngle - baseRot - diffOmega * (phase - 0.5) * 2.8 + spiralTwist;

                float2 sc = float2(cos(a), sin(a));
                float tScale = _TurbulenceScale;

                float3 warpCoord = float3(sc * (2.6 * tScale), rNorm * (5.5 * tScale));
                float w1 = FbmGrad3D(warpCoord, 2) - 0.5;
                float w2 = FbmGrad3D(warpCoord + float3(5.2, 1.3, 8.7), 2) - 0.5;

                float rW = rNorm + w1 * 0.11;
                float aW = a + w2 * 0.42;
                float2 scW = float2(cos(aW), sin(aW));

                float3 pStream = float3(scW * (3.8 * tScale), rW * (21.0 * tScale));
                float3 pFine   = float3(scW * (9.5 * tScale), rW * (48.0 * tScale));
                float3 pClump  = float3(sc * (4.2 * tScale),  rW * (8.5 * tScale));

                float sMain = FbmGrad3D(pStream, 4);
                float sFine = FbmGrad3D(pFine + float3(3.1, 7.4, 2.9), 3);
                float sClmp = FbmGrad3D(pClump + float3(9.4, 2.1, 6.3), 3);

                float ridge = 1.0 - abs(sMain * 2.0 - 1.0);
                ridge = pow(saturate(ridge), 1.85);

                filaments = saturate(lerp(sMain, ridge, 0.52) * 0.68 + sFine * 0.38);
                clumps = saturate(0.35 + 0.95 * sClmp);

                float dustNoise = FbmGrad3D(float3(scW * (4.8 * tScale), rW * (26.0 * tScale)) + 14.2, 3);
                dust = smoothstep(0.46, 0.80, dustNoise) * (1.0 - smoothstep(0.55, 0.88, filaments));
            }

            void EvaluateDiskPlasma(
                float3 pos, float3 rayDir, float rs, float rHorizon, float rIn, float rOut,
                int diskCrossCount,
                float3 lightDirOS, half3 mainLightCol, half3 ambientCol,
                out half3 emitPerLen, out float sigmaT, out half3 coronaEmit)
            {
                emitPerLen = half3(0, 0, 0);
                sigmaT = 0.0;
                coronaEmit = half3(0, 0, 0);

                if (_DiskIntensity <= 0.001 && _SceneLightInfluence <= 0.001 && _AmbientLightInfluence <= 0.001)
                    return;

                float r = length(pos.xz);
                if (r < rHorizon * 1.02 || r > rOut)
                    return;

                float rNorm = saturate((r - rIn) / max(rOut - rIn, 1e-4));

                float plungingFade = smoothstep(rHorizon * 1.04, rIn * 1.06, r);
                float iscoCore = smoothstep(rIn * 0.86, rIn * 1.18, r);
                float radialInner = lerp(plungingFade * 0.22, 1.0, iscoCore);
                float radialOuter = pow(saturate(1.0 - smoothstep(0.28, 1.0, rNorm)), 1.85);
                float radialMask = radialInner * radialOuter;
                if (radialMask <= 1e-4)
                    return;

                float rawAngle = atan2(pos.z, pos.x);
                float baseRot = _Time.y * _OrbitSpeed * 0.28;
                float diffOmega = pow(rIn / max(r, rIn * 0.72), 1.45) - 0.35;

                float cycle = _Time.y * _OrbitSpeed * 0.16;
                float p0 = frac(cycle);
                float p1 = frac(cycle + 0.5);
                float wBlend = abs(2.0 * p0 - 1.0);
                wBlend = wBlend * wBlend * (3.0 - 2.0 * wBlend);

                float fil0, clm0, dst0;
                float fil1, clm1, dst1;
                EvaluateTurbulentPhase(r, rNorm, rIn, rawAngle, p0, baseRot, diffOmega, fil0, clm0, dst0);
                EvaluateTurbulentPhase(r, rNorm, rIn, rawAngle, p1, baseRot, diffOmega, fil1, clm1, dst1);

                float filaments = lerp(fil0, fil1, wBlend);
                float clumps = lerp(clm0, clm1, wBlend);
                float dustLane = lerp(dst0, dst1, wBlend);

                float rEff = max(r, rIn * 1.005);
                float xRatio = clamp(rIn / rEff, 0.0, 0.995);
                float ntProfile = pow(max(1.0 - sqrt(xRatio), 0.008), 0.25) * pow(rIn / rEff, 0.75);
                float ntNorm = saturate(ntProfile * 2.05);

                float tempVariation = lerp(0.76, 1.24, filaments);
                float emitTemp = lerp(_MinTempKelvin, _PeakTempKelvin, ntNorm * iscoCore) * tempVariation;
                emitTemp = lerp(emitTemp, emitTemp * 0.62, dustLane * 0.75);

                float rOverRs = max(r / max(rs, 1e-4), 0.52);
                float beta = clamp(1.0 / (sqrt(2.0 * rOverRs) + _Spin * 0.5 / rOverRs), 0.0, 0.91);
                float gamma = rsqrt(max(1.0 - beta * beta, 1e-3));

                float3 velDir = normalize(float3(-pos.z, 0.0, pos.x));
                float cosTheta = dot(velDir, -rayDir);

                float gravRedshift = sqrt(max(1.0 - rHorizon / max(r, rHorizon * 1.005), 0.008));
                float g = gravRedshift / max(gamma * (1.0 - beta * cosTheta), 0.08);

                float beaming = pow(clamp(g, 0.14, 2.35), _BeamingStrength);
                float colorShift = lerp(1.0, g, _DopplerColorShift);
                half3 thermalCol = PlanckBlackbody(emitTemp * colorShift);

                float gasDensity = pow(saturate(filaments), 1.45) * clumps * radialMask;
                float photonSubRingBoost = (diskCrossCount >= 2) ? (1.0 + _PhotonRingBoost * 0.75) : 1.0;

                float innerBoost = lerp(1.0, _InnerGlowBoost, pow(saturate(1.0 - rNorm), 2.5) * iscoCore);

                float thermalPower = lerp(0.18, 1.0, pow(ntNorm, 1.35)) * (0.4 + 0.9 * filaments);

                emitPerLen = thermalCol * _DiskTint.rgb * (gasDensity * beaming * thermalPower * _DiskIntensity * photonSubRingBoost * innerBoost * 16.0);

                if (_SceneLightInfluence > 0.001 || _AmbientLightInfluence > 0.001)
                {
                    float scatterDensity = (gasDensity * 0.65 + dustLane * radialMask * 0.85);
                    float3 diskNormal = float3(0.0, (pos.y >= 0.0) ? 1.0 : -1.0, 0.0);
                    float wrapLit = saturate(dot(diskNormal, lightDirOS) * 0.5 + 0.5);
                    float forwardScatter = pow(saturate(dot(rayDir, lightDirOS)), 3.0) * 1.5;
                    half3 sceneScatter = mainLightCol * (_SceneLightInfluence * (wrapLit + forwardScatter));
                    half3 ambScatter = ambientCol * _AmbientLightInfluence;
                    emitPerLen += (sceneScatter + ambScatter) * _DiskTint.rgb * (scatterDensity * 6.0);
                }

                sigmaT = (gasDensity * 0.95 + dustLane * radialMask * _DustAbsorption * 1.4) * _DiskOpacity * 18.0;

                float coronaMask = pow(saturate(1.0 - rNorm), 2.1) * radialInner * (0.45 + 0.55 * clumps);
                coronaEmit = thermalCol * _CoronaTint.rgb * (coronaMask * beaming * _CoronaIntensity * _DiskIntensity * 1.6);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionOS = input.positionOS.xyz;
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 baseScreenUV = input.screenPos.xy / max(input.screenPos.w, 1e-5);
                float tiltRad = radians(_DiskTilt);

                float2 immunity = SampleImmunityAtUV(baseScreenUV);
                bool pixelNoCurve = immunity.r > 0.5;
                bool pixelNoStretch = immunity.g > 0.5;

                float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 rayDirRaw = normalize(input.positionOS - camOS);
                float3 worldOrigDir = TransformObjectToWorldDir(rayDirRaw);

                float b = dot(camOS, rayDirRaw);
                float c = dot(camOS, camOS) - 0.249;
                float disc = b * b - c;
                if (disc < 0.0)
                    return half4(0, 0, 0, 0);

                float rawDepth = SampleSceneDepth(baseScreenUV);
                #if UNITY_REVERSED_Z
                    bool hasSceneGeom = rawDepth > 1e-6;
                #else
                    bool hasSceneGeom = rawDepth < 0.999999;
                #endif
                float sceneDistOS = 1e9;
                if (hasSceneGeom)
                {
                    float3 sceneWorldPos = ComputeWorldSpacePosition(baseScreenUV, rawDepth, UNITY_MATRIX_I_VP);
                    float3 sceneOS = TransformWorldToObject(sceneWorldPos);
                    sceneDistOS = length(sceneOS - camOS);
                }

                float jitter = InterleavedGradientNoise(input.positionCS.xy);
                float tNear = max(0.0, -b - sqrt(disc));

                if (hasSceneGeom && tNear > sceneDistOS)
                    return half4(0, 0, 0, 0);

                float3 pos = RotateX(camOS + rayDirRaw * tNear, tiltRad);
                float3 dir = normalize(RotateX(rayDirRaw, tiltRad));

                pos += dir * (_StepSize * 0.45 * jitter);

                float camDist = length(camOS);

                float impactB = length(cross(pos, dir));
                float edgeFade = smoothstep(0.495, 0.34, impactB);

                float rs = _SchwarzschildRadius * _BlackHoleScale;
                float rHorizon = 0.5 * rs * (1.0 + sqrt(max(1.0 - _Spin * _Spin, 0.015)));
                float rIn = rs * lerp(3.0, 1.15, pow(_Spin, 1.25));
                float rOut = max(_DiskOuterRadius * _BlackHoleScale, rIn * 1.45);
                float rCapture = min(rHorizon * 1.01, max(camDist * 0.985, rHorizon * _HorizonBlackoutEnd));

                float camEscape = smoothstep(rHorizon * _HorizonBlackoutEnd, rHorizon * max(_HorizonBlackoutStart, _HorizonBlackoutEnd + 0.05), camDist);
                float camFade = camEscape * camEscape * (3.0 - 2.0 * camEscape);
                half3 camRedshift = lerp(half3(0.45, 0.06, 0.005), half3(1.0, 1.0, 1.0), pow(camEscape, 0.7));
                camRedshift = lerp(half3(1.0, 1.0, 1.0), camRedshift, saturate(_HorizonRedshiftStrength));

                float3 lightDirOS = float3(0.0, 1.0, 0.0);
                half3 mainLightCol = half3(0, 0, 0);
                half3 ambientCol = half3(0, 0, 0);
                if (_SceneLightInfluence > 0.001)
                {
                    Light mainLight = GetMainLight();
                    lightDirOS = normalize(RotateX(TransformWorldToObjectDir(mainLight.direction), tiltRad));
                    mainLightCol = mainLight.color;
                }
                if (_AmbientLightInfluence > 0.001)
                {
                    ambientCol = SampleSH(float3(0.0, 1.0, 0.0));
                }

                half3 accumColor = half3(0, 0, 0);
                float transmittance = 1.0;
                bool swallowed = false;
                bool hitSceneGeom = false;
                float tTravelled = tNear;
                float minRadius = 10.0;
                int diskCrossCount = 0;

                if (camFade <= 1e-4 && !(hasSceneGeom && pixelNoCurve))
                {
                    return half4(0, 0, 0, 1);
                }

                float glareDopplerBias = 0.0;

                int maxSteps = (int)_MaxSteps;
                [loop]
                for (int i = 0; i < maxSteps; i++)
                {
                    if (hasSceneGeom && tTravelled >= sceneDistOS)
                    {
                        hitSceneGeom = true;
                        break;
                    }

                    float r = length(pos);
                    if (r <= rCapture)
                    {
                        swallowed = true;
                        break;
                    }

                    if (r > 0.515 && dot(pos, dir) > 0.0)
                        break;

                    float dt = _StepSize * clamp(r * 2.45, 0.06, 1.65);
                    if (r < rs * 3.8)
                        dt = min(dt, rs * 0.14);

                    float H = DiskHalfHeight(r, rIn, rOut);
                    if (abs(pos.y) < H * 4.5 && r < rOut * 1.12)
                        dt = min(dt, max(H * 0.85, _StepSize * 0.22));

                    float3 prevPos = pos;

                    if (r < rs * 4.5)
                    {
                        float3 k1p = dir;
                        float3 k1v = ComputeGeodesicAccel(pos, dir, rs);

                        float3 p2 = pos + 0.5 * dt * k1p;
                        float3 v2 = normalize(dir + 0.5 * dt * k1v);
                        float3 k2p = v2;
                        float3 k2v = ComputeGeodesicAccel(p2, v2, rs);

                        float3 p3 = pos + 0.5 * dt * k2p;
                        float3 v3 = normalize(dir + 0.5 * dt * k2v);
                        float3 k3p = v3;
                        float3 k3v = ComputeGeodesicAccel(p3, v3, rs);

                        float3 p4 = pos + dt * k3p;
                        float3 v4 = normalize(dir + dt * k3v);
                        float3 k4p = v4;
                        float3 k4v = ComputeGeodesicAccel(p4, v4, rs);

                        pos += (dt / 6.0) * (k1p + 2.0 * k2p + 2.0 * k3p + k4p);
                        dir = normalize(dir + (dt / 6.0) * (k1v + 2.0 * k2v + 2.0 * k3v + k4v));
                    }
                    else
                    {
                        float3 a1 = ComputeGeodesicAccel(pos, dir, rs);
                        float3 midPos = pos + dir * (0.5 * dt);
                        float3 midDir = normalize(dir + a1 * (0.5 * dt));
                        float3 a2 = ComputeGeodesicAccel(midPos, midDir, rs);

                        dir = normalize(dir + a2 * dt);
                        pos += midDir * dt;
                    }

                    float3 seg = pos - prevPos;
                    float segLenSq = dot(seg, seg);
                    float segLen = sqrt(max(segLenSq, 1e-10));

                    if (hasSceneGeom && tTravelled + segLen >= sceneDistOS)
                    {
                        hitSceneGeom = true;
                        break;
                    }
                    tTravelled += segLen;

                    float tClosest = clamp(-dot(prevPos, seg) / max(segLenSq, 1e-10), 0.0, 1.0);
                    float3 closestPt = prevPos + seg * tClosest;
                    float segMinR = length(closestPt);
                    if (segMinR < minRadius)
                    {
                        minRadius = segMinR;
                        float3 tangent = normalize(float3(-closestPt.z, 0.0, closestPt.x) + float3(1e-5, 0, 0));
                        glareDopplerBias = dot(tangent, -dir);
                    }

                    bool crossedEquator = (prevPos.y * pos.y <= 0.0);
                    float evalR = length(0.5 * (prevPos.xz + pos.xz));
                    float evalH = DiskHalfHeight(evalR, rIn, rOut);
                    float coronaH = evalH * _CoronaHeight;

                    if (crossedEquator || abs(prevPos.y) < coronaH * 2.5 || abs(pos.y) < coronaH * 2.5)
                    {
                        float dy = pos.y - prevPos.y;
                        float tEval = (crossedEquator && abs(dy) > 1e-6) ? saturate(-prevPos.y / dy) : 0.5;
                        float3 samplePos = lerp(prevPos, pos, tEval);
                        float sampleR = length(samplePos.xz);

                        if (sampleR >= rHorizon * 1.02 && sampleR <= rOut)
                        {
                            if (crossedEquator)
                                diskCrossCount++;

                            half3 emitPerLen;
                            float sigmaT;
                            half3 coronaEmit;
                            EvaluateDiskPlasma(
                                samplePos, dir, rs, rHorizon, rIn, rOut,
                                diskCrossCount,
                                lightDirOS, mainLightCol, ambientCol,
                                emitPerLen, sigmaT, coronaEmit);

                            float dsDisk = GaussianSlabPath(prevPos.y, pos.y, segLen, evalH);

                            float tau = sigmaT * dsDisk;
                            float stepTrans = exp(-tau);
                            float scatterWeight = (tau > 1e-4) ? ((1.0 - stepTrans) / max(sigmaT, 1e-5)) : dsDisk;

                            accumColor += emitPerLen * (scatterWeight * transmittance);
                            transmittance *= stepTrans;

                            if (_CoronaIntensity > 0.001)
                            {
                                float yMid = 0.5 * (prevPos.y + pos.y);
                                float coronaWeight = exp(-abs(yMid) / max(coronaH, 1e-4)) * segLen;
                                accumColor += coronaEmit * (coronaWeight * transmittance);
                            }
                        }
                    }

                    if (transmittance < max(_BHTransmittanceThreshold, 0.004))
                        break;
                }

                float rPh = 1.5 * rs * lerp(1.0, 0.82, _Spin * 0.5);

                if (_RimLightIntensity > 0.001 && !swallowed)
                {
                    float dRim = (minRadius - rPh) / max(rs, 1e-4);
                    float rimMask = exp(-dRim * dRim * _RimLightWidth) * smoothstep(0.48, 0.16, impactB);
                    accumColor += _RimLightColor.rgb * (rimMask * _RimLightIntensity * transmittance);
                }

                if (_OpticalGlare > 0.001 && _DiskIntensity > 0.001)
                {
                    float dGlare = max(minRadius - rPh, 0.0) / max(rs * 1.9, 1e-4);
                    float psf = 1.0 / (1.0 + dGlare * dGlare * _OpticalGlareSpread);
                    float asym = lerp(0.45, 1.65, saturate(glareDopplerBias * 0.5 + 0.5));
                    float glareTemp = lerp(2900.0, 7400.0, saturate(glareDopplerBias * 0.5 + 0.5));
                    float glareFade = smoothstep(0.48, 0.16, impactB);
                    accumColor += PlanckBlackbody(glareTemp) * _OpticalGlareTint.rgb * (psf * asym * _OpticalGlare * glareFade * 0.24 * (swallowed ? 0.35 : 1.0));
                }

                half3 bhColor = accumColor * _FilmicExposure;
                if (_EnableInternalTonemap > 0.5)
                {
                    bhColor = AgXTonemapLinear(bhColor);
                }

                if (abs(_Saturation - 1.0) > 0.001)
                {
                    half luma = dot(bhColor, half3(0.2126, 0.7152, 0.0722));
                    bhColor = max(lerp((half3)luma, bhColor, _Saturation), half3(0, 0, 0));
                }
                if (abs(_Contrast - 1.0) > 0.001)
                {
                    bhColor = pow(max(bhColor, half3(0, 0, 0)), _Contrast);
                }

                bhColor *= camRedshift * camFade;

                if (hitSceneGeom && pixelNoCurve)
                {
                    float fgAlpha = saturate(1.0 - transmittance);
                    if (fgAlpha <= 1e-4)
                        return half4(0, 0, 0, 0);
                    return half4(bhColor / fgAlpha, fgAlpha);
                }

                if (!swallowed)
                {
                    float gravEscape = smoothstep(rCapture, rCapture * max(_ShadowSoftness, 1.02), minRadius);
                    float gravSoft = pow(gravEscape, 1.5);
                    half3 edgeRedshift = lerp(half3(0.55, 0.12, 0.01), half3(1.0, 1.0, 1.0), gravEscape);
                    edgeRedshift = lerp(half3(1.0, 1.0, 1.0), edgeRedshift, saturate(_HorizonRedshiftStrength));

                    float3 worldBentDir = TransformObjectToWorldDir(RotateX(dir, -tiltRad));
                    half3 bg = SampleLensedScene(baseScreenUV, worldOrigDir, worldBentDir, edgeFade, rs, pixelNoStretch);
                    bhColor += bg * (transmittance * gravSoft * edgeRedshift * camFade * camRedshift);
                }

                return half4(bhColor, 1.0);
            }
            ENDHLSL
        }
    }
}