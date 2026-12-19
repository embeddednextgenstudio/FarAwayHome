Shader "FarAwayHome/WeatherCards"
{
 Properties { _Tint("Tint",Color)=(1,1,1,1) _Motion("Motion",Vector)=(0,0,0,0) }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint;
 float4 _Motion;
 CBUFFER_END
 struct A { float4 positionOS:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float2 corner:TEXCOORD1; };
 struct V { float4 positionCS:SV_POSITION; half4 color:COLOR; half2 corner:TEXCOORD0; };
 V vert(A a) {
 V o;
 float3 p=a.positionOS.xyz;
 if(_Motion.w>0.5) {
 float3 center=float3(a.uv.x,a.uv.y,a.color.r*36-18);
 float3 offset=p-center;
 center.y=frac((center.y+12-_Time.y*_Motion.y)/24)*24-12;
 center.x=frac((center.x+18+_Time.y*_Motion.x)/36)*36-18;
 p=center+offset;
 a.color.rgb=1;
 a.color.a*=saturate((12-abs(center.y))*0.5)*saturate((18-abs(center.x))*0.5);
 }
 o.positionCS=TransformObjectToHClip(p);
 o.color=a.color*_Tint;
 o.corner=a.corner;
 return o;
 }
 half4 frag(V i):SV_Target {
 if(_Motion.w>.5) {
     half edge=_Motion.z>.5 ? 1-smoothstep(.22,1,length(i.corner)) : (1-smoothstep(.12,1,abs(i.corner.x)))*(1-smoothstep(.55,1,abs(i.corner.y)));
     i.color.a*=edge;
 }
 return i.color;
 }
 ENDHLSL
 }
 }
}
