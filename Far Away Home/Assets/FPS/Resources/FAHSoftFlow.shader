Shader "FarAwayHome/Effects/Soft Flow"
{
    Properties
    {
        _Tint("Tint", Color) = (0.32, 0.72, 1, 1)
        _Power("Intensity", Range(0, 1)) = 1
        _Steam("Steam Mode", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _DestinationBlend("Destination Blend", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha [_DestinationBlend]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Power;
                half _Steam;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv * 2 - 1;
                float age = saturate(input.uv.y);
                if (_Steam > .5)
                {
                    float radius = length(centered);
                    float breakup = .83 + .17 * sin(centered.x * 11.5 + centered.y * 8.3 + _Time.y);
                    half alpha = pow(saturate(1 - radius * radius), 2) * breakup * _Tint.a * input.color.a;
                    return half4(_Tint.rgb * input.color.rgb, alpha);
                }

                float width = lerp(.68, .25, age);
                float ripple = sin(age * 19 - _Time.y * 39 + centered.x * 2.4) * .045 * age;
                float edge = saturate(1 - abs(centered.x + ripple) / width);
                float tail = (1 - smoothstep(.10, 1.0, age));
                float core = pow(edge, 4) * (1 - smoothstep(0, .48, age));
                float shimmer = .85 + .15 * sin(age * 31 - _Time.y * 44);
                half3 color = lerp(_Tint.rgb * .9, half3(.88, .97, 1.25), core) * 1.75;
                return half4(color, edge * edge * tail * shimmer * _Power * .61);
            }
            ENDHLSL
        }
    }
}
