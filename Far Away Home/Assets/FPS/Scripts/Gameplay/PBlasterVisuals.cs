using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    /// <summary>Procedural gun model and energy effects for the P-Blaster.</summary>
    public sealed partial class PBlaster
    {
        const int ParticleCount = 5000, Sides = 48;
        static readonly Color Energy = new Color(.15f, 1f, .55f);

        ParticleSystem particles;
        readonly ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[ParticleCount];
        readonly Vector3[] shape = new Vector3[ParticleCount]; // offsets from the ally's feet
        readonly LineRenderer[] beams = new LineRenderer[3];
        readonly List<Object> gunAssets = new List<Object>();
        Material glow;
        Light flash;
        GameObject gun;
        Transform muzzle, core, orbit;

        // ---------- Gun model ----------

        void BuildGun()
        {
            gun = new GameObject("P-Blaster viewmodel");
            gun.transform.SetParent(player.PlayerCamera.transform, false);
            gun.transform.localPosition = new Vector3(.19f, -.145f, .5f);
            gun.transform.localRotation = Quaternion.Euler(-1f, -3f, 0f);

            var steel = Surface(new Color(.46f, .5f, .57f), .35f, .45f);
            var dark = Surface(new Color(.07f, .08f, .1f), .2f, .35f);
            var brass = Surface(new Color(.8f, .52f, .2f), .5f, .45f);
            var lit = Surface(Energy * .4f, 0f, .9f, Energy * 3f);

            // (z, radius) profiles, spun around the barrel axis
            Lathe(steel, V(-.13f, 0), V(-.125f, .022f), V(-.1f, .042f), V(-.04f, .05f), V(.05f, .046f),
                V(.08f, .032f), V(.09f, .032f), V(.095f, .022f), V(.1f, 0));
            Lathe(dark, V(.09f, .016f), V(.24f, .014f), V(.24f, 0));
            Lathe(steel, V(.23f, .018f), V(.245f, .034f), V(.275f, .04f), V(.28f, .03f), V(.255f, .014f), V(.255f, 0));
            for (int i = 0; i < 4; i++) Ring(brass, .115f + i * .029f, .025f - i * .001f, .005f);
            Ring(lit, .272f, .031f, .0035f);
            Ring(lit, .082f, .035f, .003f);
            Ring(brass, -.085f, .045f, .004f);

            var grip = Lathe(dark, V(-.065f, 0), V(-.06f, .022f), V(0, .019f), V(.06f, .025f), V(.065f, 0));
            grip.localPosition = new Vector3(0f, -.085f, -.065f);
            grip.localRotation = Quaternion.Euler(108f, 0f, 0f);
            grip.localScale = new Vector3(.8f, 1.15f, 1f);

            var guard = Ring(steel, 0f, .027f, .004f);
            guard.localPosition = new Vector3(0f, -.062f, -.012f);
            guard.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // Glass particle chamber on top
            var socket = Ring(brass, 0f, .032f, .006f);
            socket.localPosition = new Vector3(0f, .056f, -.02f);
            socket.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var glass = Sphere(Additive(new Color(.3f, .8f, .7f, .12f), null), .074f);
            glass.localPosition = new Vector3(0f, .082f, -.02f);
            core = Sphere(lit, .028f);
            core.localPosition = glass.localPosition;
            orbit = new GameObject("Orbit").transform;
            orbit.SetParent(gun.transform, false);
            orbit.localPosition = glass.localPosition;
            for (int i = 0; i < 14; i++)
                Sphere(lit, .006f, orbit).localPosition = Random.onUnitSphere * .025f;

            BuildHands();
            HideSuitArms();

            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(gun.transform, false);
            muzzle.localPosition = new Vector3(0f, 0f, .285f);
        }

        void AnimateGun()
        {
            if (!core) return;
            bool full = state == State.Stored;
            orbit.gameObject.SetActive(state != State.Ready);
            orbit.Rotate(new Vector3(130f, 250f, 70f) * Time.deltaTime, Space.Self);
            core.localScale = Vector3.one * (.028f + (full ? .012f : 0f) +
                Mathf.Sin(Time.time * (full ? 11f : 3f)) * .003f);
        }

        void DestroyGun()
        {
            foreach (var arm in hiddenArms) if (arm) arm.enabled = true;
            hiddenArms.Clear();
            if (gun) Destroy(gun);
            foreach (var asset in gunAssets) Destroy(asset);
            gunAssets.Clear();
        }

        // ---------- Hands ----------

        readonly List<Renderer> hiddenArms = new List<Renderer>();

        /// <summary>The suit's default arms don't follow this gun, so swap them out.</summary>
        void HideSuitArms()
        {
            var arms = player.PlayerCamera.transform.Find("FAH First Person Suit Arms");
            if (!arms) return;
            foreach (var arm in arms.GetComponentsInChildren<Renderer>(true))
                if (arm.enabled) { arm.enabled = false; hiddenArms.Add(arm); }
        }

        void BuildHands()
        {
            var glove = Surface(new Color(.09f, .13f, .18f), 0f, .3f);
            var suit = Surface(new Color(.62f, .65f, .7f), 0f, .25f);

            // Right hand: palm behind the grip, three fingers round the front, index on the trigger
            Limb(glove, P(.04f, -.11f, -.125f), P(.028f, -.078f, -.075f), .027f, .026f);
            var down = new Vector3(0f, -.95f, -.31f);
            var front = new Vector3(0f, -.31f, .95f);
            for (int i = 0; i < 3; i++)
            {
                var c = new Vector3(0f, -.085f, -.065f) + down * (-.012f + i * .023f);
                var side = Vector3.right;
                Finger(glove, .0115f, c + side * .028f - front * .012f, c + side * .025f + front * .022f,
                    c + front * .034f, c - side * .023f + front * .022f);
            }
            Finger(glove, .0115f, P(.031f, -.047f, -.082f), P(.029f, -.052f, -.035f), P(.006f, -.058f, -.018f));
            Finger(glove, .013f, P(.022f, -.06f, -.1f), P(-.02f, -.043f, -.093f), P(-.038f, -.033f, -.055f));
            Limb(glove, P(.052f, -.128f, -.15f), P(.04f, -.11f, -.125f), .037f, .031f);
            Limb(suit, P(.15f, -.29f, -.38f), P(.052f, -.128f, -.15f), .052f, .034f);

            // Left hand: cradles the body from underneath
            Limb(glove, P(-.062f, -.1f, -.025f), P(-.036f, -.066f, .02f), .025f, .025f);
            for (int i = 0; i < 4; i++)
            {
                float z = -.004f + i * .023f;
                Finger(glove, .0105f, Around(215f, z), Around(260f, z), Around(305f, z), Around(348f, z));
            }
            Finger(glove, .012f, Around(212f, -.02f), Around(180f, .008f), Around(155f, .038f));
            Limb(glove, P(-.079f, -.122f, -.05f), P(-.062f, -.1f, -.025f), .035f, .029f);
            Limb(suit, P(-.29f, -.3f, -.27f), P(-.079f, -.122f, -.05f), .052f, .033f);
        }

        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        static Vector3 Around(float degrees, float z)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * .056f, Mathf.Sin(a) * .056f, z);
        }

        void Finger(Material material, float radius, params Vector3[] joints)
        {
            for (int i = 0; i < joints.Length - 1; i++)
                Limb(material, joints[i], joints[i + 1], radius, radius * .92f);
        }

        /// <summary>A rounded, tapered segment from a to b.</summary>
        void Limb(Material material, Vector3 a, Vector3 b, float startRadius, float endRadius)
        {
            float length = (b - a).magnitude;
            var part = Lathe(material, V(-startRadius, 0), V(-.7f * startRadius, .7f * startRadius),
                V(0, startRadius), V(length, endRadius), V(length + .7f * endRadius, .7f * endRadius),
                V(length + endRadius, 0));
            part.localPosition = a;
            part.localRotation = Quaternion.FromToRotation(Vector3.forward, b - a);
        }

        static Vector2 V(float z, float radius) => new Vector2(z, radius);

        Transform Ring(Material material, float z, float radius, float tube)
        {
            var profile = new Vector2[25];
            for (int i = 0; i < profile.Length; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                profile[i] = V(z + Mathf.Sin(a) * tube, radius + Mathf.Cos(a) * tube);
            }
            return Lathe(material, profile);
        }

        Transform Lathe(Material material, params Vector2[] profile)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int p = 0; p < profile.Length - 1; p++)
            {
                int start = vertices.Count;
                for (int s = 0; s <= Sides; s++)
                {
                    float a = s / (float)Sides * Mathf.PI * 2f;
                    for (int end = 0; end < 2; end++)
                    {
                        var point = profile[p + end];
                        vertices.Add(new Vector3(Mathf.Cos(a) * point.y, Mathf.Sin(a) * point.y, point.x));
                    }
                }
                for (int s = 0; s < Sides; s++)
                {
                    int a = start + s * 2, c = a + 1, b = a + 2, d = a + 3;
                    triangles.AddRange(new[] { a, b, c, b, d, c });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            gunAssets.Add(mesh);
            var part = new GameObject("Part");
            part.transform.SetParent(gun.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        Transform Sphere(Material material, float size, Transform parent = null)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var solid = part.GetComponent<Collider>();
            solid.enabled = false;
            Destroy(solid);
            part.transform.SetParent(parent ? parent : gun.transform, false);
            part.transform.localScale = Vector3.one * size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        Material Surface(Color color, float metallic, float smoothness, Color emission = default)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader ? shader : Shader.Find("Standard"));
            material.color = color;
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            gunAssets.Add(material);
            return material;
        }

        /// <summary>See-through glowing material. Pass a texture for soft particles.</summary>
        Material Additive(Color color, Texture texture)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var material = new Material(shader ? shader : Shader.Find("Sprites/Default"));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.color = color;
            material.SetColor("_BaseColor", color);
            if (texture) material.mainTexture = texture;
            if (texture) material.SetTexture("_BaseMap", texture);
            return material;
        }

        // ---------- Energy effects ----------

        void BuildEffects()
        {
            const int size = 64;
            var dot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                    dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2f)));
                }
            dot.Apply();
            glow = Additive(Color.white, dot);

            var go = new GameObject("P-Blaster particles");
            go.transform.SetParent(transform, false);
            particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = ParticleCount;
            main.playOnAwake = false;
            var emission = particles.emission;
            emission.enabled = false;
            var view = go.GetComponent<ParticleSystemRenderer>();
            view.sharedMaterial = glow;
            view.shadowCastingMode = ShadowCastingMode.Off;

            var beamMaterial = Additive(Color.white, null);
            for (int i = 0; i < beams.Length; i++)
            {
                var line = new GameObject("Beam").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial = beamMaterial;
                line.positionCount = 40;
                line.startWidth = .012f;
                line.endWidth = .03f;
                line.startColor = new Color(.7f, 1f, .9f, .9f);
                line.endColor = new Color(.1f, 1f, .5f, .2f);
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.enabled = false;
                beams[i] = line;
            }
            flash = new GameObject("P-Blaster light").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.color = Energy;
            flash.range = 7f;
            flash.enabled = false;
        }

        void SampleShape()
        {
            var points = new List<Vector3>();
            var mesh = new Mesh();
            foreach (var skin in ally.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMesh) continue;
                skin.BakeMesh(mesh, true);
                var v = mesh.vertices;
                var t = mesh.triangles;
                // Points across each triangle, not only its corners, for a solid silhouette
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    float a = Random.value, b = Random.value;
                    if (a + b > 1f) { a = 1f - a; b = 1f - b; }
                    var p = v[t[i]] + (v[t[i + 1]] - v[t[i]]) * a + (v[t[i + 2]] - v[t[i]]) * b;
                    points.Add(skin.transform.TransformPoint(p) - ally.transform.position);
                }
            }
            Destroy(mesh);
            for (int i = 0; i < ParticleCount; i++)
                shape[i] = points.Count > 0 ? points[Random.Range(0, points.Count)]
                    : new Vector3(Random.Range(-.3f, .3f), Random.Range(0f, AllyHeight), Random.Range(-.2f, .2f));
        }

        void AnimateStream()
        {
            if (!particles) BuildEffects();
            timer += Time.deltaTime;
            bool absorbing = state == State.Absorbing;
            Vector3 feet = ally.transform.position;
            Vector3 tip = muzzle ? muzzle.position : player.PlayerCamera.transform.position;
            Vector3 axis = (feet + Vector3.up - tip).normalized;
            Vector3 side = Vector3.Cross(axis, Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, axis);

            int alive = 0;
            for (int i = 0; i < ParticleCount; i++)
            {
                float delay = (i % 100) / 100f * .4f;
                float k = Mathf.Clamp01((timer / StreamTime - delay) / .6f);
                if (!absorbing) k = 1f - k; // 0 = body, 1 = muzzle
                if (absorbing && k >= 1f) continue;
                float angle = i * 2.4f + k * 14f + Time.time * 4f;
                float radius = Mathf.Sin(k * Mathf.PI) * (.08f + (i % 13) * .025f);
                Vector3 swirl = (side * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius;
                var color = Color.Lerp(Energy, new Color(.6f, .9f, 1f), i % 7 / 6f);
                color.a = .75f;
                buffer[alive++] = new ParticleSystem.Particle
                {
                    position = Vector3.Lerp(feet + shape[i], tip, k * k) + swirl,
                    startColor = color,
                    startSize = Mathf.Lerp(i % 31 == 0 ? .11f : .035f, .008f, k),
                    startLifetime = 10f,
                    remainingLifetime = 10f
                };
            }
            particles.SetParticles(buffer, alive);

            float strength = Mathf.Sin(Mathf.Clamp01(timer / StreamTime) * Mathf.PI);
            for (int b = 0; b < beams.Length; b++)
            {
                var line = beams[b];
                line.enabled = true;
                line.widthMultiplier = strength;
                for (int p = 0; p < line.positionCount; p++)
                {
                    float k = p / (line.positionCount - 1f);
                    float angle = k * 16f - Time.time * 18f + b * 2.1f;
                    Vector3 twist = (side * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * (Mathf.Sin(k * Mathf.PI) * .12f);
                    line.SetPosition(p, Vector3.Lerp(tip, feet + Vector3.up, k) + twist);
                }
            }
            flash.enabled = true;
            flash.transform.position = feet + Vector3.up;
            flash.intensity = strength * 5f;

            if (timer < StreamTime) return;
            ClearEffects();
            if (absorbing) { state = State.Stored; Say("Ally stored. Aim and fire to restore"); }
            else FinishRestore();
        }

        void ClearEffects()
        {
            if (!particles) return;
            particles.Clear();
            foreach (var line in beams) line.enabled = false;
            flash.enabled = false;
        }
    }
}
