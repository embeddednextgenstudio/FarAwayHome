Shader "FarAwayHome/ShotWake"
{
    Properties { _Color("Light", Color) = (1,.6,.2,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Color;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings v;
                v.position=TransformObjectToHClip(position);
                v.uv=uv;
                return v;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                float2 p=v.uv*2-1;
                float edge=saturate(1-dot(p,p));
                float core=exp(-dot(p,p)*9);
                return half4((_Color.rgb*edge*edge*.65+core)*_Color.a,0);
            }
            ENDHLSL
        }
    }
}
