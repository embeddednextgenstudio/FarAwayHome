Shader "FarAwayHome/Expressway"
{
    Properties
    {
        _RoadTex ("Asphalt", 2D) = "white" {}
        [Normal] _RoadNormal ("Asphalt normal", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RoadTex);
            SAMPLER(sampler_RoadTex);
            TEXTURE2D(_RoadNormal);
            SAMPLER(sampler_RoadNormal);

            struct Input
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half fog : TEXCOORD2;
                half3 color : COLOR;
                float3 world : TEXCOORD3;
            };
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                o.position = TransformObjectToHClip(v.position);
                o.world = TransformObjectToWorld(v.position);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.fog = ComputeFogFactor(o.position.z);
                o.uv = v.uv;
                o.color = v.color.rgb;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                Light sun = GetMainLight();
                float2 roadUV = i.world.xz / 4.5;
                half3 pavement = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,roadUV).rgb;
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_RoadNormal,sampler_RoadNormal,roadUV));
                half road = step(i.uv.x,-.5);
                half3 normal = normalize(i.normal + road * half3(bump.x,0,bump.y)*.65);
                half3 light = max(half3(.09,.12,.12), SampleSH(normal));
                light += sun.color * saturate(dot(normal,sun.direction));
                half3 color = i.color * light * lerp(1, .48 + pavement*2.7, road);
                float2 cell = abs(frac(i.uv)-.5);
                float2 pixel = fwidth(i.uv);
                float window = 1-smoothstep(.31,.38,cell.x);
                window *= 1-smoothstep(.23,.31,cell.y);
                window *= 1-smoothstep(.21,.62,max(pixel.x,pixel.y));
                float activity = frac(sin(dot(floor(i.uv),float2(12.73,49.18)))*4273.5);
                half3 glass = half3(.06,.13,.14)*light + half3(.78,.49,.21)*step(.81,activity);
                color = lerp(color,glass,window*(1-road));
                color += i.color * saturate((i.color.r-.68)*2.8) * .46;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
