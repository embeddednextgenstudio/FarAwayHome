Shader "FarAwayHome/GraffitiPaint"
{
 Properties { _BaseMap ("Artwork", 2D) = "white" {} }
 SubShader
 {
  Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   Cull Back ZWrite Off Offset -1,-1 Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   struct A {float3 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0;};
   struct V {float4 pos:SV_POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; float fog:TEXCOORD1;};
   V vert(A a)
   {
    V o;
    o.pos=TransformObjectToHClip(a.p);
    o.n=TransformObjectToWorldNormal(a.n);
    o.uv=a.uv;
    o.fog=ComputeFogFactor(o.pos.z);
    return o;
   }
   half4 frag(V i):SV_Target
   {
    half4 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
    float3 n=normalize(i.n);
    Light sun=GetMainLight();
    half3 light=SampleSH(n)+sun.color*saturate(dot(n,sun.direction))*.8;
    // A little self-light keeps the colours readable in tunnels.
    half3 color=paint.rgb*(light+.18);
    return half4(MixFog(color,i.fog),paint.a*.95);
   }
   ENDHLSL
  }
 }
}
