Shader "Hidden/RTXShadowsDebug"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "RTXShadowsDebugPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_RTXShadowMask);
            SAMPLER(sampler_RTXShadowMask);
            TEXTURE2D(_RTXPointShadowMask);
            SAMPLER(sampler_RTXPointShadowMask);
            TEXTURE2D(_RTXBounceMask);
            SAMPLER(sampler_RTXBounceMask);

            int _RTXDebugMode;
            int _RTXDebugPointCount;

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float4 mainMask = SAMPLE_TEXTURE2D(_RTXShadowMask, sampler_RTXShadowMask, uv);
                float4 ptMask = SAMPLE_TEXTURE2D(_RTXPointShadowMask, sampler_RTXPointShadowMask, uv);
                float3 bounce = SAMPLE_TEXTURE2D(_RTXBounceMask, sampler_RTXBounceMask, uv).rgb;

                float ptCombined = 1.0;
                if (_RTXDebugPointCount >= 1) ptCombined = min(ptCombined, ptMask.r);
                if (_RTXDebugPointCount >= 2) ptCombined = min(ptCombined, ptMask.g);
                if (_RTXDebugPointCount >= 3) ptCombined = min(ptCombined, ptMask.b);
                if (_RTXDebugPointCount >= 4) ptCombined = min(ptCombined, ptMask.a);

                if (_RTXDebugMode == 1)
                {
                    float s = mainMask.r * ptCombined;
                    return half4(s, s, s, 1.0);
                }
                else if (_RTXDebugMode == 2)
                {
                    return half4(mainMask.rrr, 1.0);
                }
                else if (_RTXDebugMode == 3)
                {
                    return half4(ptCombined, ptCombined, ptCombined, 1.0);
                }
                else if (_RTXDebugMode == 4)
                {
                    return half4(bounce, 1.0);
                }

                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
            }
            ENDHLSL
        }

        Pass
        {
            Name "RTXCyclesComposite"
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 FragComposite(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
            }
            ENDHLSL
        }
    }
}
