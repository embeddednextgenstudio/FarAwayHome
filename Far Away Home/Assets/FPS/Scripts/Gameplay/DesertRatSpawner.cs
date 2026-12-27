using System.Collections;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Put this on an empty GameObject in the desert. Rats spawn around it.
    public sealed class DesertRatSpawner : MonoBehaviour
    {
        public int Count = 8;
        public float Radius = 20f, SpotDistance = 14f, BiteStrength = 3f, PackBiteGap = .8f; // gap between bites from the whole pack
        public float RatHealth = 25f, RespawnSeconds = 45f, RatScale = 1f;
        public GameObject RatModel; // optional imported rat model, facing +Z, feet at zero
        public AudioClip Squeak;
        public int Crows = 2;
        public AudioClip Caw;
        internal static readonly System.Collections.Generic.List<DesertRatSpawner> All = new();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        internal bool Perch;
        internal static void Habitat(Transform parent,Vector3 position,bool roof)
        {
            var host=new GameObject(roof?"Rooftop roost":"Ridge road burrow");
            host.transform.SetParent(parent,false);
            host.transform.position=position;
            var pack=host.AddComponent<DesertRatSpawner>();
            pack.Perch=roof;
            pack.Count=roof?2:3;
            pack.Radius=roof?2.6f:6;
            pack.Crows=roof?1:0;
            pack.SpotDistance=0;
            foreach(var other in All)
                if(other && other!=pack && other.RatModel)
                {
                    pack.RatModel=other.RatModel;
                    pack.RatScale=other.RatScale;
                    pack.Caw=other.Caw;
                    pack.Squeak=other.Squeak;
                    break;
                }
        }

        Material fur, skin, eye, black, beak;
        void OnDestroy()
        {
            if(fur && fur.mainTexture) Destroy(fur.mainTexture);
            foreach(var mat in new[]{fur,skin,eye,black,beak}) if(mat) Destroy(mat);
        }
        internal PlayerCharacterController Player;
        internal float NextPackBite;

        IEnumerator Start()
        {
            if(SpotDistance==0)
            {
                while(!Camera.main || (Camera.main.transform.position-transform.position).sqrMagnitude>145*145)
                    yield return new WaitForSeconds(1.5f);
            }
            fur = Paint(new Color(.34f, .27f, .2f));
            skin = Paint(new Color(.5f, .33f, .31f));
            fur.SetTexture("_BaseMap", FurTexture());
            eye = Paint(new Color(.09f, .01f, .01f));
            yield return new WaitForSeconds(1f); // let the terrain load
            for (int i = 0; i < Count; i++) Spawn();
            black = Paint(new Color(.015f, .015f, .022f));
            black.SetFloat("_Smoothness", .45f);
            beak = Paint(new Color(.07f, .065f, .06f));
            for (int i = 0; i < Crows; i++)
            {
                var crow=new GameObject("Crow");
                crow.transform.SetParent(transform,false);
                crow.AddComponent<DesertCrow>().Setup(this, black, beak);
            }
        }

        static Material Paint(Color color)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", .15f);
            return m;
        }

        static Texture2D FurTexture()
        {
            var t = new Texture2D(256, 256);
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    float v = .55f + .55f * Mathf.PerlinNoise(x * .45f, y * .06f) + Random.Range(-.12f, .12f);
                    t.SetPixel(x, y, new Color(v, v, v));
                }
            t.Apply();
            return t;
        }

        internal void Spawn(Vector3? diedAt = null)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var offset = Random.insideUnitCircle * Radius;
                var from = transform.position + new Vector3(offset.x, 3f, offset.y); // low start avoids roofs
                if (!Ground(from, 12f, out var point)) continue;
                if (Mathf.Abs(point.y - transform.position.y) > 1.2f) continue; // no ledges or canopies
                if (diedAt.HasValue && Vector3.Distance(point, diedAt.Value) < Radius * .6f) continue;
                if (Player && Vector3.Distance(point, Player.transform.position) < 10f) continue;

                var rat = new GameObject("Desert rat");
                rat.transform.SetParent(transform);
                rat.transform.position = point;
                rat.AddComponent<Health>().MaxHealth = RatHealth;
                var hitbox = rat.AddComponent<SphereCollider>();
                hitbox.isTrigger = true;
                hitbox.center = new Vector3(0, .2f, 0) * RatScale;
                hitbox.radius = .3f * RatScale;
                rat.AddComponent<Rigidbody>().isKinematic = true;
                rat.AddComponent<Damageable>();
                rat.AddComponent<DesertRat>().Setup(this, fur, skin, eye);
                return;
            }
            Debug.LogWarning("DesertRatSpawner: no ground found near " + name);
        }

        // Highest solid surface below a point, ignoring rats, NPCs and the player.
        internal static bool Ground(Vector3 from, float distance, out Vector3 point)
        {
            point = default;
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= best || hit.collider.GetComponentInParent<Health>()) continue;
                best = hit.distance;
                point = hit.point;
            }
            return best < float.MaxValue;
        }
    }

    public sealed class DesertRat : MonoBehaviour
    {
        internal static readonly System.Collections.Generic.List<DesertRat> Alive = new();
        internal DesertCrow Hunter;
        DesertRatSpawner home;
        Health health;
        Transform body;
        readonly Transform[] legs = new Transform[4], tail = new Transform[6];
        Vector3 goal;
        float nextGoal, nextBite;
        bool dead;

        internal void Setup(DesertRatSpawner spawner, Material fur, Material skin, Material eye)
        {
            home = spawner;
            Alive.Add(this);
            goal = transform.position;
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            body.localScale = Vector3.one * home.RatScale;
            if (home.RatModel) Instantiate(home.RatModel, body, false);
            else BuildRat(fur, skin, eye);

            health = GetComponent<Health>();
            health.OnDamaged += Hurt;
            health.OnDie += Die;
        }

        // Each ring is (z, centre height, half width, half height).
        internal static Transform Loft(Transform parent, Material material, params Vector4[] rings)
        {
            const int sides = 18;
            var v = new Vector3[rings.Length * (sides + 1)];
            var uv = new Vector2[v.Length];
            var t = new int[(rings.Length - 1) * sides * 6];
            for (int i = 0, k = 0; i < rings.Length; i++)
                for (int j = 0; j <= sides; j++, k++)
                {
                    float a = j * Mathf.PI * 2 / sides;
                    var r = rings[i];
                    v[k] = new Vector3(Mathf.Cos(a) * r.z, r.y + Mathf.Sin(a) * r.w, r.x);
                    uv[k] = new Vector2(j / (float)sides, r.x * 2f);
                }
            for (int i = 0, k = 0; i < rings.Length - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * (sides + 1) + j, b = a + sides + 1;
                    t[k++] = a; t[k++] = a + 1; t[k++] = b + 1;
                    t[k++] = a; t[k++] = b + 1; t[k++] = b;
                }
            var mesh = new Mesh { vertices = v, uv = uv, triangles = t };
            mesh.RecalculateNormals();
            var part = new GameObject("Rat part", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            part.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        Transform Ball(Material material, Vector3 position, Vector3 size)
        {
            var part = Loft(body, material, new(-.5f, 0, 0, 0), new(-.35f, 0, .36f, .36f),
                new(0, 0, .5f, .5f), new(.35f, 0, .36f, .36f), new(.5f, 0, 0, 0));
            part.localPosition = position;
            part.localScale = size;
            return part;
        }

        void BuildRat(Material fur, Material skin, Material eye)
        {
            // One smooth body: rump, arched back, neck, head and pointed snout.
            Loft(body, fur, new(-.29f, .13f, 0, 0), new(-.26f, .14f, .07f, .075f),
                new(-.17f, .155f, .115f, .115f), new(-.05f, .15f, .11f, .11f),
                new(.07f, .13f, .085f, .085f), new(.14f, .13f, .065f, .065f),
                new(.21f, .135f, .07f, .065f), new(.28f, .12f, .042f, .042f),
                new(.35f, .105f, .015f, .015f), new(.36f, .105f, 0, 0));
            Ball(skin, new(0, .105f, .358f), Vector3.one * .024f);
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(skin, new(side * .058f, .2f, .18f), new(.052f, .062f, .014f));
                Ball(eye, new(side * .05f, .157f, .26f), Vector3.one * .022f);
                for (int w = -1; w <= 1; w++) // whiskers
                    Ball(skin, new(side * .065f, .105f + w * .015f, .315f), new(.11f, .002f, .002f))
                        .localRotation = Quaternion.Euler(0, side * -18f, side * w * 12f);
            }
            for (int i = 0; i < 4; i++)
            {
                var leg = new GameObject("Leg").transform;
                leg.SetParent(body, false);
                leg.localPosition = new(i % 2 == 0 ? -.08f : .08f, .1f, i < 2 ? .1f : -.16f);
                Loft(leg, fur, new(-.02f, -.07f, 0, 0), new(0, -.04f, .025f, .045f), new(.02f, 0, 0, 0));
                var paw = Loft(leg, skin, new(-.02f, -.09f, 0, 0), new(.01f, -.09f, .022f, .012f),
                    new(.05f, -.092f, 0, 0));
                paw.name = "Paw";
                legs[i] = leg;
            }
            Transform joint = body;
            for (int i = 0; i < tail.Length; i++)
            {
                var next = new GameObject("Tail").transform;
                next.SetParent(joint, false);
                next.localPosition = i == 0 ? new Vector3(0, .13f, -.27f) : new Vector3(0, 0, -.075f);
                next.localRotation = Quaternion.Euler(i == 0 ? -20f : 3f, 0, 0);
                float thick = .022f - i * .0033f, thin = thick - .0033f;
                Loft(next, skin, new(-.08f, 0, thin, thin), new(0, 0, thick, thick));
                tail[i] = joint = next;
            }
        }

        internal void Eaten() => health.Kill();

        void OnDestroy() => Alive.Remove(this);

        void Update()
        {
            if (dead) return;
            if(home.SpotDistance==0 && home.Player && (home.Player.transform.position-transform.position).sqrMagnitude>110*110) return;
            if (!home.Player) home.Player = FindAnyObjectByType<PlayerCharacterController>();
            var player = home.Player;
            bool hunting = player && !player.IsDead
                && Vector3.Distance(transform.position, player.transform.position) < home.SpotDistance
                && Vector3.Distance(home.transform.position, player.transform.position) < home.Radius * 2f;

            if (hunting) goal = player.transform.position;
            else if (Time.time > nextGoal)
            {
                var offset = Random.insideUnitCircle * home.Radius;
                goal = home.transform.position + new Vector3(offset.x, 0, offset.y);
                if(Random.value<.65f)
                    MeridianSphere.SeekScraps(home.transform.position,home.Radius,ref goal);
                nextGoal = Time.time + Random.Range(2f, 6f);
            }

            var flat = Vector3.ProjectOnPlane(goal - transform.position, Vector3.up);
            float reach = hunting ? 1.5f : .3f;
            float speed = hunting ? 4.2f : 1.4f;
            if (flat.magnitude > reach)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(flat), 540f * Time.deltaTime);
                var next = transform.position + transform.forward * (speed * Time.deltaTime);
                bool wall = Physics.Raycast(transform.position + Vector3.up * .3f, transform.forward,
                    out var hit, .6f, ~0, QueryTriggerInteraction.Ignore)
                    && !hit.collider.GetComponentInParent<Health>() && hit.normal.y < .5f;
                if (!wall && DesertRatSpawner.Ground(next + Vector3.up, 2f, out var ground))
                    transform.position = ground;
                else nextGoal = 0;
                Animate(speed);
            }
            else if (hunting && Time.time > nextBite && Time.time > home.NextPackBite
                && Mathf.Abs(player.transform.position.y - transform.position.y) < 1.5f)
            {
                nextBite = Time.time + 1.2f;
                home.NextPackBite = Time.time + home.PackBiteGap;
                player.GetComponent<Health>().TakeDamage(home.BiteStrength, gameObject);
                Sound();
            }
            // Short lunge just after a bite.
            body.localPosition = Vector3.forward * Mathf.Max(0, .35f - (Time.time - (nextBite - 1.2f)));
        }

        void Animate(float speed)
        {
            float t = Time.time * speed * 9f;
            for (int i = 0; i < legs.Length; i++)
                if (legs[i])
                    legs[i].localRotation = Quaternion.Euler(Mathf.Sin(t + (i == 0 || i == 3 ? 0 : Mathf.PI)) * 35f, 0, 0);
            for (int i = 0; i < tail.Length; i++)
                if (tail[i])
                    tail[i].localRotation = Quaternion.Euler(i == 0 ? -20f : 3f, Mathf.Sin(t * .3f - i * .8f) * 9f, 0);
        }

        void Hurt(float amount, GameObject source)
        {
            Sound();
            if (source) goal = source.transform.position;
            nextGoal = Time.time + 4f;
        }

        void Sound()
        {
            if (home.Squeak) AudioSource.PlayClipAtPoint(home.Squeak, transform.position);
        }

        void Die()
        {
            dead = true;
            Alive.Remove(this);
            GetComponent<Collider>().enabled = false;
            body.localRotation = Quaternion.Euler(0, 0, 180);
            body.localPosition = Vector3.up * (.38f * home.RatScale);
            home.StartCoroutine(Replace());
            Destroy(gameObject, 4f);
        }

        IEnumerator Replace()
        {
            var spawner = home;
            var diedAt = transform.position;
            yield return new WaitForSeconds(spawner.RespawnSeconds);
            spawner.Spawn(diedAt);
        }
    }
}
