Shader "FarAwayHome/Surface wear"
{
    Properties { _Kind("Pattern",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Kind;
            CBUFFER_END
            struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0;};
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;o.p=TransformObjectToHClip(p);o.uv=uv;return o;
            }
            float hash(float2 p){return frac(sin(dot(p,float2(23.31,73.43)))*17311.37);}
            float noise(float2 p)
            {
                float2 f=smoothstep(0,1,frac(p)); p=floor(p);
                return lerp(lerp(hash(p),hash(p+float2(1,0)),f.x),lerp(hash(p+float2(0,1)),hash(p+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                float2 v=i.uv*2-1;
                float grain=noise(v*12)*.36+noise(v*31)*.17+noise(v*4)*.47;
                float radial=1-smoothstep(.35,1,length(v)+.47*(grain-.5));
                float edge=1-smoothstep(.84,1,max(abs(v.x),abs(v.y)));
                if(_Kind<.5)return half4(.12,.068,.035,radial*grain*.56);
                if(_Kind<1.5)return half4(.018,.014,.013,radial*(1-grain*.65));
                if(_Kind<2.5)return half4(.06,.046,.023,edge*smoothstep(.3,.86,noise(v*float2(22,1.7)))*i.uv.y*.75);
                return half4(1,.54,.07,edge*step(.5,frac(4*v.x+v.y))*smoothstep(.2,.48,grain)*.83);
            }
            ENDHLSL
        }
    }
}
