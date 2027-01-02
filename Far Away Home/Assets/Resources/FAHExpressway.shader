Shader "FarAwayHome/Expressway"
{
    Properties
    {
        _RoadTex ("Asphalt", 2D) = "white" {}
        [Normal] _RoadNormal ("Asphalt normal", 2D) = "bump" {}
        [HideInInspector] _Fleet ("Fleet", Float) = 0
        [HideInInspector] _SrcBlend ("Source", Float) = 1
        [HideInInspector] _DstBlend ("Destination", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            Blend [_SrcBlend] [_DstBlend]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RoadTex);
            float _Fleet;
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
                half4 color : COLOR;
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
                o.color = v.color;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                Light sun = GetMainLight();
                if (_Fleet > .5)
                {
                    half3 n = normalize(i.normal);
                    half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                    half3 reflected = reflect(-eye,n);
                    half3 sky = lerp(half3(.33,.22,.17),half3(.38,.57,.76),saturate(reflected.y*.7+.45));
                    half fresnel = pow(1-saturate(dot(n,eye)),4);
                    half3 lit = i.color.rgb * (max(SampleSH(n),half3(.22,.24,.26)) +
                        sun.color*saturate(dot(n,sun.direction)));
                    half shine = pow(saturate(dot(n,normalize(sun.direction+eye))),48);
                    half glass = step(i.color.r,.09)*step(.12,i.color.b)*step(i.color.b,.21);
                    lit += sky * (.045+.24*fresnel+glass*.41) + sun.color*shine*.42;
                    lit += i.color.rgb * saturate((i.color.r-.85)*5) * .67;
                    return half4(MixFog(lit,i.fog),1);
                }
                float2 roadUV = i.world.xz / 4.5;
                float district = smoothstep(770,910,i.world.x)*(1-smoothstep(1330,1480,i.world.x));
                float2 detailUV = float2(roadUV.x + roadUV.y*.37,roadUV.y - roadUV.x*.37);
                half3 pavement = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,roadUV).rgb;
                half3 wear = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,detailUV*.22).rgb;
                pavement = lerp(pavement,wear,.33);
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_RoadNormal,sampler_RoadNormal,roadUV));
                half road = step(i.uv.x,-.5);
                half3 normal = normalize(i.normal + road * half3(bump.x,0,bump.y)*.65);
                half3 light = max(half3(.16,.19,.22), SampleSH(normal));
                light += sun.color * saturate(dot(normal,sun.direction));
                half3 color = i.color.rgb * light * lerp(1, .48 + pavement*2.7, road);
                color *= lerp(1,lerp(half3(1.13,1.04,.92),half3(.91,1.03,1.18),district),road);
                float2 wallUV = (i.world.xz + i.world.y*float2(.37,.83))*.28;
                half3 wallWear = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,wallUV).rgb;
                color *= lerp(.84+wallWear*.72,1,road);
                float seed = frac(sin(dot(floor(i.world.xz/48),float2(12.73,49.18)))*4273.5);
                float2 facadeUV = i.uv * float2(.8+seed*.5,1.1-seed*.24);
                float2 cell = abs(frac(facadeUV)-.5);
                float2 pixel = fwidth(facadeUV);
                float window = 1-smoothstep(.31,.38,cell.x);
                window *= 1-smoothstep(.23,.31,cell.y);
                window *= 1-smoothstep(.21,.62,max(pixel.x,pixel.y));
                float activity = frac(sin(dot(floor(facadeUV)+seed*52,float2(12.73,49.18)))*4273.5);
                half3 glass = half3(.06,.13,.14)*light + lerp(half3(.78,.49,.21),half3(.19,.57,.72),seed)*step(.81,activity);
                color = lerp(color,glass,window*(1-road));
                color += i.color.rgb * saturate((i.color.r-.68)*2.8) * .46;
                color += i.color.rgb * saturate((i.color.b-.72)*4) * .7;
                return half4(MixFog(color,i.fog),i.color.a);
            }
            ENDHLSL
        }
    }
}
