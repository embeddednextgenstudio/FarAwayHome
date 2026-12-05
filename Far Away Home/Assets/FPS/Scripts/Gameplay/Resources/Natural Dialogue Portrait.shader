Shader "Hidden/FarAwayHome/NaturalDialoguePortrait"
{
    Properties { _PortraitStrength ("Close-up fill", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Screen blending lifts the character's dark tones more than bright ones.
            // Depth equality keeps the fill on surfaces already visible in the main render.
            ZWrite Off ZTest Equal Cull Back
            Blend One OneMinusSrcColor
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _PortraitStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                Light sun = GetMainLight();
                float ambient = saturate(dot(max(SampleSH(n), 0.0), float3(.2126, .7152, .0722)) * 2.0);
                float sunLevel = saturate(dot(sun.color, float3(.2126, .7152, .0722)));
                float sky = smoothstep(-.55, .9, n.y);
                // Favor the side away from the hard key while respecting the scene's brightness.
                float bounce = lerp(.65, 1.0 - saturate(dot(n, sun.direction)), sunLevel);
                float daylight = saturate(max(ambient, sunLevel * .74));
                float amount = lerp(.002, .010, daylight) + lerp(.003, .016, daylight) * sky * (.22 + .78 * bounce);
                float3 color = amount * lerp(float3(.96, .98, 1.0), float3(1.01, 1.0, .98), daylight);

                // Dialogue and Photo Mode use a closer fill. Ordinary gameplay stays scene-relative.
                if (_PortraitStrength > 0.0)
                {
                    float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    float3 right = UNITY_MATRIX_I_V._m00_m10_m20;
                    float3 up = UNITY_MATRIX_I_V._m01_m11_m21;
                    float3 softbox = normalize(view - right * .30 + up * .24);
                    float front = smoothstep(.02, .94, dot(n, softbox));
                    float faceFill = front * lerp(.009, .023, daylight) * (.30 + .70 * bounce);
                    float proximity = 1.0 - smoothstep(1.5, 4.5, distance(_WorldSpaceCameraPos, i.positionWS));
                    color += _PortraitStrength * proximity * faceFill * float3(1.01, 1.0, .98);
                }

                return half4(min(color, lerp(.022, .038, _PortraitStrength)), 1);
            }
            ENDHLSL
        }
    }
}
