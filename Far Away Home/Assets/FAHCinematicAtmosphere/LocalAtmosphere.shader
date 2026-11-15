Shader "Far Away Home/Local Atmosphere"
{
    Properties
    {
        _Tint ("Tint", Color) = (.23,.35,.51,1)
        _Density ("Density", Range(0,.1)) = .014
        _Opacity ("Opacity limit", Range(0,.35)) = .18
        _ClearRadius ("Clear radius", Float) = 6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Front
            ZWrite Off
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Density;
                float _Opacity;
                float _ClearRadius;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings result;
                result.positionWS = TransformObjectToWorld(input.positionOS);
                result.positionCS = TransformWorldToHClip(result.positionWS);
                return result;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.positionWS - _WorldSpaceCameraPos);
                float3 origin = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 localRay = mul((float3x3)GetWorldToObjectMatrix(), ray);
                float3 denominator = lerp(-1.0, 1.0, step(0.0, localRay)) * max(abs(localRay), .00001);
                float3 a = (-.5 - origin) / denominator;
                float3 b = (.5 - origin) / denominator;
                float3 enter = min(a,b);
                float3 leave = max(a,b);
                float start = max(_ClearRadius, max(enter.x, max(enter.y, enter.z)));
                float depth = SampleSceneDepth(input.positionCS.xy / _ScaledScreenParams.xy);
                float eyeDepth = LinearEyeDepth(depth, _ZBufferParams);
                float visibleDistance = eyeDepth / max(.01, -TransformWorldToViewDir(ray, false).z);
                float end = min(visibleDistance, min(leave.x, min(leave.y, leave.z)));
                float distanceInHaze = max(0, end - start);
                float3 midpoint = origin + localRay * (start + distanceInHaze * .5);
                float edge = saturate((.5 - max(abs(midpoint.x), abs(midpoint.z))) * 7.0);
                float height = saturate((.5 - midpoint.y) * 1.5);
                float opacity = min(_Opacity, 1.0 - exp(-_Density * distanceInHaze * edge * height));
                return half4(_Tint.rgb, opacity);
            }
            ENDHLSL
        }
    }
}
