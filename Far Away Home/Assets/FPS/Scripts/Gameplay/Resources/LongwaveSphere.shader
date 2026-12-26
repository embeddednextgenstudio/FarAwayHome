Shader "Far Away Home/Longwave Mall"
{
    Properties
    {
        _Grain("Weathered alloy", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
                float fog : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.local = position;
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            float Line(float distance,float width)
            {
                float aa = max(fwidth(distance),.0001);
                return 1-smoothstep(width,width+aa,abs(distance));
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 radial = normalize(i.local);
                float3 n = TransformObjectToWorldNormal(radial)*(front?1:-1);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float longitude = atan2(radial.x,radial.z)*.15915494;
                float latitude = asin(clamp(radial.y,-1,1))*.31830989;
                float2 uv = float2(longitude,latitude);
                float4 wear = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*float2(12,6));
                float4 fine = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*float2(42,21));
                float2 panel = uv*float2(48,28);
                float2 edge = abs(frac(panel+.5)-.5);
                float seam = max(Line(edge.x,.018),Line(edge.y,.035));
                float random = frac(52.982*frac(dot(floor(panel),float2(.06711,.005837))));
                float h = radial.y*19.4+19.5;
                float bay = abs(frac(longitude*12+.5)-.5);
                float rib = Line(bay,.047);
                float trim = Line(bay,.058);
                float glass = max(Line(h-10.2,2.1),max(Line(h-20.1,2.7),Line(h-30.1,2.15)));
                glass *= 1-trim;
                float mullion = max(Line(frac(longitude*120+.5)-.5,.04),Line(frac(h*.5+.5)-.5,.024));
                float3 metal = lerp(float3(.115,.145,.16),float3(.37,.39,.39),rib);
                metal *= (.55+wear.r*.55+fine.a*.27+random*.22)*(1-.55*seam);
                float vent = (Line(h-5.8,1.1)+Line(h-34.7,1.2))*(1-trim);
                metal *= 1-vent*(.47+.4*Line(frac(h*5)-.5,.18));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 reflected = GlossyEnvironmentReflection(reflect(-view,n),i.world,.23,1);
                float fresnel = pow(1-saturate(dot(n,view)),4);
                float spec = pow(saturate(dot(n,normalize(sun.direction+view))),62);
                float3 light = SampleSH(n)*.6 + sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction));
                float3 color = metal*(light+.14)+reflected*(.09+.18*fresnel)+spec*sun.color*.35;
                float3 glazing = float3(.022,.055,.077)+reflected*(.15+.46*fresnel);
                float2 window = float2(longitude*96,h*.38);
                float lit = frac(52.98*frac(dot(floor(window),float2(.0671,.0058))));
                float strip = Line(frac(window.y)-.78,.036)*step(.3,lit);
                float room = step(.58,lit)*smoothstep(.2,.8,frac(window.y));
                glazing += float3(1,.55,.19)*(strip*.86+room*.22);
                if (!front) glazing = float3(.095,.19,.25)+float3(.32,.44,.55)*saturate(radial.y+.25);
                color = lerp(color,lerp(glazing,float3(.035,.047,.058),mullion),glass);
                float cyan = Line(bay,.008)*smoothstep(.07,.22,abs(radial.y))*(1-smoothstep(.83,.96,abs(radial.y)));
                cyan += Line(h-16.5,.085)+Line(h-23.4,.085);
                float amber = Line(h-7.7,.066)+Line(h-12.65,.066)+Line(h-27.55,.066)+Line(h-32.65,.066);
                color += float3(.025,1.3,1.65)*cyan + float3(1.7,.69,.15)*amber;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
