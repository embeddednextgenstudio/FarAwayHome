Shader "Hidden/Far Away Home/Helix Outboard Decals"
{
    Properties { _MainTex ("Hull atlas", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Fragment
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            // Five rows per glyph, packed from left to right with three bits per row.
            static const uint Helix[5] = { 23533u, 31143u, 18727u, 29847u, 23213u };

            float Mask(float2 pixel, float4 rect)
            {
                return all(pixel >= rect.xy) && all(pixel < rect.zw) ? 1.0 : 0.0;
            }

            float Decal(float2 pixel, float2 origin, float2 scale)
            {
                float2 p = (pixel - origin) / scale;
                if (any(p < 0) || p.x >= 19.0 || p.y >= 5.0) return 0;
                uint column = (uint)p.x % 4u;
                if (column == 3u) return 0;
                uint shift = (4u - (uint)p.y) * 3u + 2u - column;
                return (float)((Helix[(uint)p.x / 4u] >> shift) & 1u);
            }

            fixed4 Fragment(v2f_img input) : SV_Target
            {
                fixed4 color = tex2D(_MainTex, input.uv);
                float2 pixel = float2(input.uv.x, 1.0 - input.uv.y) * 850.0;
                // Atlas coordinates refer to the full hull map, including the outboard UV islands.
                float cover = max(Mask(pixel, float4(565, 35, 751, 99)),
                                  Mask(pixel, float4(615, 295, 761, 345)));
                cover = max(cover, Mask(pixel, float4(463, 100, 820, 196)));
                fixed3 cowlingPaint = tex2D(_MainTex, float2(835, 800) / 850.0).rgb;
                color.rgb = lerp(color.rgb, cowlingPaint, cover);
                float decal = max(Decal(pixel, float2(579, 43), float2(8.4, 9.5)),
                                  Decal(pixel, float2(632, 306), float2(6.1, 5.7)));
                float stripe = Mask(pixel, float4(512, 147, 774, 154));
                color.rgb = lerp(color.rgb, fixed3(.20, .79, .84), max(decal, stripe));
                return color;
            }
            ENDCG
        }
    }
}
