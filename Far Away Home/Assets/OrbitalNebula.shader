Shader "FarAwayHome/OrbitalNebula" {
 SubShader { Tags { "Queue"="Background" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
 Pass { Cull Front ZWrite Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A {float4 positionOS:POSITION;};struct V {float4 positionCS:SV_POSITION;float3 p:TEXCOORD0;};
 V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.p=a.positionOS.xyz;return o;}
 float hash(float3 p){return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453);}
 float noise(float3 p){float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(lerp(hash(i),hash(i+float3(1,0,0)),f.x),lerp(hash(i+float3(0,1,0)),hash(i+float3(1,1,0)),f.x),f.y),lerp(lerp(hash(i+float3(0,0,1)),hash(i+float3(1,0,1)),f.x),lerp(hash(i+float3(0,1,1)),hash(i+1),f.x),f.y),f.z);}
 half4 frag(V i):SV_Target {float3 p=normalize(i.p);float n=noise(p*5)*.55+noise(p*13)*.28+noise(p*29)*.12+noise(p*61)*.05;float band=exp(-pow((p.y+.15*sin(p.x*4))*3,2));return half4(float3(.003,.005,.012)+float3(.008,.022,.038)*smoothstep(.35,.8,n)*band,1);}
 ENDHLSL
 } } }
