Shader "FarAwayHome/CharacterRainOverlay"
{
 Properties { _Wetness("Wetness", Range(0,1)) = 0 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off
 ZTest LEqual
 Cull Back
 Offset -1, -1
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float _Wetness;
 struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
 struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 normalWS:TEXCOORD1; float3 posWS:TEXCOORD2; };
 V vert(A a) { V o; o.posWS=TransformObjectToWorld(a.positionOS.xyz); o.positionCS=TransformWorldToHClip(o.posWS); o.normalWS=TransformObjectToWorldNormal(a.normalOS); o.uv=a.uv; return o; }
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 half4 frag(V i):SV_Target {
 float2 p=i.uv*float2(95,65);
 float2 cell=floor(p); float2 f=frac(p)-.5;
 float h=hash(cell);
 f.x-=(h-.5)*.5;
 f.y=frac(f.y+_Time.y*(.15+h*.22)+h)-.5;
 float d=length(f*float2(5,2.1));
 float bead=(1-smoothstep(.22,.48,d))*step(.57,h);
 float glint=(1-smoothstep(.08,.24,length((f-float2(-.035,.09))*float2(5,2.1))))*step(.57,h);
 float rim=pow(1-saturate(dot(normalize(i.normalWS),normalize(GetWorldSpaceViewDir(i.posWS)))),3);
 return half4(lerp(float3(.48,.65,.76),float3(.95,.98,1),glint),saturate((bead*.48+glint*.65+rim*.07)*_Wetness));
 }
 ENDHLSL
 }
 }
}