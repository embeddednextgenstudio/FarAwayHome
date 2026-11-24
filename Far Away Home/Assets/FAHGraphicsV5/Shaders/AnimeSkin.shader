Shader "FAH/Anime V5/Skin"
{
 Properties {
 _BaseMap("Albedo", 2D)="white" {}
 _BaseColor("Tint", Color)=(1,1,1,1)
 _ShadowTint("Shadow tint", Color)=(0.48,0.40,0.48,1)
 _Threshold("Shadow threshold", Range(0,1))=0.35
 _Softness("Band softness", Range(0.01,0.3))=0.22
 _RimColor("Rim", Color)=(1,0.65,0.35,1)
 _FaceFill("Face fill", Range(0,1))=0.8
 _ShadowInfluence("Cast shadow influence", Range(0,1))=0.35
 _AmbientFill("Ambient fill", Range(0,1))=0.25
 _Highlight("Stylized highlight", Range(0,1))=0
 _RimStrength("Rim strength", Range(0,1))=0.035
 _OutlineWidth("Outline world width", Range(0,0.03))=0
 _OutlineColor("Outline", Color)=(0.12,0.08,0.09,1)
 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseMap_ST, _BaseColor, _ShadowTint, _RimColor, _OutlineColor;
 float _Threshold, _Softness, _RimStrength, _OutlineWidth, _FaceFill, _Highlight, _ShadowInfluence, _AmbientFill;
 CBUFFER_END
 struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
 struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; float fog:TEXCOORD3; };
 V vert(A a) {
 V o; o.positionWS=TransformObjectToWorld(a.positionOS.xyz);
 o.positionCS=TransformWorldToHClip(o.positionWS);
 o.normalWS=TransformObjectToWorldNormal(a.normalOS);
 o.uv=TRANSFORM_TEX(a.uv,_BaseMap); o.fog=ComputeFogFactor(o.positionCS.z); return o;
 }
 ENDHLSL
 Pass {
 Name "Forward" Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 half4 frag(V i):SV_Target {
 half3 n=normalize(i.normalWS);
 #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
 float4 sc=ComputeScreenPos(TransformWorldToHClip(i.positionWS));
 #else
 float4 sc=TransformWorldToShadowCoord(i.positionWS);
 #endif
 Light l=GetMainLight(sc);
 half band=smoothstep(_Threshold-_Softness,_Threshold+_Softness,(dot(n,l.direction)*0.5+0.5)*lerp(1,l.shadowAttenuation,_ShadowInfluence));
 half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
 half3 shadow=lerp(_ShadowTint.rgb,half3(0.82,0.75,0.72),_FaceFill);
 half3 ambient=max(SampleSH(n),half3(0,0,0));
 half3 lit=base*lerp(shadow, max(l.color,half3(0.35,0.35,0.35)),band);
 lit=lerp(lit,base*max(shadow,ambient),_AmbientFill);
 half3 h=SafeNormalize(l.direction+GetWorldSpaceNormalizeViewDir(i.positionWS));
 lit+=_Highlight*smoothstep(0.88,0.95,saturate(dot(n,h)))*l.color*l.shadowAttenuation;
 half rim=pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.positionWS))),3)*_RimStrength;
 return half4(MixFog(lit+rim*_RimColor.rgb,i.fog),1);
 }
 ENDHLSL
 }
 Pass {
 Name "Outline" Tags {"LightMode"="SRPDefaultUnlit"} Cull Front ZWrite Off
 HLSLPROGRAM
 #pragma vertex outlineVert
 #pragma fragment outlineFrag
 #pragma multi_compile_fog
 V outlineVert(A a) { V o=vert(a); o.positionWS+=normalize(o.normalWS)*_OutlineWidth; o.positionCS=TransformWorldToHClip(o.positionWS); o.fog=ComputeFogFactor(o.positionCS.z); return o; }
 half4 outlineFrag(V i):SV_Target { clip(_OutlineWidth-0.00001); return half4(MixFog(_OutlineColor.rgb,i.fog),1); }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
