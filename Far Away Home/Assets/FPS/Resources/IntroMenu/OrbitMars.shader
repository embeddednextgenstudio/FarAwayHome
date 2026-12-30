Shader "FarAwayHome/OrbitMars"
{
    Properties { _BaseMap("Mars atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL)
            {
                Varyings v;
                v.position=TransformObjectToHClip(position);
                v.local=position;
                v.normal=TransformObjectToWorldNormal(normal);
                v.world=TransformObjectToWorld(position);
                return v;
            }
            float2 Atlas(float3 p)
            {
                float3 a=abs(p);
                float2 tile, uv;
                if(a.y>=max(a.x,a.z))
                {
                    tile=p.y>0 ? float2(0,2) : float2(2,0);
                    uv=float2(-p.z,-p.x)/a.y;
                }
                else if(a.x>a.z)
                {
                    tile=p.x>0 ? float2(1,1) : float2(3,1);
                    uv=float2(p.x>0?p.z:-p.z,p.y)/a.x;
                }
                else
                {
                    tile=p.z>0 ? float2(2,1) : float2(0,1);
                    uv=float2(p.z>0?-p.x:p.x,p.y)/a.z;
                }
                return (tile+.5+uv*.485)/float2(4,3);
            }
            half4 Frag(Varyings v) : SV_Target
            {
                float3 n=normalize(v.normal);
                float3 view=normalize(_WorldSpaceCameraPos-v.world);
                float sun=dot(n,normalize(float3(-.72,.44,-.54)));
                float3 sand=SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,Atlas(v.local),1).rgb;
                float rim=pow(1-saturate(dot(view,n)),3);
                return half4(sand*(.08+1.23*saturate(sun))+rim*float3(.45,.28,.18)*saturate(sun+.28),1);
            }
            ENDHLSL
        }
    }
}
