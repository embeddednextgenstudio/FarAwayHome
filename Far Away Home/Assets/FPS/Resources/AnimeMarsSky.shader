Shader "Far Away Home/Anime Mars Sky"
{
    Properties
    {
        _Daylight("Daylight", Range(0,1)) = 1
        _Twilight("Twilight", Range(0,1)) = .14
        _Dust("Storm dust", Range(0,1)) = 0
        _SunDirection("Sun direction", Vector) = (.48,.19,.85,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _Daylight, _Twilight, _Dust;
            float4 _SunDirection;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION; float3 sky:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A a)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(a.positionOS.xyz);
                o.sky = a.positionOS.xyz;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 ray = normalize(i.sky);
                float altitude = saturate(ray.y);
                half warm = (1-smoothstep(.01,.42,altitude));
                half3 highDay = lerp(half3(.14,.30,.47),half3(.25,.24,.43),_Twilight);
                half3 lowDay = lerp(half3(.77,.48,.32),half3(.96,.33,.20),_Twilight);
                half3 day = lerp(highDay,lowDay,warm);
                half3 night = lerp(half3(.018,.024,.072),half3(.12,.075,.17),warm);
                half3 color = lerp(night,day,_Daylight);
                float sweep = ray.y + sin(ray.x*8-ray.z*5.4)*.026 + sin(ray.z*23+ray.x*13)*.008;
                float threads = sin((sweep + ray.z*.023) * 32 + ray.x*1.9);
                float divide = sin(ray.x*14+ray.z*8.1 + sin(ray.z*19)*.8);
                half wisps = smoothstep(.72,.98,threads) * smoothstep(-.13,.76,divide);
                wisps *= smoothstep(.04,.15,altitude) * (1-smoothstep(.36,.64,altitude));
                half3 cloudPaint = lerp(half3(.63,.70,.73),half3(.96,.57,.40),_Twilight);
                color = lerp(color,cloudPaint,wisps * _Daylight * .42);
                float3 cell = floor(ray * 182);
                float seed = frac(sin(dot(cell,float3(19.17,37.39,91.63)))*14575.35);
                half star = smoothstep(.992,.999,seed) * saturate(1-length(frac(ray*182)-.5)*3);
                color += star * (1-_Daylight) * smoothstep(.02,.12,altitude)*half3(.37,.50,.74);
                half sunDot = saturate(dot(ray,normalize(_SunDirection.xyz)));
                float sharpSun = smoothstep(.9991,.9995,(float)sunDot);
                half sunHalo = pow(sunDot,24);
                color += _Daylight * (sharpSun * half3(1.18,.83,.48) + sunHalo * half3(.19,.081,.03));
                color = lerp(color,lerp(half3(.27,.17,.19),half3(.59,.29,.16),warm),_Dust * .83);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
