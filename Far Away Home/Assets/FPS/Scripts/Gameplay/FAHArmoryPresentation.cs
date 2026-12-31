using System;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public static class FAHArmoryPresentation
    {
        enum Frame { Carbine, Sidearm, Scattergun, Rail, Support, Launcher, Torch, Breacher, Compression, Hellraizer }
        static readonly Dictionary<(Frame, bool), AudioClip> Clips = new();
        internal static readonly Vector3 HandGrip = new(.009f, -.118f, -.175f);
        static Mesh bevel, bore;
        static Material ceramic, graphite, metal, compressionCore, hellraizerCore, copper, ember;
        static Frame Select(string name)
        {
            if (name == "Hellraizer") return Frame.Hellraizer;
            if (name == PinprickCompression.WeaponName) return Frame.Compression;
            name = (name ?? "").ToLowerInvariant();
            if (name.Contains("cinderbreaker") || name.Contains("thunderforge")) return Frame.Breacher;
            if (name.Contains("flamethrower")) return Frame.Torch;
            if (name.Contains("launcher") || name.Contains("rocket")) return Frame.Launcher;
            if (name.Contains("shotgun")) return Frame.Scattergun;
            if (name.Contains("rail") || name.Contains("sniper")) return Frame.Rail;
            if (name.Contains("sidearm") || name.Contains("pistol") || name.Contains("smg")) return Frame.Sidearm;
            if (name.Contains("lmg") || name.Contains("overdrive") || name.Contains("support")) return Frame.Support;
            return Frame.Carbine;
        }

        internal static string DisplayName(string source) => source switch
        {
            "Blaster" => "Glassline Carbine",
            "AK74" => "Rook Carbine",
            "Alien Blaster" => "Quasar Carbine",
            "Fireworks Rocket" => "Festival Launcher",
            "Disc Launcher" => "Orbital Disc Launcher",
            "Neon Hexa-Blaster" => "Sixfold Carbine",
            "Nova Sidearm" => "Wisp Sidearm",
            "Overdrive Blaster" => "Furnace Support Rifle",
            "Overdrive LMG" => "Bulwark LMG",
            "Own Sci-Fi Gun" => "Horizon Carbine",
            "Sci-Fi Flamethrower" => "Furnace Flamethrower",
            "Neon Pulse Rifle" => "Signal Carbine",
            "Railstorm Sniper" => "Longglass Rail Rifle",
            "Shotgun" => "Sundown Shotgun",
            "Thunderforge Shotgun" => "Cinderbreaker",
            "Viper SMG" => "Sparrow SMG",
            _ => source
        };

        internal static float Impulse(string name) => Select(name) switch
        {
            Frame.Rail or Frame.Breacher => 1.65f,
            Frame.Launcher or Frame.Scattergun => 1.36f,
            Frame.Sidearm or Frame.Support => .74f,
            Frame.Torch => .28f,
            Frame.Hellraizer => 1.18f,
            _ => 1f
        };

        internal static void ApplyAudio(WeaponController weapon)
        {
            weapon.WeaponName = DisplayName(weapon.WeaponName);
            var frame = Select(weapon.WeaponName);
            if (weapon.UseContinuousShootSound) return;
            if (weapon.ShotVariations == null || weapon.ShotVariations.Length == 0)
                weapon.ShootSfx = Clip(frame, false);
            else weapon.ShotLayer = Clip(frame,false);
            if (weapon.UsesCleanPresentation && weapon.Owner && weapon.Owner.GetComponent<Unity.FPS.Gameplay.PlayerWeaponsManager>() &&
                weapon.TryGetComponent<AudioSource>(out var source))
            {
                source.volume = frame == Frame.Launcher ? .74f : .65f;
                source.pitch = 1f;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
            }
            weapon.ChangeWeaponSfx = Clip(frame, true);
        }

        internal static AudioClip CombatReport(bool earth)
        {
            var catalog = CityWeaponCatalog.Current;
            var rifle = catalog ? catalog.MissionCarbine : null;
            if (rifle && rifle.ShotVariations != null && rifle.ShotVariations.Length >= 2)
            {
                var report = rifle.ShotVariations[earth ? 1 : 0];
                if (report) return report;
            }
            return Clip(earth ? Frame.Carbine : Frame.Support, false);
        }
        internal static AudioClip CompressionBurst => Clip(Frame.Compression, true);

        static AudioClip Clip(Frame frame, bool handling)
        {
            var key = (frame, handling);
            if (Clips.TryGetValue(key, out var existing) && existing) return existing;
            const int rate = 44100;
            int kind = (int)frame;
            float mass = frame is Frame.Breacher ? 1.65f : frame is Frame.Scattergun or Frame.Rail or Frame.Launcher ? 1.22f : frame == Frame.Sidearm ? .75f : 1f;
            var samples = new float[(int)(rate * (handling ? .22f : .68f))];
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
                if (frame == Frame.Compression && !handling)
                    sound = Mathf.Sin(2f * Mathf.PI * (470f * t + 42f * (1f - Mathf.Exp(-t * 24f)))) *
                        .65f * Mathf.Exp(-t * 12f) + fast * .42f * decay;
                if (!handling)
                {
                    // Independent transient, descending field tone, capacitor discharge and late reflections.
                    float sweep = frame switch { Frame.Rail=>1830, Frame.Hellraizer=>1230, Frame.Support=>440,
                        Frame.Scattergun or Frame.Breacher=>240, Frame.Sidearm=>960, _=>680+kind*44 };
                    float arc=2*Mathf.PI*(sweep*(1-Mathf.Exp(-38*t))/38+(84+kind*7)*t);
                    float plasma=(Mathf.Sin(arc)+.32f*Mathf.Sin(arc*2.013f))*Mathf.Exp(-t*18);
                    float punch=Mathf.Sin(2*Mathf.PI*(65*t/mass+2.35f*(1-Mathf.Exp(-65*t))))*Mathf.Exp(-t*21/mass);
                    float vent=(fast-slow)*Mathf.Min(1,t*16)*Mathf.Exp(-t*9);
                    sound+=.55f*punch+.52f*vent+plasma*(frame is Frame.Hellraizer or Frame.Rail ? .52f : .24f);
                    int echo=i-(int)(rate*(.061f+.004f*kind));
                    if (echo>0) sound+=.19f*samples[echo]+.09f*samples[echo-1];
                }
                float finalFade = Mathf.Clamp01((samples.Length - 1f - i) / (rate * .027f));
                samples[i] = (float)Math.Tanh(sound * (handling ? .61f : 1.12f)) * Mathf.Min(1f, i / 5f) * finalFade;
            }
            var clip = AudioClip.Create($"FAH {frame} {(handling ? "latch" : "report")}", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            Clips[key] = clip;
            return clip;
        }

        internal static readonly Color ShotSparkColor = new(1f, .87f, .67f);

        internal static void PrepareCleanWeapon(WeaponController weapon)
        {
            foreach (var renderer in weapon.WeaponRoot.GetComponentsInChildren<MeshRenderer>(true))
                renderer.enabled = false;
            Vector3 aperture = Build(weapon.WeaponRoot.transform, weapon.WeaponName);
            weapon.WeaponMuzzle.SetParent(weapon.WeaponRoot.transform, false);
            weapon.WeaponMuzzle.localPosition = aperture;
            weapon.WeaponMuzzle.localRotation = Quaternion.identity;
            if (weapon.WeaponName != "Lattice Carbine" && weapon.WeaponName != "Kiln Shotgun" &&
                !weapon.WeaponName.Contains("Skybreaker"))
                weapon.OnShootProcessed += () =>
                {
                    var muzzle = InvasionTacticalCamera.VisualMuzzle(weapon) ?? weapon.WeaponMuzzle;
                    FAHProceduralCombatFX.EmitSparks(muzzle.position, muzzle.forward,
                        weapon.WeaponName == PinprickCompression.WeaponName ? PinprickCompression.PulseColor : ShotSparkColor,
                        3, 3.2f, shortFlash: true);
                };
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
            uint signature = 5381;
            foreach (char letter in DisplayName(weaponName) ?? "")
                signature = unchecked(signature * 33 + char.ToUpperInvariant(letter));
            int variant = (int)(signature % 11);
            var root = new GameObject($"Far Away Home · {frame}").transform;
            root.gameObject.layer = anchor.gameObject.layer;
            root.SetParent(anchor, false);

            bool large = frame is Frame.Support or Frame.Scattergun or Frame.Launcher or Frame.Torch or Frame.Breacher;
            float width = frame == Frame.Breacher ? .174f : large ? .114f : .082f;
            float muzzle = frame switch
            {
                Frame.Sidearm => .365f, Frame.Compression => .445f, Frame.Rail => .675f, Frame.Scattergun => .485f,
                Frame.Support => .56f, Frame.Launcher => .475f, Frame.Torch => .46f, Frame.Breacher => .56f,
                _ => .52f
            };

            float receiverLength = .30f + variant * .009f;
            Part("Receiver", new(0,-.024f,-.045f), new(width,.103f,receiverLength), ceramic);
            Part("Upper spine", new(0,.039f,-.029f), new(width*.71f,.035f,.36f), graphite);
            Part("Hand grip", HandGrip, new(.055f,.117f,.077f), graphite,
                Quaternion.Euler(-18f,0,0));
            Part("Rear counterbalance", new(0,-.020f,-.294f), new(width*.75f,.068f,.18f), graphite);
            Part("Power latch", new(0,-.094f,.054f), new(width*.65f,.056f,.14f), metal);
            Part("Foregrip", new(0,-.057f,.168f), new(width*.76f,.061f,.19f), graphite);
            Part("Core jacket", new(0,-.013f,.223f), new(width*.72f,.07f,.267f), graphite);
            Part("Trigger guard", new(0,-.129f,-.076f), new(.024f,.009f,.099f), metal);
            Part("Trigger", new(0,-.095f,-.083f), new(.012f,.056f,.015f), graphite, Quaternion.Euler(14f,0f,0f));
            for (int i = 0; i < 5; i++)
                Part("Grip rib", HandGrip + new Vector3(0f, -.041f + i * .018f, -.013f + i * .006f),
                    new(.057f,.006f,.079f), graphite);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * width * .49f;
                Part("Sloped ceramic shoulder", new(x,-.015f,.116f), new(.022f,.074f,.28f), ceramic,
                    Quaternion.Euler(0,side*4f,0));
                for (int vent = 0; vent < 3; vent++)
                    Part("Recess vent", new(x + side*.014f,-.037f,.076f+vent*.036f),
                        new(.0045f,.038f,.014f), graphite, Quaternion.Euler(-22f,0,0));
            }

            // The rear of the receiver dominates the first-person view.
            var energy=frame==Frame.Compression ? compressionCore :
                frame is Frame.Breacher or Frame.Support or Frame.Scattergun or Frame.Launcher ? ember : hellraizerCore;
            Part("Breech saddle",new(0,.026f,-.161f),new(width*1.12f,.064f,.103f),metal);
            Part("Induction slide",new(0,.058f,-.154f),new(width*.81f,.015f,.088f),graphite);
            for (int i = 0; i < 7; i++)
                Part("Slide serration", new(0f,.066f,-.19f + i * .012f), new(width*.74f,.003f,.006f), metal);
            for (int side=-1;side<=1;side+=2)
            {
                float x=side*width;
                Part("Locking lug",new(x*.55f,.01f,-.132f),new(.016f,.051f,.115f),graphite);
                Part("Bus bar",new(x*.55f,.019f,-.027f),new(.011f,.013f,.18f),copper);
                Part("Field seam",new(x*.568f,.029f,-.086f),new(.008f,.005f,.156f),energy);
                Part("Receiver pin",new(x*.65f,.005f,-.156f),new(.017f,.017f,.006f),metal,
                    Quaternion.Euler(0,90,0),bore);
                for (int i = 0; i < 4; i++)
                    Part("Recessed fastener", new(x*.57f,-.038f,.032f + i * .051f),
                        new(.012f,.012f,.005f), metal, Quaternion.Euler(0,90,0),bore);
            }
            Part("Cell gauge",new(0,.058f,-.098f),new(width*.82f,.008f,.026f),graphite);
            for (int i=0;i<6;i++)
                Part("Charge "+i,new((i-2.5f)*width*.115f,.063f,-.098f),
                    new(width*.075f,.003f,.016f),energy);
            if (frame is Frame.Carbine or Frame.Hellraizer or Frame.Sidearm)
            {
                for (int side=-1;side<=1;side+=2)
                {
                    Part("Reflex wing",new(side*.032f,.081f,-.046f),new(.008f,.05f,.026f),graphite,
                        Quaternion.Euler(0,0,-side*10));
                    Part("Sight index",new(side*.029f,.087f,-.061f),new(.005f,.009f,.004f),energy);
                }
                Part("Reflex hood",new(0,.107f,-.046f),new(.08f,.008f,.025f),metal);
                Part("Front post",new(0,.064f,.122f),new(.005f,.02f,.009f),energy);
            }
            if (frame == Frame.Hellraizer)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("Split pulse emitter", new(side*.049f,-.015f,.382f), new(.032f,.054f,.225f), metal);
                    Part("Ionized conductor", new(side*.049f,.018f,.378f), new(.016f,.013f,.18f), hellraizerCore);
                    Part("Field terminal", new(side*.065f,-.015f,.492f), new(.029f,.062f,.052f), hellraizerCore,
                        Quaternion.Euler(0,side*12f,0));
                }
                Part("Energy reservoir", new(0,-.015f,.24f), new(.075f,.075f,.16f), hellraizerCore, mesh:bore);
                return new Vector3(0,-.015f,.53f);
            }

            if (frame == Frame.Compression)
            {
                Part("Compression emitter", new(0,-.015f,.319f), new(.071f,.071f,.14f), compressionCore, mesh:bore);
                for (int i = 0; i < 3; i++)
                {
                    float diameter = .125f - i * .013f;
                    Part("Concentric field cage", new(0,-.015f,.325f+i*.049f),
                        new(diameter,diameter,.026f), metal, mesh:bore);
                }
                for (int side = -1; side <= 1; side += 2)
                    Part("Capacitor status rail", new(side*.047f,.011f,.15f),
                        new(.012f,.02f,.15f), compressionCore);
                Part("Projection aperture", new(0,-.015f,.447f), new(.078f,.078f,.023f), graphite, mesh:bore);
                return new Vector3(0,-.015f,.462f);
            }
            if (frame == Frame.Rail)
            {
                Part("Long pulse throat", new(0,-.01f,.428f), new(.047f,.054f,.44f), metal);
                for (int side = -1; side <= 1; side += 2)
                    Part("Rail element", new(.045f*side,-.012f,.432f), new(.018f,.034f,.41f), graphite);
                Part("Range optic", new(0,.072f,-.035f), new(.059f,.062f,.207f), graphite);
                Part("Optic glass", new(0,.072f,.064f), new(.041f,.037f,.013f), graphite);
            }
            else if (large)
            {
                Part("Impulse chamber", new(0,-.014f,.328f), new(width*.92f,.079f,.218f), metal);
                Part("Heat exchanger", new(0,.038f,.309f), new(width,.046f,.152f), graphite);
                for (int i = 0; i < 4; i++)
                    Part("Cooling vane", new(0,.059f,.249f+i*.039f), new(width*.84f,.019f,.022f),
                        ceramic);
            }
            else
            {
                Part("Forked shroud", new(0,-.014f,muzzle-.107f), new(.059f,.072f,.18f), ceramic);
                Part("Sight bridge", new(0,.055f,-.054f), new(.052f,.015f,.092f), graphite);
            }

            if (frame == Frame.Breacher)
            {
                Part("Wedge forearm shield", new(0,-.066f,.327f), new(.17f,.067f,.278f), ceramic);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * .049f;
                    Part("Breach barrel", new(x,-.016f,.47f), new(.082f,.084f,.16f), graphite, mesh:bore);
                    Part("Armored muzzle lip", new(x,-.016f,muzzle-.022f), new(.087f,.087f,.036f), metal, mesh:bore);
                }
                return new Vector3(0f,-.016f,muzzle+.014f);
            }

            float nozzle = large ? .085f : .061f;
            Part("Hollow Crown", new(0,-.015f,muzzle-.054f), new(nozzle,nozzle,.104f), graphite, mesh:bore);
            Part("Ceramic baffle", new(0,-.015f,muzzle-.012f), new(nozzle*.94f,nozzle*.94f,.024f), metal, mesh:bore);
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
            var brushed=FAHQuality.Enabled && FAHQuality.Level>=FAHQuality.Tier.Medium ? Resources.Load<Shader>("FAHBrushed") : null;
            if(brushed && brushed.isSupported)shader=brushed;
            ceramic = Finish("Powdered ceramic", new Color(.36f,.43f,.49f), .11f, .32f);
            graphite = Finish("Graphite composite", new Color(.045f,.061f,.081f), .23f, .29f);
            metal = Finish("Brushed alloy", new Color(.25f,.30f,.34f), .67f, .47f);
            copper = Finish("Anodized copper",new Color(.72f,.32f,.11f),.68f,.44f);
            ember = Finish("Thermal indicator",new Color(1,.36f,.044f),.2f,.56f);
            ember.EnableKeyword("_EMISSION");
            ember.SetColor("_EmissionColor",new Color(1.7f,.28f,.02f));
            compressionCore = Finish("Pinprick field core", PinprickCompression.PulseColor, .18f, .74f);
            compressionCore.EnableKeyword("_EMISSION");
            compressionCore.SetColor("_EmissionColor", PinprickCompression.PulseColor * .85f);
            hellraizerCore = Finish("Hellraizer ionized core", new Color(.02f,.75f,1f), .22f,.75f);
            hellraizerCore.EnableKeyword("_EMISSION");
            hellraizerCore.SetColor("_EmissionColor", new Color(.02f,.75f,1f)*2f);
            Vector2[] perimeter = { new(-.40f,-.5f),new(.40f,-.5f),new(.5f,-.34f),new(.5f,.34f),
                new(.40f,.5f),new(-.40f,.5f),new(-.5f,.34f),new(-.5f,-.34f) };
            bevel = Surface("Armory bevel", perimeter, new[] { -.5f,-.38f,.38f,.5f }, new[] { .83f,1f,1f,.83f }, false);
            var circle = new Vector2[32];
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
            if (closed)
            {
                var normals = mesh.normals;
                for (int i = 0; i < vertices.Count; i++)
                {
                    if (Mathf.Abs(normals[i].z) > .5f) continue;
                    Vector3 radial = new Vector3(vertices[i].x, vertices[i].y, 0f).normalized;
                    normals[i] = Vector3.Dot(normals[i], radial) > 0f ? radial : -radial;
                }
                mesh.normals = normals;
            }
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
