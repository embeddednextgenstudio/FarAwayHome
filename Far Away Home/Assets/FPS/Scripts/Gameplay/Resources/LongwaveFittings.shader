Shader "Far Away Home/Market surfaces"
{
    Properties
    {
        _BaseColor("Tint",Color)=(1,1,1,1)
        _Grain("Finish",2D)="gray" {}
        _Wear("Wear",Range(0,1))=.65
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Wear;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float fog : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION,float3 normal : NORMAL)
            {
                Varyings o;
                o.world=TransformObjectToWorld(position);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n=normalize(i.normal);
                float3 p=i.world;
                float2 uv=abs(n.y)>.65?p.xz:float2(abs(n.z)>.65?p.x:p.z,p.y);
                float4 grain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*.52);
                float4 stain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*.12);
                float2 cell=abs(frac(uv/float2(1.24,.82)+.5)-.5);
                float edge=min(cell.x,cell.y);
                float seam=1-smoothstep(.005,.012+fwidth(edge),edge);
                float patina=(grain.r-.5)*.57+(stain.g-.5)*.55+(grain.a-.5)*.3;
                float height=grain.r*.018+stain.g*.02-seam*.014;
                float3 dx=ddx(p),dy=ddy(p);
                float3 a=cross(dy,n),b=cross(n,dx);
                float det=dot(dx,a);
                float3 gradient=(a*ddx(height)+b*ddy(height))*sign(det)/max(abs(det),1e-6);
                n=normalize(n-gradient*_Wear*rsqrt(1+dot(gradient,gradient)));
                InputData input=(InputData)0;
                input.positionWS=p;
                input.normalWS=n;
                input.shadowCoord=TransformWorldToShadowCoord(p);
                input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(p);
                input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                input.bakedGI=SampleSH(n)+float3(.025,.018,.012);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=_BaseColor.rgb*(1+_Wear*(patina-.48*seam));
                surface.smoothness=.32+.24*grain.a;
                surface.occlusion=1-.32*seam;
                surface.alpha=1;
                half4 color=UniversalFragmentPBR(input,surface);
                return half4(MixFog(color.rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
