Shader "Hidden/Far Away Home/Fluid Fire Simulation"
{
    Properties { _MainTex("Previous field", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Step
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _SimTime, _StepSize;

            float4 Step(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float2 dx = float2(_MainTex_TexelSize.x, 0);
                float2 dy = float2(0, _MainTex_TexelSize.y);
                float4 center = tex2D(_MainTex, uv);
                float4 left = tex2D(_MainTex, uv - dx);
                float4 right = tex2D(_MainTex, uv + dx);
                float4 down = tex2D(_MainTex, uv - dy);
                float4 up = tex2D(_MainTex, uv + dy);

                // Trace backward through the current velocity field, then diffuse a small amount.
                float4 flow = tex2D(_MainTex, uv - center.xy * _StepSize);
                flow = lerp(flow, (left + right + down + up) * .25, .055);
                float curl = (right.y - left.y) - (up.x - down.x);
                float shear = sin(uv.y * 22 + _SimTime * 2.4) * cos(uv.x * 17 - _SimTime * 1.8);
                float wind = .028 * sin(_SimTime * .68) + .015;
                float2 force = float2(wind + shear * .18 + curl * 2.2, .29 + flow.b * .35);
                flow.xy = lerp(flow.xy, force, 3.0 * _StepSize);

                float sourceX = (uv.x - .5 - .055 * sin(_SimTime * 4.1)) / .145;
                float sourceY = (uv.y - .062) / .037;
                float flame = exp(-2 * (sourceX * sourceX + sourceY * sourceY));
                flame *= .73 + .27 * sin(uv.x * 47 + _SimTime * 7.3);
                float smokeFromCooling = flow.b * 1.15;
                flow.b = saturate(flow.b * exp(-3.7 * _StepSize) + flame * (13 * _StepSize));
                flow.a = saturate(flow.a * exp(-.32 * _StepSize) +
                    (smokeFromCooling + flame * .8) * _StepSize);
                float edge = smoothstep(0, .13, uv.x) * (1 - smoothstep(.87, 1, uv.x))
                    * (1 - smoothstep(.80, 1, uv.y)) * smoothstep(0, .025, uv.y);
                return float4(flow.xy, flow.ba * edge);
            }
            ENDCG
        }
    }
}
