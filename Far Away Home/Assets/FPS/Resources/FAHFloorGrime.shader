Shader "FarAwayHome/Environment/Floor Grime"
{
    Properties
    {
        _Amount("Macro variation and grime", Range(0,1)) = .45
        _MacroScale("Macro world scale", Float) = .21
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend DstColor Zero
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Amount;
                float _MacroScale;
            CBUFFER_END
            struct A { float3 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; };
            V Vert(A v)
            {
                V o;
                o.positionWS=TransformObjectToWorld(v.positionOS);
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.positionCS=TransformWorldToHClip(o.positionWS+o.normalWS*.003);
                return o;
            }
            float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float Noise(float2 p)
            {
                float2 i=floor(p),f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                clip(i.normalWS.y-.75);
                float2 p=i.positionWS.xz;
                float macro=Noise(p*_MacroScale+float2(9.2,5.7));
                float patches=smoothstep(.57,.84,Noise(p*.63+macro*2)*.7+Noise(p*2.7)*.3);
                float grit=Noise(p*22);
                half stain=(macro*.25+patches*.6+grit*.08)*_Amount;
                return half4(1-stain,1-stain*.94,1-stain*.86,1);
            }
            ENDHLSL
        }
    }
}
