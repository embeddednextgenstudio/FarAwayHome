Shader "FarAwayHome/TitleAtmosphere"
{
    Properties { _Color("Tint",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Color;
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(float3 position:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings v;
                v.position=TransformObjectToHClip(position);
                v.uv=uv*2-1;
                return v;
            }
            half4 Frag(Varyings v):SV_Target
            {
                float2 p=v.uv;
                float radius=dot(p,p);
                float noise=sin(p.x*11+p.y*7)*sin(p.y*12-p.x*6);
                float edge=saturate(1-radius+.12*noise);
                float opacity=_Color.g>.1 ? edge*edge : smoothstep(.1,.32,edge);
                return half4(_Color.rgb*(.82+.18*noise),_Color.a*opacity);
            }
            ENDHLSL
        }
    }
}
