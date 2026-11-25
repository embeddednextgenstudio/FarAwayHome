Shader "Far Away Home/Vesper Star Map"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Flat ("Unlit", Float) = 0
        _Bands ("Bands", Float) = 0
        _MapBlend ("Use texture", Float) = 0
        _PlanetMap ("Planet texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_PlanetMap);
            SAMPLER(sampler_PlanetMap);
            float4 _Tint;
            float _Flat, _Bands, _MapBlend;
            struct Inputs { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float2 uv : TEXCOORD1; float3 view : TEXCOORD2; };

            Pixel Vert(Inputs input)
            {
                Pixel output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.normal = TransformObjectToWorldDir(input.normal, false);
                output.view = mul((float3x3)UNITY_MATRIX_V, output.normal);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Pixel input) : SV_Target
            {
                if (_Flat > .5) return _Tint;
                float3 normal = normalize(input.normal);
                float shade = .28 + .72 * saturate(dot(normal, normalize(float3(-.57,.75,-.50))));
                float continent = sin(input.uv.x*73 + sin(input.uv.y*29)*2.5) * cos(input.uv.y*56-input.uv.x*12);
                float clouds = sin(input.uv.y*109 + sin(input.uv.x*16)*.7);
                float relief = lerp(.90 + .10*continent, .77 + .23*clouds, _Bands);
                float rim = pow(1-saturate(abs(normalize(input.view).z)), 3.5);
                half3 terrain = SAMPLE_TEXTURE2D(_PlanetMap,sampler_PlanetMap,input.uv).rgb;
                half3 color = lerp(_Tint.rgb*relief, terrain, _MapBlend);
                return half4(color*shade + rim*float3(.045,.13,.19), 1);
            }
            ENDHLSL
        }
    }
}
