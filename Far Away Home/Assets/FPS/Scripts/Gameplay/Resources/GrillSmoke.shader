Shader "FarAwayHome/GrillSmoke"
{
 SubShader
 {
  Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A {float3 p:POSITION; half4 c:COLOR; float2 uv:TEXCOORD0;};
   struct V {float4 pos:SV_POSITION; half4 c:COLOR; float2 uv:TEXCOORD0; float2 seed:TEXCOORD1;};
   V vert(A a)
   {
    V o;
    o.pos=TransformObjectToHClip(a.p);
    o.c=a.c; o.uv=a.uv;
    o.seed=a.p.xz*3.1;
    return o;
   }
   float hash21(float2 p){return frac(sin(dot(p,float2(57.31,131.7)))*4375.21);}
   float noise2(float2 p)
   {
    float2 q=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(hash21(q),hash21(q+float2(1,0)),f.x),
                lerp(hash21(q+float2(0,1)),hash21(q+1),f.x),f.y);
   }
   half4 frag(V i):SV_Target
   {
    float2 d=i.uv*2-1;
    float2 p=i.uv*3+i.seed+float2(0,-_Time.y*.25);
    float n=.65*noise2(p)+.35*noise2(p*2.3);
    float soft=saturate(1-length(d)-(.5-n)*.55);
    return half4(i.c.rgb, i.c.a*smoothstep(0,.6,soft));
   }
   ENDHLSL
  }
 }
}
