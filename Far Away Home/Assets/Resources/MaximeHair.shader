Shader "FarAwayHome/MaximeHair"
{
    Properties
    {
        _BaseMap ("Hair texture (alpha = strands)", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.27
        _HairRoot ("Root colour", Color) = (0.13,0.085,0.06,1)
        _HairTip ("Length colour", Color) = (0.25,0.165,0.11,1)
        _HairLight ("Highlight colour", Color) = (0.44,0.32,0.21,1)
        _Streak ("Highlight amount", Range(0,1)) = 0.35
        _Shine ("Shine", Range(0,1)) = 0.12
        [Toggle] _FlipV ("Flip root and tip", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _HeadPos, _HeadUp, _Sway;
            half4 _HairRoot, _HairTip, _HairLight;
            half _Cutoff, _Streak, _Shine, _FlipV;
        CBUFFER_END

        // Roots stay fixed; movement grows towards the ends. Zero until the script sets it.
        float3 Swayed(float3 ws)
        {
            float below = saturate((dot(_HeadPos.xyz - ws, _HeadUp.xyz) + 0.04) / 0.2);
            float wind = sin(_Time.y * 1.7 + ws.x * 9 + ws.z * 7) * 0.003;
            return ws + (_Sway.xyz + float3(wind, 0, wind * 0.6) * _Sway.w) * below * below;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 ws : TEXCOORD2; half fog : TEXCOORD3; };

            V Vert(A i)
            {
                V o;
                o.ws = Swayed(TransformObjectToWorld(i.pos.xyz));
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            float Noise(float x)
            {
                float a = frac(sin(floor(x) * 12.9898) * 43758.5453);
                float b = frac(sin((floor(x) + 1) * 12.9898) * 43758.5453);
                return lerp(a, b, smoothstep(0, 1, frac(x)));
            }

            half3 Shade(Light l, float3 n, float3 t, float3 view, half3 albedo, float shift)
            {
                half atten = l.distanceAttenuation * l.shadowAttenuation;
                half wrap = saturate((dot(n, l.direction) + 0.5) / 1.5);
                float th = dot(t, normalize(l.direction + view)) + shift;
                half spec = pow(sqrt(saturate(1 - th * th)), 60) * _Shine * saturate(dot(n, l.direction) + 0.25);
                return (albedo * wrap + spec * _HairLight.rgb) * l.color * atten;
            }

            half4 Frag(V i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float alpha = saturate((tex.a - _Cutoff) / max(fwidth(tex.a), 0.0001) + 0.5);
                clip(alpha - 0.01);

                float3 n = normalize(i.n) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 view = GetWorldSpaceNormalizeViewDir(i.ws);
                float3 t = normalize(float3(0, 1, 0) - n * n.y + 0.001);

                float strand = Noise(i.uv.x * 240);
                float lock_ = Noise(i.uv.x * 34 + 5);
                float along = lerp(i.uv.y, 1 - i.uv.y, _FlipV);
                half3 albedo = lerp(_HairTip.rgb, _HairRoot.rgb, smoothstep(0.5, 0.95, along));
                albedo = lerp(albedo, _HairLight.rgb, smoothstep(0.45, 0.8, lock_ * 0.7 + strand * 0.3) * _Streak * (1 - smoothstep(0.6, 0.95, along)));
                albedo *= 0.75 + 0.35 * sqrt(dot(tex.rgb, half3(0.2126, 0.7152, 0.0722)));
                albedo *= 0.92 + 0.16 * strand;
                float shift = (strand - 0.5) * 0.25;

                half3 colour = albedo * SampleSH(n);
                colour += Shade(GetMainLight(TransformWorldToShadowCoord(i.ws)), n, t, view, albedo, shift);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.ws;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    colour += Shade(GetAdditionalLight(lightIndex, i.ws), n, t, view, albedo, shift);
                LIGHT_LOOP_END
                #endif

                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            V Vert(A i)
            {
                V o;
                float3 ws = Swayed(TransformObjectToWorld(i.pos.xyz));
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.cs = TransformWorldToHClip(ApplyShadowBias(ws, o.n, _LightDirection));
                #if UNITY_REVERSED_Z
                o.cs.z = min(o.cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                o.cs.z = max(o.cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            V Vert(A i)
            {
                V o;
                float3 ws = Swayed(TransformObjectToWorld(i.pos.xyz));
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.cs = TransformWorldToHClip(ws);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            V Vert(A i)
            {
                V o;
                float3 ws = Swayed(TransformObjectToWorld(i.pos.xyz));
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.cs = TransformWorldToHClip(ws);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return half4(normalize(i.n), 0);
            }
            ENDHLSL
        }
    }
}
