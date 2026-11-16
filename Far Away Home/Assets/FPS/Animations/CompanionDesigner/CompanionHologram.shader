Shader "FarAwayHome/Companion Hologram"
{
    Properties
    {
        _Tint ("Signal Color", Color) = (0.12, 0.81, 1.0, 0.86)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Tint;

            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.normal = UnityObjectToWorldNormal(input.normal);
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos.xyz - input.world);
                float rim = pow(1.0 - saturate(dot(normalize(input.normal), view)), 2.0);
                float lines = smoothstep(0.28, 0.64, frac(input.world.y * 48.0 - _Time.y * 1.8));
                float sweep = 1.0 - smoothstep(0.0, 0.08, abs(frac(input.world.y * 0.65 - _Time.y * 0.42) - 0.5));
                float brightness = 0.45 + rim * 0.44 + lines * 0.14 + sweep * 0.12;
                return fixed4(_Tint.rgb * brightness, _Tint.a * (0.63 + lines * 0.24));
            }
            ENDCG
        }
    }
    Fallback Off
}
