using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    internal sealed class HelixShoreAnimals : MonoBehaviour
    {
        static readonly Vector2[] DodoSites = { new(-132, -13), new(-132, -44) };
        static readonly Vector2[] TurtleSites = { new(-114, -12), new(-110, -39) };
        static readonly Vector2[] Search =
        {
            Vector2.zero, new(-3, 0), new(3, 0), new(0, 3), new(0, -3),
            new(-5, 2), new(-5, -2), new(5, 2), new(5, -2)
        };
        sealed class Animal
        {
            internal Transform Root;
            internal Vector3 Home, Destination;
            internal float RetargetAt;
            internal bool Turtle, Visible;
            internal PlayableGraph Graph;
            internal AnimationClipPlayable Motion;
            internal Transform[] Flippers;
            internal Quaternion[] Rest;
            internal Transform LeftLeg, RightLeg;
            internal Quaternion LeftRest, RightRest;
            internal Vector3 SwimPoint;
            internal int SwimPhase;
            internal float Gait;
            internal bool Moving, InWater;
        }

        readonly List<Animal> animals = new();
        LakeWaves lake;
        MeshCollider beach;
        Material plumage;
        float nextCheck;
        bool lore, spawned;

        internal static void Install(Transform resort, LakeWaves lake, MeshCollider beach)
        {
            if (!lake || !beach) return;
            var root = new GameObject("Helix shoreline wildlife");
            root.transform.SetParent(resort, false);
            var wildlife = root.AddComponent<HelixShoreAnimals>();
            wildlife.lake = lake;
            wildlife.beach = beach;

        }

        void Spawn()
        {
            var dodo = Resources.Load<GameObject>("HelixWildlife/Dodo");
            var texture = Resources.Load<Texture2D>("HelixWildlife/DodoColor");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            AnimationClip animation = null;
            if (dodo && texture && shader)
            {
                plumage = new Material(shader) { name = "BlueMesh dodo plumage" };
                plumage.SetTexture("_BaseMap", texture);
                plumage.SetFloat("_Smoothness", .12f);
                foreach (var clip in Resources.LoadAll<AnimationClip>("HelixWildlife/Dodo"))
                    if (!clip.legacy && clip.length > .2f && (!animation || clip.length > animation.length)) animation = clip;
                foreach (var point in DodoSites) CreateAnimal(dodo, point, false, animation);
            }

            var turtle = Resources.Load<GameObject>("WorldAdditions/polyfork-sea-turtle");
            if (turtle)
                foreach (var point in TurtleSites) CreateAnimal(turtle, point, true, null);
        }

        void CreateAnimal(GameObject prefab, Vector2 point, bool turtle, AnimationClip clip)
        {
            Vector3 home = default;
            bool found = false;
            foreach (var adjustment in Search)
            {
                var candidate = point + adjustment;
                var world = lake.transform.TransformPoint(new Vector3(candidate.x, 0f, candidate.y));
                if (!DryFoot(world, out home) || NearbyAnimal(home)) continue;
                found = true;
                break;
            }
            if (!found) return;

            var root = new GameObject(turtle ? "Helix sea turtle" : "Helix revived dodo").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(home, Quaternion.Euler(0, turtle ? 120f : 55f, 0));
            var visual = Instantiate(prefab, root, false).transform;
            var surfaces = visual.GetComponentsInChildren<Renderer>();
            if (surfaces.Length == 0) { Destroy(root.gameObject); return; }
            var bounds = surfaces[0].bounds;
            foreach (var surface in surfaces)
            {
                bounds.Encapsulate(surface.bounds);
                if (!turtle) surface.sharedMaterial = plumage;
            }
            float size = turtle ? Mathf.Max(bounds.size.x, bounds.size.z) : bounds.size.y;
            if (size <= .001f) { Destroy(root.gameObject); return; }
            visual.localScale *= (turtle ? .87f : .67f) / size;
            bounds = surfaces[0].bounds;
            foreach (var surface in surfaces) bounds.Encapsulate(surface.bounds);
            visual.position += home - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var animal = new Animal { Root = root, Home = home, Destination = home, Turtle = turtle };

            if (clip)
            {
                var animator = visual.GetComponentInChildren<Animator>();
                if (!animator) animator = visual.gameObject.AddComponent<Animator>();
                animator.applyRootMotion = false;
                animator.fireEvents = false;
                animal.Graph = PlayableGraph.Create("Helix dodo movement");
                animal.Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                animal.Motion = AnimationClipPlayable.Create(animal.Graph, clip);
                animal.Motion.SetTime(animals.Count * .85f);
                AnimationPlayableOutput.Create(animal.Graph, "Dodo", animator).SetSourcePlayable(animal.Motion);
            }
            if (!turtle)
            {
                animal.LeftLeg = FindJoint(visual, "Bone.006");
                animal.RightLeg = FindJoint(visual, "Bone.007");
                if (animal.LeftLeg) animal.LeftRest = animal.LeftLeg.localRotation;
                if (animal.RightLeg) animal.RightRest = animal.RightLeg.localRotation;
            }
            else
            {
                var fins = new List<Transform>(4);
                foreach (var joint in visual.GetComponentsInChildren<Transform>())
                    if (joint.name == "LeftFore" || joint.name == "RightFore" ||
                        joint.name == "LeftHind" || joint.name == "RightHind")
                        fins.Add(joint);
                animal.Flippers = fins.ToArray();
                animal.Rest = new Quaternion[fins.Count];
                for (int i = 0; i < fins.Count; i++) animal.Rest[i] = fins[i].localRotation;
                animal.SwimPoint = lake.ClampToWater(home, .90f);
                animal.RetargetAt = Time.time + 4f + animals.Count * 2f;
            }
            animals.Add(animal);
            root.gameObject.SetActive(false);
        }

        static Transform FindJoint(Transform visual, string name)
        {
            foreach (var bone in visual.GetComponentsInChildren<Transform>())
                if (bone.name == name) return bone;
            return null;
        }

        bool NearbyAnimal(Vector3 point)
        {
            foreach (var other in animals)
                if ((other.Home - point).sqrMagnitude < 4f) return true;
            return false;
        }

        bool DryFoot(Vector3 origin, out Vector3 foot)
        {
            var ray = new Ray(new Vector3(origin.x, lake.transform.position.y + 3.5f, origin.z), Vector3.down);
            if (beach && beach.Raycast(ray, out var hit, 7.5f) && hit.normal.y > .72f &&
                hit.point.y >= lake.HeightAt(hit.point) + .08f &&
                !Physics.CheckSphere(hit.point + Vector3.up * .31f, .21f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
            {
                foot = hit.point + Vector3.up * .018f;
                return true;
            }
            foot = default;
            return false;
        }

        void Update()
        {
            if (!lake || !beach || Time.timeScale <= 0f) return;
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + .7f;
                var camera = Camera.main;
                if (!spawned && camera && (camera.transform.position - lake.transform.TransformPoint(new Vector3(-123, 0, -25))).sqrMagnitude < 155f * 155f)
                {
                    spawned = true;
                    Spawn();
                }
                lore = false;
                foreach (var animal in animals)
                {
                    float range = camera ? (camera.transform.position - animal.Root.position).sqrMagnitude : float.PositiveInfinity;
                    bool visible = range < (animal.Visible ? 125f * 125f : 108f * 108f);
                    if (visible != animal.Visible)
                    {
                        animal.Visible = visible;
                        animal.Root.gameObject.SetActive(visible);
                        if (animal.Graph.IsValid()) { if (visible) animal.Graph.Play(); else animal.Graph.Stop(); }
                    }
                    if (!animal.Turtle && range < 5.3f * 5.3f) lore = true;
                }
            }
            foreach (var animal in animals)
                if (animal.Visible)
                {
                    if (animal.Turtle) TickTurtle(animal);
                    else Walk(animal);
                }
        }

        void Walk(Animal animal)
        {
            float now = Time.time;
            if (now >= animal.RetargetAt)
            {
                float angle = now * (animal.Turtle ? .39f : .76f) + animal.Home.x;
                var offset = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * (animal.Turtle ? 2.1f : 3.4f);
                animal.Destination = DryFoot(animal.Home + offset, out var chosen) ? chosen : animal.Home;
                animal.RetargetAt = now + (animal.Turtle ? 9f : 6f);
            }
            var heading = Vector3.ProjectOnPlane(animal.Destination - animal.Root.position, Vector3.up);
            bool moving = heading.sqrMagnitude > .08f;
            if (moving)
            {
                var next = animal.Root.position + Vector3.ClampMagnitude(heading, (animal.Turtle ? .22f : .48f) * Time.deltaTime);
                Vector3 delta = next - animal.Root.position;
                if (delta.sqrMagnitude > .000001f && DryFoot(next, out var ground) &&
                    Mathf.Abs(ground.y - animal.Root.position.y) < .17f)
                {
                    animal.Root.position = ground;
                    animal.Root.rotation = Quaternion.RotateTowards(animal.Root.rotation,
                        Quaternion.LookRotation(heading), (animal.Turtle ? 48f : 92f) * Time.deltaTime);
                }
                else if (delta.sqrMagnitude > .000001f) { moving = false; animal.RetargetAt = now + .6f; }
            }

            if (animal.Graph.IsValid())
            {
                double duration = animal.Motion.GetAnimationClip().length;
                if (animal.Motion.GetTime() >= duration) animal.Motion.SetTime(animal.Motion.GetTime() % duration);
                animal.Motion.SetSpeed(moving ? 1f : .58f);
            }
            animal.Moving = moving;
            if (moving) animal.Gait += Time.deltaTime * 9f;
        }

        void TickTurtle(Animal animal)
        {
            if (Time.time >= animal.RetargetAt && (animal.Root.position - animal.Destination).sqrMagnitude < .16f)
            {
                switch (animal.SwimPhase)
                {
                    case 0:
                        Vector3 alongShore = animal.Home + Vector3.forward * (animal.Home.z < lake.transform.position.z - 25f ? 3f : -3f);
                        animal.Destination = DryFoot(alongShore, out var sand) ? sand : animal.Home;
                        animal.RetargetAt = Time.time + 3f;
                        break;
                    case 1:
                        animal.Destination = animal.SwimPoint;
                        animal.RetargetAt = Time.time + 4f;
                        break;
                    case 2:
                        animal.Destination = lake.ClampToWater(animal.SwimPoint + Vector3.forward * 6f, .91f);
                        animal.RetargetAt = Time.time + 3f;
                        break;
                    case 3:
                        animal.Destination = animal.SwimPoint;
                        break;
                    default:
                        animal.Destination = animal.Home;
                        animal.RetargetAt = Time.time + 12f;
                        break;
                }
                animal.Destination.y = animal.Root.position.y;
                animal.SwimPhase = (animal.SwimPhase + 1) % 5;
            }

            Vector3 heading = Vector3.ProjectOnPlane(animal.Destination - animal.Root.position, Vector3.up);
            animal.Moving = heading.sqrMagnitude > .12f;
            float speed = animal.InWater ? 1.25f : .45f;
            Vector3 next = animal.Root.position + Vector3.ClampMagnitude(heading, speed * Time.deltaTime);
            float water = lake.HeightAt(next);
            bool dry = TrySandHeight(next, out float ground);
            Vector3 offset = next - lake.transform.position;
            float radius = new Vector2(offset.x / lake.Radius.x, offset.z / lake.Radius.y).sqrMagnitude;
            animal.InWater = radius < 1f && (!dry || ground < water - .09f);
            next.y = animal.InWater ? (dry ? Mathf.Max(ground, water - .20f) : water - .20f) : dry ? ground : animal.Root.position.y;
            animal.Root.position = next;
            animal.Destination.y = next.y;
            if (animal.Moving)
            {
                animal.Gait += Time.deltaTime * (animal.InWater ? 3.9f : 6f);
                Quaternion facing = Quaternion.LookRotation(heading);
                animal.Root.rotation = Quaternion.RotateTowards(animal.Root.rotation, facing, 70f * Time.deltaTime);
            }
        }

        bool TrySandHeight(Vector3 point, out float height)
        {
            var start = new Vector3(point.x, lake.transform.position.y + 3f, point.z);
            if (beach.Raycast(new Ray(start, Vector3.down), out var hit, 9f))
            {
                height = hit.point.y + .016f;
                return true;
            }
            height = 0f;
            return false;
        }

        void LateUpdate()
        {
            foreach (var animal in animals)
            {
                if (!animal.Visible) continue;
                float stride = animal.Moving ? Mathf.Sin(animal.Gait) : 0f;
                if (animal.LeftLeg)
                    animal.LeftLeg.localRotation = animal.LeftRest * Quaternion.Euler(stride * 27f, 0f, 0f);
                if (animal.RightLeg)
                    animal.RightLeg.localRotation = animal.RightRest * Quaternion.Euler(-stride * 27f, 0f, 0f);
                if (animal.Flippers == null) continue;
                for (int i = 0; i < animal.Flippers.Length; i++)
                {
                    float sign = animal.Flippers[i].name.StartsWith("Left") ? 1f : -1f;
                    animal.Flippers[i].localRotation = animal.Rest[i] * (animal.InWater
                        ? Quaternion.Euler(stride * 34f * sign, stride * 23f * sign, 0f)
                        : Quaternion.Euler(0f, stride * 12f * sign, 0f));
                }
            }
        }

        void OnGUI()
        {
            if (!lore || FieldTerminal.CapturesInput || PhotoMode.CapturesInput || MarsInvasion.CapturesInput) return;
            GUI.Box(new Rect((Screen.width - 460) * .5f, Screen.height - 124f, 460f, 36f),
                "Helix wildlife · Mars scientists brought the dodo back.");
        }

        void OnDestroy()
        {
            foreach (var animal in animals)
                if (animal.Graph.IsValid()) animal.Graph.Destroy();
            if (plumage) Destroy(plumage);
        }
    }
}
