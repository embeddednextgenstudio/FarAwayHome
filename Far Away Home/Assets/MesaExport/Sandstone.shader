Shader "Far Away Home/Eroded Sandstone"
{
    Properties
    {
        [MainTexture] _BaseMap("Mesa weathering", 2D) = "white" {}
        [MainColor] _BaseColor("Sandstone tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Mesa normals", 2D) = "bump" {}
        _BumpScale("Weathering strength", Range(0,2)) = 1
        [NoScaleOffset] _DetailAlbedoMap("Noise / joints / beds / grit", 2D) = "gray" {}
        _DetailAlbedoMapScale("Rock relief", Range(0,2)) = 1
        _DetailNormalMapScale("Ledge strength", Range(0,1)) = 1
        _Smoothness("Smoothness", Range(0,1)) = 0.1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

        // Continuous world coordinates keep duplicated vertices together at UV seams.
        float3 Terrace(float3 vertex)
        {
            float3 p = TransformObjectToWorld(vertex);
            float2 drift = SAMPLE_TEXTURE2D_LOD(_DetailAlbedoMap,sampler_DetailAlbedoMap,p.xz/185,2).ra - .5;
            float y = p.y + drift.x*6 + p.z*.028;
            float ledge = sin(y*.46 + .65*sin(y*.19)) + .29*sin(y*.91);
            float2 shear = SAMPLE_TEXTURE2D_LOD(_DetailAlbedoMap,sampler_DetailAlbedoMap,p.xz/69 + y*.002,3).rg - .5;
            float strength = smoothstep(1,16,p.y)*_DetailNormalMapScale;
            p += float3(shear.x*3.4, -ledge*1.35, shear.y*3.4)*strength;
            return TransformWorldToObject(p);
        }
        ENDHLSL
        Pass
        {
            Name "Sandstone"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RockVertex
            #pragma fragment RockFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define _NORMALMAP 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            Varyings RockVertex(Attributes v)
            {
                v.positionOS.xyz = Terrace(v.positionOS.xyz);
                return LitPassVertex(v);
            }

            float4 Rock(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_DetailAlbedoMap,sampler_DetailAlbedoMap,uv);
            }

            half4 RockFragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.positionWS;
                float3 n = normalize(i.normalWS);
                float3 w = n*n;
                w *= w;
                w /= dot(w,1.0.xxx);
                float weather = Rock(p.xz/185).r-.5;
                float y = p.y + weather*6 + p.z*.028;
                float3 q = float3(p.x,y,p.z);
                float4 blocks = Rock(q.zy/float2(97,158))*w.x + Rock(q.xy/float2(97,158))*w.z + Rock(q.xz/97)*w.y;
                float4 chips = Rock(q.zy/21)*w.x + Rock(q.xy/21)*w.z + Rock(q.xz/21)*w.y;
                float4 beds = Rock(float2((p.x+p.z)*.003,(y+.85*blocks.r+.24*chips.r)/83));
                float ash = smoothstep(.38,.93,n.y);
                float layer = (beds.b-.5)*(1-ash)*(.52+.92*blocks.r);
                float joint = blocks.g-.53;
                float fine = chips.g + chips.r + chips.a - 1.53;
                float height = layer*.52 + joint*1.46 + blocks.r*.67 + fine*.17;

                InputData lighting;
                half3 normalTS = SampleNormal(i.uv,TEXTURE2D_ARGS(_BumpMap,sampler_BumpMap),_BumpScale*.65);
                InitializeInputData(i,normalTS,lighting);
                // Convert filtered height derivatives to a surface gradient in metres.
                float3 dx = ddx(p), dy = ddy(p);
                float3 a = cross(dy,n), b = cross(n,dx);
                float det = dot(dx,a);
                float3 gradient = (a*ddx(height)+b*ddy(height))*sign(det)/max(abs(det),1e-6);
                float3 face = normalize(cross(dy,dx));
                face *= sign(dot(face,n));
                lighting.normalWS = normalize(lerp(lighting.normalWS,face,.31) - gradient*_DetailAlbedoMapScale*rsqrt(1+dot(gradient,gradient)));
                InitializeBakedGIData(i,lighting);
                // Retain sky brightness while limiting saturated indirect light on dry rock.
                lighting.bakedGI = lerp(lighting.bakedGI, Luminance(lighting.bakedGI).xxx, .67);

                float source = dot(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb,float3(.5,.4,.1));
                float dust = saturate(.32 + layer*1.14 + weather*.42 + ash*.67 + (blocks.r-.5)*.4);
                half3 stone = lerp(half3(.245,.091,.045),half3(.58,.338,.18),dust);
                float value = clamp(.58+source*1.55+layer*.36+joint*.58+(blocks.r-.5)*.42+fine*.32,.25,1.55);
                SurfaceData s = (SurfaceData)0;
                s.albedo = stone*value*_BaseColor.rgb;
                s.smoothness = _Smoothness;
                s.occlusion = saturate(.93 + joint*.68 + layer*.33);
                s.alpha = 1;
                half4 col = UniversalFragmentPBR(lighting,s);
                half reflected = Luminance(col.rgb);
                col.rgb = lerp(col.rgb, reflected * half3(1.38,.93,.72), .55 * saturate((col.g-col.r*.62)/max(reflected,.001)));
                col.rgb = MixFog(col.rgb,lighting.fogCoord);
                return col;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RockVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            Varyings RockVertex(Attributes v)
            {
                v.positionOS.xyz = Terrace(v.positionOS.xyz);
                return ShadowPassVertex(v);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RockVertex
            #pragma fragment DepthOnlyFragment
            
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            Varyings RockVertex(Attributes v)
            {
                v.position.xyz = Terrace(v.position.xyz);
                return DepthOnlyVertex(v);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RockVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            Varyings RockVertex(Attributes v)
            {
                v.positionOS.xyz = Terrace(v.positionOS.xyz);
                return DepthNormalsVertex(v);
            }
            ENDHLSL
        }
    }
}
