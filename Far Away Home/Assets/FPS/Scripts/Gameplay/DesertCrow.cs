using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Created by DesertRatSpawner. Crows patrol every rat area, dive on rats and eat them.
    public sealed class DesertCrow : MonoBehaviour
    {
        const float Detect = 45f, Height = 9f, EatSeconds = 3.5f, RestSeconds = 15f;

        DesertRatSpawner home;
        [SerializeField] Transform[] wings = new Transform[2], tips = new Transform[2];
        Transform body;
        DesertRat prey;
        Vector3 goal, meal;
        float eatUntil, hungryAt, nextScan, flapPhase;

        internal void Setup(DesertRatSpawner spawner, Material black, Material beak)
        {
            home = spawner;
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            DesertRat.Loft(body, black, new(-.24f, 0, 0, 0), new(-.14f, 0, .06f, .055f),
                new(0, 0, .1f, .095f), new(.11f, .03f, .07f, .07f), new(.18f, .07f, .06f, .06f),
                new(.25f, .065f, .028f, .03f), new(.27f, .065f, 0, 0));
            DesertRat.Loft(body, beak, new(.24f, .065f, .025f, .028f), new(.31f, .055f, .011f, .013f),
                new(.36f, .04f, 0, 0));
            for (int f = -3; f <= 3; f++) // fanned tail
                Feather(body, black, new(f * .012f, -.005f + Mathf.Abs(f) * .001f, -.17f), 180f + f * 8f, .24f, .028f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                wings[i] = new GameObject("Wing").transform;
                wings[i].SetParent(body, false);
                wings[i].localPosition = new(side * .07f, .04f, .03f);
                // Broad inner wing with a row of overlapping secondary feathers.
                Feather(wings[i], black, Vector3.zero, side * 92f, .3f, .08f);
                for (int f = 0; f < 6; f++)
                    Feather(wings[i], black, new(side * (.03f + f * .045f), -.004f - f * .001f, -.01f),
                        side * (165f - f * 4f), .19f, .033f);
                tips[i] = new GameObject("Wing tip").transform;
                tips[i].SetParent(wings[i], false);
                tips[i].localPosition = new(side * .27f, 0, 0);
                // Separate "finger" feathers at the wing tip.
                for (int f = 0; f < 6; f++)
                    Feather(tips[i], black, new(0, -f * .002f, .03f - f * .014f),
                        side * (82f + f * 13f), .3f - f * .02f, .024f);
                DesertRat.Loft(body, beak, new(-.01f, -.17f, 0, 0), new(0, -.13f, .01f, .045f),
                    new(.01f, -.07f, 0, 0)).localPosition = Vector3.right * side * .04f;
            }
            transform.position = home.transform.position + Random.insideUnitSphere * 5f + Vector3.up * Height;
            hungryAt = Time.time + Random.Range(3f, 6f);
            flapPhase = Random.Range(0f, 6f);
            NewGoal();
            if(home.Perch) Perch();
        }

        static void Feather(Transform parent, Material material, Vector3 at, float yaw, float length, float width)
        {
            var feather = DesertRat.Loft(parent, material, new(0, 0, width * .4f, .004f),
                new(length * .45f, 0, width, .005f), new(length * .82f, 0, width * .75f, .003f),
                new(length, 0, 0, 0));
            feather.localPosition = at;
            feather.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        float perchedUntil,returnAt;
        bool landing;
        void Perch()
        {
            transform.position=home.transform.position+Vector3.up*.17f;
            transform.rotation=Quaternion.Euler(0,Random.Range(0,360),0);
            perchedUntil=Time.time+Random.Range(12,28);
            landing=false;
            Fold();
        }

        void NewGoal()
        {
            var all = DesertRatSpawner.All;
            var area = !home.Perch && all.Count > 0 ? all[Random.Range(0, all.Count)] : home;
            var offset = Random.insideUnitCircle * area.Radius;
            goal = area.transform.position + new Vector3(offset.x, Height + Random.Range(-2f, 2f), offset.y);
        }

        void Update()
        {
            if (!home || !body) return;
            if (!wings[0] || !wings[1] || !tips[0] || !tips[1])
            {
                // Rebind a crow created before a script reload to its existing wing meshes.
                foreach (Transform child in body)
                {
                    if (child.name != "Wing") continue;
                    int index = child.localPosition.x < 0 ? 0 : 1;
                    wings[index] = child;
                    tips[index] = child.Find("Wing tip");
                }
                if (!wings[0] || !wings[1] || !tips[0] || !tips[1]) { enabled = false; return; }
            }
            if(home.Perch && perchedUntil>0)
            {
                if(Time.time<perchedUntil && (!home.Player || (home.Player.transform.position-transform.position).sqrMagnitude>36))
                {
                    body.localRotation=Quaternion.Euler(6+6*Mathf.Sin(Time.time*2+flapPhase),0,0);
                    return;
                }
                perchedUntil=0;
                returnAt=Time.time+Random.Range(12,21);
                goal=transform.position+Vector3.up*6+transform.forward*4;
                hungryAt=Time.time+4;
            }
            if (Time.time < eatUntil)
            {
                // Standing over the rat and pecking.
                transform.position = meal + Vector3.up * .17f - transform.forward * .28f;
                body.localRotation = Quaternion.Euler(Mathf.Abs(Mathf.Sin(Time.time * 7f)) * 40f, 0, 0);
                Fold();
                return;
            }
            body.localRotation = Quaternion.identity;

            if(home.Perch && !prey && Time.time>returnAt)
            {
                landing=true;
                goal=home.transform.position+Vector3.up*.17f;
                if((transform.position-goal).sqrMagnitude<.08f){Perch();return;}
            }
            if (!landing && !prey && Time.time > hungryAt && Time.time > nextScan)
            {
                nextScan = Time.time + .5f;
                float best = Detect;
                foreach (var rat in DesertRat.Alive)
                {
                    var flat = Vector3.ProjectOnPlane(rat.transform.position - transform.position, Vector3.up);
                    if (rat.Hunter || flat.magnitude >= best || !Sees(rat)) continue;
                    best = flat.magnitude;
                    prey = rat;
                }
                if (prey)
                {
                    prey.Hunter = this;
                    if (home.Caw) AudioSource.PlayClipAtPoint(home.Caw, transform.position);
                }
            }

            // Another cause of death, such as the player, ends the hunt.
            if (prey && !DesertRat.Alive.Contains(prey)) { prey = null; NewGoal(); }

            var target = prey ? prey.transform.position + Vector3.up * .2f : goal;
            var to = target - transform.position;
            float speed = prey ? 9f : 5f;
            if (!landing && to.magnitude < (prey ? .5f : 1.5f))
            {
                if (prey)
                {
                    meal = prey.transform.position;
                    prey.Eaten();
                    prey = null;
                    eatUntil = Time.time + EatSeconds;
                    hungryAt = eatUntil + RestSeconds;
                }
                NewGoal();
                return;
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(to), (prey ? 360f : 120f) * Time.deltaTime);
            var move = landing || prey ? to.normalized : transform.forward;
            transform.position += move * Mathf.Min(speed * Time.deltaTime, to.magnitude);
            Wings(prey ? 20f : Mathf.Sin(Time.time * 11f + flapPhase) * 38f);
        }

        // No diving through roofs or walls.
        bool Sees(DesertRat rat)
        {
            return !Physics.Linecast(transform.position, rat.transform.position + Vector3.up * .3f,
                       out var hit, ~0, QueryTriggerInteraction.Ignore)
                   || hit.collider.GetComponentInParent<Unity.FPS.Game.Health>();
        }

        void Wings(float angle)
        {
            // The tip trails behind the inner wing, so the flap bends.
            float tip = prey ? 10f : Mathf.Sin(Time.time * 11f + flapPhase - 1f) * 28f;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                wings[i].localRotation = Quaternion.Euler(0, prey ? side * 25f : 0, side * angle);
                tips[i].localRotation = Quaternion.Euler(0, prey ? side * 30f : 0, side * tip);
            }
        }

        void Fold()
        {
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                wings[i].localRotation = Quaternion.Euler(0, side * 68f, -side * 25f);
                tips[i].localRotation = Quaternion.Euler(0, side * 15f, 0);
            }
        }
    }
}
