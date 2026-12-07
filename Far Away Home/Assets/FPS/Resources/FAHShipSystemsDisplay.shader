Shader "FarAwayHome/Ship/Live systems display"
{
    Properties { _Accent("Display tint", Color) = (.18,.71,.83,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Accent;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                return o;
            }
            float Line(float2 p, float2 a, float2 b)
            {
                float2 d = b - a;
                float h = saturate(dot(p-a,d) / dot(d,d));
                return 1 - smoothstep(.003,.010,length(p-a-d*h));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float2 grid = abs(frac(p * float2(20,12) + .5) - .5);
                float lines = (1-smoothstep(.02,.055,min(grid.x,grid.y))) * .048;
                float2 q = p - float2(.32,.43);
                q.x *= 1.65;
                float wobble = sin(_Time.y * .57) * .19;
                q = mul(float2x2(cos(wobble),-sin(wobble),sin(wobble),cos(wobble)),q);
                float ship = 0;
                ship += Line(q,float2(0,.27),float2(-.21,-.19));
                ship += Line(q,float2(0,.27),float2(.21,-.19));
                ship += Line(q,float2(-.21,-.19),float2(-.072,-.14));
                ship += Line(q,float2(.21,-.19),float2(.072,-.14));
                ship += Line(q,float2(-.072,-.14),float2(.072,-.14));
                ship += Line(q,float2(0,.20),float2(0,-.17))*.7;
                ship += Line(q,float2(-.13,-.04),float2(.13,-.04))*.65;
                float scan = 1-smoothstep(.01,.08,abs(p.y-frac(_Time.y*.29)));
                float region = step(.60,p.x) * step(p.x,.92) * step(.13,p.y) * step(p.y,.62);
                float bar = step(frac((p.x-.61)*26),.65)*step(p.y,.15+.42*(.55+.45*sin(floor(p.x*26)*.62+_Time.y*1.7)));
                float trace = 1-smoothstep(.005,.021,abs(p.y-(.29+.10*sin(p.x*45+_Time.y*2))));
                float display = lines + min(ship,1.3)*(.57+scan*.44) + region * (bar*.21+trace*.32);
                display += scan * .052;
                return half4(half3(.009,.02,.031)+_Accent.rgb*display,1);
            }
            ENDHLSL
        }
    }
}
