Shader "Far Away Home/Sidewalk Grass Wind"
{
    Properties
    {
        _GroundMap ("Grass at soil level", 2D) = "white" {}
        _GroundTint ("Ground tint", Color) = (.69,.75,.53,1)
        _WindDirection ("Wind direction (world XZ)", Vector) = (0.8,0.6,0,0)
        _WindBend ("Tip displacement (metres)", Range(0,0.16)) = 0.075
        _WindSpeed ("Wind speed", Range(0,6)) = 2.25
        _WaveSpacing ("Wave frequency (world space)", Range(0.1,4)) = 1.15
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GroundMap);
            SAMPLER(sampler_GroundMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _GroundMap_ST;
                float4 _GroundTint;
                float4 _WindDirection;
                float _WindBend, _WindSpeed, _WaveSpacing;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 blade : TEXCOORD1;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fog : TEXCOORD3;
                half ground : TEXCOORD4;
                float4 shadow : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float2 direction = _WindDirection.xy / max(length(_WindDirection.xy), 0.01);
                float2 crosswind = float2(-direction.y, direction.x);
                float reach = saturate(input.blade.x);
                float phase = dot(positionWS.xz, direction) * _WaveSpacing - _Time.y * _WindSpeed;
                float gust = sin(phase) * .68 + sin(phase * 2.13 + input.blade.y * 6.28) * .24;
                float tipFlex = reach * reach * _WindBend;
                positionWS.xz += tipFlex * (direction * (.35 + gust) + crosswind * .22 * sin(phase + input.blade.y * 4));
                positionWS.y -= tipFlex * abs(gust) * .18;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _GroundMap);
                output.color = input.color;
                output.ground = input.blade.x < 0;
                output.fog = ComputeFogFactor(output.positionCS.z);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    output.shadow = ComputeScreenPos(output.positionCS);
                #else
                    output.shadow = TransformWorldToShadowCoord(positionWS);
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                Light sun = GetMainLight(input.shadow);
                half incident = dot(normal, sun.direction);
                half diffuse = lerp(.35 + .55 * abs(incident), saturate(incident), input.ground);
                half3 ambient = max(SampleSH(normalize(half3(normal.x * .27, 1, normal.z * .27))), .16);
                half3 soil = SAMPLE_TEXTURE2D(_GroundMap, sampler_GroundMap, input.uv).rgb * _GroundTint.rgb;
                half3 albedo = lerp(input.color.rgb, soil, input.ground);
                half3 light = ambient + sun.color * (diffuse * sun.shadowAttenuation * .72);
                return half4(MixFog(albedo * light, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
