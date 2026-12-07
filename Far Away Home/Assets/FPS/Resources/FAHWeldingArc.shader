Shader "FarAwayHome/Effects/Welding Arc"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha One
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half distance = abs(input.uv.y * 2 - 1);
                half soft = pow(saturate(1 - distance), 3);
                half core = exp2(-distance * distance * 100);
                half pulse = .76 + .24 * sin(_Time.y * 95 - input.uv.x * 36);
                return half4(lerp(half3(.11,.68,1.05), half3(.85,1.10,1.2), core),
                    (soft * .3 + core * .44) * pulse);
            }
            ENDHLSL
        }
    }
}
