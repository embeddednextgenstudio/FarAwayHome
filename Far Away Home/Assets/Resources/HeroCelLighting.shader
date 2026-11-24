Shader "Far Away Home/Hero Cel Lighting"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Modulate the already-lit character only where its surface wrote camera depth.
            ZWrite Off ZTest Equal Cull Back
            Blend DstColor SrcColor
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun = GetMainLight();
                float3 key = dot(sun.color, float3(0.21,0.72,0.07)) > 0.001 ? sun.direction : normalize(view + float3(-0.4,0.7,0));
                float d = dot(n,key);
                float feather = max(0.025, fwidth(d));
                float day = smoothstep(0.10-feather,0.10+feather,d);
                float glint = smoothstep(0.74-feather,0.74+feather,d);
                float3 tint = lerp(float3(0.56,0.65,0.82),float3(1.09,1.04,0.96),day);
                tint += glint * float3(0.14,0.09,0.035);
                float facing = saturate(dot(n,view));
                float edge = smoothstep(0.07,0.18 + fwidth(facing),facing);
                tint *= lerp(float3(0.35,0.40,0.50),1.0,edge);
                return half4(0.5 * tint,1);
            }
            ENDHLSL
        }
    }
}
