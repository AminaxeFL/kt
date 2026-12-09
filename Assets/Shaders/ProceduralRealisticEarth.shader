Shader "Procedural/RealisticEarth"
{
    Properties
    {
        _ContinentScale ("Continent Scale", Float) = 2.4
        _SeaLevel ("Sea Level", Float) = 0.48
        _MountainScale ("Mountain Ridge Scale", Float) = 9.0
        _TerrainBump ("Mountain Bump Strength", Float) = 0.08
        _RotationOffset ("Longitude Offset", Float) = 0.0

        _DeepOceanColor ("Deep Ocean Color", Color) = (0.012, 0.045, 0.14, 1)
        _ShallowWaterColor ("Shallow Coast Color", Color) = (0.03, 0.22, 0.34, 1)
        _BeachColor ("Coast Sand Color", Color) = (0.58, 0.52, 0.38, 1)
        _ForestColor ("Forest / Grass Color", Color) = (0.07, 0.19, 0.06, 1)
        _DesertColor ("Desert / Arid Color", Color) = (0.52, 0.40, 0.24, 1)
        _MountainColor ("Mountain Rock Color", Color) = (0.24, 0.22, 0.20, 1)
        _SnowColor ("Snow and Ice Color", Color) = (0.88, 0.92, 0.96, 1)

        _OceanSmoothness ("Ocean Smoothness", Float) = 0.88
        _LandSmoothness ("Land Smoothness", Float) = 0.15
        _IceSmoothness ("Ice Smoothness", Float) = 0.45

        _CloudCoverage ("Cloud Coverage", Float) = 0.52
        _CloudScale ("Cloud Scale", Float) = 3.8
        _CloudSpeed ("Cloud Drift Speed", Float) = 0.015
        _CloudShadowStrength ("Cloud Ground Shadow", Float) = 0.65
        _CloudColor ("Cloud Color", Color) = (0.96, 0.97, 0.99, 1)

        _AtmoColor ("Atmosphere Day Color", Color) = (0.18, 0.52, 1.0, 1)
        _SunsetColor ("Terminator Sunset Color", Color) = (1.0, 0.36, 0.08, 1)
        _AtmoIntensity ("Atmosphere Intensity", Float) = 1.65
        _AtmoPower ("Atmosphere Fresnel Power", Float) = 4.2

        _CityLightColor ("City Lights Color", Color) = (1.0, 0.68, 0.28, 1)
        _CityLightIntensity ("City Lights Intensity", Float) = 2.4
        _CityDensity ("City Density", Float) = 0.45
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
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ContinentScale;
                float _SeaLevel;
                float _MountainScale;
                float _TerrainBump;
                float _RotationOffset;
                half4 _DeepOceanColor;
                half4 _ShallowWaterColor;
                half4 _BeachColor;
                half4 _ForestColor;
                half4 _DesertColor;
                half4 _MountainColor;
                half4 _SnowColor;
                float _OceanSmoothness;
                float _LandSmoothness;
                float _IceSmoothness;
                float _CloudCoverage;
                float _CloudScale;
                float _CloudSpeed;
                float _CloudShadowStrength;
                half4 _CloudColor;
                half4 _AtmoColor;
                half4 _SunsetColor;
                float _AtmoIntensity;
                float _AtmoPower;
                half4 _CityLightColor;
                float _CityLightIntensity;
                float _CityDensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 sphereDirOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3D(float3 p)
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

            float Fbm3D(float3 p, int octaves)
            {
                float value = 0.0;
                float amp = 0.5;
                float freq = 1.0;
                for (int i = 0; i < octaves; i++)
                {
                    value += amp * ValueNoise3D(p * freq);
                    freq *= 2.05;
                    amp *= 0.5;
                }
                return value;
            }

            float RidgedFbm3D(float3 p, int octaves)
            {
                float value = 0.0;
                float amp = 0.5;
                float freq = 1.0;
                for (int i = 0; i < octaves; i++)
                {
                    float n = 1.0 - abs(ValueNoise3D(p * freq) * 2.0 - 1.0);
                    value += amp * n * n;
                    freq *= 2.1;
                    amp *= 0.5;
                }
                return value;
            }

            float3 RotateY(float3 v, float angle)
            {
                float s = sin(angle);
                float c = cos(angle);
                return float3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
            }

            float SampleClouds(float3 dirOS, float timeOffset)
            {
                float3 p = RotateY(dirOS, timeOffset) * _CloudScale;
                float3 warp = float3(
                    Fbm3D(p + 1.7, 3),
                    Fbm3D(p + 5.2, 3),
                    Fbm3D(p + 9.4, 3)
                );
                float swirl = Fbm3D(p + warp * 1.15, 5);
                float threshold = 1.0 - _CloudCoverage;
                return smoothstep(threshold - 0.15, threshold + 0.25, swirl);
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
                output.sphereDirOS = normalize(input.positionOS.xyz);
                output.normalWS = normInputs.normalWS;
                output.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 sphereNormalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 dirOS = RotateY(normalize(input.sphereDirOS), _RotationOffset);

                float3 contCoord = dirOS * _ContinentScale;
                float3 warp = float3(
                    Fbm3D(contCoord + 3.1, 3),
                    Fbm3D(contCoord + 7.4, 3),
                    Fbm3D(contCoord + 11.8, 3)
                );
                float continentNoise = Fbm3D(contCoord + (warp - 0.5) * 0.9, 6);
                float detailNoise = Fbm3D(dirOS * (_ContinentScale * 5.0), 4);
                float elevation = continentNoise * 0.85 + detailNoise * 0.15;

                float landMask = smoothstep(_SeaLevel - 0.015, _SeaLevel + 0.015, elevation);
                float landHeight = saturate((elevation - _SeaLevel) / max(1.0 - _SeaLevel, 1e-4));

                float ridges = RidgedFbm3D(dirOS * _MountainScale, 5);
                float mountainHeight = landHeight * (0.45 + ridges * 0.9);

                float absLat = abs(dirOS.y);
                float moisture = Fbm3D(dirOS * 3.5 + 19.3, 4);
                float subtropicBelt = exp(-pow((absLat - 0.28) / 0.18, 2.0));
                float aridity = saturate(subtropicBelt * 0.8 + (1.0 - moisture) * 0.55 - landHeight * 0.4);

                float iceMask = smoothstep(0.76, 0.88, absLat + (detailNoise - 0.5) * 0.14);
                float snowPeaks = smoothstep(0.58, 0.78, mountainHeight);
                float totalIce = saturate(max(iceMask, snowPeaks * landMask));

                float shelfMask = smoothstep(_SeaLevel - 0.14, _SeaLevel, elevation);
                half3 oceanCol = lerp(_DeepOceanColor.rgb, _ShallowWaterColor.rgb, shelfMask);

                float beachMask = (1.0 - smoothstep(0.0, 0.04, landHeight)) * landMask;
                half3 landCol = lerp(_ForestColor.rgb, _DesertColor.rgb, smoothstep(0.35, 0.72, aridity));
                landCol = lerp(landCol, _BeachColor.rgb, beachMask);
                landCol = lerp(landCol, _MountainColor.rgb, smoothstep(0.32, 0.62, mountainHeight));

                half3 surfaceCol = lerp(oceanCol, landCol, landMask);
                surfaceCol = lerp(surfaceCol, _SnowColor.rgb, totalIce);

                float reliefHeight = (landHeight * 0.5 + ridges * 0.5) * landMask * (1.0 - iceMask * 0.6);
                float3 terrainNormalWS = PerturbNormalFromHeight(input.positionWS, sphereNormalWS, reliefHeight * _TerrainBump);

                float smoothness = lerp(_OceanSmoothness, _LandSmoothness, landMask);
                smoothness = lerp(smoothness, _IceSmoothness, totalIce);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float ndlSphere = dot(sphereNormalWS, mainLight.direction);
                float dayFactor = smoothstep(-0.08, 0.18, ndlSphere);
                float nightFactor = smoothstep(0.06, -0.18, ndlSphere);
                float terminator = exp(-pow((ndlSphere - 0.02) / 0.14, 2.0));

                float cloudDrift = _Time.y * _CloudSpeed;
                float clouds = SampleClouds(dirOS, cloudDrift);

                float3 lightDirOS = normalize(TransformWorldToObjectDir(mainLight.direction));
                float cloudShadowSample = SampleClouds(normalize(dirOS + lightDirOS * 0.018), cloudDrift);
                float cloudShadow = 1.0 - cloudShadowSample * _CloudShadowStrength * dayFactor;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = terrainNormalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogCoord;
                inputData.bakedGI = SampleSH(terrainNormalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = surfaceCol * cloudShadow;
                surfaceData.metallic = 0.0;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1.0;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0;

                half3 groundLit = UniversalFragmentPBR(inputData, surfaceData).rgb;

                groundLit += _SunsetColor.rgb * (terminator * 0.12 * mainLight.color);

                float cityRegion = Fbm3D(dirOS * 8.5 + 41.2, 3);
                float cityClusters = pow(ValueNoise3D(dirOS * 45.0 + 17.5), 3.0);
                float cityMask = smoothstep(1.0 - _CityDensity, 1.0, cityRegion) * cityClusters;
                cityMask *= landMask * (1.0 - totalIce) * (1.0 - smoothstep(0.3, 0.55, mountainHeight));
                half3 cityEmission = _CityLightColor.rgb * (cityMask * nightFactor * _CityLightIntensity * (1.0 - clouds * 0.75));

                float cloudLit = saturate(ndlSphere * 0.9 + 0.12) * mainLight.shadowAttenuation;
                half3 cloudTint = lerp(half3(1, 1, 1), _SunsetColor.rgb * 1.2, terminator * 0.55);
                half3 finalClouds = _CloudColor.rgb * mainLight.color * cloudTint * cloudLit;

                half3 earthComposite = lerp(groundLit + cityEmission, finalClouds, clouds * 0.92);

                float fresnel = pow(1.0 - saturate(dot(sphereNormalWS, viewDirWS)), _AtmoPower);
                float atmoSunMask = smoothstep(-0.28, 0.42, ndlSphere);
                half3 atmoCol = lerp(_AtmoColor.rgb, _SunsetColor.rgb, terminator * 0.65);
                earthComposite += atmoCol * (fresnel * atmoSunMask * _AtmoIntensity * mainLight.color);

                earthComposite = MixFog(earthComposite, input.fogCoord);
                return half4(earthComposite, 1.0);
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
