using System.Linq;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay.Social
{
    internal sealed class ResidentDog : MonoBehaviour
    {
        const string ModelPath = "ResidentDogs/NeighborDog";
        const float VisitRange = 100f;
        static readonly string[] Motions = { "Idle", "Walk", "Trot" };

        SocialWorld world;
        Health ownerHealth;
        Transform dog;
        NavMeshAgent agent;
        NavMeshPath path;
        Material coat;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] clips;
        string dogName;
        float size, side, nextRoute, motionSpeed;
        bool missingAssets;
        AudioSource barkVoice;
        static AudioClip shortBark, doubleBark;
        float followUntil, nextGreeting, sniffTime, nextBark;
        static ResidentDog playerFollower;
        Vector3 goal, lastPosition;

        internal static void Attach(SocialResidentActor owner, SocialWorld world)
        {
            var pet = owner.ResidentId switch
            {
                "noah" => ("Moss", .94f, -1f),
                "gabriel" => ("Bramble", 1.08f, 1f),
                "idris" => ("Scout", 1f, -1f),
                _ => default
            };
            if (pet.Item1 == null) return;
            var follower = owner.gameObject.AddComponent<ResidentDog>();
            follower.world = world;
            follower.ownerHealth = owner.GetComponent<Health>();
            (follower.dogName, follower.size, follower.side) = pet;
        }

        static Vector3 FollowPoint(Transform target, float side) =>
            target.position - target.forward * 1.55f + target.right * (.85f * side);

        bool WantsCompany(float distanceToDog)
        {
            if (playerFollower == this)
            {
                if (!world.Player.IsDead && !world.Player.IsSwimming && Time.time < followUntil &&
                    (world.Player.transform.position - transform.position).sqrMagnitude < 38f * 38f &&
                    distanceToDog < 16f * 16f) return true;
                playerFollower = null;
                sniffTime = 0f;
                nextGreeting = Time.time + 25f;
            }
            if (playerFollower || world.Player.IsDead || world.Player.IsSwimming ||
                Time.time < nextGreeting || distanceToDog > 3.4f * 3.4f ||
                FieldTerminal.CapturesInput || MarsInvasion.CapturesInput || PhotoMode.IsActive)
            {
                sniffTime = 0f;
                return false;
            }

            var owner = GetComponent<SocialResidentActor>();
            var impression = world.Ledger.State.relationships.Find(x => x.subject == owner.ResidentId && x.actor == "player");
            if (impression != null && impression.trust < 0f) return false;
            sniffTime += Time.deltaTime;
            float settle = dogName == "Moss" ? 2f : dogName == "Bramble" ? 3f : 4f;
            if (sniffTime < settle) return false;
            playerFollower = this;
            followUntil = Time.time + 28f;
            Bark(true);
            return true;
        }

        void Bark(bool greeting)
        {
            if (!barkVoice || (greeting ? barkVoice.isPlaying : Time.time < nextBark)) return;
            var clip = greeting ? doubleBark : shortBark;
            if (!clip) return;
            nextBark = Time.time + Random.Range(14f, 28f);
            barkVoice.pitch = Mathf.Clamp(1.03f + (1f - size) * .63f + Random.Range(-.09f, .09f), .77f, 1.24f);
            barkVoice.PlayOneShot(clip, greeting ? .57f : .4f);
        }

        void Update()
        {
            if (missingAssets || !world || !world.Player) return;
            if (!world.Player.isActiveAndEnabled)
            {
                HideDog();
                return;
            }
            if (Time.timeScale <= 0f) return;
            if (dog && !graph.IsValid())
            {
                HideDog();
                Destroy(dog.gameObject);
                if (coat) Destroy(coat);
                dog = null;
                coat = null;
                agent = null;
            }
            Vector3 viewer = world.Player.transform.position;
            bool nearby = (viewer - transform.position).sqrMagnitude < VisitRange * VisitRange;
            if (!nearby || (ownerHealth && ownerHealth.CurrentHealth <= 0f))
            {
                HideDog();
                return;
            }

            if (!dog || !dog.gameObject.activeSelf)
            {
                if (Time.time < nextRoute) return;
                nextRoute = Time.time + .4f;
                if (!FindFoot(FollowPoint(transform, side), out var foot)) return;
                if (!dog && !CreateDog(foot)) return;
                if (agent.enabled) agent.enabled = false;
                dog.SetPositionAndRotation(foot, transform.rotation);
                dog.gameObject.SetActive(true);
                if (graph.IsValid()) graph.Play();
                lastPosition = foot;
                goal = FollowPoint(transform, side);
                motionSpeed = 0f;
            }

            float dogDistance = (dog.position - viewer).sqrMagnitude;
            bool followingPlayer = WantsCompany(dogDistance);
            if (!followingPlayer && dogDistance < 9f * 9f && motionSpeed < .15f &&
                !FieldTerminal.CapturesInput && !MarsInvasion.CapturesInput && !PhotoMode.IsActive)
                Bark(false);

            if (!followingPlayer && (dog.position - transform.position).sqrMagnitude > 24f * 24f &&
                (dog.position - viewer).sqrMagnitude > 22f * 22f)
            {
                HideDog();
                return;
            }

            if (Time.time >= nextRoute)
            {
                nextRoute = Time.time + .35f;
                goal = FollowPoint(followingPlayer ? world.Player.transform : transform, side);
                UpdatePath();
            }

            if (!agent.enabled || !agent.isOnNavMesh) StepOnGround();

            float dt = Time.deltaTime;
            Vector3 travel = Vector3.ProjectOnPlane(dog.position - lastPosition, Vector3.up);
            lastPosition = dog.position;
            motionSpeed = Mathf.Lerp(motionSpeed, Mathf.Min(4f, travel.magnitude / Mathf.Max(.001f, dt)),
                1f - Mathf.Exp(-10f * dt));
            Animate();
        }

        bool CreateDog(Vector3 foot)
        {
            var model = Resources.Load<GameObject>(ModelPath);
            var texture = Resources.Load<Texture2D>("ResidentDogs/NeighborDogCoat");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var imported = Resources.LoadAll<AnimationClip>(ModelPath);
            var motions = Motions.Select(name => imported.FirstOrDefault(c =>
                c.name == name || c.name.EndsWith("|" + name, System.StringComparison.Ordinal))).ToArray();
            if (!model || !texture || !shader || motions.Any(clip => !clip))
            {
                missingAssets = true;
                Debug.LogWarning("Resident dog model, coat or animation is unavailable.", this);
                return false;
            }

            dog = new GameObject(dogName + " · resident dog").transform;
            dog.SetParent(transform.parent, false);
            dog.SetPositionAndRotation(foot, transform.rotation);
            var visual = Instantiate(model, dog, false);
            visual.transform.localScale *= size;
            coat = new Material(shader) { name = dogName + " coat" };
            coat.SetTexture("_BaseMap", texture);
            coat.SetFloat("_Smoothness", .24f);
            foreach (var render in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
                render.sharedMaterial = coat;

            var animator = visual.GetComponentInChildren<Animator>();
            if (!animator) animator = visual.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.fireEvents = false;
            graph = PlayableGraph.Create(dogName + " locomotion");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, motions.Length);
            clips = new AnimationClipPlayable[motions.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = AnimationClipPlayable.Create(graph, motions[i]);
                graph.Connect(clips[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Dog pose", animator).SetSourcePlayable(mixer);
            mixer.SetInputWeight(0, 1f);
            dog.gameObject.SetActive(false);
            agent = dog.gameObject.AddComponent<NavMeshAgent>();
            if (agent.enabled) agent.enabled = false;
            agent.radius = .2f;
            agent.height = .56f;
            agent.acceleration = 6f;
            agent.angularSpeed = 400f;
            agent.stoppingDistance = .38f;
            agent.avoidancePriority = 65;
            path = new NavMeshPath();
            shortBark ??= Resources.Load<AudioClip>("ResidentDogs/Bark");
            doubleBark ??= Resources.Load<AudioClip>("ResidentDogs/BarkDouble");
            if (shortBark)
            {
                barkVoice = dog.gameObject.AddComponent<AudioSource>();
                barkVoice.playOnAwake = false;
                barkVoice.spatialBlend = 1f;
                barkVoice.minDistance = 2f;
                barkVoice.maxDistance = 15f;
                barkVoice.rolloffMode = AudioRolloffMode.Linear;
                barkVoice.dopplerLevel = 0f;
                nextBark = Time.time + Random.Range(7f, 17f);
            }
            return true;
        }

        void UpdatePath()
        {
            if (!NavMesh.SamplePosition(goal, out var target, .85f, NavMesh.AllAreas) ||
                Mathf.Abs(target.position.y - goal.y) > .65f) return;
            if (!agent.enabled || !agent.isOnNavMesh)
            {
                if (!NavMesh.SamplePosition(dog.position, out var start, .65f, NavMesh.AllAreas) ||
                    Mathf.Abs(start.position.y - dog.position.y) > .48f) return;
                dog.position = start.position;
                agent.enabled = true;
            }
            if (!agent.isOnNavMesh) return;

            float gap = (goal - dog.position).sqrMagnitude;
            agent.speed = gap > 6f ? 2.9f : 1.75f;
            if (agent.CalculatePath(target.position, path) && path.status == NavMeshPathStatus.PathComplete)
                agent.SetPath(path);
            else
                agent.ResetPath();
        }

        void StepOnGround()
        {
            var delta = Vector3.ProjectOnPlane(goal - dog.position, Vector3.up);
            if (delta.sqrMagnitude < .36f) return;
            var step = Vector3.ClampMagnitude(delta, (delta.sqrMagnitude > 6f ? 2.75f : 1.65f) * Time.deltaTime);
            if (step.sqrMagnitude < .000001f ||
                Physics.SphereCast(dog.position + Vector3.up * .31f, .17f, step.normalized,
                    out _, step.magnitude + .10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !FindFoot(dog.position + step, out var foot) || Mathf.Abs(foot.y - dog.position.y) > .24f) return;
            dog.position = foot;
            dog.rotation = Quaternion.RotateTowards(dog.rotation, Quaternion.LookRotation(step), 400f * Time.deltaTime);
        }

        static bool FindFoot(Vector3 point, out Vector3 foot)
        {
            if (Physics.Raycast(point + Vector3.up * .49f, Vector3.down, out var hit, 1.2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y >= .68f &&
                !hit.collider.attachedRigidbody && !hit.collider.GetComponentInParent<Health>())
            {
                foot = hit.point + Vector3.up * .015f;
                return true;
            }
            foot = default;
            return false;
        }

        void Animate()
        {
            float moving = Mathf.InverseLerp(.065f, .42f, motionSpeed);
            float trotting = Mathf.InverseLerp(1.05f, 1.85f, motionSpeed) * moving;
            mixer.SetInputWeight(0, 1f - moving);
            mixer.SetInputWeight(1, moving - trotting);
            mixer.SetInputWeight(2, trotting);
            clips[1].SetSpeed(Mathf.Clamp(motionSpeed / .70f, .7f, 2.2f));
            clips[2].SetSpeed(Mathf.Clamp(motionSpeed / 1.3f, .75f, 2.4f));
            foreach (var clip in clips)
            {
                float length = clip.GetAnimationClip().length;
                if (clip.GetTime() >= length) clip.SetTime(clip.GetTime() % length);
            }
        }

        void OnDisable() => HideDog();

        void HideDog()
        {
            if (playerFollower == this) playerFollower = null;
            sniffTime = 0f;
            if (!dog || !dog.gameObject.activeSelf) return;
            if (graph.IsValid()) graph.Stop();
            dog.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (dog) Destroy(dog.gameObject);
            if (coat) Destroy(coat);
        }
    }
}
