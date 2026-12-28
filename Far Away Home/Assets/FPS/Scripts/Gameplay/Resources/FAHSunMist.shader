Shader "Far Away Home/Canopy mist"
{
 SubShader
 {
  Tags { "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Cull Off ZWrite Off ZTest Always Blend One One
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   float3 _MistEye;
   float4 Vert(float3 p:POSITION):SV_POSITION { return float4(p.xy*2,0,1); }
   half4 Frag(float4 pos:SV_POSITION):SV_Target
   {
    #if !defined(_MAIN_LIGHT_SHADOWS) && !defined(_MAIN_LIGHT_SHADOWS_CASCADE)
     return 0;
    #else
     if (distance(_MistEye,_WorldSpaceCameraPos)>.1) return 0;
     float2 uv=GetNormalizedScreenSpaceUV(pos);
     float z=SampleSceneDepth(uv);
     #if !UNITY_REVERSED_Z
      z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
     #endif
     float3 ray=ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP)-_WorldSpaceCameraPos;
     Light sun=GetMainLight();
     float beam=saturate(dot(normalize(ray),sun.direction));
     float range=min(48,length(ray));
     if(range<1 || beam<.15 || sun.direction.y<=0) return 0;
     float3 stepRay=normalize(ray)*range/8;
     float jitter=frac(52.982*frac(dot(pos.xy,float2(.06711,.00584))));
     half illumination=0;
     [unroll] for(int j=0;j<8;j++)
     {
      float3 samplePos=_WorldSpaceCameraPos+stepRay*(j+jitter);
      illumination+=MainLightRealtimeShadow(TransformWorldToShadowCoord(samplePos))*exp2(-.045*(j+jitter)*range/8);
     }
     return half4(min(sun.color,2)*illumination*(range*.00032)*beam*beam,0);
    #endif
   }
   ENDHLSL
  }
 }
}
