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
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 float _Wetness;
 struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
 struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 normalWS:TEXCOORD1; float3 posWS:TEXCOORD2; };
 V vert(A a) { V o; o.posWS=TransformObjectToWorld(a.positionOS.xyz); o.positionCS=TransformWorldToHClip(o.posWS); o.normalWS=TransformObjectToWorldNormal(a.normalOS); o.uv=a.uv; return o; }
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 half4 frag(V i):SV_Target {
 // Sparse irregular rivulets in world space, descending with gravity.
 clip(_Wetness-.001);
 float3 n=normalize(i.normalWS);
 float3 v=normalize(GetWorldSpaceViewDir(i.posWS));
 float2 p=float2(i.posWS.x+i.posWS.z*.71,i.posWS.y);
 float lane=p.x*29;
 float id=floor(lane);
 float h=hash(float2(id,3));
 float y=p.y*5+_Time.y*.65;
 float bend=.055*sin(p.y*19+h*18)+.025*sin(p.y*43+h*7);
 float x=frac(lane)-.5-(h-.5)*.45-bend;
 float segment=frac(y+h*9);
 float aa=max(fwidth(x),.008);
 float trail=(1-smoothstep(.025,.065+aa,abs(x)))*smoothstep(.06,.20,segment)*(1-smoothstep(.68,.96,segment))*step(.64,h);
 float bead=(1-smoothstep(.25,1,length(float2(x/.085,(segment-.19)/.035))))*step(.64,h);
 float water=saturate(trail+bead);
 float3 lightDir=GetMainLight().direction;
 float3 side=normalize(cross(float3(0,1,0),n)+float3(.0001,0,0));
 float3 wetNormal=normalize(n+side*clamp(x*12,-1,1)*water*.45);
 float spec=pow(saturate(dot(wetNormal,normalize(lightDir+v))),48);
 float fresnel=pow(1-saturate(dot(n,v)),4);
 float rimLine=exp(-pow((abs(x)-.038)/(.018+aa),2))*trail;
 float highlight=saturate(rimLine*(.16+.38*spec+.12*fresnel)+bead*(.13+.25*spec));
 float core=water*.085;
 float film=spec*.085+fresnel*.018;
 float alpha=saturate((core+highlight+film)*_Wetness*.72);
 float3 tint=lerp(float3(.24,.28,.30),float3(.88,.94,.98),saturate((highlight+film)/max(core+highlight+film,.001)));
 return half4(tint,alpha);
 }
 ENDHLSL
 }
 }
}