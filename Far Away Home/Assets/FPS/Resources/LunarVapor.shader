Shader "FarAwayHome/Mission3/Vapor"
{
    Properties
    {
        _MainTex ("Vapor",2D) = "white" {}
        _Tint ("Vapor tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Tint;
            struct Varyings { float4 clip : SV_POSITION; half4 tint : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.clip = UnityObjectToClipPos(vertex);
                o.tint = color * _Tint;
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 d = i.uv * 2 - 1;
                half feather = saturate(1 - dot(d,d));
                return half4(i.tint.rgb, i.tint.a * tex2D(_MainTex,i.uv).a * feather * feather);
            }
            ENDCG
        }
    }
}
