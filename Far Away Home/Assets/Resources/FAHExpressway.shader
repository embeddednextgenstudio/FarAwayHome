Shader "FarAwayHome/Expressway"
{
    Properties
    {
        _RoadTex ("Asphalt", 2D) = "white" {}
        [Normal] _RoadNormal ("Asphalt normal", 2D) = "bump" {}
        [HideInInspector] _Fleet ("Fleet", Float) = 0
        [HideInInspector] _Regolith ("Regolith", Float) = 0
        [HideInInspector] _SrcBlend ("Source", Float) = 1
        [HideInInspector] _DstBlend ("Destination", Float) = 0
        [HideInInspector] _DepthWrite ("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_DepthWrite]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RoadTex);
            float _Fleet;
            float _Regolith;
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
                o.uv = _Fleet > 1.5 ? v.position.xz : v.uv;
                o.color = v.color;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                if (_Fleet > 1.5)
                {
                    half2 edge = abs(i.uv);
                    half footprint = 1-smoothstep(.35,1,length(edge*edge));
                    return half4(.007,.009,.014,footprint*.57);
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                sun.color *= lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(i.world));
                if (_Regolith > .5)
                {
                    half3 n = normalize(i.normal);
                    half slope = smoothstep(.12,.62,1-abs(n.y));
                    float2 sandUV = i.world.xz / 11;
                    half3 sand = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,sandUV).rgb;
                    half3 cliffX = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,i.world.zy/float2(18,6)).rgb;
                    half3 cliffZ = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,i.world.xy/float2(18,6)).rgb;
                    half3 rock = lerp(cliffZ,cliffX,abs(n.x)/max(.001,abs(n.x)+abs(n.z)));
                    half dune = Luminance(SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,i.world.xz/137).rgb);
                    half3 ripple = UnpackNormal(SAMPLE_TEXTURE2D(_RoadNormal,sampler_RoadNormal,sandUV));
                    n = normalize(n+half3(ripple.x,0,ripple.y)*(.38*(1-slope)));
                    half3 albedo = lerp(sand,rock*half3(.69,.75,.83),slope);
                    albedo *= clamp(.72+1.5*dune,.76,1.3);
                    half3 terrain = albedo*(max(SampleSH(n),half3(.16,.15,.14))+sun.color*saturate(dot(n,sun.direction)));
                    return half4(MixFog(terrain,i.fog),1);
                }
                if (_Fleet > .5)
                {
                    half3 n = normalize(i.normal);
                    half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                    half3 reflected = reflect(-eye,n);
                    half glass = step(i.color.r,.09)*step(.12,i.color.b)*step(i.color.b,.21);
                    half3 sky = GlossyEnvironmentReflection(reflected,i.world,lerp(.44h,.13h,glass),1.0h,
                        GetNormalizedScreenSpaceUV(i.position));
                    half fresnel = pow(1-saturate(dot(n,eye)),4);
                    half3 lit = i.color.rgb * (max(SampleSH(n),half3(.22,.24,.26)) +
                        sun.color*saturate(dot(n,sun.direction)));
                    half shine = pow(saturate(dot(n,normalize(sun.direction+eye))),48);
                    lit += sky * (.055+.32*fresnel+glass*.54) + sun.color*shine*.42;
                    lit += i.color.rgb * saturate((i.color.r-.85)*5) * .67;
                    return half4(MixFog(lit,i.fog),1);
                }
                float2 roadUV = i.world.xz / 4.5;
                float district = smoothstep(770,910,i.world.x)*(1-smoothstep(1330,1480,i.world.x));
                float2 detailUV = float2(roadUV.x + roadUV.y*.37,roadUV.y - roadUV.x*.37);
                half3 pavement = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,roadUV).rgb;
                half3 wear = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,detailUV*.22).rgb;
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_RoadNormal,sampler_RoadNormal,roadUV));
                half road = step(i.uv.x,-.5);
                half3 normal = normalize(i.normal + road * half3(bump.x,0,bump.y)*.65);
                half3 light = max(half3(.16,.19,.22), SampleSH(normal));
                light += sun.color * saturate(dot(normal,sun.direction));
                if (road > .5)
                {
                    half grain = Luminance(pavement);
                    half polish = smoothstep(.055,.21,Luminance(wear));
                    half3 base = i.color.rgb * clamp(.29 + grain*2.55,.32,1.08);
                    base *= lerp(half3(1.04,.98,.93),half3(.88,.96,1.04),district);
                    half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                    half grazing = pow(1-saturate(dot(normal,view)),5);
                    half spec = pow(saturate(dot(normal,SafeNormalize(view+sun.direction))),lerp(16,54,polish));
                    half3 asphalt = base * light * lerp(.92,1.06,polish);
                    asphalt += sun.color * spec * (.025+.085*polish) * saturate(dot(normal,sun.direction));
                    asphalt += max(SampleSH(half3(0,1,0)),0)*grazing*(.06+.16*polish);
                    asphalt = lerp(asphalt,base*half3(.42,.48,.56)+asphalt*.14,i.uv.y);
                    return half4(MixFog(asphalt,i.fog),i.color.a);
                }
                half3 color = i.color.rgb * light;
                float2 wallUV = (i.world.xz + i.world.y*float2(.37,.83))*.28;
                half3 wallWear = SAMPLE_TEXTURE2D(_RoadTex,sampler_RoadTex,wallUV).rgb;
                color *= .84+wallWear*.72;
                float seed = frac(sin(dot(floor(i.world.xz/48),float2(12.73,49.18)))*4273.5);
                float2 facadeUV = i.uv * float2(.8+seed*.5,1.1-seed*.24);
                float2 cell = abs(frac(facadeUV)-.5);
                float2 pixel = fwidth(facadeUV);
                float window = 1-smoothstep(.31,.38,cell.x);
                window *= 1-smoothstep(.23,.31,cell.y);
                window *= 1-smoothstep(.21,.62,max(pixel.x,pixel.y));
                float activity = frac(sin(dot(floor(facadeUV)+seed*52,float2(12.73,49.18)))*4273.5);
                half3 glass = half3(.06,.13,.14)*light + lerp(half3(.78,.49,.21),half3(.19,.57,.72),seed)*step(.81,activity);
                // Shade the inside edge of each opening and catch sky on the sill.
                float2 pane = frac(facadeUV);
                half resolved = step(.00001,max(pixel.x,pixel.y))*(1-smoothstep(.055,.25,max(pixel.x,pixel.y)));
                glass *= 1-resolved*.42*smoothstep(.59,.78,pane.y);
                half sill = (1-smoothstep(.014,.045,abs(pane.y-.19))) * resolved;
                color *= 1 + sill*.35 - resolved*.2*(1-smoothstep(.02,.09,pane.y));
                color = lerp(color,glass,window);
                color += i.color.rgb * saturate((i.color.r-.68)*2.8) * .46;
                color += i.color.rgb * saturate((i.color.b-.72)*4) * .7;
                // Bright, upward-facing road paint picks up aggregate through the pigment.
                half paint = step(.75,i.color.r)*step(.93,i.normal.y);
                color *= lerp(1,.68+.32*smoothstep(.03,.18,Luminance(pavement)),paint);
                return half4(MixFog(color,i.fog),i.color.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma fragment Depth
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct Vertex
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            float4 Cast(Vertex v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = TransformObjectToWorld(v.position);
                float3 n = TransformObjectToWorldNormal(v.normal);
                float3 dir = _LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    dir = normalize(_LightPosition-p);
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,dir)));
            }
            half4 Depth() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
