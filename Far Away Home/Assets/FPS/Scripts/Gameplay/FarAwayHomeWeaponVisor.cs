using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Optional weapon-mounted hands, holographic scanner display and emissive trim.</summary>
    public sealed class FarAwayHomeWeaponVisor : MonoBehaviour
    {
        public Transform WeaponVisual;
        public Vector3 RightGrip = new Vector3(.12f, -.08f, -.06f);
        public Vector3 LeftGrip = new Vector3(-.17f, -.04f, .27f);
        public Vector3 ScreenPosition = new Vector3(-.18f, .25f, .12f);
        public Vector3 ScreenRotation = new Vector3(12f, 0f, 0f);
        public Vector3 ScreenTextRotation = Vector3.zero;
        public bool ShowScannerReadout = true;
        public float GripScale = 1f;
        [Range(.2f, 1.5f)] public float ForearmLength = .55f;
        public Vector3 RightHandRotation = new Vector3(0f, 0f, -12f);
        public Vector3 LeftHandRotation = new Vector3(0f, 0f, 12f);
        public bool ShowGripGizmos = true;
        public bool UseProceduralHands = true;
        public bool EnableWeaponScreen = true;
        public bool EnableNeon = true;
        public Color NeonColor = new Color(.12f, .95f, 1f);
        public Color SecondaryNeon = new Color(1f, .13f, .72f);
        public float NeonIntensity = .65f;
        public FarAwayHomeScanner Scanner;

        Transform rightHand, leftHand, screenRoot;
        TextMesh screenText;
        Material armor, rubber, glow;
        float reach;
        float nextLookup;

        static Material Make(Color color, bool emissive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            mat.color = color;
            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 2f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return mat;
        }

        static Transform Shape(Transform parent, string name, PrimitiveType primitive,
            Vector3 pos, Vector3 rot, Vector3 scale, Material material)
        {
            GameObject obj = GameObject.CreatePrimitive(primitive);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localEulerAngles = rot;
            obj.transform.localScale = scale;
            Collider collider = obj.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            Renderer renderer = obj.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return obj.transform;
        }

        void Start()
        {
            if (WeaponVisual == null) WeaponVisual = transform;
            armor = Make(new Color(.52f, .58f, .65f), false);
            rubber = Make(new Color(.055f, .075f, .11f), false);
            glow = Make(NeonColor * Mathf.Clamp(NeonIntensity, .05f, 1f), false);
            Build();
        }

        void Build()
        {
            Transform old = WeaponVisual.Find("FAH Weapon Grip and Scanner");
            if (old != null) Destroy(old.gameObject);
            Transform root = new GameObject("FAH Weapon Grip and Scanner").transform;
            root.SetParent(WeaponVisual, false);
            if (UseProceduralHands)
            {
                rightHand = Hand(root, "Right Hand - Trigger Grip", true);
                leftHand = Hand(root, "Left Hand - Support Grip", false);
            }

            screenRoot = new GameObject("FAH Weapon Scanner Screen").transform;
            screenRoot.SetParent(root, false);
            screenRoot.localPosition = ScreenPosition;
            screenRoot.localEulerAngles = ScreenRotation;
            Shape(screenRoot, "Armored Display Housing", PrimitiveType.Cube, Vector3.zero,
                Vector3.zero, new Vector3(.24f, .145f, .035f), rubber);
            Shape(screenRoot, "Dark Display Glass", PrimitiveType.Cube, new Vector3(0f, 0f, -.020f),
                Vector3.zero, new Vector3(.215f, .117f, .004f), rubber);
            Shape(screenRoot, "Top Neon Strip", PrimitiveType.Cube, new Vector3(0f, .065f, -.025f),
                Vector3.zero, new Vector3(.22f, .009f, .009f), glow);
            GameObject textObject = new GameObject("Scanner Readout");
            textObject.transform.SetParent(screenRoot, false);
            textObject.transform.localPosition = new Vector3(-.093f, .045f, -.028f);
            textObject.transform.localRotation = Quaternion.Euler(ScreenTextRotation);
            textObject.transform.localScale = Vector3.one * .012f;
            screenText = textObject.AddComponent<TextMesh>();
            screenText.fontSize = 24;
            screenText.characterSize = .24f;
            screenText.anchor = TextAnchor.UpperLeft;
            screenText.color = new Color(.4f, 1f, .95f);
            screenText.text = "FAH SCAN\nSTANDBY";
            screenRoot.gameObject.SetActive(EnableWeaponScreen);
        }

        Transform Hand(Transform parent, string name, bool right)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            float sign = right ? 1f : -1f;
            Shape(pivot, "Forearm Armor", PrimitiveType.Capsule, new Vector3(sign * .025f, -.10f * ForearmLength, -.09f * ForearmLength),
                new Vector3(65f, 0f, sign * 9f), new Vector3(.10f, .16f * ForearmLength, .10f), armor);
            Shape(pivot, "Glove Palm", PrimitiveType.Cube, Vector3.zero,
                new Vector3(0f, sign * 10f, 0f), new Vector3(.13f, .09f, .15f), rubber);
            Shape(pivot, "Knuckle Guard", PrimitiveType.Cube, new Vector3(0f, .045f, .045f),
                Vector3.zero, new Vector3(.14f, .027f, .06f), armor);
            for (int i = 0; i < 4; i++)
                Shape(pivot, "Articulated Finger " + i, PrimitiveType.Capsule,
                    new Vector3((i - 1.5f) * .033f, -.013f, .112f),
                    new Vector3(65f, 0f, 0f), new Vector3(.028f, .060f, .028f), rubber);
            Shape(pivot, "Thumb", PrimitiveType.Capsule, new Vector3(sign * -.083f, -.018f, .026f),
                new Vector3(0f, 0f, 45f), new Vector3(.034f, .060f, .034f), rubber);
            Shape(pivot, "Wrist Neon", PrimitiveType.Cube, new Vector3(0f, -.085f, -.04f),
                Vector3.zero, new Vector3(.12f, .018f, .018f), glow);
            return pivot;
        }

        void Update()
        {
            if (Scanner == null && Time.time > nextLookup)
            {
                nextLookup = Time.time + 2f;
                Scanner = FindFirstObjectByType<FarAwayHomeScanner>();
            }
            bool scanning = Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.JoystickButton2);
            reach = Mathf.MoveTowards(reach, scanning ? 1f : 0f, Time.deltaTime * 3f);
            if (screenRoot != null) screenRoot.gameObject.SetActive(EnableWeaponScreen);
            if (screenText != null)
            {
                screenText.gameObject.SetActive(ShowScannerReadout);
                screenText.text = Scanner != null
                    ? (scanning ? "SCANNING\n" + Mathf.RoundToInt(Scanner.ScanProgress * 100f) + "%" :
                       "FAH SCAN\n" + Scanner.ScanCount + " LOGS")
                    : "FAH SCAN\nSTANDBY";
            }
        }

        void LateUpdate()
        {
            if (!UseProceduralHands)
            {
                if (rightHand != null) rightHand.gameObject.SetActive(false);
                if (leftHand != null) leftHand.gameObject.SetActive(false);
                return;
            }
            if (rightHand == null || leftHand == null) return;
            float bob = Mathf.Sin(Time.time * 8f) * .003f;
            rightHand.localPosition = RightGrip * GripScale + new Vector3(0f, bob, 0f);
            rightHand.localRotation = Quaternion.Euler(RightHandRotation);
            leftHand.localPosition = LeftGrip * GripScale + new Vector3(-.04f * reach, .12f * reach - bob, .13f * reach);
            leftHand.localRotation = Quaternion.Euler(LeftHandRotation + new Vector3(-30f * reach, 0f, -15f * reach));
        }

        void OnDrawGizmosSelected()
        {
            if (!ShowGripGizmos) return;
            Transform root = WeaponVisual != null ? WeaponVisual : transform;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(root.TransformPoint(RightGrip * GripScale), .055f);
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(root.TransformPoint(LeftGrip * GripScale), .055f);
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(root.TransformPoint(ScreenPosition), new Vector3(.24f, .145f, .035f));
        }

        void OnDestroy()
        {
            if (armor != null) Destroy(armor);
            if (rubber != null) Destroy(rubber);
            if (glow != null) Destroy(glow);
        }
    }
}
