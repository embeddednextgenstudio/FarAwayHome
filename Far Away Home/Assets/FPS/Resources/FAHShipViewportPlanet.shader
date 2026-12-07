Shader "FarAwayHome/Ship/Viewport Planet"
{
    Properties
    {
        _BaseMap("Surface", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1, 0.85, 0.74, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = normalize(GetCameraPositionWS() - input.positionWS);
                half lit = smoothstep(-0.15, 0.45, dot(normal, normalize(float3(-0.55, 0.65, -0.5))));
                half rim = pow(1 - saturate(dot(normal, view)), 3.5) * lit;
                half3 terrain = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                return half4(terrain * lerp(0.035, 1.1, lit) + rim * half3(0.42, 0.22, 0.12), 1);
            }
            ENDHLSL
        }
    }
}
