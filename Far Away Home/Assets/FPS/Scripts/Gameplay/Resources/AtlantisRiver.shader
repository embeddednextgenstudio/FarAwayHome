Shader "Far Away Home/Atlantis River"
{
    Properties
    {
        _Grain("Surface noise", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Mirror);
            SAMPLER(sampler_Mirror);
            float4x4 _MirrorVP;
            float _Live;
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float depth : TEXCOORD1;
                float fog : TEXCOORD2;
            };
            Varyings Vert(float3 p : POSITION, float4 color : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p);
                o.clip = TransformWorldToHClip(o.world);
                o.depth = color.r*4;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                float t = _Time.y;
                float2 flow = p*float2(.094,.038)+float2(.013,-.024)*t;
                float4 a = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,flow);
                float4 b = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p*float2(.36,.14)+float2(-.04,-.11)*t);
                float4 c = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p*.63+float2(.066,-.16)*t);
                float2 slope = (a.rg-.5)*.38+(b.gr-.5)*.35+(c.ra-.5)*.19;
                float waves = sin(p.x*2.7+p.y*.83-t*1.6+a.r*7) + sin(p.y*3.1-p.x*.69+t*2+b.g*8);
                slope += float2(.075,.052)*waves;
                float3 n = normalize(float3(slope.x,1,slope.y));
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                float fresnel = pow(1-saturate(dot(n,v)),4);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 sky = GlossyEnvironmentReflection(reflect(-v,n),i.world,.24,1);
                sky = min(sky,float3(.28,.48,.68));
                sky = lerp(sky,float3(.06,.19,.28),.48);
                if (_Live > .5)
                {
                    float4 clip = mul(_MirrorVP,float4(i.world,1));
                    float2 uv = clip.xy/max(.001,clip.w)*.5+.5+slope*.023;
                    float2 edge = saturate(min(uv,1-uv)*24);
                    sky = lerp(sky,SAMPLE_TEXTURE2D(_Mirror,sampler_Mirror,uv).rgb,edge.x*edge.y*.85);
                }
                float3 tint = lerp(float3(.075,.37,.31),float3(.012,.11,.14),saturate(i.depth*.42));
                float3 lit = sun.color*sun.shadowAttenuation*.55+SampleSH(float3(0,1,0))*.55;
                float3 water = tint*(lit+.14)*(.65+.45*a.r+.25*b.r);
                water = lerp(water,sky,.045+.36*fresnel);
                float sparkle = pow(saturate(dot(n,normalize(sun.direction+v))),160);
                water += sun.color*sun.shadowAttenuation*sparkle*1.6;
                float shallows = 1-smoothstep(.15,1.5,i.depth);
                float caustic = pow(saturate((b.g+c.g)*.62),6);
                water += caustic*shallows*float3(.26,.46,.32);
                float foam = (1-smoothstep(.02,.25,i.depth))*smoothstep(.42,.64,a.r*.6+c.a*.4);
                water = lerp(water,lit*.72,foam);
                float alpha = saturate(.24+.73*(1-exp(-i.depth*1.1))+.22*fresnel+foam*.48);
                return half4(MixFog(water,i.fog),alpha);
            }
            ENDHLSL
        }
    }
}
