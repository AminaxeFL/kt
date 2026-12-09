Shader "Hidden/CinematicPhotorealismCamera"
{
    Properties
    {
        _ExposureEV ("Exposure (EV)", Float) = 0.0
        _Temperature ("Temperature", Float) = 0.0
        _Tint ("Tint", Float) = 0.0
        _Contrast ("Contrast", Float) = 1.06
        _ContrastPivot ("Contrast Pivot", Float) = 0.18
        _Saturation ("Saturation", Float) = 1.02
        _Vibrance ("Vibrance", Float) = 0.12

        _Lift ("Lift (Shadows)", Color) = (0, 0, 0, 0)
        _Gamma ("Gamma (Midtones)", Color) = (1, 1, 1, 1)
        _Gain ("Gain (Highlights)", Color) = (1, 1, 1, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.94, 0.98, 1.04, 1)
        _HighlightTint ("Highlight Tint", Color) = (1.03, 1.0, 0.95, 1)
        _SplitBalance ("Split Tone Balance", Float) = 0.0

        _TonemapMode ("Tonemap Mode", Float) = 0.0
        _FilmEmulationStrength ("Kodak 2383 Emulation", Float) = 0.35

        _LensDistortion ("Lens Distortion", Float) = -0.06
        _ChromaticAberration ("Chromatic Aberration", Float) = 0.35
        _VignetteIntensity ("Vignette Intensity", Float) = 0.28
        _VignetteSmoothness ("Vignette Smoothness", Float) = 1.0

        _HalationIntensity ("Film Halation", Float) = 0.25
        _HalationThreshold ("Halation Threshold", Float) = 1.1
        _HalationSpread ("Halation Spread", Float) = 1.0
        _AnamorphicStreak ("Anamorphic Streak", Float) = 0.18
        _AnamorphicTint ("Anamorphic Tint", Color) = (0.45, 0.72, 1.0, 1)

        _Sharpness ("Micro Sharpness", Float) = 0.18
        _GrainIntensity ("Film Grain Intensity", Float) = 0.025
        _GrainSize ("Film Grain Size", Float) = 1.25
        _GrainResponse ("Film Grain Response", Float) = 0.75
        _LetterboxAmount ("Cinema Letterbox", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "CinematicPhotorealismCamera"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ExposureEV;
                float _Temperature;
                float _Tint;
                float _Contrast;
                float _ContrastPivot;
                float _Saturation;
                float _Vibrance;

                half4 _Lift;
                half4 _Gamma;
                half4 _Gain;
                half4 _ShadowTint;
                half4 _HighlightTint;
                float _SplitBalance;

                float _TonemapMode;
                float _FilmEmulationStrength;

                float _LensDistortion;
                float _ChromaticAberration;
                float _VignetteIntensity;
                float _VignetteSmoothness;

                float _HalationIntensity;
                float _HalationThreshold;
                float _HalationSpread;
                float _AnamorphicStreak;
                half4 _AnamorphicTint;

                float _Sharpness;
                float _GrainIntensity;
                float _GrainSize;
                float _GrainResponse;
                float _LetterboxAmount;
            CBUFFER_END

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float2 DistortUV(float2 uv, float k1, float aspect)
            {
                float2 d = uv - 0.5;
                d.x *= aspect;
                float r2 = dot(d, d);
                float r4 = r2 * r2;
                float radialScale = 1.0 + k1 * r2 + (k1 * 0.35) * r4;
                float edgeComp = 1.0 / max(1.0 + min(k1, 0.0) * 0.45, 0.65);
                d *= radialScale * edgeComp;
                d.x /= aspect;
                return d + 0.5;
            }

            half3 SampleSceneOptical(float2 uv, float aspect)
            {
                float2 baseUV = (abs(_LensDistortion) > 1e-4)
                    ? DistortUV(uv, _LensDistortion, aspect)
                    : uv;

                if (_ChromaticAberration <= 1e-4)
                {
                    return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(baseUV)).rgb;
                }

                float2 centered = baseUV - 0.5;
                float r2 = dot(centered, centered);
                float caStrength = _ChromaticAberration * 0.0085 * r2;

                float2 uvR = saturate(baseUV - centered * caStrength);
                float2 uvG = saturate(baseUV);
                float2 uvB = saturate(baseUV + centered * caStrength);

                half r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uvR).r;
                half g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uvG).g;
                half b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uvB).b;
                return half3(r, g, b);
            }

            half3 ComputeOpticalHalationAndStreak(float2 uv, float2 texelSize)
            {
                half3 result = half3(0, 0, 0);

                if (_HalationIntensity > 1e-4)
                {
                    static const float2 dirs[8] = {
                        float2( 1.0,  0.0),
                        float2(-1.0,  0.0),
                        float2( 0.0,  1.0),
                        float2( 0.0, -1.0),
                        float2( 0.7071,  0.7071),
                        float2(-0.7071,  0.7071),
                        float2( 0.7071, -0.7071),
                        float2(-0.7071, -0.7071)
                    };

                    half3 halAccum = half3(0, 0, 0);
                    float radiusPx = 10.0 * max(_HalationSpread, 0.2);

                    [unroll]
                    for (int i = 0; i < 8; i++)
                    {
                        float2 off1 = dirs[i] * texelSize * radiusPx;
                        float2 off2 = dirs[i] * texelSize * (radiusPx * 2.1);

                        half3 s1 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + off1)).rgb;
                        half3 s2 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + off2)).rgb;

                        float l1 = max(dot(s1, half3(0.2126, 0.7152, 0.0722)) - _HalationThreshold, 0.0);
                        float l2 = max(dot(s2, half3(0.2126, 0.7152, 0.0722)) - _HalationThreshold, 0.0);

                        halAccum += s1 * (l1 / max(dot(s1, half3(0.2126, 0.7152, 0.0722)), 1e-3)) * 0.65;
                        halAccum += s2 * (l2 / max(dot(s2, half3(0.2126, 0.7152, 0.0722)), 1e-3)) * 0.35;
                    }

                    half3 emulsionScatter = half3(1.0, 0.24, 0.045);
                    result += (halAccum / 8.0) * emulsionScatter * (_HalationIntensity * 0.45);
                }

                if (_AnamorphicStreak > 1e-4)
                {
                    half3 streakAccum = half3(0, 0, 0);
                    [unroll]
                    for (int s = 1; s <= 6; s++)
                    {
                        float dx = (float)s * 14.0 * texelSize.x;
                        float w = exp(-(float)s * 0.42);
                        half3 lCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv - float2(dx, 0.0))).rgb;
                        half3 rCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + float2(dx, 0.0))).rgb;

                        float ll = max(dot(lCol, half3(0.2126, 0.7152, 0.0722)) - _HalationThreshold, 0.0);
                        float lr = max(dot(rCol, half3(0.2126, 0.7152, 0.0722)) - _HalationThreshold, 0.0);

                        streakAccum += (lCol * min(ll, 8.0) + rCol * min(lr, 8.0)) * (w * 0.15);
                    }

                    result += streakAccum * _AnamorphicTint.rgb * _AnamorphicStreak;
                }

                return result;
            }

            half3 ApplyWhiteBalance(half3 col, float temp, float tint)
            {
                float t = clamp(temp, -1.0, 1.0) * 0.35;
                float n = clamp(tint, -1.0, 1.0) * 0.35;
                half3 balance = half3(
                    1.0 + t + n * 0.45,
                    1.0 - n * 0.55,
                    1.0 - t + n * 0.45
                );
                return max(col * max(balance, half3(0.2, 0.2, 0.2)), half3(0, 0, 0));
            }

            half3 ApplyKodak2383Print(half3 col, float strength)
            {
                if (strength <= 1e-4)
                    return col;

                const float3x3 printMat = float3x3(
                     1.065, -0.045, -0.020,
                    -0.025,  1.045, -0.020,
                    -0.015, -0.040,  1.055
                );

                float luma = dot(col, half3(0.2126, 0.7152, 0.0722));
                float shadowW = exp(-luma * 3.5);
                half3 graded = max(mul(printMat, (float3)col), 0.0);
                graded += half3(-0.002, 0.001, 0.004) * shadowW;
                return lerp(col, graded, saturate(strength));
            }

            float3 AgXContrastCurve(float3 x)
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

            half3 TonemapAgXLinear(half3 linearCol)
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
                c = AgXContrastCurve(c);
                c = mul(agxMatInv, c);
                c = saturate(c);
                return (half3)SRGBToLinear(c);
            }

            half3 TonemapACESLinear(half3 x)
            {
                const float a = 2.51;
                const float b = 0.03;
                const float c = 2.43;
                const float d = 0.59;
                const float e = 0.14;
                float3 v = max((float3)x, 0.0);
                return (half3)saturate((v * (a * v + b)) / (v * (c * v + d) + e));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float2 texelSize = _BlitTexture_TexelSize.xy;
                float aspect = _ScreenSize.x / max(_ScreenSize.y, 1.0);

                if (_LetterboxAmount > 1e-4)
                {
                    float bar = saturate(_LetterboxAmount * 0.45);
                    float edge = min(uv.y, 1.0 - uv.y);
                    if (edge < bar)
                    {
                        float aa = smoothstep(bar - texelSize.y * 1.5, bar, edge);
                        if (aa <= 1e-4)
                            return half4(0, 0, 0, 1);
                    }
                }

                half3 col = SampleSceneOptical(uv, aspect);

                if (_Sharpness > 1e-4)
                {
                    half3 n0 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + float2( texelSize.x, 0))).rgb;
                    half3 n1 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + float2(-texelSize.x, 0))).rgb;
                    half3 n2 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + float2(0,  texelSize.y))).rgb;
                    half3 n3 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + float2(0, -texelSize.y))).rgb;
                    half3 blur = (n0 + n1 + n2 + n3) * 0.25;
                    half3 detail = clamp(col - blur, -0.35, 0.35);
                    col = max(col + detail * _Sharpness, half3(0, 0, 0));
                }

                col += ComputeOpticalHalationAndStreak(uv, texelSize);

                if (_VignetteIntensity > 1e-4)
                {
                    float2 centered = (uv - 0.5) * float2(aspect, 1.0);
                    float r2 = dot(centered, centered);
                    float falloff = 1.0 / pow(1.0 + r2 * _VignetteIntensity * 1.4, max(_VignetteSmoothness * 2.0, 0.5));
                    col *= falloff;
                }

                col *= exp2(_ExposureEV);
                col = ApplyWhiteBalance(col, _Temperature, _Tint);

                col *= max(_Gain.rgb, half3(0.01, 0.01, 0.01));
                float preLuma = dot(col, half3(0.2126, 0.7152, 0.0722));
                float shadowMask = exp(-preLuma * 2.5);
                col = max(col + _Lift.rgb * shadowMask * 0.35, half3(0, 0, 0));
                col = pow(max(col, half3(1e-5, 1e-5, 1e-5)), 1.0 / max(_Gamma.rgb, half3(0.1, 0.1, 0.1)));

                if (abs(_Contrast - 1.0) > 1e-4)
                {
                    float pivot = max(_ContrastPivot, 0.01);
                    float3 logCol = log2(max((float3)col, 1e-5) / pivot);
                    col = (half3)(exp2(logCol * _Contrast) * pivot);
                }

                float splitLuma = saturate(dot(col, half3(0.2126, 0.7152, 0.0722)) * 0.75 + _SplitBalance * 0.5);
                half3 splitCol = lerp(_ShadowTint.rgb, _HighlightTint.rgb, smoothstep(0.0, 1.0, splitLuma));
                col *= splitCol;

                float luma = dot(col, half3(0.2126, 0.7152, 0.0722));
                float maxC = max(col.r, max(col.g, col.b));
                float minC = min(col.r, min(col.g, col.b));
                float curSat = (maxC - minC) / max(maxC, 1e-4);
                float vibBoost = 1.0 + _Vibrance * (1.0 - curSat);
                col = max(lerp((half3)luma, col, _Saturation * vibBoost), half3(0, 0, 0));

                col = ApplyKodak2383Print(col, _FilmEmulationStrength);

                if (_TonemapMode < 0.5)
                {
                    col = TonemapAgXLinear(col);
                }
                else if (_TonemapMode < 1.5)
                {
                    col = TonemapACESLinear(col);
                }

                if (_GrainIntensity > 1e-4)
                {
                    float2 grainCoord = floor((uv * _ScreenSize.xy) / max(_GrainSize, 0.5));
                    float timeSeed = frac(_Time.y * 24.0) * 137.0;
                    float g0 = Hash12(grainCoord + timeSeed);
                    float g1 = Hash12(grainCoord + timeSeed + 19.37);
                    float grain = (g0 + g1 - 1.0);

                    float outLuma = saturate(dot(col, half3(0.2126, 0.7152, 0.0722)));
                    float response = lerp(1.0, 1.0 - outLuma * outLuma, _GrainResponse);
                    half3 srgbCol = (half3)LinearToSRGB(max((float3)col, 0.0));
                    srgbCol = saturate(srgbCol + grain * (_GrainIntensity * response));
                    col = (half3)SRGBToLinear(srgbCol);
                }

                if (_LetterboxAmount > 1e-4)
                {
                    float bar = saturate(_LetterboxAmount * 0.45);
                    float edge = min(uv.y, 1.0 - uv.y);
                    float aa = smoothstep(bar - texelSize.y * 1.5, bar, edge);
                    col *= aa;
                }

                return half4(max(col, half3(0, 0, 0)), 1.0);
            }
            ENDHLSL
        }
    }
}
