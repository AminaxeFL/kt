Shader "Hidden/RTXCyclesProxy"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.7, 0.7, 0.7, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _Metallic ("Metallic", Float) = 0.0
        _Smoothness ("Smoothness", Float) = 0.5
        _MetallicGlossMap ("Metallic Gloss Map", 2D) = "white" {}
        _UseMetallicMap ("Use Metallic Map", Float) = 0.0
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }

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

            Texture2D<float4> _BaseMap;
            SamplerState sampler_BaseMap;
            Texture2D<float4> _MetallicGlossMap;
            SamplerState sampler_MetallicGlossMap;

            cbuffer UnityPerMaterial
            {
                float4 _BaseColor;
                float4 _BaseMap_ST;
                float  _Metallic;
                float  _Smoothness;
                float  _UseMetallicMap;
                float4 _EmissionColor;
            }

            [shader("closesthit")]
            void ClosestHitMain(inout RayPayload payload, AttributeData attribs : SV_IntersectionAttributes)
            {
                uint3 tri = UnityRayTracingFetchTriangleIndices(PrimitiveIndex());

                float3 p0 = UnityRayTracingFetchVertexAttribute3(tri.x, kVertexAttributePosition);
                float3 p1 = UnityRayTracingFetchVertexAttribute3(tri.y, kVertexAttributePosition);
                float3 p2 = UnityRayTracingFetchVertexAttribute3(tri.z, kVertexAttributePosition);

                float3 n0 = UnityRayTracingFetchVertexAttribute3(tri.x, kVertexAttributeNormal);
                float3 n1 = UnityRayTracingFetchVertexAttribute3(tri.y, kVertexAttributeNormal);
                float3 n2 = UnityRayTracingFetchVertexAttribute3(tri.z, kVertexAttributeNormal);

                float2 uv0 = UnityRayTracingFetchVertexAttribute2(tri.x, kVertexAttributeTexCoord0);
                float2 uv1 = UnityRayTracingFetchVertexAttribute2(tri.y, kVertexAttributeTexCoord0);
                float2 uv2 = UnityRayTracingFetchVertexAttribute2(tri.z, kVertexAttributeTexCoord0);

                float3 bary = float3(1.0 - attribs.barycentrics.x - attribs.barycentrics.y,
                                     attribs.barycentrics.x,
                                     attribs.barycentrics.y);

                float3 normalOS = normalize(n0 * bary.x + n1 * bary.y + n2 * bary.z);
                float3 posOS = p0 * bary.x + p1 * bary.y + p2 * bary.z;
                bool isSecondary = payload.occluded;

                float3 geoOS = cross(p1 - p0, p2 - p0);
                float2 uv = uv0 * bary.x + uv1 * bary.y + uv2 * bary.z;
                uv = uv * _BaseMap_ST.xy + _BaseMap_ST.zw;

                float3x4 w2o = WorldToObject3x4();
                float3x4 o2w = ObjectToWorld3x4();
                float3 normalWS = normalize(mul(normalOS, (float3x3)w2o));
                float3 geoWS = (dot(geoOS, geoOS) > 1e-10) ? normalize(mul(geoOS, (float3x3)w2o)) : normalWS;
                if (dot(geoWS, -WorldRayDirection()) < 0.0)
                    geoWS = -geoWS;
                if (dot(normalWS, geoWS) < 0.0)
                    normalWS = -normalWS;

                float3 hitWS = WorldRayOrigin() + WorldRayDirection() * RayTCurrent();
                float3 smoothWS = hitWS;
                if (!isSecondary)
                {
                    float d0 = dot(posOS - p0, normalize(n0));
                    float d1 = dot(posOS - p1, normalize(n1));
                    float d2 = dot(posOS - p2, normalize(n2));
                    float smoothDisp = max(0.0, -(bary.x * d0 + bary.y * d1 + bary.z * d2));
                    float3 smoothOS = posOS + normalOS * smoothDisp;
                    smoothWS = mul(o2w, float4(smoothOS, 1.0));
                }

                float mip = isSecondary ? 3.0 : 0.0;
                float4 texColor = _BaseMap.SampleLevel(sampler_BaseMap, uv, mip);
                float met = _Metallic;
                float sm  = _Smoothness;
                if (_UseMetallicMap > 0.5)
                {
                    float4 mg = _MetallicGlossMap.SampleLevel(sampler_MetallicGlossMap, uv, mip);
                    met = mg.r;
                    sm  = mg.a * _Smoothness;
                }

                payload.hit = true;
                payload.hitT = RayTCurrent();
                payload.worldPos = hitWS;
                payload.smoothPos = smoothWS;
                payload.worldNormal = normalWS;
                payload.geoNormal = geoWS;
                payload.albedo = _BaseColor.rgb * texColor.rgb;
                payload.metallic = saturate(met);
                payload.roughness = clamp(1.0 - sm, 0.04, 1.0);
                payload.emission = _EmissionColor.rgb;
                payload.layer = (int)InstanceID();
            }
            ENDHLSL
        }
    }
}
