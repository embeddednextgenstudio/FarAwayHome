Shader "FarAwayHome/Character/Masked Lit"
{
    Properties
    {
        [MainColor] _BaseColor("Overall tint", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Base map",2D)="white"{}
        _MaskMode("Material mask mode", Float)=0
        _BaseColorMap("Armor base texture",2D)="white"{}
        _NormalMap("Armor normal",2D)="bump"{}
        _MetallicAOSmoothness("Armor metallic/AO/smoothness",2D)="white"{}
        _Mask_1("Armor color mask 1",2D)="black"{}
        _Mask_2("Armor color mask 2",2D)="black"{}
        _Color1("Armor color 1",Color)=(1,1,1,1)
        _Color2("Armor color 2",Color)=(1,1,1,1)
        _Color3("Armor color 3",Color)=(1,1,1,1)
        _Color4("Armor color 4",Color)=(1,1,1,1)
        _Color5("Armor dirt color",Color)=(.2,.2,.2,1)
        _Color6("Armor color 6",Color)=(0,0,0,1)
        _Dirtintensity("Armor dirt strength",Range(0,1))=.1
        _Color("Soldier base tint",Color)=(1,1,1,1)
        _MainTex("Soldier albedo",2D)="white"{}
        _BumpMap("Soldier normal",2D)="bump"{}
        _BumpScale("Normal strength",Float)=1
        _MetallicGlossMap("Soldier metallic/smoothness",2D)="black"{}
        _Metallic("Metallic factor",Range(0,1))=0
        _Glossiness("Smoothness factor",Range(0,2))=1
        _ColorMask("Soldier color mask",2D)="black"{}
        _MaskedColorA("Soldier red mask tint",Color)=(1,0,0,1)
        _MaskedColorB("Soldier green mask tint",Color)=(0,1,0,1)
        _MaskedColorC("Soldier blue mask tint",Color)=(0,0,1,1)
        _EmissionMap("Emission map",2D)="black"{}
        [HDR] _Emissioncolor("Armor emission",Color)=(0,0,0,1)
        [HDR] _EmissionColor("Soldier emission",Color)=(0,0,0,1)
        _Emission("Armor emission toggle",Float)=1
        _EmissionFactor("Soldier emission factor",Float)=1
        [HideInInspector] _Cutoff("Cutoff",Float)=.5
        [HideInInspector] _Surface("Surface",Float)=0
        [HideInInspector] _Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseColorMap);SAMPLER(sampler_BaseColorMap);
            TEXTURE2D(_NormalMap);SAMPLER(sampler_NormalMap);
            TEXTURE2D(_MetallicAOSmoothness);SAMPLER(sampler_MetallicAOSmoothness);
            TEXTURE2D(_Mask_1);SAMPLER(sampler_Mask_1);
            TEXTURE2D(_Mask_2);SAMPLER(sampler_Mask_2);
            TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap);SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap);SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_ColorMask);SAMPLER(sampler_ColorMask);
            TEXTURE2D(_EmissionMap);SAMPLER(sampler_EmissionMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor,_Color1,_Color2,_Color3,_Color4,_Color5,_Color6,_Color;
                half4 _MaskedColorA,_MaskedColorB,_MaskedColorC,_Emissioncolor,_EmissionColor;
                float4 _MainTex_ST;
                half _MaskMode,_Dirtintensity,_BumpScale,_Metallic,_Glossiness,_Emission,_EmissionFactor;
            CBUFFER_END

            struct A { float3 positionOS:POSITION;float3 normalOS:NORMAL;float4 tangentOS:TANGENT;float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;half4 tangentWS:TEXCOORD2;float2 uv:TEXCOORD3;half fog:TEXCOORD4; };
            V Vert(A input)
            {
                V o;
                VertexPositionInputs pos=GetVertexPositionInputs(input.positionOS);
                VertexNormalInputs n=GetVertexNormalInputs(input.normalOS,input.tangentOS);
                o.positionCS=pos.positionCS;o.positionWS=pos.positionWS;o.normalWS=n.normalWS;
                o.tangentWS=half4(n.tangentWS,input.tangentOS.w*GetOddNegativeScale());
                o.uv=input.uv;o.fog=ComputeFogFactor(pos.positionCS.z);return o;
            }
            half4 Frag(V i):SV_Target
            {
                SurfaceData surface=(SurfaceData)0;
                surface.alpha=1; surface.occlusion=1;
                if(_MaskMode<.5)
                {
                    half3 a=SAMPLE_TEXTURE2D(_Mask_1,sampler_Mask_1,i.uv).rgb;
                    half3 b=SAMPLE_TEXTURE2D(_Mask_2,sampler_Mask_2,i.uv).rgb;
                    half3 tint=lerp(lerp(lerp(_Color1.rgb,_Color2.rgb,a.g),_Color3.rgb,a.b),_Color4.rgb,a.r);
                    tint=lerp(tint,SAMPLE_TEXTURE2D(_BaseColorMap,sampler_BaseColorMap,i.uv).rgb,b.r);
                    tint=lerp(lerp(tint,_Color5.rgb,_Dirtintensity*b.g),_Color6.rgb,b.b);
                    half4 packed=SAMPLE_TEXTURE2D(_MetallicAOSmoothness,sampler_MetallicAOSmoothness,i.uv);
                    surface.albedo=tint*_BaseColor.rgb;surface.metallic=packed.r;surface.occlusion=packed.g;surface.smoothness=packed.a;
                    surface.normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,i.uv),_BumpScale);
                    surface.emission=SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,i.uv).rgb*_Emissioncolor.rgb*_Emission;
                }
                else
                {
                    float2 uv=TRANSFORM_TEX(i.uv,_MainTex);
                    half3 tint=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb*_Color.rgb;
                    half3 mask=SAMPLE_TEXTURE2D(_ColorMask,sampler_ColorMask,uv).rgb;
                    half3 masked=_MaskedColorA.rgb*mask.r+_MaskedColorB.rgb*mask.g+tint*_MaskedColorC.rgb*mask.b;
                    surface.albedo=lerp(tint,masked,saturate(mask.r+mask.g+mask.b))*_BaseColor.rgb;
                    half4 packed=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,uv);
                    surface.metallic=saturate(_Metallic*packed.r);surface.smoothness=saturate(_Glossiness*packed.a);
                    surface.normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv),_BumpScale);
                    surface.emission=SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,uv).rgb*_EmissionColor.rgb*_EmissionFactor;
                }
                half3 normal=normalize(i.normalWS),tangent=normalize(i.tangentWS.xyz);
                half3 bitangent=cross(normal,tangent)*i.tangentWS.w;
                InputData input=(InputData)0;
                input.positionWS=i.positionWS;
                input.normalWS=NormalizeNormalPerPixel(TransformTangentToWorld(surface.normalTS,half3x3(tangent,bitangent,normal)));
                input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord=TransformWorldToShadowCoord(i.positionWS);
                input.bakedGI=SampleSH(input.normalWS);
                input.vertexLighting=VertexLighting(i.positionWS,input.normalWS);
                input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask=half4(1,1,1,1);
                half4 color=UniversalFragmentPBR(input,surface);
                color.rgb=MixFog(color.rgb,i.fog);return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    FallBack Off
}
