using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class EarthDistrict : MonoBehaviour
    {
        sealed class Patrol
        {
            public Transform actor;
            public Transform[] stops;
            public int next;
            public bool car;
            public float groundOffset;
            public Animator animator;
            public int movingParameter;
            public float speed;
            public Health health;
            public float range;
            public float attackInterval;
            public float nextAttack;
        }

        readonly List<Patrol> patrols = new();
        readonly List<(Transform left, Transform right, Vector3 leftClosed, Vector3 rightClosed)> doors = new();
        PlayerCharacterController player;
        Health playerHealth;
        readonly RaycastHit[] patrolHits = new RaycastHit[16];
        ParticleSystem[] showers;
        bool raining;
        Light sun;
        Light fill;
        Renderer sky;
        MaterialPropertyBlock skyProperties;
        internal float Hour { get; set; } = 14f;

        internal static EarthDistrict ForPlayer(PlayerCharacterController actor)
        {
            var district = FindAnyObjectByType<EarthDistrict>();
            return district && actor && Mathf.Abs(actor.transform.position.y - district.transform.position.y) < 150f
                ? district : null;
        }

        void UpdateLighting(bool overcast)
        {
            if (!transform.parent) return;
            if (!sun) sun = transform.parent.Find("Earth sunlight")?.GetComponent<Light>();
            if (!fill) fill = transform.parent.Find("Earth sky fill")?.GetComponent<Light>();
            float elevation = Mathf.Sin((Hour - 6f) * Mathf.PI / 12f);
            float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.12f, .35f, elevation));
            if (sun)
            {
                sun.transform.rotation = Quaternion.Euler(elevation * 75f, (Hour - 12f) * 15f - 37f, 0f);
                sun.intensity = daylight * (overcast ? .72f : 1.8f);
                sun.color = Color.Lerp(new Color(1f, .64f, .43f), new Color(1f, .97f, .88f), daylight);
            }
            if (fill) fill.intensity = Mathf.Lerp(.08f, overcast ? .36f : .55f, daylight);
            if (!sky) sky = transform.Find("Earth cloud sky")?.GetComponent<Renderer>();
            if (!sky || !sun) return;
            skyProperties ??= new MaterialPropertyBlock();
            skyProperties.SetFloat("_EarthDaylight", daylight);
            skyProperties.SetFloat("_EarthOvercast", overcast ? 1f : 0f);
            skyProperties.SetVector("_EarthSunDirection", -sun.transform.forward);
            sky.SetPropertyBlock(skyProperties);
        }

        void Awake()
        {
            foreach (Transform entrance in transform.Find("Entrances"))
            {
                var left = entrance.Find("Left panel");
                var right = entrance.Find("Right panel");
                doors.Add((left, right, left.localPosition, right.localPosition));
            }

            foreach (Transform route in transform.Find("Population"))
            {
                var actor = route.Find("Actor");
                var path = route.Find("Route");
                if (!actor || !path || path.childCount < 2) continue;
                bool car = route.name.StartsWith("Car");
                var animator = actor.GetComponentInChildren<Animator>();
                var collider = actor.Find("Traffic collision")?.GetComponent<BoxCollider>();
                var stops = new Transform[path.childCount];
                for (int i = 0; i < stops.Length; i++) stops[i] = path.GetChild(i);
                bool mech = route.name.StartsWith("Mech");
                bool hostile = mech || route.name.StartsWith("Bot");
                patrols.Add(new Patrol
                {
                    actor = actor,
                    car = car,
                    animator = animator && animator.runtimeAnimatorController ? animator : null,
                    movingParameter = Animator.StringToHash(mech ? "Moving" : "IsWalking"),
                    groundOffset = car && collider ? actor.position.y - collider.bounds.min.y : 0f,
                    stops = stops,
                    next = 1 % stops.Length,
                    speed = route.name.StartsWith("Car") ? 13f : mech ? 2.8f : hostile ? 4.5f : 1.6f,
                    health = actor.GetComponent<Health>(),
                    range = hostile ? (mech ? 25f : 16f) : 0f,
                    attackInterval = mech ? 2.7f : 1.7f
                });
            }

            showers = transform.Find("Weather").GetComponentsInChildren<ParticleSystem>();
            if (showers.Length > 0)
            {
                var main = showers[0].main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = Mathf.Max(main.maxParticles, 3500);
                var shape = showers[0].shape;
                var scale = shape.scale;
                shape.scale = new Vector3(Mathf.Max(scale.x, 100f), Mathf.Max(scale.y, 100f), scale.z);
                for (int i = 1; i < showers.Length; i++)
                    showers[i].gameObject.SetActive(false);
            }
        }

        void Update()
        {
            if (!player)
            {
                player = FindAnyObjectByType<PlayerCharacterController>();
                if (player) playerHealth = player.GetComponent<Health>();
            }

            bool nextRain = Time.timeSinceLevelLoad % 95f >= 55f;
            UpdateLighting(nextRain);
            bool outdoors = player && ForPlayer(player) == this &&
                !Physics.Raycast(player.transform.position + Vector3.up * 1.8f, Vector3.up, 40f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (showers.Length > 0 && player)
                showers[0].transform.position = player.transform.position + Vector3.up * 19f;

            nextRain &= outdoors;
            if (nextRain != raining)
            {
                raining = nextRain;
                if (showers.Length > 0)
                {
                    if (raining) showers[0].Play();
                    else showers[0].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            foreach (var door in doors)
            {
                bool near = player && (player.transform.position - door.left.parent.position).sqrMagnitude < 20f;
                var travel = Vector3.right * (near ? 1.45f : 0f);
                door.left.localPosition = Vector3.MoveTowards(door.left.localPosition, door.leftClosed - travel, 2.8f * Time.deltaTime);
                door.right.localPosition = Vector3.MoveTowards(door.right.localPosition, door.rightClosed + travel, 2.8f * Time.deltaTime);
            }

            foreach (var patrol in patrols)
            {
                if (!patrol.actor || (patrol.health && patrol.health.CurrentHealth <= 0f))
                {
                    if (patrol.actor) patrol.actor.gameObject.SetActive(false);
                    continue;
                }

                PatrolAttack(patrol);
                var target = patrol.stops[patrol.next].position;
                var delta = target - patrol.actor.position;
                if (delta.sqrMagnitude < .04f)
                {
                    patrol.next = (patrol.next + 1) % patrol.stops.Length;
                    continue;
                }

                Face(patrol.actor, delta);
                var current = patrol.actor.position;
                var step = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(delta, Vector3.up), patrol.speed * Time.deltaTime);
                if (step.sqrMagnitude < .000001f)
                {
                    patrol.next = (patrol.next + 1) % patrol.stops.Length;
                    continue;
                }

                const int mask = Physics.DefaultRaycastLayers;
                bool blocked = false;
                int contacts = Physics.SphereCastNonAlloc(current + Vector3.up * .8f, patrol.car ? .6f : .28f,
                    step.normalized, patrolHits, step.magnitude + (patrol.car ? 3f : .3f), mask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < contacts; i++)
                {
                    var hit = patrolHits[i];
                    if (hit.transform.IsChildOf(patrol.actor) || hit.normal.y > .7f) continue;
                    blocked = true;
                    break;
                }
                if (patrol.animator && patrol.animator.runtimeAnimatorController)
                {
                    foreach (var parameter in patrol.animator.parameters)
                        if (parameter.nameHash == patrol.movingParameter)
                        {
                            patrol.animator.SetBool(patrol.movingParameter, !blocked);
                            break;
                        }
                }
                if (blocked) continue;
                var next = current + step;
                if (Physics.Raycast(next + Vector3.up * 1.6f, Vector3.down, out var surface, 3f, mask,
                        QueryTriggerInteraction.Ignore) && !surface.transform.IsChildOf(patrol.actor) && surface.normal.y > .65f)
                    next.y = surface.point.y + patrol.groundOffset;
                patrol.actor.position = next;
            }
        }

        void PatrolAttack(Patrol patrol)
        {
            if (!playerHealth || playerHealth.CurrentHealth <= 0f || patrol.range <= 0f) return;
            var origin = patrol.actor.position + Vector3.up * (patrol.range > 20f ? 3f : 1.7f);
            var toward = player.transform.position + Vector3.up - origin;
            if (toward.sqrMagnitude > patrol.range * patrol.range ||
                !Physics.Raycast(origin, toward.normalized, out var hit, toward.magnitude + 1f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !hit.transform.IsChildOf(player.transform)) return;
            if (Time.time >= patrol.nextAttack)
            {
                patrol.nextAttack = Time.time + patrol.attackInterval;
                playerHealth.TakeDamage(patrol.range > 20f ? 12f : 5f, patrol.actor.gameObject);
            }
        }

        static void Face(Transform actor, Vector3 toward)
        {
            toward.y = 0f;
            if (toward.sqrMagnitude > .001f)
                actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(toward), 240f * Time.deltaTime);
        }
    }
}
