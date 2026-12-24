using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    /// Depth effect for lake pools (CommunalPool with Waves) while the camera is under the surface.
    /// Creates itself at startup: no scene or prefab changes needed.
    public sealed class LakeUnderwaterView : MonoBehaviour
    {
        static readonly int WaterY = Shader.PropertyToID("_FAHWaterY");
        static readonly int Blend = Shader.PropertyToID("_FAHUnderBlend");

        Material material;
        Mesh triangle;
        CommunalPool[] lakes = System.Array.Empty<CommunalPool>();
        AudioLowPassFilter muffle;
        float nextSearch, blend;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var host = new GameObject("Lake underwater view");
            DontDestroyOnLoad(host);
            host.AddComponent<LakeUnderwaterView>();
        }

        void Awake()
        {
            var shader = Resources.Load<Shader>("FAHUnderwater");
            if (!shader) { Debug.LogError("Missing Resources/FAHUnderwater.shader"); enabled = false; return; }
            material = new Material(shader) { renderQueue = 3500 };
            triangle = new Mesh
            {
                vertices = new[] { new Vector3(-1, -1), new Vector3(3, -1), new Vector3(-1, 3) },
                triangles = new[] { 0, 1, 2 }
            };
        }

        void LateUpdate()
        {
            var view = Camera.main;
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                lakes = FindObjectsByType<CommunalPool>();
            }

            float surface = 0, under = 0;
            if (view)
            {
                Vector3 eye = view.transform.position;
                foreach (var lake in lakes)
                {
                    if (!lake || !lake.isActiveAndEnabled || !lake.Waves) continue;
                    Vector3 p = lake.transform.InverseTransformPoint(eye);
                    if (Mathf.Abs(p.x) > lake.WaterSize.x * .5f || Mathf.Abs(p.z) > lake.WaterSize.y * .5f ||
                        p.y < lake.MinimumY - 1f) continue;
                    float height = lake.Waves.HeightAt(eye);
                    if (eye.y >= height) continue;
                    surface = height;
                    under = 1;
                    break;
                }
            }

            // Snap visuals at the waterline; ease the audio.
            blend = Mathf.MoveTowards(blend, under, Time.unscaledDeltaTime * 6f);
            UpdateAudio(view);

            if (under == 0) return;
            material.SetFloat(WaterY, surface);
            material.SetFloat(Blend, 1);
            var parameters = new RenderParams(material)
            {
                camera = view,
                worldBounds = new Bounds(view.transform.position, Vector3.one * 10f),
                shadowCastingMode = ShadowCastingMode.Off
            };
            Graphics.RenderMesh(parameters, triangle, 0, Matrix4x4.identity);
        }

        void UpdateAudio(Camera view)
        {
            if (!muffle)
            {
                if (blend <= 0 || !view) return;
                var listener = FindAnyObjectByType<AudioListener>();
                if (!listener || listener.GetComponent<AudioLowPassFilter>()) return;
                muffle = listener.gameObject.AddComponent<AudioLowPassFilter>();
            }
            muffle.enabled = blend > 0;
            muffle.cutoffFrequency = Mathf.Lerp(22000f, 700f, Mathf.Sqrt(blend));
        }

        void OnDestroy()
        {
            if (muffle) Destroy(muffle);
            if (material) Destroy(material);
            if (triangle) Destroy(triangle);
        }
    }
}
