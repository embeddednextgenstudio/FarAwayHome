Shader "FarAwayHome/MarsSoftCloud"
{
    Properties
    {
        _MainTex ("Cloud Alpha", 2D) = "white" {}
        _Tint ("Cloud Tint", Color) = (0.8,0.67,0.61,0.35)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _Tint;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 c=tex2D(_MainTex,i.uv);
                float edge = max(.015,fwidth(c.a));
                float silhouette = smoothstep(.055-edge,.16+edge,c.a);
                float middle = smoothstep(.26-edge,.35+edge,c.a);
                float highlight = smoothstep(.62-edge,.72+edge,c.a);
                float sunSide = saturate(i.uv.y * 1.25 - .16);
                float3 incoming = _Tint.rgb * lerp(float3(.67,.73,.91),float3(.94,.91,.97),middle);
                float3 sunlit = lerp(incoming,saturate(_Tint.rgb * float3(1.16,1.05,.96)),highlight * sunSide);
                return fixed4(sunlit,_Tint.a*silhouette*lerp(c.a,.70+c.a*.30,middle));
            }
            ENDCG
        }
    }
    FallBack Off
}
