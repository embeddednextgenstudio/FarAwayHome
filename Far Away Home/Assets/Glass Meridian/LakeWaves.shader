Shader "Far Away Home/Lake Waves"
{
    Properties
    {
        _Shallow("Shallow water",Color)=(0.05,0.30,0.34,0.65)
        _Amplitude("Wave strength",Float)=1
        _Lake("Lake center and radii",Vector)=(1450,0,105,75)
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
            half4 _Shallow;half4 _Deep;float4 _Lake;float _Amplitude;float4 _Wake0,_Wake1,_Wake2,_Wake3;
            CBUFFER_END
            struct A {float4 positionOS:POSITION;};
            struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;};
            float Fade(float2 p){return 1-smoothstep(.82,1,length((p-_Lake.xy)/_Lake.zw));}
            float Height(float2 p){float t=_Time.y;return Fade(p)*_Amplitude*(sin(dot(p,float2(.94,.342))*.314159-t*1.080)*.28+sin(dot(p,float2(-.6,.8))*.571199-t*1.456)*.16+sin(dot(p,float2(.242,.9703))*1.256637-t*2.159)*.08);}
            float Wake(float2 p,float4 w){float2 d=float2(sin(w.z),cos(w.z));float2 q=p-w.xy;float behind=-dot(q,d);float side=abs(dot(q,float2(d.y,-d.x)));float wakeEdge=abs(side-behind*.21);return w.w*saturate(1-wakeEdge/.32)*smoothstep(0,.8,behind)*(1-smoothstep(7,14,behind));}
            V Vert(A a)
            {
                V o;
                o.positionWS=TransformObjectToWorld(a.positionOS.xyz);
                o.positionWS.y+=Height(o.positionWS.xz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
                half3 normal=normalize(half3(Height(i.positionWS.xz-float2(.2,0))-Height(i.positionWS.xz+float2(.2,0)),.4,Height(i.positionWS.xz-float2(0,.2))-Height(i.positionWS.xz+float2(0,.2))));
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
                half foam=(1-smoothstep(.015,.48,depth))*(.45+.18*sin(i.positionWS.x*5+_Time.y*2));
                foam+=saturate(Wake(i.positionWS.xz,_Wake0)+Wake(i.positionWS.xz,_Wake1)+Wake(i.positionWS.xz,_Wake2)+Wake(i.positionWS.xz,_Wake3))*.7;
                half3 color=lerp(background,tint,.35+saturate(depth*.16));
                color=lerp(color,reflection,fresnel*.72)+spec*light.color+foam;
                return half4(color,.88);
            }
            ENDHLSL
        }
    }
}
