Shader "FarAwayHome/Mission2/EarthOrbital"
{
    Properties
    {
        _BaseMap ("Earth map", 2D) = "white" {}
        _UseColorMap ("Map contains color", Float) = 0
        _Airglow ("Atmospheric rim", Float) = 1
        _NightFill ("Night fill", Float) = 0.17
        _DayGain ("Daylight gain", Float) = 1.18
        _Storms ("Planetary storms", Float) = 0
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
                float _Storms;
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
                float2 weatherUV = uv*float2(28,15);
                float wind = _Time.y*.17;
                float bands=sin(weatherUV.x+sin(weatherUV.y*.5+wind)*2.1-wind)+.63*sin(weatherUV.y*1.78+weatherUV.x*.23);
                float storm=smoothstep(.35,1.23,bands)*smoothstep(.48,.78,sin(weatherUV.x*.23+weatherUV.y*.43));
                float lightning=pow(saturate(sin(_Time.y*4.2+floor(weatherUV.x)*7.1+floor(weatherUV.y)*4.3)),28);
                float filament=pow(saturate(1-abs(sin(weatherUV.x*2.7+sin(weatherUV.y*5)*.8))),9);
                surface=lerp(surface,half3(.24,.28,.35),storm*_Storms*.82);
                // Broad cirrus and clusters of inhabited land. Airless moons never emit.
                half inhabited = smoothstep(-.02,.08, surface.r - surface.b) * (1-ice);
                float2 cell = floor(uv*float2(1800,900));
                float seed = frac(sin(dot(cell,float2(17.37,83.17)))*4123.742);
                half cluster = saturate(sin(uv.x*232+sin(uv.y*182)*2.1)*.52+cos(uv.y*148)*.5);
                half towns = smoothstep(.83,.97,seed)*cluster*inhabited*_Storms*_Airglow;
                half clouds = smoothstep(.45,1.35,bands+filament*.23)*.46*_Storms;
                surface = lerp(surface,half3(.91,.93,.97),clouds);
                float3 n = normalize(i.normalWS);
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                half lit = smoothstep(_Phase.x, _Phase.y, dot(n, normalize(float3(-.72,.44,-.86))));
                half rim = pow(1-saturate(dot(n,view)), 3.8) * (.22 + .78 * lit);
                return half4(half3(1,.61,.24)*towns*(1-lit) + surface * (_NightFill + _DayGain * lit) + rim * _Airglow * half3(.087,.38,.82)+
                    half3(.62,.78,1.15)*lightning*filament*storm*_Storms*1.5, 1);
            }
            ENDHLSL
        }
    }
}
