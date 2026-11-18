Shader "Far Away Home/Communal Pool Water"
{
    Properties
    {
        _Shallow("Shallow water",Color)=(0.07,0.40,0.43,0.65)
        _Deep("Deep water",Color)=(0.015,0.09,0.14,0.85)
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Shallow;half4 _Deep;
            CBUFFER_END
            struct A {float4 positionOS:POSITION;};
            struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;};
            V Vert(A a)
            {
                V o;
                o.positionWS=TransformObjectToWorld(a.positionOS.xyz);
                o.positionWS.y+=sin(o.positionWS.x*.8+_Time.y*.65)*.018+sin(o.positionWS.z*1.1-_Time.y*.82)*.014;
                o.positionCS=TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
                half3 normal=normalize(half3(-cos(i.positionWS.x*.8+_Time.y*.65)*.045,1,
                    -cos(i.positionWS.z*1.1-_Time.y*.82)*.036));
                float sceneDepth=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                float eye=-TransformWorldToView(i.positionWS).z;
                float depth=clamp(sceneDepth-eye,0,7);
                float2 refracted=clamp(uv+normal.xz*.013*saturate(depth),.002,.998);
                half3 background=SampleSceneColor(refracted);
                half3 tint=lerp(_Shallow.rgb,_Deep.rgb,1-exp(-depth*.55));
                half3 view=GetWorldSpaceNormalizeViewDir(i.positionWS);
                half fresnel=.04+.96*pow(1-saturate(abs(dot(view,normal))),5);
                half3 reflection=SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0,samplerunity_SpecCube0,reflect(-view,normal),1).rgb;
                reflection=max(reflection,half3(.09,.15,.21));
                Light light=GetMainLight();
                half3 halfDirection=normalize(light.direction+view);
                half spec=pow(saturate(dot(normal,halfDirection)),160)*.55;
                half foam=(1-smoothstep(.01,.20,depth))*.22;
                half3 color=lerp(background,tint,.35+saturate(depth*.16));
                color=lerp(color,reflection,fresnel*.72)+spec*light.color+foam;
                return half4(color,.88);
            }
            ENDHLSL
        }
    }
}
