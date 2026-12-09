Shader "Custom/RTXShadowReceiver"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.7, 0.7, 0.7, 1)
        _Ambient   ("Ambient", Float) = 0.05
        _BounceReceive ("Bounce Receive", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_RTXShadowMask);
            SAMPLER(sampler_RTXShadowMask);
            TEXTURE2D(_RTXPointShadowMask);
            SAMPLER(sampler_RTXPointShadowMask);
            TEXTURE2D(_RTXBounceMask);
            SAMPLER(sampler_RTXBounceMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half  _Ambient;
                half  _BounceReceive;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float2 rtxShadows = SAMPLE_TEXTURE2D(_RTXShadowMask, sampler_RTXShadowMask, screenUV).rg;
                float4 pointShadows = SAMPLE_TEXTURE2D(_RTXPointShadowMask, sampler_RTXPointShadowMask, screenUV);
                half3 bounceLight = SAMPLE_TEXTURE2D(_RTXBounceMask, sampler_RTXBounceMask, screenUV).rgb;

                float3 N = normalize(IN.normalWS);
                half3 totalLight = _Ambient.xxx + bounceLight * _BounceReceive;

                Light mainLight = GetMainLight();
                half NdotL = saturate(dot(N, mainLight.direction));
                totalLight += mainLight.color * NdotL * rtxShadows.r;

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    #if USE_CLUSTER_LIGHT_LOOP
                        uint ptIdx = (lightIndex >= URP_FP_DIRECTIONAL_LIGHTS_COUNT) ? (lightIndex - URP_FP_DIRECTIONAL_LIGHTS_COUNT) : 0;
                    #else
                        uint ptIdx = lightIndex;
                    #endif
                    half pNdotL = saturate(dot(N, addLight.direction));
                    half pShadow = (ptIdx == 0) ? pointShadows.r :
                                   (ptIdx == 1) ? pointShadows.g :
                                   (ptIdx == 2) ? pointShadows.b :
                                   (ptIdx == 3) ? pointShadows.a : 1.0h;
                    totalLight += addLight.color * addLight.distanceAttenuation * pNdotL * pShadow;
                LIGHT_LOOP_END
                #endif

                return half4(_BaseColor.rgb * totalLight, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
