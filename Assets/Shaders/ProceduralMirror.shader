Shader "Procedural/Mirror"
{
    Properties
    {
        _MirrorTint ("Mirror Tint (F0)", Color) = (0.93, 0.95, 0.96, 1)
        _MirrorSmoothness ("Mirror Smoothness", Float) = 0.99
        _Metallic ("Metallic", Float) = 1.0

        _SmudgeStrength ("Smudge Strength", Float) = 0.04
        _SmudgeScale ("Smudge Scale", Float) = 2.0
        _ScratchStrength ("Micro Scratch Strength", Float) = 0.03
        _ScratchScale ("Micro Scratch Scale", Float) = 10.0
        _NormalDistortion ("Glass Ripple / Micro Bump", Float) = 0.002
        _BumpScale ("Glass Ripple Scale", Float) = 12.0

        _EdgeTarnishColor ("Edge Tarnish Color", Color) = (0.25, 0.27, 0.26, 1)
        _EdgeTarnishStrength ("Edge Tarnish Strength", Float) = 0.08
        _EdgeTarnishWidth ("Edge Tarnish Width", Float) = 1.2

        _FlareIntensity ("Flare Intensity", Float) = 1.5
        _FlareColor ("Flare Color", Color) = (1, 0.96, 0.9, 1)
        _FlareTightness ("Flare Tightness", Float) = 128.0
        _FlareAnisotropy ("Anamorphic Stretch", Float) = 0.65
        _FlareStreakWidth ("Flare Streak Sharpness", Float) = 16.0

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
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ PROBE_VOLUMES_L1 PROBE_VOLUMES_L2
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _MirrorTint;
                float _MirrorSmoothness;
                float _Metallic;
                float _SmudgeStrength;
                float _SmudgeScale;
                float _ScratchStrength;
                float _ScratchScale;
                float _NormalDistortion;
                float _BumpScale;
                half4 _EdgeTarnishColor;
                float _EdgeTarnishStrength;
                float _EdgeTarnishWidth;
                float _FlareIntensity;
                half4 _FlareColor;
                float _FlareTightness;
                float _FlareAnisotropy;
                float _FlareStreakWidth;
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
                float3 normalWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm2D(float2 p, int octaves)
            {
                float value = 0.0;
                float amp = 0.5;
                float freq = 1.0;
                for (int i = 0; i < octaves; i++)
                {
                    value += amp * ValueNoise2D(p * freq);
                    freq *= 2.0;
                    amp *= 0.5;
                }
                return value;
            }

            float3 GetTriplanarWeights(float3 normalOS, float blend)
            {
                float sharpness = lerp(16.0, 1.0, saturate(blend));
                float3 w = pow(abs(normalOS), sharpness);
                return w / max(w.x + w.y + w.z, 1e-5);
            }

            float TriplanarFbm(float3 posOS, float3 weights, float scale, int octaves)
            {
                float fx = Fbm2D(posOS.zy * scale, octaves);
                float fy = Fbm2D(posOS.xz * scale, octaves);
                float fz = Fbm2D(posOS.xy * scale, octaves);
                return fx * weights.x + fy * weights.y + fz * weights.z;
            }

            float Scratches2D(float2 uv)
            {
                float2 p1 = uv * float2(1.0, 10.0);
                float2 p2 = float2(uv.x * 0.7 - uv.y * 0.7, uv.x * 0.7 + uv.y * 0.7) * float2(10.0, 1.2);
                float warp = Fbm2D(uv * 1.5, 2);
                float s1 = smoothstep(0.72, 0.80, ValueNoise2D(p1 + warp));
                float s2 = smoothstep(0.74, 0.82, ValueNoise2D(p2 + 11.3));
                return saturate(max(s1, s2));
            }

            float TriplanarScratches(float3 posOS, float3 weights, float scale)
            {
                float sx = Scratches2D(posOS.zy * scale);
                float sy = Scratches2D(posOS.xz * scale);
                float sz = Scratches2D(posOS.xy * scale);
                return sx * weights.x + sy * weights.y + sz * weights.z;
            }

            float3 PerturbNormalFromHeight(float3 posWS, float3 normalWS, float height)
            {
                float3 dPosX = ddx(posWS);
                float3 dPosY = ddy(posWS);
                float dHx = ddx(height);
                float dHy = ddy(height);

                float3 r1 = cross(dPosY, normalWS);
                float3 r2 = cross(normalWS, dPosX);
                float det = dot(dPosX, r1);
                float3 surfGrad = sign(det) * (dHx * r1 + dHy * r2);
                float absDet = max(abs(det), 1e-6);
                return normalize(absDet * normalWS - surfGrad);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = normInputs.normalWS;
                output.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                OUTPUT_LIGHTMAP_UV(input.uvLM, unity_LightmapST, output.lightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 posOS = input.positionOS;
                float3 faceNormalOS = normalize(cross(ddy(posOS), ddx(posOS)));
                float3 triWeights = GetTriplanarWeights(faceNormalOS, _TriplanarBlend);

                float smudge = TriplanarFbm(posOS, triWeights, _SmudgeScale, 4);
                float scratches = TriplanarScratches(posOS, triWeights, _ScratchScale);
                float ripple = TriplanarFbm(posOS + 3.7, triWeights, _BumpScale, 3);

                float3 dN = fwidth(faceNormalOS);
                float dP = max(length(fwidth(posOS)), 1e-4);
                float edgeFactor = saturate(length(dN) / (dP * 18.0) * _EdgeTarnishWidth);
                float tarnishMask = saturate(edgeFactor * (0.4 + smudge * 0.8)) * _EdgeTarnishStrength;

                half3 albedo = lerp(_MirrorTint.rgb, _EdgeTarnishColor.rgb, tarnishMask);
                float metallic = lerp(_Metallic, _Metallic * 0.4, tarnishMask);
                float smoothness = saturate(_MirrorSmoothness - smudge * _SmudgeStrength - scratches * _ScratchStrength - tarnishMask * 0.5);

                float height = ripple * _NormalDistortion - scratches * (_ScratchStrength * 0.02);
                float3 bumpedNormalWS = PerturbNormalFromHeight(input.positionWS, normalWS, height);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = bumpedNormalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogCoord;
                inputData.bakedGI = SAMPLE_GI(input.lightmapUV, input.vertexSH, bumpedNormalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = metallic;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1.0 - tarnishMask * 0.35;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);

                Light mainLight = GetMainLight(inputData.shadowCoord);
                float3 halfVec = normalize(mainLight.direction + inputData.viewDirectionWS);
                float ndh = saturate(dot(bumpedNormalWS, halfVec));
                float coreFlare = pow(ndh, _FlareTightness);

                float3 camRight = normalize(cross(float3(0, 1, 0), inputData.viewDirectionWS));
                float3 camUp = normalize(cross(inputData.viewDirectionWS, camRight));
                float hAlign = abs(dot(halfVec - bumpedNormalWS * dot(bumpedNormalWS, halfVec), camRight));
                float vAlign = abs(dot(halfVec - bumpedNormalWS * dot(bumpedNormalWS, halfVec), camUp));
                float streak = exp(-vAlign * _FlareStreakWidth) * exp(-hAlign * lerp(_FlareStreakWidth, 1.5, _FlareAnisotropy));

                float flareMask = lerp(coreFlare, max(coreFlare, streak * 0.65), _FlareAnisotropy);
                float flareMaskClean = flareMask * (1.0 - tarnishMask) * smoothstep(0.5, 1.0, smoothness);
                color.rgb += _FlareColor.rgb * mainLight.color * (flareMaskClean * _FlareIntensity * mainLight.shadowAttenuation);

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
    }
}
