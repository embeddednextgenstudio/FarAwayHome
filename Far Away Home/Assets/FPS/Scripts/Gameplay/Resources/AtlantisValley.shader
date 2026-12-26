Shader "Far Away Home/Atlantis Valley"
{
    Properties
    {
        _Grain("Terrain detail", 2D) = "gray" {}

    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 color : COLOR;
                float fog : TEXCOORD2;
            };
            Varyings Vert(float3 p : POSITION, float3 normal : NORMAL, float4 color : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p);
                float bend = saturate((.27-color.a)*5);
                float wind = sin(o.world.x*.31+o.world.z*.15+_Time.y*1.35);
                o.world.xz += float2(.075,.035)*wind*bend;
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normal)*(front?1:-1);
                float2 p = i.world.xz;
                if (i.color.a < .1)
                {
                    float2 leaves = (p + i.world.y*float2(.35,.52))*2.4;
                    float4 mask = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,leaves);
                    clip(mask.r*.55+mask.a*.45-.39);
                }
                float4 patch = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/48);
                float4 field = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/13);
                float4 sand = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/.86);
                float4 grit = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/3.2);
                float3 albedo = i.color.rgb*(.33+.52*patch.r+.38*field.r+.39*grit.a+.35*sand.a);
                float road = smoothstep(.18,.32,i.color.a)*(1-smoothstep(.35,.8,i.color.a));
                float4 gravel = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p*.93);
                float dust = smoothstep(.38,.72,field.r*.6+gravel.r*.4);
                albedo = lerp(albedo,lerp(float3(.29,.145,.081),float3(.56,.34,.19),dust)*(.74+.5*gravel.a),road);
                albedo *= 1-road*.29*smoothstep(.57,.72,gravel.g);
                float grassy = saturate((i.color.g-i.color.r*.52)*6);
                float erosion = smoothstep(.49,.74,field.r*.6+grit.r*.4);
                albedo = lerp(albedo,albedo*float3(1.34,.88,.62),erosion*.52);
                float stone = smoothstep(.57,.74,grit.g*.67+sand.r*.33);
                albedo *= 1-.34*stone;
                albedo += grassy*float3(.08,.095,.025)*smoothstep(.55,.78,sand.a);
                float blades = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p*float2(1.7,4.3)).a;
                albedo *= lerp(1, .63+.77*blades, grassy);
                float height = grit.r*.036+sand.a*.018+field.g*.024+road*gravel.g*.027;
                float3 gradient = float3(ddx(height),0,ddy(height));
                float3 dx = ddx(i.world), dy = ddy(i.world);
                float3 a = cross(dy,n), b = cross(n,dx);
                float det = dot(dx,a);
                float3 bump = (a*gradient.x+b*gradient.z)*sign(det)/max(abs(det),1e-6);
                n = normalize(n-bump*rsqrt(1+dot(bump,bump)));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                
                float3 light = lerp(SampleSH(n),Luminance(SampleSH(n)).xxx,.65)*.75 + sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction));
                if (i.color.a < .1) light += .12;
                float3 color = albedo*light;
                float distance = length(i.world-GetCameraPositionWS());
                float haze = smoothstep(75,520,distance)*(1-smoothstep(42,112,i.world.y));
                float3 sky = lerp(float3(.11,.14,.19),float3(.44,.49,.53),saturate(sun.color.r));
                color=lerp(color,sky,haze*.34);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
