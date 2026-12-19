Shader "FarAwayHome/Prison/Pressure Glass"
{
    Properties
    {
        [MainColor] _BaseColor("Glass tint", Color) = (0.22, 0.52, 0.64, 0.18)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normalWS), normalize(GetWorldSpaceViewDir(input.positionWS))));
                half edgeReflection = pow(1 - facing, 3);
                half3 tint = lerp(_BaseColor.rgb, half3(0.52, 0.76, 0.84), edgeReflection);
                return half4(tint, saturate(_BaseColor.a + edgeReflection * 0.23));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
