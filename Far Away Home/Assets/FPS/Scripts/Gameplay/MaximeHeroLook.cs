using System.Text;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // First visual pass for Maxime only: portrait lighting and surface response.
    // Put in Assets/FPS/Scripts/Gameplay. Delete this file to undo everything.
    public sealed class MaximeHeroLook : MonoBehaviour
    {
        public float keyIntensity = 1.8f;
        public float rimIntensity = 0.8f;
        public float skinSmoothness = 0.42f;
        public float hairSmoothness = 0.38f;
        public float clothSmoothness = 0.22f;

        Animator animator;
        Light key, rim;
        float nextRefresh;
        bool logged;

        [Header("Hair physics")]
        public float hairStiffness = 90f;
        public float hairDamping = 9f;
        public float hairMaxSway = 0.045f;
        readonly System.Collections.Generic.List<Material> hairMaterials = new();
        Vector3 localUp, localTail, lastAnchor, lastAnchorVelocity, sway, swayVelocity;
        bool hairReady;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var host = new GameObject("Maxime look installer");
            DontDestroyOnLoad(host);
            host.AddComponent<Installer>();
        }

        sealed class Installer : MonoBehaviour
        {
            float next;

            void Update()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 2f;
                foreach (var companion in FindObjectsByType<CompanionBedSleep>())
                    if (MaximeVoice.IsMaxime(companion) && !companion.GetComponent<MaximeHeroLook>())
                        companion.gameObject.AddComponent<MaximeHeroLook>();
            }
        }

        void Start()
        {
            animator = GetComponentInChildren<Animator>();
            key = MakeLight("Maxime key", new Color(1f, 0.91f, 0.82f));
            rim = MakeLight("Maxime rim", new Color(1f, 0.86f, 0.72f));
        }

        Light MakeLight(string label, Color color)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = LightType.Point;
            light.color = color;
            light.range = 2.2f; // short, so it barely spills onto the scene
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        void LateUpdate()
        {
            var view = Camera.main;
            if (!view || !key) return;

            Transform head = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            Vector3 face = head ? head.position : transform.position + Vector3.up * 1.6f;
            Vector3 toCamera = Vector3.ProjectOnPlane(view.transform.position - face, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, toCamera);

            SimulateHair(head);

            key.transform.position = face + toCamera * 0.9f + side * 0.35f + Vector3.up * 0.05f;
            rim.transform.position = face - toCamera * 0.6f - side * 0.5f + Vector3.up * 0.35f;

            // Full strength up close, gone by 7 m.
            float near = Mathf.InverseLerp(7f, 3f, Vector3.Distance(view.transform.position, face));
            key.intensity = keyIntensity * near;
            rim.intensity = rimIntensity * near;
            // These lights are for Maxime only: beside Maximus they bleach his face and hair.
            foreach (var other in MaximusLook.Active)
                if (other && Vector3.ProjectOnPlane(other.transform.position - face, Vector3.up).sqrMagnitude < 9f)
                    near = 0f;
            key.intensity = keyIntensity * near;
            rim.intensity = rimIntensity * near;
            key.enabled = rim.enabled = near > 0f;

            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 1f; // outfit changes swap materials
                TuneSurfaces();
            }
        }

        void SimulateHair(Transform head)
        {
            if (!head || hairMaterials.Count == 0) return;
            if (!hairReady)
            {
                var inverse = Quaternion.Inverse(head.rotation);
                localUp = inverse * Vector3.up;
                localTail = inverse * (Vector3.down * 0.16f - transform.forward * 0.08f);
            }

            Vector3 anchor = head.position + head.rotation * localTail;
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f) return;

            // First frame or a teleport: start again from rest.
            if (!hairReady || (anchor - lastAnchor).sqrMagnitude > 0.25f)
            {
                lastAnchor = anchor;
                lastAnchorVelocity = sway = swayVelocity = Vector3.zero;
                hairReady = true;
            }

            // A damped spring that lags behind changes in the head's movement.
            Vector3 velocity = (anchor - lastAnchor) / Time.deltaTime;
            swayVelocity -= (velocity - lastAnchorVelocity) * 0.25f;
            swayVelocity += (-sway * hairStiffness - swayVelocity * hairDamping) * dt;
            sway = Vector3.ClampMagnitude(sway + swayVelocity * dt, hairMaxSway);
            lastAnchor = anchor;
            lastAnchorVelocity = velocity;

            Vector4 value = sway;
            value.w = 1f; // light idle breeze
            foreach (var hair in hairMaterials)
            {
                if (!hair) continue;
                hair.SetVector("_HeadPos", head.position);
                hair.SetVector("_HeadUp", head.rotation * localUp);
                hair.SetVector("_Sway", value);
            }
        }

        void ApplyHair(SkinnedMeshRenderer skin)
        {
            var shader = Resources.Load<Shader>("MaximeHair");
            if (!shader || !shader.isSupported) return;
            var materials = skin.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                var source = materials[i];
                if (!source || source.shader == shader) continue;
                if ((skin.name + " " + source.name).ToLowerInvariant().IndexOf("hair") < 0) continue;

                Texture strands = null;
                foreach (var property in source.GetTexturePropertyNames())
                {
                    string p = property.ToLowerInvariant();
                    if (p.Contains("base") || p.Contains("main") || p.Contains("diffuse") || p.Contains("albedo"))
                        strands = source.GetTexture(property);
                    if (strands) break;
                }
                if (!strands) { Debug.LogWarning("Maxime hair: no texture found on " + source.name, this); continue; }

                var hair = new Material(shader) { name = source.name + " (Maxime hair)" };
                hair.SetTexture("_BaseMap", strands);
                hair.EnableKeyword("_ALPHATEST_ON");
                materials[i] = hair;
                hairMaterials.Add(hair);
                changed = true;
            }
            if (changed) skin.sharedMaterials = materials;
        }

        void TuneSurfaces()
        {
            var block = new MaterialPropertyBlock();
            var report = new StringBuilder("Maxime renderers and materials:\n");

            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.quality = SkinQuality.Bone4;
                ApplyHair(skin);
                var materials = skin.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material) continue;
                    report.AppendLine($"{skin.name} | {material.name} | {material.shader.name}");
                    if (!material.HasProperty("_Smoothness")) continue;

                    string id = (skin.name + " " + material.name).ToLowerInvariant();
                    float value;
                    if (id.Contains("hair")) value = hairSmoothness;
                    else if (id.Contains("skin") || id.Contains("face") || id.Contains("head")) value = skinSmoothness;
                    else if (id.Contains("top") || id.Contains("pant") || id.Contains("cloth")) value = clothSmoothness;
                    else continue; // leave eyes, teeth and anything unknown alone

                    skin.GetPropertyBlock(block, i);
                    block.SetFloat("_Smoothness", value);
                    skin.SetPropertyBlock(block, i);
                }
            }

            if (logged) return;
            logged = true;
            Debug.Log(report.ToString(), this);
        }
    }
}
