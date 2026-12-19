Shader "FarAwayHome/Earth/Daylight"
{
    Properties
    {
        _EarthDaylight("Daylight", Range(0, 1)) = 1
        _EarthOvercast("Overcast", Range(0, 1)) = 0
        _EarthSnow("Snow clouds", Range(0,1)) = 0
        _EarthLightning("Lightning", Range(0,1)) = 0
        _EarthSunDirection("Sun direction", Vector) = (-.56, .64, .48, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Background" "Queue"="Background" }
        Pass
        {
            Cull Front
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FAHLivingSkyCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _EarthDaylight;
                float _EarthOvercast;
                float _EarthSnow, _EarthLightning;
                float4 _EarthSunDirection;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.ray = normalize(input.positionOS);
                output.positionCS = TransformWorldToHClip(GetCameraPositionWS() + output.ray * 80.0);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float twilight = saturate(1 - abs(normalize(_EarthSunDirection.xyz).y) * 4.0);
                return half4(FAHLivingSky(input.ray,_EarthSunDirection.xyz,_EarthDaylight,twilight,
                    _EarthOvercast,0,_EarthSnow,_EarthLightning,1),1);
            }
            ENDHLSL
        }
    }
}
