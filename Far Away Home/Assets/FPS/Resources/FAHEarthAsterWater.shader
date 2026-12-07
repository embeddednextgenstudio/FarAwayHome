Shader "FarAwayHome/Earth/Aster Water"
{
    Properties { _BaseColor("Water color", Color) = (.025,.23,.28,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float t = _Time.y;
                float a = dot(p, float2(.76,.44)) - t * 1.8;
                float b = dot(p, float2(-1.35,.61)) - t * 1.1 + .6 * sin(a * .38);
                float c = dot(p, float2(.42,-2.14)) + t * 1.2;
                float3 n = normalize(float3(.12*cos(a)-.09*cos(b),1,.07*cos(a)+.11*cos(c)));
                float3 v = normalize(GetCameraPositionWS() - input.positionWS);
                float reflection = pow(1-saturate(abs(dot(n,v))), 4);
                float shine = pow(saturate(dot(reflect(-v,n),normalize(float3(-.5,.7,.5)))), 70);
                half3 col = lerp(_BaseColor.rgb, half3(.30,.49,.59), reflection * .78);
                col += .035 * (sin(a)+sin(b)*.6) + shine * .4;
                return half4(col, lerp(.5,.91,reflection));
            }
            ENDHLSL
        }
    }
}
