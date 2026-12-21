Shader "FarAwayHome/Brushed equipment"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color)=(.3,.33,.36,1)
        _Metallic("Metal",Range(0,1))=.12
        _Smoothness("Finish",Range(0,1))=.4
        [HDR] _EmissionColor("Illumination",Color)=(0,0,0,0)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _EmissionColor;
                half _Metallic, _Smoothness;
            CBUFFER_END
            struct V {float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1;};
            V Vert(float3 p:POSITION,float3 n:NORMAL)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                InputData d=(InputData)0;
                d.positionWS=i.world;
                d.normalWS=NormalizeNormalPerPixel(i.normal);
                d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                d.shadowCoord=TransformWorldToShadowCoord(i.world);
                d.bakedGI=SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                d.shadowMask=half4(1,1,1,1);
                SurfaceData s=(SurfaceData)0;
                s.albedo=_BaseColor.rgb;
                s.occlusion=1;s.alpha=1;
                s.normalTS=half3(0,0,1);
                s.metallic=_Metallic;s.smoothness=_Smoothness;
                half rim=pow(1-saturate(dot(d.normalWS,d.viewDirectionWS)),4);
                s.emission=_EmissionColor.rgb + rim*half3(.036,.073,.092);
                return UniversalFragmentPBR(d,s);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    Fallback "Universal Render Pipeline/Lit"
}
