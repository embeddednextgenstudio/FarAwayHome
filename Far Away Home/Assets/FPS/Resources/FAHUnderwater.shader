Shader "FarAwayHome/Underwater"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+500" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        float _FAHWaterY, _FAHUnderBlend;

        // Tune these. Higher absorption = murkier. Red dies first.
        static const float3 Absorb = float3(0.30, 0.11, 0.075);
        static const float3 DownAbsorb = float3(0.34, 0.14, 0.09);
        static const float3 Shallow = float3(0.035, 0.23, 0.27);
        static const float3 Deep = float3(0.002, 0.018, 0.04);

        float4 Vert(float3 p : POSITION) : SV_POSITION { return float4(p.xy, UNITY_NEAR_CLIP_VALUE, 1); }

        float Caustic(float2 p)
        {
            float t = _Time.y;
            p += 0.45 * float2(sin(p.y * 1.3 + t * 0.8), sin(p.x * 1.1 - t * 0.7));
            float a = sin(p.x * 2.1 + t) + sin(p.y * 2.4 - t * 1.2) + sin((p.x + p.y) * 1.6 + t * 0.6);
            return pow(saturate(1.0 - abs(a) * 0.65), 4.0);
        }

        float Hash(float3 p) { return frac(sin(dot(p, float3(12.99, 78.23, 37.72))) * 43758.55); }

        // Transmittance and added light for one pixel.
        void Water(float4 positionCS, out float3 transmit, out float3 add)
        {
            float2 uv = GetNormalizedScreenSpaceUV(positionCS);
            float raw = SampleSceneDepth(uv);
            float3 eye = GetCameraPositionWS();
            float3 world = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
            float3 ray = world - eye;
            float dist = length(ray);
            float3 dir = ray / max(dist, 0.001);

            float toSurface = dir.y > 0.001 ? (_FAHWaterY - eye.y) / dir.y : 100000.0;
            bool surface = toSurface < dist;
            float path = min(min(dist, toSurface), 60.0);
            float eyeDepth = max(_FAHWaterY - eye.y, 0.0);

            Light sun = GetMainLight();
            float day = saturate(dot(sun.color, float3(0.21, 0.72, 0.07)) * saturate(sun.direction.y * 2.0 + 0.2));
            day = lerp(0.12, 1.0, day);

            // The deeper you are, or the further down you look, the darker the water.
            float dark = saturate(eyeDepth / 4.0 - dir.y * 0.8);
            float3 fog = lerp(Shallow, Deep, dark) * day;

            float3 point_ = eye + dir * path;
            float pointDepth = max(_FAHWaterY - point_.y, 0.0);
            transmit = exp(-Absorb * path - DownAbsorb * pointDepth);
            float haze = 1.0 - exp(-0.13 * path);
            add = fog * haze;

            if (surface)
            {
                // Snell's window: the sky is only visible in a bright circle overhead.
                float2 s = point_.xz;
                float ripple = 0.035 * (sin(s.x * 2.3 + _Time.y * 1.7) + sin(s.y * 2.9 - _Time.y * 1.3));
                float window = smoothstep(0.62, 0.72, dir.y + ripple);
                transmit *= lerp(0.2, 1.0, window);
                add += day * exp(-DownAbsorb * eyeDepth) *
                       (window * 0.07 + Caustic(s * 0.9) * lerp(0.04, 0.16, window));
            }
            else if (raw != UNITY_RAW_FAR_CLIP_VALUE)
            {
                // Moving light on the lakebed, fading with depth and distance.
                float c = Caustic(world.xz * 1.5);
                add += float3(0.12, 0.26, 0.24) * c * day * exp(-pointDepth * 0.45 - path * 0.12);
            }

            // Shafts of light hanging in the water.
            float shafts = 0;
            float2 slant = sun.direction.xz / max(sun.direction.y, 0.35);
            float jitter = InterleavedGradientNoise(positionCS.xy, 0);
            for (int i = 0; i < 10; i++)
            {
                float t = (i + jitter) * 1.2;
                if (t > path) break;
                float3 q = eye + dir * t;
                float d = max(_FAHWaterY - q.y, 0.0);
                shafts += Caustic((q.xz + slant * d) * 0.35) * exp(-d * 0.4 - t * 0.1);
            }
            add += float3(0.05, 0.14, 0.15) * shafts * 0.22 * day;

            // Drifting silt at three distances: the main cue for movement and scale.
            for (int j = 0; j < 3; j++)
            {
                float t = 1.2 + j * 1.6;
                if (t > path) break;
                float3 q = (eye + dir * t + float3(0, _Time.y * 0.04, _Time.y * 0.02)) * 6.0;
                float3 cell = floor(q);
                float speck = step(0.965, Hash(cell)) * smoothstep(0.16, 0.02, length(frac(q) - 0.5));
                add += speck * day * (0.16 - j * 0.04);
            }

            // Mask edges feel enclosed.
            float2 c2 = uv - 0.5;
            float vignette = 1.0 - saturate(dot(c2, c2) * (0.5 + eyeDepth * 0.15));
            transmit = lerp(1.0, transmit * vignette, _FAHUnderBlend);
            add *= vignette * _FAHUnderBlend;
        }
        ENDHLSL

        Pass // scene * transmittance
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend DstColor Zero
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(float4 p : SV_POSITION) : SV_Target
            {
                float3 t, a; Water(p, t, a); return float4(t, 1);
            }
            ENDHLSL
        }
        Pass // + scattered light
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(float4 p : SV_POSITION) : SV_Target
            {
                float3 t, a; Water(p, t, a); return float4(a, 0);
            }
            ENDHLSL
        }
    }
}
