
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(100)]
    public sealed class LakeWaves : MonoBehaviour
    {
        [Header("Lake")]
        public Vector2 Radius = new Vector2(105f, 75f);
        public Material Water;
        public LakeJetSki[] Craft;

        [Min(0f)]
        public float Amplitude = 1f;

        [Range(0.5f, 1f)]
        public float ShorelineStart = 0.78f;

        [Header("Wave Motion")]
        [Min(0.01f)]
        public float NormalAtStep = 0.15f;

        [Min(0f)]
        public float WaveSpeed = 1f;

        [Range(0f, 0.5f)]
        public float SwellVariation = 0.12f;

        [Header("Camera")]
        public float CameraRange = 300f;
        public float CameraCheckInterval = 0.5f;

        private readonly Dictionary<
            UniversalAdditionalCameraData,
            Vector2Int
        > touched = new();

        private readonly List<UniversalAdditionalCameraData>
            cameraBuffer = new();

        private Camera view;
        private float nextCamera;

        private struct Wave
        {
            public Vector2 direction;
            public float frequency;
            public float speed;
            public float amplitude;
            public float phase;
        }

        private static readonly Wave[] Waves =
        {
            new Wave
            {
                direction = new Vector2(0.87f, 0.49f),
                frequency = 0.055f,
                speed = 0.65f,
                amplitude = 0.30f,
                phase = 0f
            },

            new Wave
            {
                direction = new Vector2(-0.58f, 0.81f),
                frequency = 0.064f,
                speed = 0.83f,
                amplitude = 0.22f,
                phase = 1.7f
            },

            new Wave
            {
                direction = new Vector2(0.81f, 0.59f),
                frequency = 0.12f,
                speed = 1.25f,
                amplitude = 0.10f,
                phase = 3.1f
            },

            new Wave
            {
                direction = new Vector2(-0.79f, 0.61f),
                frequency = 0.17f,
                speed = 1.65f,
                amplitude = 0.045f,
                phase = 4.8f
            },

            new Wave
            {
                direction = new Vector2(0.79f, 0.61f),
                frequency = 0.31f,
                speed = 2.1f,
                amplitude = 0.018f,
                phase = 2.4f
            }
        };

        private void OnDisable()
        {
            RestoreCameras();
        }

        private void OnDestroy()
        {
            RestoreCameras();
        }

        private void RestoreCameras()
        {
            foreach (var item in touched)
            {
                if (!item.Key)
                    continue;

                item.Key.requiresColorTexture = item.Value.x != 0;
                item.Key.requiresDepthTexture = item.Value.y != 0;
            }

            touched.Clear();
            cameraBuffer.Clear();
        }

        private float ShorelineFade(Vector3 p)
        {
            Vector3 q = p - transform.position;

            float r = new Vector2(
                q.x / Mathf.Max(0.001f, Radius.x),
                q.z / Mathf.Max(0.001f, Radius.y)
            ).magnitude;

            float edge = Mathf.InverseLerp(
                1f,
                ShorelineStart,
                r
            );

            return Mathf.SmoothStep(0f, 1f, edge);
        }

        public float HeightAt(Vector3 p)
        {
            float t = Time.time * WaveSpeed;

            float swell =
                1f
                + Mathf.Sin(t * 0.19f + p.x * 0.008f) * SwellVariation
                + Mathf.Sin(t * 0.13f - p.z * 0.011f)
                    * SwellVariation * 0.65f;

            float waves = 0f;

            for (int i = 0; i < Waves.Length; i++)
            {
                Wave w = Waves[i];

                float phase =
                    (p.x * w.direction.x +
                     p.z * w.direction.y) * w.frequency
                    - t * w.speed
                    + w.phase;

                waves += Mathf.Sin(phase) * w.amplitude;
            }

            return transform.position.y
                + waves * swell * ShorelineFade(p) * Amplitude;
        }

        public Vector3 NormalAt(Vector3 p)
        {
            float e = NormalAtStep;

            float left = HeightAt(p - Vector3.right * e);
            float right = HeightAt(p + Vector3.right * e);

            float back = HeightAt(p - Vector3.forward * e);
            float front = HeightAt(p + Vector3.forward * e);

            return new Vector3(
                left - right,
                2f * e,
                back - front
            ).normalized;
        }

        public Vector3 ClampToWater(
            Vector3 p,
            float limit = 0.92f
        )
        {
            Vector3 q = p - transform.position;

            float r = new Vector2(
                q.x / Mathf.Max(0.001f, Radius.x),
                q.z / Mathf.Max(0.001f, Radius.y)
            ).magnitude;

            if (r > limit)
            {
                float scale = limit / r;
                q.x *= scale;
                q.z *= scale;
            }

            return transform.position + q;
        }

        private void LateUpdate()
        {
            UpdateWaterMaterial();

            if (Time.unscaledTime < nextCamera)
                return;

            nextCamera = Time.unscaledTime + CameraCheckInterval;

            UpdateCameraTextures();
        }

        bool checkedMirror;
        private void UpdateWaterMaterial()
        {
            if (!Water)
                return;

            Vector3 pos = transform.position;

            if (!checkedMirror && Application.isPlaying && Water.shader.name=="Far Away Home/Lake Waves")
            {
                checkedMirror=true;
                foreach(var surface in GetComponentsInChildren<MeshRenderer>())
                {
                    if (surface.sharedMaterial!=Water) continue;
                    surface.gameObject.AddComponent<RiverMirror>().Init(Water,surface);
                    break;
                }
            }

            Water.SetVector(
                "_Lake",
                new Vector4(
                    pos.x,
                    pos.z,
                    Radius.x,
                    Radius.y
                )
            );

            Water.SetFloat("_Amplitude", Amplitude);

            for (int i = 0; i < 4; i++)
            {
                LakeJetSki ski =
                    Craft != null && i < Craft.Length
                        ? Craft[i]
                        : null;

                Vector4 wake = Vector4.zero;

                if (ski)
                {
                    wake = new Vector4(
                        ski.transform.position.x,
                        ski.transform.position.z,
                        ski.transform.eulerAngles.y * Mathf.Deg2Rad,
                        Mathf.Clamp01(
                            Mathf.Abs(ski.CurrentSpeed) / 12f
                        )
                    );
                }

                Water.SetVector("_Wake" + i, wake);
            }
        }

        private void UpdateCameraTextures()
        {
            cameraBuffer.Clear();

            foreach (var item in touched)
                cameraBuffer.Add(item.Key);

            foreach (var data in cameraBuffer)
            {
                if (!data)
                {
                    touched.Remove(data);
                    continue;
                }

                float distance =
                    (data.transform.position - transform.position)
                    .sqrMagnitude;

                if (distance > CameraRange * CameraRange)
                {
                    RestoreCamera(data);
                }
            }

            view = Camera.main;

            if (!view)
                return;

            float cameraDistance =
                (view.transform.position - transform.position)
                .sqrMagnitude;

            if (cameraDistance > CameraRange * CameraRange)
                return;

            UniversalAdditionalCameraData cameraData =
                view.GetUniversalAdditionalCameraData();

            if (!cameraData)
                return;

            if (!touched.ContainsKey(cameraData))
            {
                touched[cameraData] = new Vector2Int(
                    cameraData.requiresColorTexture ? 1 : 0,
                    cameraData.requiresDepthTexture ? 1 : 0
                );
            }

            cameraData.requiresColorTexture = true;
            cameraData.requiresDepthTexture = true;
        }

        private void RestoreCamera(
            UniversalAdditionalCameraData data
        )
        {
            if (!data || !touched.TryGetValue(data, out var old))
                return;

            data.requiresColorTexture = old.x != 0;
            data.requiresDepthTexture = old.y != 0;

            touched.Remove(data);
        }
    }
}
