using System;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Sci-fi effects for the Lattice Carbine only. Delete this file and SciFiGlow.shader to undo.
    public sealed class LatticeCarbineFx : MonoBehaviour
    {
        static readonly Color Cool = new(0.1f, 0.9f, 1f), Hot = new(1f, 0.4f, 0.08f);
        internal static Material dot, line;

        WeaponController weapon;
        Transform anchor, ringA, ringB, core;
        LineRenderer lineA, lineB;
        Renderer coreRenderer;
        Light glow;
        float heat, flash;
        int layer;
        bool resolved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var host = new GameObject("Lattice Carbine FX installer");
            DontDestroyOnLoad(host);
            host.AddComponent<Installer>();
        }

        sealed class Installer : MonoBehaviour
        {
            float next;
            void Update()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 1f;
                foreach (var w in FindObjectsByType<WeaponController>())
                    if (w.WeaponName == "Lattice Carbine" && w.WeaponMuzzle && !w.GetComponent<LatticeCarbineFx>())
                        w.gameObject.AddComponent<LatticeCarbineFx>();
            }
        }

        // A short-lived effect: calls step with 0..1, then removes itself.
        internal sealed class Burst : MonoBehaviour
        {
            public float life;
            public Action<float> step;
            float age;
            void Update()
            {
                age += Time.deltaTime;
                if (age >= life) { Destroy(gameObject); return; }
                step?.Invoke(age / life);
            }
        }

        void Start()
        {
            weapon = GetComponent<WeaponController>();
            if (!MakeMaterials()) { enabled = false; return; }
            var renderer = weapon.WeaponRoot ? weapon.WeaponRoot.GetComponentInChildren<Renderer>(true) : null;
            layer = renderer ? renderer.gameObject.layer : weapon.WeaponMuzzle.gameObject.layer;

            anchor = new GameObject("Lattice emitter").transform;
            anchor.SetParent(weapon.WeaponMuzzle, false);
            Vector3 s = weapon.WeaponMuzzle.lossyScale;
            anchor.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(s.x)), 1f / Mathf.Max(.001f, Mathf.Abs(s.y)), 1f / Mathf.Max(.001f, Mathf.Abs(s.z)));

            ringA = Ring("Ring A", -0.05f, 0.045f, out lineA);
            ringB = Ring("Ring B", -0.12f, 0.055f, out lineB);
            core = Quad("Core", anchor, layer, out coreRenderer);

            glow = new GameObject("Muzzle light").AddComponent<Light>();
            glow.transform.SetParent(anchor, false);
            glow.type = LightType.Point;
            glow.range = 6f;
            glow.intensity = 0f;

            weapon.OnInstantShotResolved += OnResolved;
            weapon.OnShootProcessed += OnFired;
        }

        void OnDestroy()
        {
            if (weapon)
            {
                weapon.OnInstantShotResolved -= OnResolved;
                weapon.OnShootProcessed -= OnFired;
            }
            if (anchor) Destroy(anchor.gameObject);
        }

        internal static bool MakeMaterials()
        {
            if (dot && line) return true;
            var shader = Resources.Load<Shader>("SciFiGlow");
            if (!shader) { Debug.LogWarning("Put SciFiGlow.shader in Assets/Resources."); return false; }
            var round = new Texture2D(64, 64) { wrapMode = TextureWrapMode.Clamp };
            var soft = new Texture2D(4, 32) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                    round.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2)));
                }
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 4; x++)
                    soft.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - Mathf.Abs(y - 15.5f) / 15.5f)));
            round.Apply();
            soft.Apply();
            dot = new Material(shader) { mainTexture = round };
            line = new Material(shader) { mainTexture = soft };
            dot.SetColor("_Color", Color.white * 2.5f); // above 1 so Bloom picks it up
            line.SetColor("_Color", Color.white * 2.5f);
            return true;
        }

        internal static LineRenderer Line(string name, Transform parent, int layer, float width, int points)
        {
            var go = new GameObject(name) { layer = layer };
            if (parent) go.transform.SetParent(parent, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = line;
            l.widthMultiplier = width;
            l.positionCount = points;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }

        internal static Transform Quad(string name, Transform parent, int layer, out Renderer renderer)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.layer = layer;
            if (parent) go.transform.SetParent(parent, false);
            var filter = go.GetComponent<MeshFilter>();
            var mesh = filter.mesh;
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = dot;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<OwnedMesh>().mesh = mesh;
            return go.transform;
        }

        internal sealed class OwnedMesh : MonoBehaviour
        {
            public Mesh mesh;
            void OnDestroy() { if (mesh) Destroy(mesh); }
        }

        internal static void Tint(Transform quad, Color color)
        {
            var mesh = quad.GetComponent<OwnedMesh>().mesh;
            mesh.colors = new[] { color, color, color, color };
        }

        internal static void Colour(LineRenderer l, Color color) { l.startColor = l.endColor = color; }

        Transform Ring(string name, float z, float radius, out LineRenderer l)
        {
            // An open hexagon, so the spin is easy to see.
            l = Line(name, anchor, layer, 0.008f, 6);
            l.useWorldSpace = false;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                l.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0));
            }
            l.transform.localPosition = new Vector3(0, 0, z);
            return l.transform;
        }

        void LateUpdate()
        {
            bool active = weapon.IsWeaponActive;
            anchor.gameObject.SetActive(active);
            if (!active) return;

            heat = Mathf.MoveTowards(heat, 0f, Time.deltaTime * 0.55f);
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 14f);
            Color colour = Color.Lerp(Cool, Hot, heat);

            float spin = (60f + heat * 900f) * Time.deltaTime;
            ringA.Rotate(0, 0, spin, Space.Self);
            ringB.Rotate(0, 0, -spin * 0.7f, Space.Self);
            Colour(lineA, colour);
            Colour(lineB, colour);

            var view = Camera.main;
            if (view) core.rotation = view.transform.rotation;
            core.localScale = Vector3.one * (0.05f + heat * 0.04f + flash * 0.22f);
            Tint(core, Color.Lerp(colour, Color.white, flash));
            glow.color = colour;
            glow.intensity = flash * 2.5f + heat * 0.4f;
        }

        void OnFired()
        {
            heat = Mathf.Clamp01(heat + 0.12f);
            flash = 1f;

            // Projectile shots report no hit result, so look ahead for the beam's end.
            if (!resolved)
            {
                var muzzle = weapon.WeaponMuzzle;
                bool hit = Physics.Raycast(muzzle.position, muzzle.forward, out var info, 250f, ~0, QueryTriggerInteraction.Ignore);
                Beam(muzzle.position, hit ? info.point : muzzle.position + muzzle.forward * 80f);
                if (hit) Impact(info.point, info.normal);
            }
            resolved = false;
        }

        void OnResolved(ShotResult shot)
        {
            resolved = true;
            Beam(weapon.WeaponMuzzle.position, shot.End);
            if (!shot.Collider) return;
            Vector3 normal = shot.Normal.sqrMagnitude > .1f ? shot.Normal : (shot.Origin - shot.End).normalized;
            Impact(shot.End, normal);
        }

        void Beam(Vector3 from, Vector3 to)
        {
            var wide = Line("Lattice beam", null, 0, 0.11f, 2);
            var thin = Line("Core", wide.transform, 0, 0.025f, 2);
            wide.SetPosition(0, from); wide.SetPosition(1, to);
            thin.SetPosition(0, from); thin.SetPosition(1, to);
            var burst = wide.gameObject.AddComponent<Burst>();
            burst.life = 0.11f;
            burst.step = t =>
            {
                Colour(wide, new Color(Cool.r, Cool.g, Cool.b, 0.7f * (1 - t)));
                Colour(thin, new Color(0.85f, 1f, 1f, 1 - t));
                wide.widthMultiplier = 0.11f * (1 - t);
            };
            burst.step(0f);
        }

        void Impact(Vector3 point, Vector3 normal)
        {
            var root = new GameObject("Lattice impact").transform;
            root.SetPositionAndRotation(point + normal * 0.02f, Quaternion.LookRotation(normal));

            // A grid that snaps onto the surface and fades.
            var grid = new List<LineRenderer>();
            for (int i = -2; i <= 2; i++)
                for (int axis = 0; axis < 2; axis++)
                {
                    var l = Line("Grid", root, 0, 0.012f, 2);
                    l.useWorldSpace = false;
                    float o = i * 0.11f, reach = i == 0 ? 0.3f : 0.24f;
                    l.SetPosition(0, axis == 0 ? new Vector3(o, -reach) : new Vector3(-reach, o));
                    l.SetPosition(1, axis == 0 ? new Vector3(o, reach) : new Vector3(reach, o));
                    grid.Add(l);
                }

            var flare = Quad("Flare", root, 0, out _);
            flare.localPosition = new Vector3(0, 0, 0.03f);

            var sparks = new LineRenderer[9];
            var velocity = new Vector3[9];
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i] = Line("Spark", root, 0, 0.015f, 2);
                velocity[i] = (normal + UnityEngine.Random.onUnitSphere).normalized * UnityEngine.Random.Range(2f, 5.5f);
            }

            var burst = root.gameObject.AddComponent<Burst>();
            burst.life = 0.55f;
            burst.step = t =>
            {
                float seconds = t * 0.55f, fade = 1 - t;
                root.localScale = Vector3.one * Mathf.Lerp(0.35f, 1f, 1 - fade * fade * fade);
                foreach (var l in grid) Colour(l, new Color(Cool.r, Cool.g, Cool.b, fade * fade));
                flare.localScale = Vector3.one * (0.6f * Mathf.Clamp01(1 - t * 4));
                Tint(flare, new Color(0.7f, 1f, 1f, Mathf.Clamp01(1 - t * 4)));
                for (int i = 0; i < sparks.Length; i++)
                {
                    Vector3 head = point + velocity[i] * seconds + Physics.gravity * (0.5f * seconds * seconds);
                    sparks[i].SetPosition(0, head);
                    sparks[i].SetPosition(1, head - (velocity[i] + Physics.gravity * seconds) * 0.025f);
                    Colour(sparks[i], new Color(0.6f, 1f, 1f, fade));
                }
            };
            burst.step(0f);
        }
    }
}
