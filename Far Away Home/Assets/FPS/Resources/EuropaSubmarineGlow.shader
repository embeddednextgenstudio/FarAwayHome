Shader "Far Away Home/Europa Submarine Glow"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.25, 0.75, 1, 1)
        _BeamMode ("Beam Mode", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _BeamMode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float along = saturate(input.uv.y);
                float soft = 1.0 - smoothstep(0.0, 0.5, abs(input.uv.x - 0.5));
                float beam = soft * soft * smoothstep(0.0, 0.09, along) *
                    (1.0 - smoothstep(0.12, 1.0, along));
                float radius = length(input.uv - 0.5) * 2.0;
                float plume = pow(saturate(1.0 - radius), 1.6);
                half falloff = lerp(plume, beam, _BeamMode) * input.color.a * _Tint.a;
                return half4(_Tint.rgb * input.color.rgb * falloff, 0);
            }
            ENDHLSL
        }
    }
}