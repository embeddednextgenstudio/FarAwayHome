using System;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public static class FAHArmoryPresentation
    {
        enum Frame { Carbine, Sidearm, Scattergun, Rail, Support, Launcher, Torch }
        static readonly Dictionary<(Frame, bool), AudioClip> Clips = new();
        static Mesh bevel, bore;
        static Material ceramic, graphite, metal;
        static readonly Material[] Accents = new Material[7];
        static readonly Color[] Colors =
        {
            new(.10f,.85f,1f), new(.24f,.95f,.65f), new(1f,.51f,.15f), new(.57f,.39f,1f),
            new(1f,.75f,.27f), new(.98f,.25f,.53f), new(1f,.36f,.19f)
        };

        static Frame Select(string name)
        {
            name = (name ?? "").ToLowerInvariant();
            if (name.Contains("flamethrower")) return Frame.Torch;
            if (name.Contains("launcher") || name.Contains("rocket")) return Frame.Launcher;
            if (name.Contains("shotgun")) return Frame.Scattergun;
            if (name.Contains("rail") || name.Contains("sniper")) return Frame.Rail;
            if (name.Contains("sidearm") || name.Contains("pistol") || name.Contains("smg")) return Frame.Sidearm;
            if (name.Contains("lmg") || name.Contains("overdrive")) return Frame.Support;
            return Frame.Carbine;
        }

        internal static void ApplyAudio(WeaponController weapon)
        {
            var frame = Select(weapon.WeaponName);
            if (weapon.UseContinuousShootSound) return;
            weapon.ShootSfx = Clip(frame, false);
            weapon.ChangeWeaponSfx = Clip(frame, true);
        }

        internal static AudioClip CombatReport(bool earth) => Clip(earth ? Frame.Carbine : Frame.Support, false);

        static AudioClip Clip(Frame frame, bool handling)
        {
            var key = (frame, handling);
            if (Clips.TryGetValue(key, out var existing) && existing) return existing;
            const int rate = 24000;
            int kind = (int)frame;
            float mass = frame is Frame.Scattergun or Frame.Rail or Frame.Launcher ? 1.22f : frame == Frame.Sidearm ? .75f : 1f;
            var samples = new float[(int)(rate * (handling ? .17f : .44f))];
            var random = new System.Random(8103 + kind * 659 + (handling ? 521 : 0));
            float slow = 0f, fast = 0f, phase = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float n = (float)(random.NextDouble() * 2.0 - 1.0);
                slow += (n - slow) * .024f;
                fast += (n - fast) * .29f;
                float decay = Mathf.Exp(-t * (39f / mass));
                float clackTime = t - (handling ? .07f : .028f + kind * .002f);
                float clack = clackTime > 0 ? Mathf.Exp(-clackTime * 122f) : 0f;
                phase += 2f * Mathf.PI * (118f / mass + (30f + kind * 9f) * Mathf.Exp(-t * 48f)) / rate;
                float impact = (n - fast) * .65f * Mathf.Exp(-t * 151f) + fast * .8f * decay +
                    Mathf.Sin(phase) * .53f * decay + slow * .65f * Mathf.Exp(-t * 15f / mass);
                float coil = Mathf.Sin(2f * Mathf.PI * ((680f + kind * 79f) * t + 12f * (1f - Mathf.Exp(-t * 15f)))) *
                    .10f * Mathf.Exp(-t * 26f);
                float metalHit = (fast * .57f + Mathf.Sin(t * (4200f + 110f * kind)) * .18f) * clack;
                float sound = handling ? metalHit * .64f + fast * .8f * Mathf.Exp(-t * 120f) : impact + coil + metalHit;
                float finalFade = Mathf.Clamp01((samples.Length - 1f - i) / (rate * .027f));
                samples[i] = (float)Math.Tanh(sound * (handling ? .61f : 1.12f)) * Mathf.Min(1f, i / 5f) * finalFade;
            }
            var clip = AudioClip.Create($"FAH {frame} {(handling ? "latch" : "report")}", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            Clips[key] = clip;
            return clip;
        }

        internal static bool TryBuild(Transform anchor, string weaponName, out Vector3 aperture)
        {
            aperture = default;
            if (!Shader.Find("Universal Render Pipeline/Lit")) return false;
            var previous = anchor.GetComponentsInChildren<MeshRenderer>(true);
            aperture = Build(anchor, weaponName);
            foreach (var renderer in previous) renderer.enabled = false;
            return true;
        }

        public static Vector3 Build(Transform anchor, string weaponName)
        {
            var frame = Select(weaponName);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return new Vector3(0f, -.015f, .51f);
            Prepare(shader);
            int kind = (int)frame;
            if (!Accents[kind])
            {
                var accent = new Material(shader) { name = $"FAH {frame} illuminated inlay", color = Colors[kind] };
                accent.EnableKeyword("_EMISSION");
                accent.SetColor("_EmissionColor", Colors[kind] * 1.65f);
                Accents[kind] = accent;
            }

            var root = new GameObject($"Far Away Home · {frame}").transform;
            root.gameObject.layer = anchor.gameObject.layer;
            root.SetParent(anchor, false);
            var highlight = Accents[kind];
            bool large = frame is Frame.Support or Frame.Scattergun or Frame.Launcher or Frame.Torch;
            float width = large ? .114f : .082f;
            float muzzle = frame switch
            {
                Frame.Sidearm => .365f, Frame.Rail => .675f, Frame.Scattergun => .485f,
                Frame.Support => .56f, Frame.Launcher => .475f, Frame.Torch => .46f,
                _ => .52f
            };

            Part("Receiver", new(0,-.024f,-.045f), new(width,.103f,.34f), ceramic);
            Part("Upper spine", new(0,.039f,-.029f), new(width*.71f,.035f,.36f), graphite);
            Part("Hand grip", new(.009f,-.118f,-.175f), new(.055f,.117f,.077f), graphite,
                Quaternion.Euler(-18f,0,0));
            Part("Rear counterbalance", new(0,-.020f,-.294f), new(width*.75f,.068f,.18f), graphite);
            Part("Power latch", new(0,-.094f,.054f), new(width*.65f,.056f,.14f), metal);
            Part("Foregrip", new(0,-.057f,.168f), new(width*.76f,.061f,.19f), graphite);
            Part("Core jacket", new(0,-.013f,.223f), new(width*.72f,.07f,.267f), graphite);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * width * .49f;
                Part("Sloped ceramic shoulder", new(x,-.015f,.116f), new(.022f,.074f,.28f), ceramic,
                    Quaternion.Euler(0,side*4f,0));
                Part("Charge line", new(x + side*.012f,.008f,.107f), new(.004f,.012f,.146f), highlight);
                for (int vent = 0; vent < 3; vent++)
                    Part("Recess vent", new(x + side*.014f,-.037f,.076f+vent*.036f),
                        new(.0045f,.038f,.014f), graphite, Quaternion.Euler(-22f,0,0));
            }

            if (frame == Frame.Rail)
            {
                Part("Long pulse throat", new(0,-.01f,.428f), new(.047f,.054f,.44f), metal);
                for (int side = -1; side <= 1; side += 2)
                    Part("Rail element", new(.045f*side,-.012f,.432f), new(.018f,.034f,.41f), highlight);
                Part("Range optic", new(0,.072f,-.035f), new(.059f,.062f,.207f), graphite);
                Part("Optic glass", new(0,.072f,.064f), new(.041f,.037f,.013f), highlight);
            }
            else if (large)
            {
                Part("Impulse chamber", new(0,-.014f,.328f), new(width*.92f,.079f,.218f), metal);
                Part("Heat exchanger", new(0,.038f,.309f), new(width,.046f,.152f), graphite);
                for (int i = 0; i < 4; i++)
                    Part("Cooling vane", new(0,.059f,.249f+i*.039f), new(width*.84f,.019f,.022f),
                        i == 2 ? highlight : ceramic);
            }
            else
            {
                Part("Forked shroud", new(0,-.014f,muzzle-.107f), new(.059f,.072f,.18f), ceramic);
                Part("Sight bridge", new(0,.063f,-.075f), new(.052f,.028f,.12f), graphite);
                Part("Sight dot", new(0,.075f,-.013f), new(.026f,.008f,.012f), highlight);
            }

            float nozzle = large ? .085f : .061f;
            Part("Hollow Crown", new(0,-.015f,muzzle-.054f), new(nozzle,nozzle,.104f), graphite, mesh:bore);
            Part("Ceramic baffle", new(0,-.015f,muzzle-.012f), new(nozzle*.94f,nozzle*.94f,.024f), metal, mesh:bore);
            Part("Charge aperture", new(0,-.015f,muzzle+.001f), new(nozzle*.71f,nozzle*.71f,.006f), highlight, mesh:bore);
            return new Vector3(0,-.015f,muzzle+.014f);

            void Part(string name, Vector3 at, Vector3 size, Material material,
                Quaternion rotation = default, Mesh mesh = null)
            {
                var part = new GameObject(name);
                part.layer = root.gameObject.layer;
                part.transform.SetParent(root, false);
                part.transform.SetLocalPositionAndRotation(at, rotation == default ? Quaternion.identity : rotation);
                part.transform.localScale = size;
                part.AddComponent<MeshFilter>().sharedMesh = mesh ? mesh : bevel;
                part.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        static void Prepare(Shader shader)
        {
            if (bevel && bore && ceramic) return;
            ceramic = Finish("Powdered ceramic", new Color(.36f,.43f,.49f), .11f, .32f);
            graphite = Finish("Graphite composite", new Color(.045f,.061f,.081f), .23f, .29f);
            metal = Finish("Brushed alloy", new Color(.25f,.30f,.34f), .67f, .47f);
            Vector2[] perimeter = { new(-.40f,-.5f),new(.40f,-.5f),new(.5f,-.34f),new(.5f,.34f),
                new(.40f,.5f),new(-.40f,.5f),new(-.5f,.34f),new(-.5f,-.34f) };
            bevel = Surface("Armory bevel", perimeter, new[] { -.5f,-.38f,.38f,.5f }, new[] { .83f,1f,1f,.83f }, false);
            var circle = new Vector2[12];
            for (int i = 0; i < circle.Length; i++)
            {
                float angle = Mathf.PI * 2f * i / circle.Length;
                circle[i] = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)) * .5f;
            }
            bore = Surface("Armory hollow crown", circle, new[] { -.5f,.5f,.5f,-.5f }, new[] { 1f,1f,.62f,.62f }, true);

            Material Finish(string name, Color color, float metallic, float smoothness)
            {
                var material = new Material(shader) { name = "FAH " + name, color = color };
                material.SetFloat("_Metallic", metallic);
                material.SetFloat("_Smoothness", smoothness);
                return material;
            }
        }

        static Mesh Surface(string name, Vector2[] ring, float[] heights, float[] widths, bool closed)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            int strips = closed ? heights.Length : heights.Length - 1;
            for (int layer = 0; layer < strips; layer++)
            {
                int nextLayer = (layer + 1) % heights.Length;
                for (int i = 0; i < ring.Length; i++)
                {
                    int next = (i + 1) % ring.Length;
                    Vector3 a = Point(layer, i), b = Point(layer, next), c = Point(nextLayer, next), d = Point(nextLayer, i);
                    Add(a,b,c);
                    Add(a,c,d);
                }
            }
            if (!closed)
                for (int i = 1; i < ring.Length - 1; i++)
                {
                    Add(Point(0,0),Point(0,i+1),Point(0,i));
                    Add(Point(heights.Length-1,0),Point(heights.Length-1,i),Point(heights.Length-1,i+1));
                }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;

            Vector3 Point(int layer, int index) =>
                new(ring[index].x * widths[layer], ring[index].y * widths[layer], heights[layer]);
            void Add(Vector3 a, Vector3 b, Vector3 c)
            {
                int index = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                triangles.Add(index); triangles.Add(index+1); triangles.Add(index+2);
            }
        }
    }
}
