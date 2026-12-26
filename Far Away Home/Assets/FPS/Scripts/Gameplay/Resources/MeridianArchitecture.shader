Shader "Far Away Home/Meridian Architecture"
{
    Properties
    {
        [HDR] _EmissionColor("Signage", Color) = (1,1,1,1)
        [HDR] _ServiceColor("Service lights", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _EmissionColor;
            float4 _ServiceColor;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 color : COLOR;
                float2 panel : TEXCOORD2;
                float fog : TEXCOORD3;
            };
            Varyings Vert(float3 p : POSITION, float3 normal : NORMAL, float4 color : COLOR, float2 panel : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                o.panel = panel;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                InputData input = (InputData)0;
                input.positionWS = i.world;
                input.normalWS = n;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord = TransformWorldToShadowCoord(i.world);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                input.bakedGI = SampleSH(n);
                SurfaceData s = (SurfaceData)0;
                s.albedo = i.color.rgb;
                s.smoothness = .49;
                s.metallic = .37;
                s.occlusion = 1;
                s.alpha = 1;
                // Alpha identifies metal, glass, neon or the secondary service circuit.
                if (i.color.a > .2 && i.color.a < .5)
                {
                    float2 cell = floor(i.panel);
                    float2 uv = frac(i.panel);
                    float random = frac(52.982 * frac(dot(cell + floor(i.world.xz/48),float2(.06711,.005837))));
                    float2 edge = min(uv,1-uv);
                    float2 aa = max(fwidth(i.panel),.002);
                    float2 pane = smoothstep(float2(.035,.075),float2(.035,.075)+aa,edge);
                    float glass = pane.x*pane.y;
                    float stripe = smoothstep(.7,.74,uv.y)*smoothstep(.96,.91,uv.y);
                    float3 room = lerp(float3(1,.57,.23),float3(.22,.74,.96),step(.84,random));
                    s.albedo = lerp(float3(.025,.035,.045),i.color.rgb*(.64+.65*random),glass);
                    s.smoothness = .83;
                    s.metallic = .55;
                    s.emission = glass*(.035*i.color.rgb + room*step(.69,random)*(.22+.55*stripe));
                }
                if (i.color.a > .5)
                {
                    s.emission = i.color.rgb*(i.color.a>.9 ? _ServiceColor.rgb : _EmissionColor.rgb);
                    s.albedo *= .18;
                }
                half4 result = UniversalFragmentPBR(input,s);
                result.rgb = MixFog(result.rgb,i.fog);
                return result;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
