using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class HomeFireside : MonoBehaviour
    {
        readonly Material[] materials = new Material[4];
        readonly Transform[] flames = new Transform[8];
        Transform props;
        Light glow;
        float sceneTime;

        internal static void Install(HomeArcade cabinet)
        {
            Transform nearest = null;
            float distance = 6f * 6f;
            foreach (var root in cabinet.gameObject.scene.GetRootGameObjects())
            foreach (var item in root.GetComponentsInChildren<Renderer>(true))
            {
                if (item.name != "Sofa" || item.transform.parent?.name != "Living Area") continue;
                float sq = (item.bounds.center - cabinet.transform.position).sqrMagnitude;
                if (sq >= distance) continue;
                distance = sq;
                nearest = item.transform;
            }
            if (!nearest || nearest.TryGetComponent<HomeFireside>(out _)) return;
            var room = nearest.gameObject.AddComponent<HomeFireside>();
            room.Build(nearest);
        }

        void Build(Transform sofa)
        {
            var cushion = sofa.GetComponent<Renderer>().bounds;
            var room = sofa.parent;
            props = new GameObject("Fireside lounge").transform;
            props.SetParent(room, false);
            props.position = cushion.center + sofa.forward * -.55f;
            props.rotation = sofa.rotation;
            materials[0] = Surface(new Color(.16f, .13f, .12f), false);
            materials[1] = Surface(new Color(.045f, .035f, .032f), false);
            materials[2] = Surface(new Color(.9f, .72f, .49f), false);
            materials[3] = Surface(new Color(1f, .28f, .035f), true);

            Vector3 hearth = cushion.center - sofa.right * 1.9f - sofa.forward * 1.6f;
            hearth.y = cushion.min.y + .44f;
            Block("Hearth stone", hearth, new Vector3(1.14f,.89f,.42f), 0);
            Block("Firebox inset", hearth + sofa.forward * .22f, new Vector3(.88f,.56f,.04f), 1);
            Block("Hearth ledge", hearth + Vector3.up * .47f, new Vector3(1.21f,.10f,.48f), 0);
            Block("Ember bed", hearth - Vector3.up * .22f + sofa.forward * .27f, new Vector3(.69f,.06f,.20f), 3);
            for (int i = 0; i < 5; i++)
            {
                var p = hearth + sofa.right * ((i - 2) * .13f) - Vector3.up * .12f + sofa.forward * .29f;
                flames[i] = Flame(p, .092f);
            }
            glow = new GameObject("Fireside glow").AddComponent<Light>();
            glow.transform.SetParent(props, false);
            glow.transform.position = hearth + sofa.forward * .47f + Vector3.up * .06f;
            glow.color = new Color(1f, .46f, .18f);
            glow.range = 4.4f;

            var table = room.Find("Coffee Table");
            if (table && table.TryGetComponent<Renderer>(out var top))
            {
                Vector3 at = top.bounds.center;
                at.y = top.bounds.max.y;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 wax = at - sofa.right * (.42f - i * .14f) + sofa.forward * .10f;
                    float height = .10f + i * .04f;
                    Block("Pillar candle", wax + Vector3.up * (height * .5f),
                        new Vector3(.09f,height,.09f), 2, PrimitiveType.Cylinder);
                    flames[i + 5] = Flame(wax + Vector3.up * (height + .022f), .023f);
                }
            }
        }

        void Update()
        {
            if (!props) return;
            var view = Camera.main;
            bool nearby = view && (view.transform.position - props.position).sqrMagnitude < 18f * 18f;
            if (props.gameObject.activeSelf != nearby) props.gameObject.SetActive(nearby);
            if (!nearby) return;
            sceneTime += Time.deltaTime;
            glow.intensity = 2.15f + Mathf.Sin(sceneTime * 12f) * .22f + Mathf.Sin(sceneTime * 7f) * .19f;
            for (int i = 0; i < flames.Length; i++)
            {
                if (!flames[i]) continue;
                float width = i < 5 ? .092f : .023f;
                flames[i].localScale = new Vector3(width, width * (2.4f + Mathf.Sin(sceneTime * 10 + i * 2.3f) * .64f), width);
                flames[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(sceneTime * 6f + i) * 13f);
            }
        }

        Material Surface(Color color, bool unlit)
        {
            var mat = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            return mat;
        }

        Transform Flame(Vector3 point, float width) => Block("Flame", point, new Vector3(width,width * 2.4f,width), 3, PrimitiveType.Sphere);

        Transform Block(string name, Vector3 position, Vector3 size, int material, PrimitiveType shape = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            go.transform.SetParent(props, false);
            go.transform.position = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = materials[material];
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            return go.transform;
        }

        void OnDestroy()
        {
            if (props) Destroy(props.gameObject);
            foreach (var mat in materials) if (mat) Destroy(mat);
        }
    }
}
