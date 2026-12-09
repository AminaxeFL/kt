Shader "Procedural/VolumetricExplosion"
{
    Properties
    {
        _Progress ("Explosion Progress", Float) = 0.25
        _FromBottom ("From Bottom Mode (0=Air, 1=Ground)", Float) = 0.0
        _RaySteps ("Raymarch Steps", Float) = 72.0
        _ShadowSteps ("Self Shadow Steps", Float) = 4.0
        _NoiseScale ("Cauliflower Billow Scale", Float) = 6.2
        _TurbulenceSpeed ("Turbulence Speed", Float) = 1.9
        _WarpStrength ("Curl Warp Strength", Float) = 1.05
        _SpikeCount ("Radial Spike Frequency", Float) = 12.0
        _SpikeLength ("Radial Spike Length", Float) = 0.28
        _SpikeSharpness ("Radial Spike Sharpness", Float) = 6.0
        _SmokeDensity ("Smoke Optical Density", Float) = 56.0
        _FireDensity ("Fire Optical Density", Float) = 20.0
        _EmissionHDR ("Core Fire HDR Intensity", Float) = 34.0
        _PeakKelvin ("Peak Fire Temp (K)", Float) = 5600.0
        _MinKelvin ("Edge Ember Temp (K)", Float) = 1150.0
        _InnerLightBoost ("Internal Core Scattering", Float) = 7.5
        _CreviceFireStrength ("Crevice Fire Cracks", Float) = 2.0
        _MultiScatterBoost ("Multiple Scattering", Float) = 0.65
        _CavityDarkening ("Lobe Fold AO", Float) = 0.82
        _Anisotropy ("Phase Forward Scatter", Float) = 0.62
        _SmokeColor ("Smoke Albedo", Color) = (0.16, 0.145, 0.135, 1.0)
        _GroundBounceColor ("Ground Warm Fill", Color) = (0.28, 0.14, 0.06, 1.0)
        _SkyFillColor ("Sky Cool Fill", Color) = (0.06, 0.08, 0.11, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "VolumetricExplosionPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            Cull Front
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float  _Progress;
                float  _FromBottom;
                float  _RaySteps;
                float  _ShadowSteps;
                float  _NoiseScale;
                float  _TurbulenceSpeed;
                float  _WarpStrength;
                float  _SpikeCount;
                float  _SpikeLength;
                float  _SpikeSharpness;
                float  _SmokeDensity;
                float  _FireDensity;
                float  _EmissionHDR;
                float  _PeakKelvin;
                float  _MinKelvin;
                float  _InnerLightBoost;
                float  _CreviceFireStrength;
                float  _MultiScatterBoost;
                float  _CavityDarkening;
                float  _Anisotropy;
                half4  _SmokeColor;
                half4  _GroundBounceColor;
                half4  _SkyFillColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
            };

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

            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            float Fbm3D(float3 p)
            {
                float val = 0.0;
                float amp = 0.5;
                float freq = 1.0;

                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float n = Noise3D(p * freq);
                    float billow = 1.0 - abs(n * 2.0 - 1.0);
                    val += amp * lerp(n, billow, 0.7);
                    freq *= 2.11;
                    amp *= 0.5;
                    p += float3(13.7, 7.1, 19.3);
                }
                return val;
            }

            float2 Voronoi3D(float3 p)
            {
                float3 n = floor(p);
                float3 f = frac(p);
                float f1 = 8.0;
                float f2 = 8.0;

                [unroll]
                for (int k = -1; k <= 1; k++)
                {
                    [unroll]
                    for (int j = -1; j <= 1; j++)
                    {
                        [unroll]
                        for (int i = -1; i <= 1; i++)
                        {
                            float3 g = float3(i, j, k);
                            float3 o = Hash33(n + g);
                            float3 r = g + (0.12 + 0.76 * o) - f;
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
                }
                return float2(sqrt(f1), sqrt(f2) - sqrt(f1));
            }

            float CauliflowerBillow3D(float3 p)
            {
                float2 v1 = Voronoi3D(p);
                float2 v2 = Voronoi3D(p * 2.25 + float3(5.3, 1.7, 9.1));
                float2 v3 = Voronoi3D(p * 4.8 + float3(11.1, 3.9, 6.7));
                float puff1 = saturate(1.0 - v1.x * 1.15);
                float puff2 = saturate(1.0 - v2.x * 1.18);
                float puff3 = saturate(1.0 - v3.x * 1.22);
                return saturate(puff1 * 0.56 + puff2 * 0.29 + puff3 * 0.15);
            }

            float PlanckChannel(float lambdaMeters, float T)
            {
                const float hc_k = 0.01438777;
                float l5 = lambdaMeters * lambdaMeters * lambdaMeters * lambdaMeters * lambdaMeters;
                float exponent = clamp(hc_k / max(lambdaMeters * T, 1e-6), 0.01, 60.0);
                return 1.0 / (l5 * (exp(exponent) - 1.0));
            }

            float3 KelvinToLinearRGB(float kelvin)
            {
                float T = clamp(kelvin, 800.0, 15000.0);
                float3 spec = float3(
                    PlanckChannel(650e-9, T),
                    PlanckChannel(530e-9, T),
                    PlanckChannel(460e-9, T)
                );
                float3 refWhite = float3(
                    PlanckChannel(650e-9, 5800.0),
                    PlanckChannel(530e-9, 5800.0),
                    PlanckChannel(460e-9, 5800.0)
                );
                float3 col = spec / max(refWhite, 1e-12);
                float peak = max(col.r, max(col.g, col.b));
                return col / max(peak, 1e-5);
            }

            float DualHenyeyGreenstein(float cosTheta, float g)
            {
                float g2 = g * g;
                float fwd = (1.0 - g2) / (4.0 * 3.14159265 * pow(max(1.0 + g2 - 2.0 * g * cosTheta, 1e-3), 1.5));
                float bck = (1.0 - 0.09) / (4.0 * 3.14159265 * pow(max(1.0 + 0.09 + 0.6 * cosTheta, 1e-3), 1.5));
                return lerp(bck, fwd, 0.72) * 3.14159265;
            }

            bool IntersectBox(float3 ro, float3 rd, float3 halfExtents, out float tNear, out float tFar)
            {
                float3 invDir = 1.0 / (rd + sign(rd) * 1e-6);
                float3 t0 = (-halfExtents - ro) * invDir;
                float3 t1 = (halfExtents - ro) * invDir;
                float3 tMin = min(t0, t1);
                float3 tMax = max(t0, t1);
                tNear = max(max(tMin.x, tMin.y), tMin.z);
                tFar  = min(min(tMax.x, tMax.y), tMax.z);
                return tFar > max(tNear, 0.0);
            }

            void EvaluateExplosionMedium(float3 posOS, float tProg, out float smokeDens, out float fireHeat, out float lobeAO)
            {
                bool isGround = _FromBottom > 0.5;
                float3 centerOS = isGround ? float3(0.0, -0.42, 0.0) : float3(0.0, 0.0, 0.0);
                float3 relPos = posOS - centerOS;

                if (isGround && posOS.y < -0.48)
                {
                    smokeDens = 0.0;
                    fireHeat = 0.0;
                    lobeAO = 1.0;
                    return;
                }

                float r = length(relPos);
                float baseRadius = lerp(0.09, 0.34, pow(saturate(tProg), 0.44));

                if (!isGround && r > baseRadius + _SpikeLength + 0.14)
                {
                    smokeDens = 0.0;
                    fireHeat = 0.0;
                    lobeAO = 1.0;
                    return;
                }

                float3 dir = relPos / max(r, 1e-4);
                float3 riseBuoyancy = isGround
                    ? float3(0.0, -tProg * _TurbulenceSpeed * 2.1, 0.0)
                    : float3(0.0, -tProg * _TurbulenceSpeed * 0.42, 0.0);
                float3 advect = dir * (tProg * _TurbulenceSpeed * 1.25) + riseBuoyancy;
                float3 q = relPos * _NoiseScale + advect;

                float3 warpVec = float3(
                    Fbm3D(q * 0.55 + float3(4.2, 1.9, 8.5)),
                    Fbm3D(q * 0.55 + float3(17.1, 6.3, 2.8)),
                    Fbm3D(q * 0.55 + float3(9.4, 21.5, 11.2))
                ) - 0.5;
                float3 warpedQ = q + warpVec * _WarpStrength;

                float cauliflower = CauliflowerBillow3D(warpedQ * 0.52);
                float detailFbm = Fbm3D(warpedQ * 1.45);
                float wispNoise = Noise3D(warpedQ * 3.8);
                float billowShape = saturate(cauliflower * 0.62 + detailFbm * 0.28 + wispNoise * 0.10);

                float2 spikeVor = Voronoi3D(dir * _SpikeCount + float3(0.0, tProg * 0.35, 0.0));
                float spikeJet = pow(saturate(1.0 - spikeVor.x * 1.38), max(_SpikeSharpness, 1.0));
                float spikeTime = saturate(1.0 - smoothstep(0.30, 0.92, tProg));
                float spikeDisp = spikeJet * _SpikeLength * (0.30 + 0.70 * spikeTime) * (0.45 + 0.55 * detailFbm);

                float distToSurface;
                float coreMask;

                if (isGround)
                {
                    float plumeH = lerp(0.16, 0.72, pow(saturate(tProg), 0.52));
                    float3 capCenter = float3(0.0, -0.42 + plumeH, 0.0);
                    float capR = lerp(0.10, 0.30, pow(saturate(tProg), 0.45));
                    float dCap = length(posOS - capCenter) - capR;

                    float stemH = max(plumeH, 0.05);
                    float stemT = saturate((posOS.y + 0.42) / stemH);
                    float stemR = lerp(0.16, 0.11, stemT) * lerp(0.6, 1.0, saturate(tProg * 2.0));
                    float dStem = max(length(posOS.xz) - stemR, max(-0.42 - posOS.y, posOS.y - (-0.42 + stemH)));

                    float skirtR = lerp(0.12, 0.44, pow(saturate(tProg), 0.36));
                    float dSkirt = length(float3(posOS.x, (posOS.y + 0.40) * 2.6, posOS.z)) - skirtR;

                    float baseDist = min(min(dCap, dStem), dSkirt);
                    float lobeDisp = (billowShape - 0.34) * lerp(0.06, 0.14, tProg) + (wispNoise - 0.5) * 0.03;
                    float upMask = saturate(dir.y * 0.8 + 0.4);
                    distToSurface = baseDist - (lobeDisp + spikeDisp * upMask);
                    coreMask = saturate(1.0 - min(length(posOS - capCenter), length(relPos)) / max(capR * 0.95, 0.01));
                }
                else
                {
                    float lobeDisp = (billowShape - 0.34) * lerp(0.08, 0.17, tProg) + (wispNoise - 0.5) * 0.035;
                    distToSurface = r - (baseRadius + lobeDisp + spikeDisp);
                    coreMask = saturate(1.0 - r / max(baseRadius * 0.88, 0.01));
                }

                float edgeSoft = 0.018;
                float volumeMask = saturate(1.0 - smoothstep(-edgeSoft, edgeSoft * 0.55, distToSurface));

                float fadeOut = 1.0 - smoothstep(0.72, 1.0, tProg);
                smokeDens = volumeMask * saturate(0.42 + billowShape * 0.88) * _SmokeDensity * fadeOut;

                lobeAO = lerp(1.0, saturate(cauliflower * 0.75 + 0.25), _CavityDarkening);

                float crevice = saturate(1.0 - cauliflower * 1.55);
                float heatDecay = 1.0 - smoothstep(0.14, 0.92, tProg);
                float spikeFire = spikeJet * spikeTime * saturate(1.0 - r / max(baseRadius + _SpikeLength, 0.05)) * 1.35;
                float crackFire = crevice * coreMask * _CreviceFireStrength;
                float emberSparks = pow(saturate(wispNoise * 1.08), 8.0) * spikeTime * 0.9;

                fireHeat = volumeMask * saturate((coreMask * 0.62 + crackFire + spikeFire + (detailFbm - 0.45) * 0.45 + emberSparks) * heatDecay);
            }

            float3 BlackbodyFireColor(float heat)
            {
                float h = saturate(heat);
                float kelvin = lerp(_MinKelvin, _PeakKelvin, h);
                float3 bb = KelvinToLinearRGB(kelvin);
                return bb * (pow(h, 1.65) * _EmissionHDR);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.screenPos  = ComputeScreenPos(posInputs.positionCS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float tProg = saturate(_Progress);
                if (tProg >= 0.999)
                    return half4(0.0, 0.0, 0.0, 0.0);

                float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 rayDirOS = normalize(TransformWorldToObject(input.positionWS) - camOS);

                float tNear, tFar;
                if (!IntersectBox(camOS, rayDirOS, float3(0.5, 0.5, 0.5), tNear, tFar))
                    return half4(0.0, 0.0, 0.0, 0.0);

                tNear = max(tNear, 0.0);

                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 1e-5);
                float rawDepth = SampleSceneDepth(screenUV);
                bool isSky =
#if UNITY_REVERSED_Z
                    (rawDepth <= 0.00001);
#else
                    (rawDepth >= 0.99999);
#endif
                if (!isSky)
                {
                    float3 sceneWS = ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
                    float3 sceneOS = TransformWorldToObject(sceneWS);
                    float maxDistOS = length(sceneOS - camOS);
                    tFar = min(tFar, maxDistOS);
                }

                if (tFar <= tNear)
                    return half4(0.0, 0.0, 0.0, 0.0);

                int steps = max(16, (int)_RaySteps);
                float dt = (tFar - tNear) / (float)steps;

                float dither = InterleavedGradientNoise(input.positionCS.xy, (uint)(_Time.y * 60.0));
                float t = tNear + dt * dither;

                Light mainLight = GetMainLight();
                float3 lightDirOS = normalize(TransformWorldToObjectDir(mainLight.direction));
                int sSteps = max(1, (int)_ShadowSteps);
                float hgPhase = DualHenyeyGreenstein(dot(rayDirOS, lightDirOS), clamp(_Anisotropy, 0.05, 0.92));

                float3 accumLight = float3(0.0, 0.0, 0.0);
                float transmittance = 1.0;

                [loop]
                for (int i = 0; i < steps; i++)
                {
                    if (transmittance < 0.008)
                        break;

                    float3 posOS = camOS + rayDirOS * t;
                    float smokeDens, fireHeat, lobeAO;
                    EvaluateExplosionMedium(posOS, tProg, smokeDens, fireHeat, lobeAO);

                    if (smokeDens > 0.001 || fireHeat > 0.001)
                    {
                        float3 fireEmit = BlackbodyFireColor(fireHeat);

                        float occSun = 0.0;
                        float occCore = 0.0;
                        if (smokeDens > 0.05)
                        {
                            float sDt = 0.048;
                            float3 toCore = normalize(-posOS + float3(1e-5, 0, 0));

                            for (int s = 1; s <= sSteps; s++)
                            {
                                float sdSun, fhSun, aoSun;
                                EvaluateExplosionMedium(posOS + lightDirOS * (sDt * s), tProg, sdSun, fhSun, aoSun);
                                occSun += sdSun * sDt;

                                float sdCore, fhCore, aoCore;
                                EvaluateExplosionMedium(posOS + toCore * (sDt * 0.65 * s), tProg, sdCore, fhCore, aoCore);
                                occCore += sdCore * (sDt * 0.65);
                            }
                        }

                        float sunScatter = 0.0;
                        float coreScatter = 0.0;
                        float msAmp = 1.0;
                        float msExt = 1.0;
                        [unroll]
                        for (int ms = 0; ms < 2; ms++)
                        {
                            sunScatter  += msAmp * exp(-occSun * 1.25 * msExt);
                            coreScatter += msAmp * exp(-occCore * 0.95 * msExt);
                            msAmp *= _MultiScatterBoost;
                            msExt *= 0.42;
                        }

                        float coreDist = max(length(posOS), 0.05);
                        float coreFlash = (1.0 - smoothstep(0.14, 0.88, tProg)) * _InnerLightBoost / (1.0 + coreDist * coreDist * 9.0);
                        float3 coreColor = KelvinToLinearRGB(lerp(2200.0, _PeakKelvin, saturate(1.0 - tProg)));

                        float skyFactor = saturate(posOS.y * 1.5 + 0.5);
                        float3 envBounce = lerp(_GroundBounceColor.rgb, _SkyFillColor.rgb, skyFactor);

                        float3 directSun = mainLight.color * (sunScatter * hgPhase);
                        float3 internalFire = coreColor * (coreFlash * coreScatter);
                        float3 scatteredSmoke = _SmokeColor.rgb * ((directSun + internalFire + envBounce) * lobeAO);

                        float totalDens = smokeDens + fireHeat * _FireDensity * 0.1;
                        float stepTrans = exp(-totalDens * dt);

                        float3 stepRad = fireEmit * _FireDensity + scatteredSmoke * smokeDens;
                        accumLight += transmittance * stepRad * ((1.0 - stepTrans) / max(totalDens, 1e-4));
                        transmittance *= stepTrans;
                    }

                    t += dt;
                }

                float alpha = saturate(1.0 - transmittance);
                return half4(accumLight, alpha);
            }
            ENDHLSL
        }
    }
}
