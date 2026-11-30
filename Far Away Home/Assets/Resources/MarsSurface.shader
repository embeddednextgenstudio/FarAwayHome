Shader "FarAwayHome/MarsSurface" {
 Properties { _Surface("Surface",2D)="white"{} _UseMap("Use texture",Float)=0 }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Surface); SAMPLER(sampler_Surface); float _UseMap;
 struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
 struct V {float4 positionCS:SV_POSITION;float3 n:TEXCOORD0;float2 uv:TEXCOORD1;};
 V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.n=TransformObjectToWorldNormal(a.normalOS);o.uv=a.uv;return o;}
 float hash(float3 p){return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453);}
 float noise(float3 p){float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(lerp(hash(i),hash(i+float3(1,0,0)),f.x),lerp(hash(i+float3(0,1,0)),hash(i+float3(1,1,0)),f.x),f.y),lerp(lerp(hash(i+float3(0,0,1)),hash(i+float3(1,0,1)),f.x),lerp(hash(i+float3(0,1,1)),hash(i+1),f.x),f.y),f.z);}
 half4 frag(V i):SV_Target {float3 n=normalize(i.n);float f=noise(n*5)*.6+noise(n*17)*.28+noise(n*65)*.12;float3 rock=lerp(float3(.21,.065,.028),float3(.82,.43,.22),smoothstep(.2,.8,f));rock=lerp(rock,SAMPLE_TEXTURE2D(_Surface,sampler_Surface,i.uv).rgb,saturate(_UseMap)*.65);float sun=saturate(dot(n,normalize(float3(-.6,.5,-.7))));return half4(rock*(.12+sun*1.4),1);}
 ENDHLSL
 } } }
