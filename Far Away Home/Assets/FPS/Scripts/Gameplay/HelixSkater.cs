using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(350)]
    public sealed class HelixSkater : MonoBehaviour
    {
        Transform visual, board, leftFoot, rightFoot, hips, carryHand;
        HelixSkater[] peers;
        readonly RaycastHit[] surfaceHits = new RaycastHit[20];
        CompanionRinseMotion.Limb leftLeg, rightLeg;
        float deckHeight = .087f;
        ActivityClipPlayback playback;
        enum Routine { Approaching, Skating, Leaving, Away }

        AnimationClip ride, push, walk, idle;
        Routine routine;
        float returnAt, skateUntil;
        Vector3 walkPoint;
        float phase, age, nextRigCheck;
        int lane;

        internal void Configure(GameObject avatar, GameObject boardPrefab, Material graphic,
            Material wood, Material metal, AnimationClip rideClip, AnimationClip pushClip, int slot)
        {
            lane = slot;
            phase = .2f + slot * (Mathf.PI * 2f / 3f);
            age = slot * 1.65f;
            routine = slot == 0 ? Routine.Skating : Routine.Approaching;
            skateUntil = Time.time + 35f + slot * 8f;
            walkPoint = Entrance;
            if (routine == Routine.Approaching) transform.localPosition = walkPoint;
            var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            walk = locomotion ? locomotion.Walk : null;
            idle = locomotion ? locomotion.Idle : null;
            ride = rideClip;
            push = pushClip;
            visual = Instantiate(avatar, transform, false).transform;
            ResortHumanMotion.PrepareVisual(visual.gameObject);
            ResortHumanMotion.LimitBeachAvatarAtlas(visual.gameObject);
            board = new GameObject("Skateboard").transform;
            board.SetParent(transform, false);

            if (boardPrefab)
            {
                var model = Instantiate(boardPrefab, board, false).transform;
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    if (renderer.name.Contains("ground", System.StringComparison.OrdinalIgnoreCase))
                        renderer.enabled = false;
                    else if (graphic && graphic.mainTexture)
                        renderer.sharedMaterial = graphic;
                }
                if (TryModelBounds(model, board, out var bounds))
                {
                    if (bounds.size.x > bounds.size.z) model.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    if (TryModelBounds(model, board, out bounds))
                    {
                        model.localScale *= .81f / Mathf.Max(.001f, bounds.size.z);
                        if (TryModelBounds(model, board, out bounds))
                        {
                            model.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                            deckHeight = bounds.size.y;
                        }
                    }
                    foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
                    return;
                }
                model.gameObject.SetActive(false);
                Destroy(model.gameObject);
            }

            Part(PrimitiveType.Cube, new Vector3(0f, .074f, 0f), new Vector3(.22f, .026f, .81f), wood);
            foreach (float x in new[] { -.095f, .095f })
                foreach (float z in new[] { -.24f, .24f })
                {
                    var wheel = Part(PrimitiveType.Cylinder, new Vector3(x, .033f, z),
                        new Vector3(.065f, .023f, .065f), metal);
                    wheel.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
        }

        Transform Part(PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = type == PrimitiveType.Cube ? "Deck" : "Wheel";
            part.transform.SetParent(board, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.GetComponent<Collider>().enabled = false;
            return part.transform;
        }

        float MountAngle => lane == 0 ? Mathf.PI * .5f : lane == 1 ? Mathf.PI : Mathf.PI * 1.5f;
        Vector3 Entrance => lane == 0 ? new Vector3(0f, 0f, 21.3f) :
            lane == 1 ? new Vector3(-21.3f, 0f, 0f) : new Vector3(0f, 0f, -21.3f);
        float RouteX => lane == 0 ? 4.65f : lane == 1 ? 12.35f : 14.35f;
        float RouteZ => lane == 0 ? 6.7f : lane == 1 ? 12.35f : 14.05f;
        Vector3 MountPoint => new Vector3(Mathf.Cos(MountAngle) * RouteX, 0f, Mathf.Sin(MountAngle) * RouteZ);

        void Start() => peers = transform.parent.GetComponentsInChildren<HelixSkater>();

        void PlaceOnSurface(Vector3 point, Vector3 heading)
        {
            var park = transform.parent;
            var origin = park.TransformPoint(point + Vector3.up * 2f);
            int count = Physics.RaycastNonAlloc(origin, -park.up, surfaceHits, 4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = surfaceHits[i];
                if (hit.distance >= closest || hit.transform.GetComponentInParent<HelixSkater>()) continue;
                closest = hit.distance;
                point.y = park.InverseTransformPoint(hit.point).y;
            }
            transform.localPosition = point;
            if (heading.sqrMagnitude > .0001f) transform.localRotation = Quaternion.LookRotation(heading);
        }

        bool MustYield(Vector3 step)
        {
            if (peers == null) return false;
            foreach (var other in peers)
            {
                if (!other || other == this || other.routine != Routine.Skating) continue;
                var delta = other.transform.localPosition - step;
                delta.y = 0f;
                if (delta.sqrMagnitude < 1.6f * 1.6f) return true;
            }
            return false;
        }

        void CarryBoard()
        {
            if (carryHand)
            {
                board.SetPositionAndRotation(carryHand.position + transform.right * .10f - transform.up * .19f,
                    Quaternion.LookRotation(transform.up, transform.right));
                return;
            }

            // A late-loading or incompatible avatar leaves the board flat on the surface.
            board.localPosition = new Vector3(.38f, .022f, 0f);
            board.localRotation = Quaternion.identity;
        }

        bool TickArrival()
        {
            if (routine == Routine.Skating) return false;
            // Keep the avatar active through the whole routine so UMA does not rebuild.
            if (routine == Routine.Away)
            {
                if (Time.time < returnAt)
                {
                    if (idle) playback?.Sample(3, age);
                    else if (walk) playback?.Sample(2, 0f);
                    CarryBoard();
                    return true;
                }
                routine = Routine.Approaching;
            }

            Vector3 destination = routine == Routine.Approaching ? MountPoint : Entrance;
            Vector3 heading = destination - walkPoint;
            var nextPoint = Vector3.MoveTowards(walkPoint, destination, 2.15f * Time.deltaTime);
            bool yielding = MustYield(nextPoint);
            if (!yielding) walkPoint = nextPoint;
            PlaceOnSurface(walkPoint, heading);
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            if (yielding && idle) playback?.Sample(3, age);
            else if (walk) playback?.Sample(2, yielding ? 0f : age);
            CarryBoard();
            if ((walkPoint - destination).sqrMagnitude > .002f) return true;

            if (routine == Routine.Approaching)
            {
                phase = MountAngle;
                skateUntil = Time.time + 34f + lane * 7f;
                routine = Routine.Skating;
            }
            else
            {
                routine = Routine.Away;
                returnAt = Time.time + 8f + lane * 3f;
            }
            return true;
        }

        void LateUpdate()
        {
            if (!visual) return;
            if (!hips && Time.time >= nextRigCheck)
            {
                nextRigCheck = Time.time + .5f;
                var animator = visual.GetComponentInChildren<Animator>();
                if (animator && animator.isHuman && animator.avatar && animator.avatar.isValid)
                {
                    hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                    carryHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    if (hips)
                    {
                        ResortHumanMotion.FitStandingRig(animator, visual);
                        leftLeg = new CompanionRinseMotion.Limb(animator,
                            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
                        rightLeg = new CompanionRinseMotion.Limb(animator,
                            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
                        if (ride || push)
                        {
                            // This graph samples poses only. The reused walk clip has player footstep events.
                            animator.fireEvents = false;
                            playback = new ActivityClipPlayback(animator, ride ? ride : push, push, walk, idle);
                        }
                    }
                }
            }

            age += Time.deltaTime;
            if (TickArrival()) return;
            float cycle = Mathf.Repeat(age, 5.2f);
            float pushing = push ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.2f, .55f, cycle)) *
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 2.0f, cycle)) : 0f;
            phase += Time.deltaTime * Mathf.Lerp(.25f, .36f, pushing);
            float sin = Mathf.Sin(phase), cos = Mathf.Cos(phase);
            var position = new Vector3(cos * RouteX, 0f, sin * RouteZ);
            PlaceOnSurface(position, new Vector3(-sin * RouteX, 0f, cos * RouteZ));
            if (Time.time >= skateUntil && (position - MountPoint).sqrMagnitude < .35f)
            {
                walkPoint = position;
                routine = Routine.Leaving;
                return;
            }
            float lean = 6f + Mathf.Sin(phase * 2f) * 2.5f;
            board.localPosition = Vector3.up * .016f;
            board.localRotation = Quaternion.Euler(0f, 0f, lean * .3f);
            visual.localPosition = Vector3.up * .09f;
            visual.localRotation = Quaternion.Euler(0f, 0f, lean);
            playback?.Sample(0, age, 1, pushing);
            if (playback == null || !leftFoot || !rightFoot) return;

            const float ankleClearance = .064f;
            Vector3 leftPlant = board.TransformPoint(new Vector3(-.035f, deckHeight + ankleClearance, .18f));
            Vector3 rightPlant = board.TransformPoint(new Vector3(.035f, deckHeight + ankleClearance, -.19f));
            float supportOffset = Mathf.Lerp((leftPlant.y - leftFoot.position.y + rightPlant.y - rightFoot.position.y) * .5f,
                leftPlant.y - leftFoot.position.y, pushing);
            visual.position += Vector3.up * Mathf.Clamp(supportOffset, -.40f, .40f);

            Vector3 kick = board.InverseTransformPoint(rightFoot.position);
            Vector3 pavementPlant = transform.TransformPoint(new Vector3(
                Mathf.Clamp(Mathf.Abs(kick.x), .23f, .40f), Mathf.Max(0f, kick.y - deckHeight) + ankleClearance,
                Mathf.Clamp(kick.z, -.42f, .22f)));
            leftLeg?.Reach(leftPlant, board.forward, endOrientation: leftFoot.rotation);
            rightLeg?.Reach(Vector3.Lerp(rightPlant, pavementPlant, pushing), board.forward,
                endOrientation: rightFoot.rotation);
        }

        void OnDestroy() => playback?.Dispose();

        internal static bool TryModelBounds(Transform model, Transform reference, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled) continue;
                var box = renderer.localBounds;
                Matrix4x4 toLocal = reference.worldToLocalMatrix * renderer.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = toLocal.MultiplyPoint3x4(new Vector3(
                        (corner & 1) == 0 ? box.min.x : box.max.x,
                        (corner & 2) == 0 ? box.min.y : box.max.y,
                        (corner & 4) == 0 ? box.min.z : box.max.z));
                    if (found) bounds.Encapsulate(point);
                    else { bounds = new Bounds(point, Vector3.zero); found = true; }
                }
            }
            return found;
        }
    }
}