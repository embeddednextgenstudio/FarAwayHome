using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    /// Depth effect for lake pools (CommunalPool with Waves) while the camera is under the surface.
    /// Creates itself at startup: no scene or prefab changes needed.
    public sealed class LakeUnderwaterView : MonoBehaviour
    {
        static readonly int Level = Shader.PropertyToID("_FAHLevel");
        static readonly int Lake = Shader.PropertyToID("_FAHLake");
        static readonly int Amplitude = Shader.PropertyToID("_FAHAmplitude");
        static readonly int Blend = Shader.PropertyToID("_FAHUnderBlend");

        Material material;
        Mesh triangle;
        CommunalPool[] lakes = System.Array.Empty<CommunalPool>();
        AudioLowPassFilter muffle;
        float nextSearch, blend;
        readonly System.Collections.Generic.Dictionary<CommunalPool, MeshRenderer> surfaces = new();
        string readout = "";
        bool showReadout;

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
                FindSurfaces();
            }

            float under = 0;
            CommunalPool near = null;
            float level = 0;
            if (view)
            {
                Vector3 eye = view.transform.position;
                foreach (var lake in lakes)
                {
                    if (!lake || !lake.isActiveAndEnabled || !lake.Waves || !lake.Waves.Water) continue;
                    Vector3 p = lake.transform.InverseTransformPoint(eye);
                    if (Mathf.Abs(p.x) > lake.WaterSize.x * .5f || Mathf.Abs(p.z) > lake.WaterSize.y * .5f ||
                        p.y < lake.MinimumY - 1f) continue;
                    // Height of the flat water mesh itself; waves are added on top.
                    level = surfaces.TryGetValue(lake, out var mesh) && mesh
                        ? mesh.bounds.center.y : lake.Waves.transform.position.y;
                    // Anywhere near the surface: the shader decides per pixel what is under water.
                    if (eye.y > level + 1.5f) continue;
                    near = lake;
                    float height = lake.Waves.HeightAt(eye) - lake.Waves.transform.position.y + level;
                    under = eye.y < height ? 1 : 0;
                    readout = $"Eye above water: {eye.y - height:F2} m   near clip: {view.nearClipPlane:F2}";
                    break;
                }
            }

            if (UnityEngine.InputSystem.Keyboard.current?.f9Key.wasPressedThisFrame == true)
                showReadout = !showReadout;

            // Snap visuals at the waterline; ease the audio.
            blend = Mathf.MoveTowards(blend, under, Time.unscaledDeltaTime * 6f);
            UpdateAudio(view);

            if (!near) return;
            var water = near.Waves.Water;
            material.SetFloat(Level, level);
            material.SetVector(Lake, water.GetVector("_Lake"));
            material.SetFloat(Amplitude, water.GetFloat("_Amplitude"));
            material.SetFloat(Blend, 1);
            var parameters = new RenderParams(material)
            {
                camera = view,
                worldBounds = new Bounds(view.transform.position, Vector3.one * 10f),
                shadowCastingMode = ShadowCastingMode.Off
            };
            Graphics.RenderMesh(parameters, triangle, 0, Matrix4x4.identity);
        }

        void FindSurfaces()
        {
            foreach (var lake in lakes)
            {
                if (!lake || !lake.Waves || !lake.Waves.Water || surfaces.ContainsKey(lake)) continue;
                foreach (var candidate in lake.GetComponentsInChildren<MeshRenderer>(true))
                    if (candidate.sharedMaterial == lake.Waves.Water)
                    {
                        surfaces[lake] = candidate;
                        break;
                    }
            }
        }

        void OnGUI()
        {
            if (showReadout) GUI.Box(new Rect(10, 40, 420, 26), readout);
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
