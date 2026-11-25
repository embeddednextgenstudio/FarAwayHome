using UnityEngine;

namespace FarAwayHome.Gameplay.Social
{
    // Nursery models are decorative family actors. They have no recruitment, combat or romance hooks.
    internal sealed class FamilyChildVisual : MonoBehaviour
    {
        readonly Material[] materials = new Material[5];
        Transform figure;
        static GameObject infantPrefab;
        public int Stage { get; private set; }

        internal void Build(string childName, bool female, int stage, int seed, bool fixedBassinet = false)
        {
            Stage = stage;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return;
            materials[0] = Paint(shader, new Color(.30f,.24f,.20f));
            materials[1] = Paint(shader, Color.Lerp(new Color(.75f,.53f,.38f), new Color(.38f,.24f,.18f), (seed % 4) / 3f));
            materials[2] = Paint(shader, female ? new Color(.63f,.39f,.57f) : new Color(.20f,.51f,.61f));
            materials[3] = Paint(shader, new Color(.12f,.14f,.19f));
            materials[4] = Paint(shader, new Color(.91f,.82f,.68f));
            figure = new GameObject("Family character").transform;
            figure.SetParent(transform, false);
            var size = stage == 0 ? .70f : stage == 1 ? .94f : stage == 2 ? 1.12f : 1.35f;
            if (stage == 0)
            {
                if (!fixedBassinet)
                {
                    Part(transform, "Bassinet frame", PrimitiveType.Cube, new Vector3(0,.21f,0), new Vector3(.68f,.42f,.92f), materials[0]);
                    Part(transform, "Bassinet mattress", PrimitiveType.Cube, new Vector3(0,.45f,0), new Vector3(.61f,.12f,.83f), materials[4]);
                    figure.localPosition = new Vector3(0,.51f,0);
                }
                BuildInfant(figure, fixedBassinet);
            }
            else
            {
                float h = size;
                Part(figure, "Sweater", PrimitiveType.Sphere, new Vector3(0,h*.53f,0), new Vector3(.36f*h,.41f*h,.23f*h), materials[2]);
                Part(figure, "Head", PrimitiveType.Sphere, new Vector3(0,h*.86f,.01f), new Vector3(.29f*h,.29f*h,.27f*h), materials[1]);
                Part(figure, "Hair", PrimitiveType.Sphere, new Vector3(0,h*.95f,-.01f), new Vector3(.29f*h,.18f*h,.27f*h), materials[0]);
                for(int side=-1;side<=1;side+=2)
                {
                    var x = side * h;
                    var arm = Part(figure, "Sleeve", PrimitiveType.Capsule, new Vector3(x*.192f,h*.51f,0), new Vector3(.115f*h,.15f*h,.11f*h), materials[2]);
                    arm.localRotation = Quaternion.Euler(0,0,side*13f);
                    Part(figure, "Trouser leg", PrimitiveType.Capsule, new Vector3(x*.085f,h*.22f,0), new Vector3(.13f*h,.21f*h,.13f*h), materials[3]);
                    Part(figure, "Shoe", PrimitiveType.Sphere, new Vector3(x*.085f,h*.049f,.048f*h), new Vector3(.16f*h,.095f*h,.20f*h), materials[4]);
                    Part(figure, "Eye", PrimitiveType.Sphere, new Vector3(x*.048f,h*.875f,.138f*h), Vector3.one * (.031f*h), materials[3]);
                }
            }
            var label = new GameObject("Family name").AddComponent<TextMesh>();
            label.transform.SetParent(transform, false);
            label.transform.localPosition = Vector3.up * (fixedBassinet ? .47f : size + .23f);
            if (fixedBassinet) enabled = false;
            label.text = childName;
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 34;
            label.characterSize = .045f;
            label.color = new Color(.91f,.94f,1f);
        }

        void BuildInfant(Transform parent, bool useLod)
        {
            if (!infantPrefab) infantPrefab = Resources.Load<GameObject>("FamilyNursery/Infant");
            if (!infantPrefab || useLod)
            {
                Part(parent, "Swaddle", PrimitiveType.Sphere, new Vector3(0,.07f,.06f), new Vector3(.31f,.15f,.49f), materials[2]);
                Part(parent, "Head", PrimitiveType.Sphere, new Vector3(0,.12f,-.19f), new Vector3(.19f,.19f,.19f), materials[1]);
            }
            if (!infantPrefab) return;
            var simple = useLod ? parent.GetComponentsInChildren<Renderer>() : null;
            var detailed = Instantiate(infantPrefab, parent, false);
            if (!useLod) return;
            var lod = parent.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[]
            {
                new LOD(.12f, detailed.GetComponentsInChildren<Renderer>()),
                new LOD(.012f, simple)
            });
            lod.RecalculateBounds();
        }

        void Update()
        {
            if (!figure) return;
            var camera = Camera.main;
            if (!camera) return;
            Vector3 toward = Vector3.ProjectOnPlane(camera.transform.position - transform.position, Vector3.up);
            if (toward.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toward), 140f * Time.deltaTime);
            var label = transform.Find("Family name");
            if (label && toward.sqrMagnitude > .01f) label.rotation = Quaternion.LookRotation(-toward, Vector3.up);
            if (Stage == 0) return;
            figure.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 1.3f) * 5f, Mathf.Sin(Time.time * 1.8f) * 1.45f);
        }

        static Material Paint(Shader shader, Color color) => new Material(shader) { color = color };

        static Transform Part(Transform parent, string label, PrimitiveType shape, Vector3 position, Vector3 scale, Material material)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.name = label;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            obj.GetComponent<Collider>().enabled = false;
            return obj.transform;
        }

        void OnDestroy()
        {
            foreach (var material in materials) if (material) Destroy(material);
        }
    }
}
