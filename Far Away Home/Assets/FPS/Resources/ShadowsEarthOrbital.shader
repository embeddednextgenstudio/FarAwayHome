Shader "FarAwayHome/Mission2/EarthOrbital"
{
    Properties
    {
        _BaseMap ("Earth map", 2D) = "white" {}
        _UseColorMap ("Map contains color", Float) = 0
        _Airglow ("Atmospheric rim", Float) = 1
        _NightFill ("Night fill", Float) = 0.17
        _DayGain ("Daylight gain", Float) = 1.18
        _Phase ("Shadow ramp", Vector) = (-0.23, 0.57, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _UseColorMap;
                float _Airglow;
                float _NightFill;
                float _DayGain;
                float4 _Phase;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                half height = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).r;
                half horizontal = max(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(.0018,0)).r,
                                      SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv - float2(.0018,0)).r);
                half vertical = max(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(0,.0036)).r,
                                    SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv - float2(0,.0036)).r);
                height = min(height, min(horizontal, vertical) + .018);
                half land = smoothstep(.024, .065, height);
                half ice = smoothstep(.60, .94, height) * smoothstep(.32,.43,abs(uv.y-.5));
                half3 ocean = lerp(half3(.022,.088,.24), half3(.062,.21,.38), saturate(height * 8));
                half3 terrain = lerp(half3(.096,.23,.115), half3(.48,.35,.195), smoothstep(.06,.47,height));
                half3 surface = lerp(lerp(ocean, terrain, land), half3(.82,.93,1), ice);
                if (_UseColorMap > .5) surface = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                float3 n = normalize(i.normalWS);
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                half lit = smoothstep(_Phase.x, _Phase.y, dot(n, normalize(float3(-.72,.44,-.86))));
                half rim = pow(1-saturate(dot(n,view)), 3.8) * (.22 + .78 * lit);
                return half4(surface * (_NightFill + _DayGain * lit) + rim * _Airglow * half3(.087,.38,.82), 1);
            }
            ENDHLSL
        }
    }
}