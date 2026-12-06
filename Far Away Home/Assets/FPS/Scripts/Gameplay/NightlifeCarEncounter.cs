using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class NightlifeCarEncounter : MonoBehaviour
    {
        const float InvitationRange = 6f;
        const float FadeSeconds = .65f;
        static NightlifeCarEncounter instance;

        sealed class Guest
        {
            internal Transform Actor;
            internal Animator Animator;
            internal PenalColonyActor Motion;
            internal Vector3 Curb;
            internal Quaternion Facing;
            internal float AvailableAt;
        }

        readonly List<Guest> guests = new();
        readonly MountedVehicleCrew seatPose = new();
        Health health;
        FAHPhoenixGTController car;
        Guest riding;
        CarInteractionMotion doorMotion;
        float blackout;

        internal static void Install(FreeRoamSession session)
        {
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (!cast || !cast.Mara || !session.Player.TryGetComponent<Health>(out var vitals)) return;

            var encounter = session.gameObject.AddComponent<NightlifeCarEncounter>();
            encounter.health = vitals;
            instance = encounter;
            Physics.SyncTransforms();
            var cars = FindObjectsByType<FAHPhoenixGTController>();
            encounter.PlaceGuest(cast, cars, "Rhea", new Vector3(83f, -11.73f, -141f));
            encounter.PlaceGuest(cast, cars, "Iona", new Vector3(1017f, -5.83f, -68f));
        }

        void PlaceGuest(PenalColonyCast cast, FAHPhoenixGTController[] cars, string name, Vector3 district)
        {
            FAHPhoenixGTController nearest = null;
            float best = 220f * 220f;
            foreach (var candidate in cars)
            {
                if (candidate.gameObject.scene != gameObject.scene || !candidate.PassengerSeat.Seat ||
                    candidate.SoloVariant) continue;
                float distance = (candidate.transform.position - district).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = candidate;
            }
            if (!nearest) return;
            Vector3 curb = Outside(nearest, null);
            foreach (var other in guests)
                if ((other.Curb - curb).sqrMagnitude < 16f) return;

            var holder = new GameObject(name + " · Adult sex worker");
            holder.SetActive(false);
            holder.transform.SetParent(transform, true);
            Quaternion facing = Quaternion.LookRotation(-nearest.transform.right);
            holder.transform.SetPositionAndRotation(curb, facing);
            var visual = Instantiate(cast.Mara, holder.transform, false);
            ImportedFPSLibrary.RemoveAuthoringCameras(visual);
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var animator = visual.GetComponentInChildren<Animator>(true);
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid)
            {
                Destroy(holder);
                return;
            }

            holder.SetActive(true);
            var motion = holder.AddComponent<PenalColonyActor>();
            motion.Bind(animator, cast.CivilianIdle, cast.CivilianWalk, cast.Footstep);
            guests.Add(new Guest { Actor = holder.transform, Animator = animator, Motion = motion, Curb = curb, Facing = facing });
        }

        internal static bool HoldsCar(FAHPhoenixGTController candidate) => instance && instance.car == candidate;

        internal static bool TryOffer(FAHPhoenixGTController candidate, bool accept, out string guestName)
        {
            guestName = null;
            if (!instance || instance.riding != null || !instance.health || instance.health.CurrentHealth <= 0f ||
                FieldTerminal.CapturesInput || PhotoMode.IsActive) return false;

            var nearby = instance.NearestGuest(candidate);
            if (nearby == null || MarsInvasion.PreventsRest(candidate.transform.position)) return false;
            guestName = nearby.Actor.name;
            if (!accept) return true;
            instance.car = candidate;
            instance.riding = nearby;
            instance.StartCoroutine(instance.Visit());
            return true;
        }

        Guest NearestGuest(FAHPhoenixGTController candidate)
        {
            float best = InvitationRange * InvitationRange;
            Guest nearest = null;
            foreach (var guest in guests)
            {
                if (!guest.Actor || guest.AvailableAt > Time.unscaledTime) continue;
                float distance = (guest.Actor.position - candidate.PassengerSeat.Seat.position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = guest;
            }
            return nearest;
        }

        IEnumerator Visit()
        {
            var guest = riding;
            var seat = car.PassengerSeat;
            Vector3 outside = Outside(car, guest.Actor);
            yield return WalkTo(guest, outside);

            guest.Motion.enabled = false;
            guest.Actor.rotation = seat.Seat.rotation;
            yield return Door("Entering Car", guest, outside, seat.Seat.position);
            guest.Actor.SetParent(seat.Seat, true);
            if (!seatPose.ApplyPose(guest.Animator, guest.Actor, seat))
            {
                EndVisit();
                yield break;
            }

            yield return Fade(1f);
            if (health && health.CurrentHealth > 0f) health.Restore(health.MaxHealth);
            yield return new WaitForSecondsRealtime(.55f);
            yield return Fade(0f);

            guest.Actor.SetParent(transform, true);
            outside = Outside(car, guest.Actor);
            yield return Door("Exiting Car", guest, guest.Actor.position, outside);
            guest.Animator.enabled = true;
            guest.Motion.enabled = true;
            yield return WalkTo(guest, guest.Curb);
            EndVisit();
        }

        IEnumerator WalkTo(Guest guest, Vector3 destination)
        {
            while ((guest.Actor.position - destination).sqrMagnitude > .025f)
            {
                Vector3 delta = destination - guest.Actor.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > .001f)
                    guest.Actor.rotation = Quaternion.RotateTowards(guest.Actor.rotation, Quaternion.LookRotation(delta), 420f * Time.deltaTime);
                guest.Motion.SetLocomotion(1.7f);
                guest.Actor.position = Vector3.MoveTowards(guest.Actor.position, destination, 1.7f * Time.deltaTime);
                yield return null;
            }
            guest.Motion.Hold();
        }

        IEnumerator Door(string clip, Guest guest, Vector3 from, Vector3 to)
        {
            doorMotion = CarInteractionMotion.Play(guest.Actor.gameObject, clip);
            float duration = doorMotion ? Mathf.Min(doorMotion.Duration, 2.3f) : .6f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                guest.Actor.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
                yield return null;
            }
            guest.Actor.position = to;
            if (doorMotion) doorMotion.Dispose();
            doorMotion = null;
        }

        IEnumerator Fade(float target)
        {
            while (!Mathf.Approximately(blackout, target))
            {
                blackout = Mathf.MoveTowards(blackout, target, Time.unscaledDeltaTime / FadeSeconds);
                yield return null;
            }
        }

        static Vector3 Outside(FAHPhoenixGTController vehicle, Transform actor)
        {
            var frame = vehicle.transform;
            float side = Mathf.Sign(frame.InverseTransformPoint(vehicle.PassengerSeat.Seat.position).x);
            var hint = frame.TransformPoint(new Vector3(side * 2.4f, .5f, .15f));
            return MountedVehicleCrew.GroundOutsideVehicle(frame, hint, actor);
        }

        internal static void Cancel(FAHPhoenixGTController candidate)
        {
            if (!HoldsCar(candidate)) return;
            instance.StopAllCoroutines();
            instance.EndVisit();
        }

        void EndVisit()
        {
            if (doorMotion) doorMotion.Dispose();
            doorMotion = null;
            if (riding != null && riding.Actor)
            {
                riding.Actor.SetParent(transform, true);
                riding.Actor.SetPositionAndRotation(riding.Curb, riding.Facing);
                riding.Animator.enabled = true;
                riding.Motion.Hold();
                riding.Motion.enabled = true;
                riding.AvailableAt = Time.unscaledTime + 18f;
            }
            car = null;
            riding = null;
            blackout = 0f;
        }

        void OnDisable()
        {
            StopAllCoroutines();
            EndVisit();
            if (instance == this) instance = null;
        }

        void OnGUI()
        {
            if (blackout <= 0f) return;
            var old = GUI.color;
            int depth = GUI.depth;
            GUI.depth = -10000;
            GUI.color = new Color(0f, 0f, 0f, blackout);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.depth = depth;
        }
    }
}
