Shader "FarAwayHome/Omitted Submesh"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ColorMask 0
            ZWrite Off
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vertex(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }

            half4 Fragment() : SV_Target
            {
                discard;
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
