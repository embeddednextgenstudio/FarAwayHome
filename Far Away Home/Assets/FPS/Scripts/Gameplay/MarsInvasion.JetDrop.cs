using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        bool TryPlanetaryJetDrop(bool earth)
        {
            if (!freeJet || !player || player.IsDead || !player.TryGetComponent<Jetpack>(out var jetpack) ||
                !player.TryGetComponent<CharacterController>(out var capsule)) return false;

            // Earth flight uses the orbital world layer for its loaded district. Its phase,
            // rather than the render layer, distinguishes atmosphere from open space.
            if (earth)
            {
                if (!LandingOnEarth || !lunarReady || !earthLandingDeck || !earthLandingDeck.enabled ||
                    !earthLandingDeck.gameObject.activeInHierarchy ||
                    lunarPhase is not (LunarPhase.FinalApproach or LunarPhase.EarthFreeFlight))
                    return false;
            }
            else if (freeInSpace || lunarPhase != LunarPhase.None || freeTransition != 0 || aboardShip)
                return false;

            Quaternion facing = Quaternion.Euler(0f, freeJet.eulerAngles.y, 0f);
            float clearance = 3f;
            if (TryGetModelBounds(freeJet, out var hull))
                clearance = Mathf.Max(clearance, (Mathf.Abs(hull.center.x) + hull.extents.x) *
                    Mathf.Abs(freeJet.lossyScale.x) + capsule.radius + 1f);

            Vector3 position = default;
            bool found = false;
            for (int side = 1; side >= -1; side -= 2)
            {
                Vector3 candidate = freeJet.position + facing * Vector3.right * (side * clearance);
                if (!TryDropSurface(candidate, earth, out var surface) || candidate.y - surface.point.y < 3f)
                    continue;

                Vector3 center = candidate + capsule.center;
                float bar = Mathf.Max(0f, capsule.height * .5f - capsule.radius);
                if (Physics.CheckCapsule(center - Vector3.up * bar, center + Vector3.up * bar,
                    capsule.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                position = candidate;
                found = true;
                break;
            }
            if (!found)
            {
                GetComponent<FreeRoamSession>()?.Notify("Jetpack exit needs clear space over the surface.");
                return false;
            }

            if (earth)
            {
                SetFreeFlightAudio(null);
                freeJet.SetPositionAndRotation(resolvedTouchdown, Quaternion.identity);
                EnableEarthJetCollision();
                if (freeJet.TryGetComponent<FreeJetThrusters>(out var thrusters)) thrusters.Throttle = 0f;
                earthLastGrounded = earthDisembarkPoint;
                SetEarthWalk(true, moveToDeck: false);
            }
            else
            {
                EndFreeJet(returnToBoardingPoint: false);
            }

            MovePlayer(position, facing);
            Physics.SyncTransforms();
            player.BeginJetDrop(jetpack, facing * Vector3.forward * 5f + Vector3.down * 3f);
            if (player.TryGetComponent<PlayerInputHandler>(out var input)) input.RequireFireRelease();
            GetComponent<FreeRoamSession>()?.Notify("Hold Jump to slow your descent.");
            return true;
        }

        bool TryDropSurface(Vector3 position, bool earth, out RaycastHit surface)
        {
            surface = default;
            float distance = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(position, Vector3.down, 1200f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= distance || hit.transform.IsChildOf(freeJet) ||
                    hit.transform.IsChildOf(player.transform) ||
                    (earth && (!lunarRoot || !hit.transform.IsChildOf(lunarRoot.transform))))
                    continue;
                distance = hit.distance;
                surface = hit;
            }
            return surface.collider;
        }

        void TickEarthJetSteering(Keyboard keys, Gamepad pad)
        {
            float dt = Mathf.Min(.05f, Time.deltaTime);
            var steer = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
            if (keys != null)
            {
                steer.x += (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f);
                steer.y += (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);
            }
            Vector2 mouse = Mouse.current != null ? Vector2.ClampMagnitude(Mouse.current.delta.ReadValue(), 120f) : Vector2.zero;
            freeJetYaw += Mathf.Clamp(steer.x, -1f, 1f) * (carrierPiloting ? 48f : 100f) * dt + mouse.x * (carrierPiloting ? .055f : .11f);
            freeJetPitch = Mathf.Clamp(freeJetPitch - Mathf.Clamp(steer.y, -1f, 1f) * (carrierPiloting ? 42f : 76f) * dt - mouse.y * (carrierPiloting ? .055f : .1f), -55f, 55f);
            bool boost = keys?.leftShiftKey.isPressed == true || pad?.leftShoulder.isPressed == true;
            bool brake = keys?.leftCtrlKey.isPressed == true || pad?.leftTrigger.ReadValue() > .35f;
            freeJetSpeed = Mathf.MoveTowards(freeJetSpeed, brake ? 12f : boost ? 110f : 55f, 65f * dt);
            var heading = Quaternion.Euler(freeJetPitch, freeJetYaw, 0f);
            Vector3 next = freeJet.position + heading * Vector3.forward * freeJetSpeed * dt;
            next.y = Mathf.Min(next.y, LunarSite.y + 430f);
            if (TryDropSurface(next + Vector3.up * 450f, true, out var ground))
            {
                next.y = Mathf.Max(next.y, ground.point.y + (carrierPiloting ? 28f : 15f));
                freeJet.position = next;
            }
            freeJet.rotation = heading * Quaternion.Euler(0f, 0f, -Mathf.Clamp(steer.x, -1f, 1f) * 22f);
            if (freeJet.TryGetComponent<FreeJetThrusters>(out var thrusters)) thrusters.Throttle = freeJetSpeed / 110f;
            SetLunarCamera();
        }
    }
}
