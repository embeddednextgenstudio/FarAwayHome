Shader "FarAwayHome/Earth/Daylight"
{
    Properties
    {
        _EarthDaylight("Daylight", Range(0, 1)) = 1
        _EarthOvercast("Overcast", Range(0, 1)) = 0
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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _EarthDaylight;
                float _EarthOvercast;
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

            float Hash(float2 p)
            {
                p = frac(p * float2(.1031, .11369));
                p += dot(p, p.yx + 19.19);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 blend = frac(p);
                blend = blend * blend * (3.0 - 2.0 * blend);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), blend.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), blend.x), blend.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                float altitude = saturate(ray.y);
                half3 horizon = half3(.61, .78, .92);
                half3 zenith = half3(.055, .27, .61);
                half3 sky = lerp(horizon, zenith, smoothstep(0.0, .85, altitude));

                float2 cloudUV = ray.xz / max(.11, ray.y + .17) * 2.3 + float2(9.7, 17.4) + _Time.y * float2(.012, .007);
                float layers = .58 * Noise(cloudUV) +
                    .26 * Noise(cloudUV * 2.07 + 13.0) + .11 * Noise(cloudUV * 4.12) +
                    .05 * Noise(cloudUV * 8.19);
                float cloud = smoothstep(.49, .69, layers) * smoothstep(.015, .18, altitude);
                half3 white = lerp(half3(.78, .87, .96), half3(1.05, 1.05, 1.04), smoothstep(.53, .78, layers));
                sky = lerp(sky, white, cloud * .92);

                float sun = saturate(dot(ray, normalize(_EarthSunDirection.xyz)));
                sky += half3(1.0, .88, .66) * (.22 * pow(sun, 16.0) + 2.0 * smoothstep(.9992, .9996, sun));
                sky = lerp(sky, half3(.28, .34, .42) * (.8 + cloud * .2), _EarthOvercast * .78);
                half3 night = lerp(half3(.055, .074, .12), half3(.008, .015, .048), altitude);
                return half4(lerp(night, sky, _EarthDaylight), 1);
            }
            ENDHLSL
        }
    }
}
