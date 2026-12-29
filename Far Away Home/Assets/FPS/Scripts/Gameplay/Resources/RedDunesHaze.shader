Shader "FarAwayHome/Red Dunes Haze"
{
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float time = _Time.y;
                float band = saturate(1.0 - abs(i.uv.y - 0.5) * 2.0);
                float wave = sin(screen.x*74.0 + time*2.7 + sin(screen.y*48.0-time*2.0))
                           + sin(screen.x*138.0 - time*1.6 + screen.y*75.0);
                half3 scene = SampleSceneColor(screen + float2(0, wave*0.0007*band));
                return half4(lerp(scene, half3(0.82,0.63,0.48), 0.055*band), band*0.65);
            }
            ENDHLSL
        }
    }
}
