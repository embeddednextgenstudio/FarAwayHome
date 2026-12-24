// Curtain-wall glass with parallax interiors.
// UV0 = (bay index, floor index), UV1 = (bay width m, floor height m).
Shader "FAH/Cyber Tower Glass"
{
    Properties
    {
        _Tint("Glass tint", Color) = (0.10, 0.22, 0.30, 1)
        _Frame("Frame colour", Color) = (0.10, 0.12, 0.14, 1)
        _LitRatio("Lit room ratio", Range(0,1)) = 0.42
        _RoomDepth("Room depth (m)", Float) = 4.5
        _Glow("Interior glow", Float) = 1.35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Tint, _Frame;
            float _LitRatio, _RoomDepth, _Glow;
        CBUFFER_END
        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float2 cell:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; float2 cell:TEXCOORD3; float fog:TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
        Varyings Vert(Attributes i)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.uv = i.uv; o.cell = i.cell;
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + 1), f.x), f.y);
            }

            // Ray/box "interior mapping": draws a furnished room behind a flat pane.
            float3 Room(float2 uv, float2 cell, float3 dir, float3 T, float3 N)
            {
                float2 id = float2(floor(uv.x * 0.5), floor(uv.y));
                float3 size = float3(cell.x * 2, cell.y, _RoomDepth);
                float3 p = float3(frac(uv.x * 0.5) * size.x, frac(uv.y) * size.y, 0);
                float3 d = float3(dot(dir, T), dir.y, max(-dot(dir, N), 0.02));
                d.xy = (step(0, d.xy) * 2 - 1) * max(abs(d.xy), 0.0001);
                float3 t3 = (step(0, d) * size - p) / d;
                float t = min(t3.x, min(t3.y, t3.z));
                float3 h = p + d * t;

                float seed = Hash(id);
                float lit = step(1 - _LitRatio, Hash(id + 17.3));
                float3 lamp = seed < 0.55 ? float3(1.0, 0.72, 0.42) : seed < 0.85 ? float3(0.45, 0.82, 1.0) : float3(1.0, 0.25, 0.65);
                float3 col;
                if (t == t3.z)
                {
                    col = lerp(float3(0.22,0.2,0.19), float3(0.34,0.36,0.4), Hash(id + 3.1));
                    float shelf = step(h.x, size.x * (0.25 + seed * 0.3)) * step(h.y, size.y * 0.62);
                    col *= 1 - 0.55 * shelf;
                    float tv = step(abs(h.x - size.x * 0.7), 0.5) * step(abs(h.y - size.y * 0.45), 0.3) * step(0.6, Hash(id + 9));
                    col = lerp(col, float3(0.3, 0.9, 1.2), tv);
                }
                else if (t == t3.y)
                {
                    col = d.y > 0 ? float3(0.3, 0.3, 0.32) : float3(0.12, 0.08, 0.06);
                    if (d.y > 0) col += 2.0 * step(abs(h.x - size.x * 0.5), 0.55) * step(abs(h.z - size.z * 0.45), 0.18);
                }
                else col = float3(0.2, 0.19, 0.2);

                // Mid-room furniture / resident silhouette for extra parallax.
                float tm = size.z * 0.55 / d.z;
                float3 m = p + d * tm;
                float sofa = step(abs(m.x - size.x * (0.3 + 0.4 * Hash(id + 5))), 0.75) * step(m.y, 0.85) * step(0, m.y);
                float person = step(abs(m.x - size.x * Hash(id + 8)), 0.22) * step(m.y, 1.75) * step(0, m.y) * step(0.8, Hash(id + 11));
                if (tm < t) col = lerp(col, float3(0.035, 0.03, 0.04), saturate(sofa + person));

                float falloff = saturate(1 - h.z / (size.z * 1.6));
                return col * (lit > 0.5 ? lamp * _Glow * (0.45 + falloff) : float3(0.035, 0.05, 0.07));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N = normalize(i.normalWS);
                float3 T = normalize(cross(N, float3(0,1,0)));
                float3 dir = normalize(i.positionWS - GetCameraPositionWS());
                float2 f = frac(i.uv), id = floor(i.uv);
                float2 m = f * i.cell;                                  // metres inside pane
                float2 aa = max(fwidth(i.uv) * i.cell, 0.001);
                float2 edge = min(m, i.cell - m);
                float mullion = max(1 - smoothstep(0.05, 0.05 + aa.x, edge.x), 1 - smoothstep(0.07, 0.07 + aa.y, edge.y));
                float spandrel = 1 - smoothstep(0.62, 0.62 + aa.y, m.y); // opaque floor band
                float transom = 1 - smoothstep(0.02, 0.02 + aa.y, abs(m.y - i.cell.y * 0.78));

                // Each pane sits at a very slightly different angle, which breaks up reflections.
                float3 tilt = (float3(Hash(id), Hash(id + 31), Hash(id + 57)) - 0.5) * 0.035;
                float3 Ng = normalize(N + tilt);
                float3 R = reflect(dir, Ng);
                float4 enc = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, R, 0.6);
                float3 env = DecodeHDREnvironment(enc, unity_SpecCube0_HDR);
                env += lerp(float3(0.10,0.07,0.09), float3(0.07,0.14,0.24), saturate(R.y * 1.5 + 0.4)) * 0.6;
                float fresnel = 0.12 + 0.88 * pow(1 - saturate(dot(-dir, Ng)), 4);

                Light sun = GetMainLight();
                float spec = pow(saturate(dot(Ng, normalize(sun.direction - dir))), 380) * 3;

                float detail = saturate(1 - (max(aa.x, aa.y) - 0.25) * 2); // fade rooms far away
                float3 room = Room(i.uv, i.cell, dir, T, N);
                float3 farRoom = step(1 - _LitRatio, Hash(float2(floor(i.uv.x * 0.5), id.y) + 17.3)) * float3(0.4, 0.3, 0.22);
                room = lerp(farRoom, room, detail);
                float blind = step(0.72, Hash(id + 41)) * step(i.cell.y - m.y, Hash(id + 43) * 1.3);
                room *= 1 - blind * (0.55 + 0.25 * step(0.5, frac(m.y * 9)) * detail);

                float3 col = room * _Tint.rgb * 2.6 * (1 - fresnel) + env * fresnel * (0.55 + _Tint.rgb * 2) + spec * sun.color;

                // Weathering: vertical rain streaks and grime near the floor bands.
                float2 world = float2(i.uv.x * i.cell.x, i.uv.y * i.cell.y);
                float streak = Noise(world * float2(5.0, 0.22)) * Noise(world * float2(1.3, 0.8));
                col = lerp(col, float3(0.07,0.075,0.08), streak * 0.3);

                float3 light = SampleSH(N) + sun.color * saturate(dot(N, sun.direction));
                float seam = step(frac(m.x / i.cell.x * 3), 0.02);
                float3 metal = _Frame.rgb * (0.85 + 0.3 * Noise(world * float2(22, 3))) * (1 - 0.35 * seam);
                float3 frameCol = metal * light + env * 0.05 + spec * sun.color * 0.15;
                col = lerp(col, frameCol, saturate(max(max(mullion, spandrel), transom * 0.8)));
                // Thin floor-edge light on a few levels.
                float strip = step(Hash(float2(id.y, 7)), 0.16) * step(abs(m.y - 0.58), 0.025 + aa.y * 0.3);
                col += strip * float3(0.1, 1.6, 2.4);

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            half Depth(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            half4 Normals(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
