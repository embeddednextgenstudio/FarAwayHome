Shader "Far Away Home/Europa Dive Surface"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1,1,1,1)
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        _EmissionMap ("Emission Map", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0,1)) = 0.25
        _CausticStrength ("Caustic Strength", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
                half4 _EmissionColor;
                half _Smoothness;
                half _CausticStrength;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            float4 _EuropaLampPosition[2];
            float4 _EuropaLampDirection[2];
            half _EuropaLampEnabled;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                half3 vertexLighting : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(position.positionCS.z);
                output.vertexLighting = VertexLighting(output.positionWS, output.normalWS);
                return output;
            }

            half3 Searchlight(float3 worldPosition, half3 normal, half3 albedo)
            {
                UNITY_BRANCH
                if (_EuropaLampEnabled < 0.5h) return half3(0, 0, 0);

                float brightness = 0.0;
                UNITY_UNROLL
                for (int i = 0; i < 2; i++)
                {
                    float3 offset = worldPosition - _EuropaLampPosition[i].xyz;
                    float distanceSquared = max(dot(offset, offset), 0.0025);
                    float3 ray = offset * rsqrt(distanceSquared);
                    float facing = dot(ray, _EuropaLampDirection[i].xyz);
                    float cone = smoothstep(0.82, 0.93, facing);
                    float core = smoothstep(0.93, 0.995, facing);
                    float reach = 1.0 - smoothstep(34.0, 64.0, sqrt(distanceSquared));
                    float incidence = saturate(dot(normal, -ray));
                    brightness += (0.7 * cone + 1.40 * core) * reach * incidence /
                        (1.0 + distanceSquared / 630.0);
                }
                return albedo * half3(0.66h, 0.88h, 1.0h) * brightness;
            }

            half3 WaterCaustics(float3 worldPosition, half3 normal, half3 color)
            {
                UNITY_BRANCH
                if (_CausticStrength <= 0.001h) return half3(0, 0, 0);

                float2 field = worldPosition.xz * 0.39;
                float time = _Time.y;
                float waveA = abs(sin(field.x + field.y * 0.63 + sin(field.y * 1.52 - time * 0.39)));
                float waveB = abs(sin(field.y - field.x * 0.69 + sin(field.x * 1.67 + time * 0.31)));
                float ridges = 1.0 - smoothstep(0.06, 0.31, min(waveA, waveB));
                float reach = smoothstep(-54.0, -13.0, worldPosition.y);
                return color * half3(.15h, .48h, .54h) * ridges * saturate(normal.y) * reach * _CausticStrength;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = NormalizeNormalPerPixel(input.normalWS);
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.bakedGI = SampleSH(lighting.normalWS);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.vertexLighting = input.vertexLighting;
                lighting.shadowMask = half4(1,1,1,1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                surface.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;
                surface.emission += Searchlight(input.positionWS, lighting.normalWS, surface.albedo);
                surface.emission += WaterCaustics(input.positionWS, lighting.normalWS, surface.albedo);
                surface.normalTS = half3(0, 0, 1);
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(lighting, surface);
                color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
    }
}