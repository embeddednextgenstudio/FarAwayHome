Shader "FarAwayHome/TerraformingDome"
{
 Properties { _Tint("Shield tint",Color)=(0.12,0.8,1,1) }
 SubShader
 {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
 Pass
 {
 Blend SrcAlpha One
 ZWrite Off
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint;
 CBUFFER_END
 struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
 struct V { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float3 local:TEXCOORD1; float3 normal:TEXCOORD2; };
 V vert(A a) { V o; o.world=TransformObjectToWorld(a.positionOS.xyz); o.positionCS=TransformWorldToHClip(o.world); o.local=a.positionOS.xyz; o.normal=TransformObjectToWorldNormal(a.normalOS); return o; }
 float GridLine(float coordinate, float footprint)
 {
     // Keep the grid stable when a cell is smaller than a screen pixel.
     float width = max(.01, footprint);
     float distanceToLine = abs(frac(coordinate + .5) - .5);
     float line = 1 - smoothstep(max(0, .035 - width), .035 + width, distanceToLine);
     return line * (1 - smoothstep(.08, .45, width));
 }
 half4 frag(V i):SV_Target
 {
 float3 n=normalize(i.normal);
 float3 view=normalize(GetCameraPositionWS()-i.world);
 float rim=pow(1-saturate(abs(dot(n,view))),4);
 float inside=1-smoothstep(-.08,.08,dot(n,view));
 float3 p=normalize(i.local);
 float latitude=asin(clamp(p.y,0,1))*18;
 float longitude=atan2(p.z,p.x)*24/3.14159265;
 float grid=max(GridLine(latitude, fwidth(latitude)),
                GridLine(longitude, fwidth(longitude)) * smoothstep(.04,.18,length(p.xz)));
 float baseGlow=exp(-max(0,p.y)*90);
 float alpha=(.012+rim*.15+grid*.018+baseGlow*.38)*lerp(1,.22,inside);
 return half4(_Tint.rgb,alpha*_Tint.a);
 }
 ENDHLSL
 }
 }
}
