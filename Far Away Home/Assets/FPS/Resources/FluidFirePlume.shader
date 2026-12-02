Shader "Far Away Home/Fluid Fire Plume"
{
    Properties
    {
        _FluidState("Fluid field", 2D) = "black" {}
        _Plume("Smoke and variation", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Shade
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FluidState);
            SAMPLER(sampler_FluidState);
            CBUFFER_START(UnityPerMaterial)
                float4 _Plume;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 center = TransformObjectToWorld(float3(0, 0, 0));
                float3 toViewer = GetCameraPositionWS() - center;
                float2 side = length(toViewer.xz) > .001 ? normalize(float2(toViewer.z, -toViewer.x)) : float2(1, 0);
                float width = length(mul((float3x3)GetObjectToWorldMatrix(), float3(1, 0, 0)));
                float height = length(mul((float3x3)GetObjectToWorldMatrix(), float3(0, 1, 0)));
                float3 world = center + float3(side.x, 0, side.y) * input.positionOS.x * width
                    + float3(0, input.positionOS.y * height, 0);
                output.positionCS = TransformWorldToHClip(world);
                output.uv = input.uv;
                return output;
            }

            half4 Shade(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                uv.x = lerp(uv.x, 1 - uv.x, step(.5, _Plume.y));
                uv.x += .048 * sin(uv.y * 11 + _Plume.y * 15) * uv.y;
                float2 field = SAMPLE_TEXTURE2D(_FluidState, sampler_FluidState, uv).ba;
                float2 back = SAMPLE_TEXTURE2D(_FluidState, sampler_FluidState,
                    float2(.5 + (uv.x - .5) * 1.14, uv.y - .022)).ba;
                float2 front = SAMPLE_TEXTURE2D(_FluidState, sampler_FluidState,
                    float2(.5 + (uv.x - .5) * .88, uv.y + .023)).ba;
                float heat = max(field.x, max(back.x, front.x) * .76);
                float density = field.y * .55 + back.y * .23 + front.y * .22;
                float smokeAlpha = saturate(1 - exp(-density * _Plume.x * 3.7));
                float flameAlpha = smoothstep(.034, .28, heat);
                float alpha = smokeAlpha + flameAlpha * (1 - smokeAlpha);
                half3 smokeColor = lerp(half3(.12,.115,.11), half3(.34,.32,.30), saturate(back.y * 1.7));
                half3 flameColor = lerp(half3(1.05,.10,.018), half3(1.7,.73,.11), smoothstep(.10,.51,heat));
                flameColor = lerp(flameColor, half3(2.1,1.48,.65), smoothstep(.68,.99,heat));
                return half4(smokeColor * smokeAlpha * (1 - flameAlpha) + flameColor * flameAlpha, alpha);
            }
            ENDHLSL
        }
    }
}
