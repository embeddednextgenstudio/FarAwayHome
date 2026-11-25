Shader "Far Away Home/City Crowd Cel"
{
    Properties { _BaseColor("Coat color",Color)=(.3,.5,.5,1) }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct A {float4 pos:POSITION;half3 normal:NORMAL;half4 pigment:COLOR;float2 swing:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct V {float4 pos:SV_POSITION;half3 normal:TEXCOORD0;half4 pigment:TEXCOORD1;half fog:TEXCOORD2;};
            V Vert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                V o;
                float3 anchor=TransformObjectToWorld(float3(0,0,0));
                float phase=dot(anchor,float3(.31,.07,.39));
                float cycle=_Time.y*4.8+phase;
                float angle=sin(cycle)*a.swing.x*(a.swing.y>1.2?.15:.21);
                float c=cos(angle),s=sin(angle);
                float2 limb=float2(a.pos.y-a.swing.y,a.pos.z);
                float3 pose=a.pos.xyz;
                pose.y=limb.x*c-limb.y*s+a.swing.y;
                pose.z=limb.x*s+limb.y*c;
                pose.y+=.012*(1-cos(cycle*2));
                float3 world=TransformObjectToWorld(pose);
                o.pos=TransformWorldToHClip(world);
                o.normal=TransformObjectToWorldNormal(float3(a.normal.x,a.normal.y*c-a.normal.z*s,a.normal.y*s+a.normal.z*c));
                o.pigment=a.pigment;o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                Light light=GetMainLight();
                half band=smoothstep(.28,.42,dot(normalize(i.normal),light.direction)*.5+.5);
                half3 fabric=lerp(_BaseColor.rgb,i.pigment.rgb,step(.001,dot(i.pigment.rgb,half3(1,1,1))));
                return half4(MixFog(fabric*(half3(.37,.43,.55)+light.color*(.63*band)),i.fog),1);
            }
            ENDHLSL
        }
    }
}
