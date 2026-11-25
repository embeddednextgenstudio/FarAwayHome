using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        FAHHoverbike pursuitCraft;
        Transform pursuitEnemy, pursuitMarker;
        Vector3 pursuitStart, pursuitEnd, pursuitDirection;
        float pursuitLength, pursuitProgress, nextPursuitShot, nextWingShot, slowUntil;
        bool pursuitStarted;

        internal bool IsPursuitCraft(FAHHoverbike bike) => pursuitCraft == bike && phase == Phase.HoverPursuit;

        void BeginHoverPursuit()
        {
            var craftPrefab = Resources.Load<GameObject>("WorldAdditions/helix-player-hovercraft");
            var enemyPrefab = Resources.Load<GameObject>("WorldAdditions/free-cyberpunk-hovercar");
            if (!craftPrefab || !enemyPrefab || !escapeCommander || !FindPursuitRoad())
            {
                Announce("The commander reached the airstrip. Follow Maxime to the interceptors.");
                PreparePursuit();
                return;
            }

            var rotation = Quaternion.LookRotation(pursuitDirection);
            var craft = Instantiate(craftPrefab, pursuitStart + Vector3.up * .62f, rotation, group.transform);
            craft.name = "Pursuit tandem hovercraft";
            pursuitCraft = craft.GetComponent<FAHHoverbike>();
            if (!pursuitCraft || !pursuitCraft.PassengerSeat.Seat || !pursuitCraft.ChaseCamera)
            {
                Destroy(craft);
                pursuitCraft = null;
                PreparePursuit();
                return;
            }

            pursuitCraft.TopSpeed = 25f;
            pursuitCraft.VehicleLabel = "pursuit hovercraft";
            pursuitCraft.EnterDistance = 4.5f;
            pursuitEnemy = new GameObject("Commander hovercraft").transform;
            pursuitEnemy.SetParent(group.transform);
            var visual = Instantiate(enemyPrefab, pursuitEnemy, false);
            visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in visual.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.useGravity = false;
                body.detectCollisions = false;
            }
            pursuitMarker = new GameObject("Pursuit route marker").transform;
            pursuitMarker.SetParent(group.transform, false);

            PlaceBrawler(may, pursuitStart - rotation * new Vector3(1.3f, 0, 2f), pursuitStart);
            MovePlayer(Ground(pursuitStart + rotation * new Vector3(0, 0, -2.5f)), rotation);
            pursuitProgress = 12f;
            pursuitStarted = false;
            slowUntil = nextWingShot = nextPursuitShot = 0f;
            ShowPursuitEnemy();
            var commanderAnimator = escapeCommander.GetComponentInChildren<Animator>();
            if (commanderAnimator && commanderAnimator.isHuman)
            {
                var seat = new GameObject("Commander rider seat").transform;
                seat.SetParent(pursuitEnemy, false);
                seat.localPosition = new Vector3(0, .82f, -.12f);
                new MountedVehicleCrew().ApplyPose(commanderAnimator, escapeCommander, new VehicleSeatPose
                {
                    Seat = seat, Lean = 17f, LeftHand = new(-.30f,-.04f,.43f),
                    RightHand = new(.29f,-.04f,.43f), LeftFoot = new(-.34f,-.64f,.12f), RightFoot = new(.34f,-.64f,.12f)
                });
                escapeCommander.SetParent(seat, true);
            }
            else escapeCommander.gameObject.SetActive(false);
            TakeCamera();
            SetPhase(Phase.HoverIntro);
            TickHoverIntro(0f);
        }

        void TickHoverIntro(float elapsed)
        {
            if (!cinema || !pursuitCraft || !pursuitEnemy)
            {
                ReleaseCamera();
                ReleasePursuit();
                PreparePursuit();
                return;
            }
            float t = Mathf.Clamp01(elapsed / 2.35f);
            var side = Vector3.Cross(Vector3.up, pursuitDirection);
            Vector3 focus = Vector3.Lerp(pursuitEnemy.position, pursuitCraft.transform.position, t * .72f) + Vector3.up * .65f;
            Vector3 offset = side * Mathf.Lerp(4.8f, 3.7f, t) - pursuitDirection * Mathf.Lerp(2.4f, 4.25f, t)
                + Vector3.up * Mathf.Lerp(1.3f, 2.8f, t);
            if (Physics.Linecast(focus, focus + offset, out var obstruction, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && obstruction.distance > .4f)
                offset = offset.normalized * Mathf.Max(1.1f, obstruction.distance - .24f);
            cinema.fieldOfView = 58f;
            cinema.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
            if (t < 1f) return;
            ReleaseCamera();
            SetPhase(Phase.HoverPursuit);
        }

        bool FindPursuitRoad()
        {
            Vector3 origin = battleStart;
            float bestLength = 0f;
            for (int i = 0; i < 16; i++)
            {
                var heading = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                if (!StreetFloor(origin + heading * 5f, out var start)) continue;
                if (StreetPathBlocked(origin, start, .5f)) continue;
                var last = start;
                for (int metres = 4; metres <= 100; metres += 4)
                {
                    if (!StreetFloor(last + heading * 4f, out var lane) || Mathf.Abs(last.y - lane.y) > .48f ||
                        StreetPathBlocked(last, lane, 1.15f)) break;
                    last = lane;
                    if (metres <= bestLength) continue;
                    bestLength = metres;
                    pursuitStart = start;
                    pursuitEnd = lane;
                    pursuitDirection = heading;
                }
            }
            pursuitLength = bestLength;
            return bestLength >= 40f;
        }

        static bool StreetFloor(Vector3 point, out Vector3 floor)
        {
            floor = point;
            float nearest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(point + Vector3.up * 1.35f, Vector3.down, 2.8f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || hit.normal.y < .83f || hit.rigidbody ||
                    hit.collider.GetComponentInParent<Unity.FPS.Game.Damageable>()) continue;
                nearest = hit.distance;
                floor = hit.point + Vector3.up * .035f;
            }
            return nearest < float.PositiveInfinity;
        }

        static bool StreetPathBlocked(Vector3 a, Vector3 b, float radius)
        {
            Vector3 delta = b - a;
            foreach (var hit in Physics.SphereCastAll(a + Vector3.up * (radius + .36f), radius,
                delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (hit.transform && hit.normal.y < .65f && !hit.rigidbody &&
                    !hit.collider.GetComponentInParent<Unity.FPS.Game.Damageable>() &&
                    !hit.collider.GetComponentInParent<CharacterController>()) return true;
            return false;
        }

        void ShowPursuitEnemy()
        {
            float fraction = Mathf.Clamp01(pursuitProgress / pursuitLength);
            var side = Vector3.Cross(Vector3.up, pursuitDirection);
            float jink = Mathf.Sin(pursuitProgress * .18f) * .70f;
            var lane = Vector3.Lerp(pursuitStart, pursuitEnd, fraction) + side * jink;
            pursuitEnemy.SetPositionAndRotation(Ground(lane) + Vector3.up * .78f,
                Quaternion.LookRotation(pursuitDirection) * Quaternion.Euler(0, jink * 6f, -jink * 8f));
            pursuitMarker.position = pursuitEnemy.position + Vector3.up * 1.25f;
        }

        void TickHoverPursuit()
        {
            if (!pursuitCraft || !pursuitEnemy)
            {
                ReleasePursuit();
                PreparePursuit();
                return;
            }
            if (!pursuitCraft.IsDriving || Time.timeScale <= 0f || PhotoMode.CapturesInput) return;
            var bike = pursuitCraft.transform;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.rKey.wasPressedThisFrame == true)
            {
                pursuitCraft.Exit();
                pursuitCraft.transform.SetPositionAndRotation(pursuitStart + Vector3.up * .62f, Quaternion.LookRotation(pursuitDirection));
                MovePlayer(pursuitStart - pursuitDirection * 2.5f, Quaternion.LookRotation(pursuitDirection));
                PlaceBrawler(may, pursuitStart - pursuitDirection * 2f + bike.right * 1.3f, pursuitStart);
                pursuitStarted = false;
                pursuitProgress = 12f;
                ShowPursuitEnemy();
                return;
            }
            if (!pursuitStarted)
            {
                if (Mathf.Abs(pursuitCraft.CurrentSpeed) < 2f) return;
                pursuitStarted = true;
            }

            Vector3 offset = bike.position - pursuitStart;
            float playerProgress = Vector3.Dot(offset, pursuitDirection);
            float ceiling = Mathf.Clamp(playerProgress + 29f, pursuitProgress, pursuitLength + .1f);
            pursuitProgress = Mathf.Min(ceiling, pursuitProgress + (Time.time < slowUntil ? 9f : 19f) * Time.deltaTime);
            ShowPursuitEnemy();
            Vector3 aim = pursuitEnemy.position + Vector3.up * .74f;
            Vector3 source = bike.position + bike.forward * 1.55f + Vector3.up * .60f;
            Vector3 direction = aim - source;
            if (Time.time >= nextPursuitShot && (Mouse.current?.leftButton.isPressed == true || pad?.rightShoulder.isPressed == true))
            {
                nextPursuitShot = Time.time + .24f;
                bool hit = direction.magnitude < 38f && Vector3.Angle(bike.forward, direction) < 19f &&
                    LineOfFire(source, aim, bike, pursuitEnemy);
                Beam(source, hit ? aim : source + bike.forward * 48f, true);
                if (hit) slowUntil = Time.time + .72f;
            }
            var side = Vector3.Cross(Vector3.up, bike.forward);
            Vector3 wingOrigin = bike.position + Vector3.up * 1.37f + side * .84f;
            bool wingHasShot = pursuitCraft.HasGunner && direction.magnitude < 34f &&
                Vector3.Angle(bike.forward, direction) < 72f && LineOfFire(wingOrigin, aim, bike, pursuitEnemy);
            var lean = (aim - wingOrigin).normalized;
            if (Mathf.Abs(Vector3.Dot(lean, side)) < .46f) lean = (lean + side * .58f).normalized;
            pursuitCraft.AimPursuitGunner(wingHasShot ? lean : Vector3.zero);
            if (wingHasShot && Time.time >= nextWingShot)
            {
                nextWingShot = Time.time + .79f;
                Beam(wingOrigin, aim, true);
                slowUntil = Mathf.Max(slowUntil, Time.time + .32f);
            }
            if (pursuitProgress < pursuitLength - .3f || (bike.position - pursuitEnd).sqrMagnitude > 15f * 15f) return;
            ReleasePursuit();
            PreparePursuit();
        }

        void ReleasePursuit()
        {
            if (pursuitCraft)
            {
                if (pursuitCraft.IsDriving) pursuitCraft.Exit();
                pursuitCraft = null;
            }
            if (escapeCommander && pursuitEnemy && escapeCommander.IsChildOf(pursuitEnemy))
            {
                escapeCommander.SetParent(group ? group.transform : transform, true);
                escapeCommander.gameObject.SetActive(false);
            }
            if (pursuitEnemy) Destroy(pursuitEnemy.gameObject);
            if (pursuitMarker) Destroy(pursuitMarker.gameObject);
            pursuitEnemy = pursuitMarker = null;
        }

        bool DrawBrawlAndPursuit()
        {
            float w = Screen.width, h = Screen.height;
            if (phase == Phase.Disarm)
            {
                DrawPhaseCard("WEAPON DOWN", "Maxim and Maxime face the commander", 2.1f);
                return true;
            }
            if (phase == Phase.Brawl)
            {
                GUI.Box(new Rect(w * .5f - 248f, 28f, 496f, 53f),
                    $"Maxim {maximHealth:0}%     Maxime {maximeHealth:0}%     Commander {brawlEnemyHealth / 1.45f:0}%\n" +
                    (brawlLost ? "Knocked out · R / Start to retry" :
                    $"{(maximeFighting ? "Maxime" : "Maxim")} in the fight{(enemyWindup > 0f ? "  ·  INCOMING STRIKE" : "")}"));
                if (!brawlLost) GUI.Box(new Rect(w * .5f - 330f, h - 94f, 660f, 53f),
                    "Move WASD / stick · Punch Click / X · Kick Space / A\nForward + Kick: MMA · Shift / RB + Kick: Drop kick · Right mouse / LT Guard · X key / Y Tag");
                return true;
            }
            if (phase == Phase.HoverIntro)
            {
                DrawPhaseCard("MERIDIAN RUN", "The commander is making for his interceptor", 2.35f);
                return true;
            }
            if (phase != Phase.HoverPursuit) return false;
            DrawPhaseCard("MERIDIAN RUN", "Catch the commander before he reaches his interceptor", 2.8f);
            GUI.Box(new Rect(w * .5f - 290f, h - 195f, 580f, 47f), !pursuitCraft || !pursuitCraft.IsDriving
                ? "E / X · Mount the marked hovercraft with Maxime"
                : "Pursue the marker · Click / RB suppress · R restart\nMaxime fires from the passenger seat when she has a clear shot");
            return true;
        }

        void DrawPhaseCard(string title, string text, float duration)
        {
            float elapsed = Time.unscaledTime - since;
            if (elapsed >= duration) return;
            float w = Screen.width, h = Screen.height;
            var tint = GUI.color;
            GUI.color = new Color(.025f,.035f,.065f, .92f * Mathf.Clamp01((duration - elapsed) * 4f));
            GUI.DrawTexture(new Rect(0, 0, w, h * .095f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, h * .905f, w, h * .095f), Texture2D.whiteTexture);
            GUI.color = tint;
            GUI.Box(new Rect(w * .5f - 240f, h * .70f, 480f, 53f), title + "\n" + text);
        }
    }
}
