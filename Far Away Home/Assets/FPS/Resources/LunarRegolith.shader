Shader "FarAwayHome/Mission3/Regolith"
{
    Properties
    {
        _BaseMap ("Grain", 2D) = "white" {}
        [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _LunarMap ("Lunar albedo", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_LunarMap); SAMPLER(sampler_LunarMap);
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 16;
                float2 warp = float2(sin(p.y*.15 + p.x*.08),cos(p.x*.11 - p.y*.06));
                float2 fine = (p + warp*.6) * .32;
                float2 coarse = mul(float2x2(.8,-.6,.6,.8),p + warp) * .058;
                half a = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,fine).r;
                half b = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,coarse).r;
                half maria = SAMPLE_TEXTURE2D(_LunarMap,sampler_LunarMap,p*.0011+.5).r;
                half grain = lerp(a,b,.42) * .65 + maria * .27 + .052;
                half3 relief = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,fine));
                // Fade into rock projections on steep crater walls without stretching the regolith UVs.
                half3 blend=pow(abs(normalize(i.normal)),4);
                blend/=max(.001,blend.x+blend.y+blend.z);
                float2 wallX=float2(i.world.z,i.world.y)*.23;
                float2 wallZ=i.world.xy*.23;
                half2 dx=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,wallX)).xy;
                half2 dz=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,wallZ)).xy;
                half3 perturb=half3(0,dx.y,dx.x)*blend.x + half3(relief.x,0,relief.y)*blend.y + half3(dz.x,dz.y,0)*blend.z;
                half3 n=normalize(i.normal + perturb*.65);
                half side=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,wallX).r*blend.x +
                           SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,wallZ).r*blend.z;
                grain=grain*blend.y+side*.65+(1-blend.y)*(.052+maria*.27);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 light = half3(.15,.17,.22) + sun.color * saturate(dot(n,sun.direction)) * sun.shadowAttenuation;
                return half4(grain * half3(.95,.94,.93) * light,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
