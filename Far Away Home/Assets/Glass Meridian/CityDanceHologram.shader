Shader "Far Away Home/City Hologram"
{
    Properties
    {
        _BaseMap("Source Alpha",2D)="white"{}
        _Tint("Projection Color",Color)=(0.15,0.85,1,0.55)
        _ZoneRadius("Zone Radius",Float)=0.28
        _ZoneIntensity("Zone Intensity",Float)=1.8
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Tint;
            float _ZoneRadius;
            float _ZoneIntensity;
            CBUFFER_END

            // Updated from C# each frame (outside UnityPerMaterial so SRP Batcher stays happy)
            float4 _ZonePositions[6]; // xyz = world pos, w = strength
            float4 _ZoneColors[6];    // rgb = zone color

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                half3 normalWS:TEXCOORD1;
                float2 uv:TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half3 ComputeDiscoZones(float3 worldPos)
            {
                half3 glow = 0;
                float r = max(_ZoneRadius, 0.001);

                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float dist = distance(worldPos, _ZonePositions[i].xyz);
                    float mask = 1.0 - smoothstep(0.0, r, dist);
                    glow += (half3)_ZoneColors[i].rgb * (half)(mask * _ZonePositions[i].w);
                }

                return glow * (half)_ZoneIntensity;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;
                clip(alpha - 0.08);

                half3 normalWS = normalize(i.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half rim = pow(1 - saturate(abs(dot(normalWS, viewDirWS))), 2);
                half stripe = step(0.3, frac(i.positionWS.y * 38 - _Time.y * 0.45));
                half strength = (0.17 + rim * 0.65) * lerp(0.55, 1, stripe);

                half3 baseRGB = _Tint.rgb * (0.7 + rim);
                half3 discoRGB = ComputeDiscoZones(i.positionWS) * (0.4 + 0.6 * rim) * alpha;
                half3 finalRGB = baseRGB + discoRGB;

                return half4(finalRGB, strength * _Tint.a * alpha);
            }
            ENDHLSL
        }
    }
}