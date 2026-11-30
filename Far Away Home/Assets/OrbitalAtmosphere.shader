Shader "FarAwayHome/OrbitalAtmosphere" {
 Properties { _Tint("Atmosphere",Color)=(.38,.65,1,.65) }
 SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
 Pass { Blend SrcAlpha One ZWrite Off Cull Back
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _Tint;
 struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
 struct V { float4 positionCS:SV_POSITION; float3 pos:TEXCOORD0; float3 normal:TEXCOORD1; };
 V vert(A a){V o;o.pos=TransformObjectToWorld(a.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.pos);o.normal=TransformObjectToWorldNormal(a.normalOS);return o;}
 half4 frag(V i):SV_Target {float rim=pow(1-saturate(dot(normalize(i.normal),normalize(GetCameraPositionWS()-i.pos))),4);return half4(_Tint.rgb,rim*_Tint.a);}
 ENDHLSL
 } } }
