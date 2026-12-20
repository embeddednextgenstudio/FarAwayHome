Shader "FarAwayHome/Mission3/LunarApproach"
{
    Properties { _MainTex ("Lunar albedo", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Elapsed, _Aspect;

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float2 screen = (uv - .5) * float2(_Aspect,1);
                float2 grid = (screen + float2(_Elapsed * .002,0)) * 65;
                float seed = hash(floor(grid));
                float star = step(.93,seed) * (1-smoothstep(0,.085,length(frac(grid)-.5)));
                half3 sky = half3(.002,.005,.012) + star * seed * .65;
                float approach = 1-exp(-.045*_Elapsed);
                float2 p = (screen - float2(.23*_Aspect,.03)) / (.31 + .38*approach);
                float r = length(p);
                float3 n = float3(p, sqrt(saturate(1-dot(p,p))));
                float2 map = float2(.5 + atan2(n.x,n.z)/6.283185 + .001*_Elapsed,
                                    .5 + asin(clamp(n.y,-1,1))/3.141593);
                half3 rock = tex2D(_MainTex, map).rgb;
                float light = saturate(dot(n,normalize(float3(-.84,.5,.24))));
                half3 moon = rock * (.055 + 2.2 * light) * half3(.81,.91,1);
                float edge = max(fwidth(r),.0001);
                return half4(lerp(moon,sky,smoothstep(1-edge,1+edge,r)),1);
            }
            ENDCG
        }
    }
}
