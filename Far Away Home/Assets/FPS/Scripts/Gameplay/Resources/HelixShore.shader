Shader "Far Away Home/Helix Shore"
{
    Properties
    {
        _Grain("Weathering", 2D) = "gray" {}
        _Rock("Rock", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
            float _Rock;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 color : COLOR;
                float fog : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float4 color : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            float4 Grain(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.world;
                float3 n = normalize(i.normal);
                float4 broad = Grain(p.xz/61);
                float4 detail = Grain(p.xz/5.6);
                float4 grit = Grain(p.xz/1.35);
                float wet = 1-smoothstep(.03,.34,p.y+5.84+broad.r*.14-.07);
                float2 rippleUV = float2(p.x*.092,(p.z+.27*p.x)/3.2 + broad.r*.32 + detail.r*.08);
                float ripple = Grain(rippleUV).b-.5;
                float height = .024*ripple+.016*detail.r+.004*grit.a;
                float3 sand = lerp(float3(.45,.235,.106),float3(.194,.089,.045),wet);
                sand *= .63+.48*broad.r+.24*detail.r+.23*grit.a+.15*ripple;
                sand *= 1-.34*smoothstep(.56,.74,detail.g)*smoothstep(.48,.62,grit.r);
                if (_Rock > .5)
                {
                    float4 strata = Grain(float2((p.x+p.z)/18,(p.y+.6*broad.r)/21));
                    sand = i.color.rgb*(.55+.58*strata.b+.34*detail.g+.23*grit.a);
                    height = .14*strata.b+.05*detail.g+.008*grit.a;
                    wet = 0;
                }
                float3 dx = ddx(p), dy = ddy(p);
                float3 a = cross(dy,n), b = cross(n,dx);
                float det = dot(dx,a);
                float3 slope = (a*ddx(height)+b*ddy(height))*sign(det)/max(abs(det),1e-7);
                n = normalize(n-slope*rsqrt(1+dot(slope,slope)));
                InputData input = (InputData)0;
                input.positionWS = p;
                input.normalWS = n;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                input.shadowCoord = TransformWorldToShadowCoord(p);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                input.bakedGI = SampleSH(n);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = sand;
                surface.smoothness = .13+.29*wet;
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 result = UniversalFragmentPBR(input,surface);
                result.rgb = MixFog(result.rgb,i.fog);
                return result;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
