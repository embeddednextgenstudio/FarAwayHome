Shader "Far Away Home/Anime Mars Sky"
{
    Properties
    {
        _Daylight("Daylight", Range(0,1)) = 1
        _Twilight("Twilight", Range(0,1)) = .14
        _Dust("Storm dust", Range(0,1)) = 0
        _CloudCover("Cloud cover", Range(0,1)) = 0
        _Snow("Snow clouds", Range(0,1)) = 0
        _Lightning("Lightning", Range(0,1)) = 0
        _SunDirection("Sun direction", Vector) = (.48,.19,.85,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FAHLivingSkyCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _Daylight, _Twilight, _Dust, _CloudCover, _Snow, _Lightning;
            float4 _SunDirection;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION; float3 sky:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A a)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(a.positionOS.xyz);
                o.sky = a.positionOS.xyz;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                return half4(FAHLivingSky(i.sky,_SunDirection.xyz,_Daylight,_Twilight,_CloudCover,_Dust,_Snow,_Lightning,0),1);
            }
            ENDHLSL
        }
    }
}
