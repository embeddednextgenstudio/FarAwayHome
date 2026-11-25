Shader "Far Away Home/Anime Sci-Fi World"
{
    Properties
    {
        _BaseMap("Albedo", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _EmissionMap("Emission", 2D) = "white" {}
        [HDR] _EmissionColor("Emission color", Color) = (0,0,0,1)
        _Cutoff("Cutout threshold", Range(0,1)) = .5
        _Cull("Cull", Float) = 2
        _Metallic("Metal", Range(0,1)) = 0
        _Smoothness("Highlight", Range(0,1)) = .4
        _GroundStyle("Painted ground", Range(0,1)) = 0
        _FacadeStyle("Facade treatment", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _EmissionColor;
        half _Cutoff, _Cull, _Metallic, _Smoothness, _GroundStyle, _FacadeStyle;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float2 lightmapUV : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD3;
            DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings SurfaceVertex(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            o.fog = ComputeFogFactor(o.positionCS.z);
            OUTPUT_LIGHTMAP_UV(input.lightmapUV, unity_LightmapST, o.lightmapUV);
            OUTPUT_SH(o.normalWS, o.vertexSH);
            return o;
        }

        half4 SampleSurface(float2 uv)
        {
            half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
            #if defined(_ALPHATEST_ON)
                clip(base.a - _Cutoff);
            #endif
            return base;
        }

        half3 PaintedTerrain(half3 base, float3 position, half3 normal)
        {
            if (_GroundStyle < .01h) return base;
            float2 p = position.xz;
            float broad = sin(dot(p,float2(.17,.073)) + sin(dot(p,float2(.045,-.052))) * 1.2);
            float strata = sin(dot(p,float2(.55,-.92)) + broad * 1.16);
            float wash = smoothstep(-.38,.02,broad) * .065 - smoothstep(.49,.75,-broad) * .046;
            float brush = smoothstep(.49,.80,strata) * .024;
            half relief = saturate(abs(normal.y) * 1.7);
            return base * (1 + _GroundStyle * relief * (wash + brush) * half3(1.1,.84,.64));
        }

        float3 _LightDirection, _LightPosition;
        Varyings ShadowVertex(Attributes input)
        {
            Varyings o = SurfaceVertex(input);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDir = normalize(_LightPosition - o.positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
            o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, lightDir)));
            return o;
        }

        half4 DepthFragment(Varyings i) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i);
            #if defined(_ALPHATEST_ON)
                SampleSurface(i.uv);
            #endif
            return 0;
        }
        ENDHLSL

        Pass
        {
            Name "Painted Cel"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment CelFragment
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            half4 CelFragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 surface = SampleSurface(i.uv);
                half3 n = NormalizeNormalPerPixel(i.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadow = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    float4 shadow = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light sun = GetMainLight(shadow);
                half exposure = (dot(n,sun.direction) * .5 + .5) * sun.shadowAttenuation;
                half mid = smoothstep(.35,.45,exposure);
                half bright = smoothstep(.67,.74,exposure);
                half value = dot(surface.rgb,half3(.2126,.7152,.0722));
                half3 dye = max(0,lerp(value.xxx,surface.rgb,1.07));
                half3 pigment = PaintedTerrain(dye,i.positionWS,n) * lerp(.93,1.045,smoothstep(.18,.50,value));
                half3 bounce = SAMPLE_GI(i.lightmapUV, i.vertexSH, n);
                half3 coolShadow = half3(.11,.14,.21);
                half3 graded = coolShadow + bounce * .68;
                float horizontal = abs(n.x) > abs(n.z) ? i.positionWS.z : i.positionWS.x;
                if (_FacadeStyle == 1 && abs(n.y) < .65)
                {
                    float tier = frac(i.positionWS.y / 8.25);
                    float cell = frac(horizontal * .23);
                    float soften = clamp(fwidth(cell) * .64,.015,.08);
                    half mullion = 1 - smoothstep(.025,.06 + soften,min(cell,1-cell));
                    half bands = smoothstep(.12,.24,tier) * (1-smoothstep(.69,.86,tier));
                    half reflection = smoothstep(.18,.88,n.y*.42 + view.y*.6 + .38);
                    pigment *= 1 + bands*.14 - mullion*.13;
                    graded += half3(.10,.145,.18) + reflection*half3(.045,.06,.08);
                }
                graded += sun.color * (.37 * mid + .44 * bright);

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light local = GetAdditionalLight(lightIndex,i.positionWS);
                        half level = saturate(dot(n,local.direction)) * local.distanceAttenuation;
                        graded += local.color * (level * .7 + smoothstep(.15,.29,level) * .13);
                    LIGHT_LOOP_END
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    graded += VertexLighting(i.positionWS,n) * .67;
                #endif

                half facing = 1 - saturate(dot(n,view));
                half rim = smoothstep(.74,.88,facing) * (1 - _GroundStyle * .9);
                half edgeLight = saturate(dot(n,sun.direction) * 2) * sun.shadowAttenuation;
                half spec = saturate(dot(n,SafeNormalize(view + sun.direction)));
                half gloss = smoothstep(lerp(.70,.91,_Smoothness),lerp(.76,.96,_Smoothness),spec);
                half3 color = pigment * graded + rim * edgeLight * (.047 + _Metallic * .11) * sun.color;
                color += gloss * edgeLight * _Smoothness * (.06 + _Metallic * .15) * sun.color;
                #if defined(_EMISSION)
                    half3 emission = SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,i.uv).rgb * _EmissionColor.rgb;
                    if (_FacadeStyle == 2)
                    {
                        float row = floor((i.positionWS.y + 1.20) / 2.75);
                        float column = floor(horizontal * .32);
                        half varied = frac(sin(dot(float2(row,column),float2(17.19,67.05)))*1067.53);
                        half strength = lerp(.23,.72,smoothstep(.16,.84,varied));
                        half neutral = dot(emission,half3(.21,.72,.07));
                        emission = lerp(emission,neutral*half3(1,.88,.71),.24) * strength;
                        color *= .58 + strength*.38;
                    }
                    color += emission;
                #endif
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex SurfaceVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex SurfaceVertex
            #pragma fragment DepthNormals
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 DepthNormals(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #if defined(_ALPHATEST_ON)
                    SampleSurface(i.uv);
                #endif
                float3 n = NormalizeNormalPerPixel(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * .5 + .5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
    }
}
