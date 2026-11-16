using System;
using System.Reflection;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Opt-in lightweight first-person suit, gloves and stylized visor reflection.</summary>
    public sealed class FarAwayHomeFirstPersonSuit : MonoBehaviour
    {
        [Header("View")]
        public Camera ViewCamera;
        public bool ShowArms = true;
        public bool ShowVisor = true;
        public float ArmScale = 1f;
        [Range(0f, 1f)] public float VisorOpacity = .35f;
        [Header("Reaction")]
        public float ShotPulse = .25f;
        public float DamagePulse = .9f;
        public KeyCode ControllerFire = KeyCode.JoystickButton5;

        Transform armRoot;
        Transform leftArm;
        Transform rightArm;
        Material suitMaterial;
        Material gloveMaterial;
        Material trimMaterial;
        float pulse;
        float fireKick;
        float lastHealth = -1f;
        Component healthComponent;
        PropertyInfo healthProperty;
        FieldInfo healthField;
        GUIStyle visorText;
        Texture2D pixel;

        void Start()
        {
            if (ViewCamera == null) ViewCamera = GetComponentInChildren<Camera>(true);
            CreateArms();
            LocateHealth();
            pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply();
        }

        static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material material = new Material(shader);
            material.color = color;
            return material;
        }

        static Transform Part(Transform parent, string name, PrimitiveType type,
            Vector3 position, Vector3 rotation, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localEulerAngles = rotation;
            part.transform.localScale = scale;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return part.transform;
        }

        void CreateArms()
        {
            if (ViewCamera == null) return;
            Transform existing = ViewCamera.transform.Find("FAH First Person Suit Arms");
            if (existing != null) Destroy(existing.gameObject);
            armRoot = new GameObject("FAH First Person Suit Arms").transform;
            armRoot.SetParent(ViewCamera.transform, false);
            armRoot.localPosition = Vector3.zero;
            armRoot.localRotation = Quaternion.identity;
            armRoot.localScale = Vector3.one * Mathf.Max(.1f, ArmScale);
            suitMaterial = MakeMaterial(new Color(.76f, .79f, .83f));
            gloveMaterial = MakeMaterial(new Color(.11f, .17f, .23f));
            trimMaterial = MakeMaterial(new Color(.1f, .66f, .86f));

            leftArm = new GameObject("Left Suit Arm").transform;
            leftArm.SetParent(armRoot, false);
            rightArm = new GameObject("Right Suit Arm").transform;
            rightArm.SetParent(armRoot, false);
            BuildArm(leftArm, false);
            BuildArm(rightArm, true);
        }

        void BuildArm(Transform root, bool right)
        {
            float sign = right ? 1f : -1f;
            root.localPosition = new Vector3(sign * .26f, -.30f, .54f);
            Part(root, "Armored Forearm", PrimitiveType.Capsule,
                new Vector3(sign * .085f, -.12f, -.10f), new Vector3(65f, sign * 15f, sign * 18f),
                new Vector3(.13f, .25f, .14f), suitMaterial);
            Part(root, "Wrist Seal", PrimitiveType.Cylinder,
                new Vector3(sign * .02f, -.01f, .055f), new Vector3(68f, 0f, sign * 16f),
                new Vector3(.13f, .055f, .13f), gloveMaterial);
            Part(root, "Armored Glove", PrimitiveType.Capsule,
                new Vector3(0f, .01f, .115f), new Vector3(90f, 0f, sign * 12f),
                new Vector3(.125f, .115f, .11f), gloveMaterial);
            Part(root, "Suit Accent", PrimitiveType.Cube,
                new Vector3(sign * .095f, -.075f, -.07f), new Vector3(0f, sign * 10f, sign * 15f),
                new Vector3(.018f, .026f, .18f), trimMaterial);
        }

        void LocateHealth()
        {
            // Reflection keeps this cosmetic feature independent of FPS framework versions.
            foreach (Component component in GetComponentsInChildren<Component>(true))
            {
                if (component == null || component.GetType().Name != "Health") continue;
                healthComponent = component;
                Type type = component.GetType();
                healthProperty = type.GetProperty("CurrentHealth", BindingFlags.Public | BindingFlags.Instance);
                healthField = type.GetField("CurrentHealth", BindingFlags.Public | BindingFlags.Instance);
                break;
            }
        }

        void Update()
        {
            if (ViewCamera == null || !ViewCamera.isActiveAndEnabled)
            {
                Camera current = Camera.main;
                if (current != null && current.transform.IsChildOf(transform))
                {
                    ViewCamera = current;
                    CreateArms();
                }
            }
            if (armRoot != null) armRoot.gameObject.SetActive(ShowArms && ViewCamera != null && ViewCamera.isActiveAndEnabled && !DialogueCloseUp.HasInteraction);
            bool firing = Input.GetMouseButtonDown(0) || Input.GetKeyDown(ControllerFire);
            if (firing)
            {
                fireKick = 1f;
                pulse = Mathf.Max(pulse, ShotPulse);
            }
            if (healthComponent != null)
            {
                try
                {
                    object value = healthProperty != null ? healthProperty.GetValue(healthComponent, null)
                        : healthField != null ? healthField.GetValue(healthComponent) : null;
                    if (value != null)
                    {
                        float health = Convert.ToSingle(value);
                        if (lastHealth >= 0f && health < lastHealth - .01f)
                            pulse = Mathf.Max(pulse, DamagePulse);
                        lastHealth = health;
                    }
                }
                catch (Exception) { healthComponent = null; }
            }
            pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * .85f);
            fireKick = Mathf.MoveTowards(fireKick, 0f, Time.deltaTime * 6f);
        }

        void LateUpdate()
        {
            if (leftArm == null || rightArm == null) return;
            float bob = Mathf.Sin(Time.time * 9f) * .006f *
                Mathf.Clamp01(Mathf.Abs(Input.GetAxisRaw("Vertical")) + Mathf.Abs(Input.GetAxisRaw("Horizontal")));
            leftArm.localPosition = new Vector3(-.26f, -.30f + bob, .54f - fireKick * .025f);
            rightArm.localPosition = new Vector3(.26f, -.30f - bob, .54f - fireKick * .035f);
            leftArm.localRotation = Quaternion.Euler(-fireKick * 5f, 0f, 0f);
            rightArm.localRotation = Quaternion.Euler(-fireKick * 8f, 0f, 0f);
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (!ShowVisor || ViewCamera == null || !ViewCamera.isActiveAndEnabled || pixel == null) return;
            float w = Screen.width, h = Screen.height;
            Color previous = GUI.color;
            float opacity = Mathf.Clamp01(VisorOpacity);
            // Helmet glass edges and highlights, with a subtle face-shaped reflected silhouette.
            Draw(new Rect(0f, 0f, w, h * .035f), new Color(.035f, .12f, .19f, opacity * .75f));
            Draw(new Rect(0f, h * .965f, w, h * .035f), new Color(.035f, .12f, .19f, opacity * .75f));
            Draw(new Rect(0f, 0f, w * .023f, h), new Color(.035f, .12f, .19f, opacity * .7f));
            Draw(new Rect(w * .977f, 0f, w * .023f, h), new Color(.035f, .12f, .19f, opacity * .7f));
            Draw(new Rect(w * .06f, h * .10f, w * .005f, h * .26f), new Color(.5f, .85f, 1f, opacity * .23f));
            Draw(new Rect(w * .91f, h * .11f, w * .004f, h * .18f), new Color(.5f, .85f, 1f, opacity * .23f));
            if (pulse > .01f)
            {
                float p = Mathf.Clamp01(pulse);
                Draw(new Rect(0f, 0f, w, h), new Color(.34f, .76f, .95f, p * .045f));
                // Stylized reflected face / helmet silhouette, not a real character reflection.
                float cx = w * .50f, cy = h * .53f;
                Draw(new Rect(cx - w * .024f, cy - h * .085f, w * .048f, h * .14f),
                    new Color(.55f, .79f, .9f, p * .09f));
                Draw(new Rect(cx - w * .037f, cy + h * .057f, w * .074f, h * .025f),
                    new Color(.55f, .79f, .9f, p * .07f));
                if (visorText == null)
                {
                    visorText = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
                }
                visorText.normal.textColor = new Color(.65f, .92f, 1f, p * .6f);
                GUI.Label(new Rect(w * .41f, h * .77f, w * .18f, 24f), "VISOR REFLECTION", visorText);
            }
            GUI.color = previous;
        }

        void Draw(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, pixel);
        }

        void OnDestroy()
        {
            if (suitMaterial != null) Destroy(suitMaterial);
            if (gloveMaterial != null) Destroy(gloveMaterial);
            if (trimMaterial != null) Destroy(trimMaterial);
            if (pixel != null) Destroy(pixel);
        }
    }
}
