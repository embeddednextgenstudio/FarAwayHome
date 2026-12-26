Shader "Beach/Lagoon Limestone" {
Properties {
_BaseMap("Limestone",2D)="white"{}
_BumpMap("Relief",2D)="bump"{}
_MetallicGlossMap("AO (G) Smoothness (A)",2D)="white"{}
_BaseColor("Tint",Color)=(1,1,1,1)
_BumpScale("Relief Strength",Range(0,2))=0.85
_Cull("Cull",Float)=2
}
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
Pass {
Tags {"LightMode"="UniversalForwardOnly"}
HLSLPROGRAM
#pragma target 3.5
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
#pragma multi_compile _ _ADDITIONAL_LIGHTS
#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
#pragma multi_compile_fragment _ _SHADOWS_SOFT
#pragma multi_compile_fog
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
CBUFFER_START(UnityPerMaterial)
float4 _BaseColor;
float _BumpScale;
CBUFFER_END
struct V {float4 pos:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float3 p:TEXCOORD2;half fog:TEXCOORD3;};
V vert(float3 p:POSITION,float3 n:NORMAL,float4 smoothN:COLOR){
 V o;o.w=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.w);
 o.p=p*57+0.38;o.n=normalize(lerp(n,smoothN.xyz*2-1,0.82));o.fog=ComputeFogFactor(o.pos.z);return o;
}
void layer(float2 uv,float weight,inout half3 col,inout half2 mask,out float2 slope){
 col+=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb*weight;
 mask+=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,uv).ga*weight;
 slope=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv)).xy*weight;
}
half4 frag(V i):SV_Target{
 float3 n=normalize(i.n),w=n*n;w*=w;w/=dot(w,1.0.xxx);
 half3 c=0;half2 m=0;float2 x,y,z;
 layer(i.p.yz,w.x,c,m,x);layer(i.p.zx+0.23,w.y,c,m,y);layer(i.p.xy+0.16,w.z,c,m,z);
 float3 s=float3(y.y+z.x,x.x+z.y,x.y+y.x);
 float3 normal=normalize(TransformObjectToWorldNormal(n+_BumpScale*(s-n*dot(n,s))));
 float damp=1-smoothstep(-.12,.34,i.p.z+0.1*c.g-.38);
 InputData a=(InputData)0;
 a.positionWS=i.w;a.normalWS=normal;a.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w);
 a.shadowCoord=TransformWorldToShadowCoord(i.w);a.bakedGI=SampleSH(normal);
 a.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);a.shadowMask=1;
 SurfaceData b=(SurfaceData)0;
 b.albedo=c*_BaseColor.rgb*lerp(1.0.xxx,half3(.53,.69,.52),damp);
 b.smoothness=m.y+.21*damp;b.occlusion=m.x;b.alpha=1;b.normalTS=half3(0,0,1);
 half4 color=UniversalFragmentPBR(a,b);color.rgb=MixFog(color.rgb,i.fog);return color;
}
ENDHLSL
}
UsePass "Universal Render Pipeline/Lit/ShadowCaster"
UsePass "Universal Render Pipeline/Lit/DepthOnly"
UsePass "Universal Render Pipeline/Lit/DepthNormals"
}
}
