Shader "FarAwayHome/GrillHeat"
{
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Cull Off ZWrite Off Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float phase:TEXCOORD1;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0)
   {
    V o;
    o.pos=TransformObjectToHClip(p);
    o.uv=uv;
    o.phase=dot(TransformObjectToWorld(float3(0,0,0)),float3(9,0,13));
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
    float2 uv=i.uv;
    float t=_Time.y*3.7;
    float2 p=float2(uv.x*13+frac(i.phase)*37,uv.y*2.7-t);
    p.x+=uv.y*1.6*sin(3*p.y+p.x*.72);
    float heat=.61*noise2(p)+.25*noise2(p*2.4)+.14*noise2(p*5.2);
    float f=heat-uv.y;
    float a=smoothstep(-.045,.16,f)*smoothstep(0,.065,min(uv.x,1-uv.x))*smoothstep(0,.065,uv.y);
    float3 c=lerp(float3(1.7,.105,.006),float3(2.6,1.36,.16),smoothstep(.06,.48,f));
    return half4(c*a*.86,a*.86);
   }
   ENDHLSL
  }
 }
}
