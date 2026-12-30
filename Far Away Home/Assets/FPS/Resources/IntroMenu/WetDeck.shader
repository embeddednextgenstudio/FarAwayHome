Shader "FarAwayHome/WetDeck"
{
    Properties { _Reflection("Mirror",2D)="black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Reflection);
            SAMPLER(sampler_Reflection);
            float4 _Pools[4];
            float _Spread;
            struct Varyings
            {
                float4 position:SV_POSITION;
                float4 screen:TEXCOORD0;
                float3 world:TEXCOORD1;
            };
            Varyings Vert(float3 position:POSITION)
            {
                Varyings v;
                v.position=TransformObjectToHClip(position);
                v.screen=ComputeScreenPos(v.position);
                v.world=TransformObjectToWorld(position);
                return v;
            }
            half4 Frag(Varyings v):SV_Target
            {
                float2 p=v.world.xz;
                float2 uv=v.screen.xy/v.screen.w;
                uv.y=1-uv.y;
                float rough=sin(p.x*17+p.y*5)*cos(p.y*11-p.x*9);
                float wet=0, ripple=0;
                for(int i=0;i<4;i++)
                {
                    float4 pool=_Pools[i];
                    float2 delta=p-pool.xy;
                    float d=length(delta*float2(.85,.62));
                    float edge=pool.z*(1.45+_Spread*.9)-d+.12*rough+.11*sin(p.y*4+p.x*8);
                    wet=max(wet,smoothstep(.02,.19,edge));
                    ripple+=sin(28*d-pool.w*9)*saturate(1-d/2.5)*pool.z;
                }
                float2 distortion=float2(rough*.002+ripple*.0015,sin(p.x*14+p.y*18+_Time.y*4)*.003+ripple*.002);
                float3 color=SAMPLE_TEXTURE2D(_Reflection,sampler_Reflection,uv+distortion).rgb;
                float grazing=1-saturate(normalize(_WorldSpaceCameraPos-v.world).y);
                return half4(color*(.55+.45*grazing)+float3(.008,.04,.034),wet*(.33+.36*grazing));
            }
            ENDHLSL
        }
    }
}
