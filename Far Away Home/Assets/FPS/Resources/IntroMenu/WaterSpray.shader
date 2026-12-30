Shader "FarAwayHome/WaterSpray"
{
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings
            {
                float4 position:SV_POSITION;
                float2 uv:TEXCOORD0;
                float4 tint:COLOR;
                float3 world:TEXCOORD1;
            };
            Varyings Vert(float3 position:POSITION,float2 uv:TEXCOORD0,float4 tint:COLOR)
            {
                Varyings v;
                v.position=TransformObjectToHClip(position);
                v.world=TransformObjectToWorld(position);
                v.uv=uv;
                v.tint=tint;
                return v;
            }
            half4 Frag(Varyings v):SV_Target
            {
                float edge=abs(v.uv.x*2-1);
                float glint=pow(saturate(.5+.5*cos(v.world.z*17+v.world.y*21-_Time.y*12)),5);
                float3 lit=v.tint.rgb*(.5+.54*glint)+float3(.32,.68,.78)*pow(1-edge,4);
                return half4(lit,v.tint.a*saturate(1-edge*edge)*smoothstep(0,.35,v.uv.y)*(1-smoothstep(.76,1,v.uv.y)));
            }
            ENDHLSL
        }
    }
}
