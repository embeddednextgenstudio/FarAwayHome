using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        static readonly (string Key, string Speaker, string Caption)[] SquadComms =
        {
            ("squad_roundup", "Earth squad leader", "Round them up! Against the wall, you goddamn Martians!"),
            ("civilian_plea_01", "Meridian civilian", "Please! Somebody help us! We haven't done anything!"),
            ("squad_pay", "Earth infantry", "Make them pay. They left us to die on Earth."),
            ("civilian_plea_02", "Meridian civilian", "Wait! Please, don't shoot! My family is still here!"),
            ("squad_kill", "Earth squad leader", "Kill these bastards!"),
            ("squad_no_survivors", "Earth squad leader", "Don't leave anyone alive. Kill them all!"),
            ("squad_martians", "Earth infantry", "Goddamn Martians. You don't deserve to live!"),
            ("squad_goodbye", "Earth infantry", "Say goodbye to Mars. It's the last time you'll see this goddamn planet!"),
            ("squad_traitors", "Earth infantry", "Traitors!"),
            ("civilian_plea_03", "Meridian civilian", "Help! Please, I don't want to die!"),
            ("civilian_plea_04", "Meridian civilian", "Please! Help me!"),
        };

        bool squadArrivalSeen, useRoundupBarrier;
        Transform squadArrivalRoot;
        Combatant[] arrivalSquad;
        Transform[] arrivalCivilians;
        Vector3 arrivalWall, arrivalAway, arrivalSide;
        int arrivalCue, arrivalKills, nextCombatBark;
        float arrivalStarted, arrivalNextCue, nextCivilianPlea, nextBarkAt;
        const float MaximumSquadArrivalSeconds = 31f;
        const float MaximumSquadLineSeconds = 4.5f;

        bool TryBeginSquadArrival()
        {
            if (squadArrivalSeen || !cityAssaultRoot || approachingMeridian || rooftopStarted ||
                !player.PlayerCamera || FieldTerminal.CapturesInput || PhotoMode.IsActive) return false;
            squadArrivalSeen = true;

            Vector3 street = SelectInvasionGround(raidCenter + Vector3.left * 10f);
            if (!TryFindRoundupWall(street)) return false;
            squadArrivalRoot = Marker("Earth squad arrival", arrivalWall);
            squadArrivalRoot.SetParent(cityAssaultRoot, true);
            if (useRoundupBarrier)
            {
                var barrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
                barrier.name = "Meridian street barricade";
                barrier.transform.SetParent(squadArrivalRoot, false);
                barrier.transform.SetPositionAndRotation(arrivalWall + Vector3.up * 1.27f,
                    Quaternion.LookRotation(arrivalAway));
                barrier.transform.localScale = new Vector3(6f, 2.54f, .40f);
                if (podHull) barrier.GetComponent<Renderer>().sharedMaterial = podHull;
            }
            arrivalCivilians = new Transform[2];
            for (int i = 0; i < arrivalCivilians.Length; i++)
            {
                float side = i == 0 ? -.85f : .85f;
                Vector3 foot = SelectInvasionGround(arrivalWall + arrivalAway * 1.1f + arrivalSide * side);
                var civilian = MakeCivilian(foot);
                if (!civilian) continue;

                Face(civilian.transform, arrivalWall + arrivalAway * 4f);
                var health = civilian.GetComponent<Health>();
                if (!health) health = civilian.AddComponent<Health>();
                health.MaxHealth = 75f;
                health.Restore(75f);
                streetResidents.Add(civilian.transform, new ProtectedResident { Health = health });
                residentsSeen++;
                arrivalCivilians[i] = civilian.transform;
            }

            arrivalSquad = new Combatant[4];
            for (int i = 0; i < arrivalSquad.Length; i++)
            {
                Vector3 foot = ArrivalSquadPoint(i, 0f);
                var soldier = SpawnEnemy(i == 0 ? "Earth arrival squad leader" : "Earth arrival infantry",
                    soldierModel, foot, 75f, 1.78f, commander: i == 0);
                soldier.Body.transform.SetParent(squadArrivalRoot, true);
                Face(soldier.Body.transform, arrivalWall);
                arrivalSquad[i] = soldier;
            }
            TakeCamera();
            arrivalCue = arrivalKills = 0;
            arrivalStarted = Time.unscaledTime;
            arrivalNextCue = arrivalStarted + .8f;
            StopStoryDialogue();
            subtitleUntil = 0f;
            return true;
        }

        bool TryFindRoundupWall(Vector3 street)
        {
            for (int offset = 0; offset < 6; offset++)
            {
                Vector3 origin = street + Vector3.forward * ((offset % 3 - 1) * 5f) +
                    Vector3.right * (offset / 3 * 8f) + Vector3.up * 1.2f;
                for (int direction = 0; direction < 8; direction++)
                {
                    Vector3 ray = Quaternion.Euler(0f, direction * 45f, 0f) * Vector3.forward;
                    if (!Physics.Raycast(origin, ray, out var hit, 19f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                        hit.distance < 3f || Mathf.Abs(hit.normal.y) > .3f || hit.rigidbody ||
                        hit.collider.GetComponentInParent<Damageable>()) continue;
                    if (!Physics.Raycast(origin + Vector3.up, ray, out var high, hit.distance + .65f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                        (high.point - hit.point).sqrMagnitude > 1.5f * 1.5f) continue;
                    Vector3 away = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                    Vector3 wall = hit.point - Vector3.up * 1.2f;
                    Vector3 side = Vector3.Cross(Vector3.up, away);
                    if (!CityStreet.OpenPoint(wall + away * 1.1f + side * .85f, out _) ||
                        !CityStreet.OpenPoint(wall + away * 1.1f - side * .85f, out _) ||
                        !CityStreet.OpenPoint(wall + away * 5f, out _)) continue;
                    arrivalWall = wall;
                    arrivalAway = away;
                    arrivalSide = side;
                    return true;
                }
            }

            // A freestanding street barrier covers locations with no suitable building facade.
            if (!CityStreet.OpenPoint(street, out arrivalWall)) return false;
            useRoundupBarrier = true;
            arrivalAway = Vector3.left;
            arrivalSide = Vector3.forward;
            return true;
        }

        Vector3 ArrivalSquadPoint(int index, float progress)
        {
            float lane = (index % 2 == 0 ? -.8f : .8f) * (index < 2 ? 1f : 1.7f);
            float march = Mathf.Lerp(12f + (index / 2) * 1.8f, 4.1f + (index / 2) * 1.5f, progress);
            return Ground(arrivalWall + arrivalAway * march + arrivalSide * lane);
        }

        void TickSquadArrival()
        {
            float elapsed = Time.unscaledTime - arrivalStarted;
            if (!cinema || player.IsDead || elapsed >= MaximumSquadArrivalSeconds ||
                arrivalSquad == null || arrivalCivilians == null || !arrivalSquad[0]?.Body ||
                (elapsed > 1.1f && (Keyboard.current?.enterKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonSouth.wasPressedThisFrame == true)))
            {
                FinishSquadArrival();
                return;
            }

            float march = Mathf.Clamp01(elapsed / 3.2f);
            for (int i = 0; i < arrivalSquad.Length && march < 1f; i++)
            {
                if (!arrivalSquad[i]?.Body) continue;
                arrivalSquad[i].Body.transform.position = ArrivalSquadPoint(i, march);
                arrivalSquad[i].Motion?.Step(InvasionCombatMotion.Pose.Walk);
            }
            if (elapsed < 3.3f)
            {
                var lead = arrivalSquad[0].Body.transform.position;
                FrameSquadArrival(lead + Vector3.up * 1.24f,
                    lead - arrivalAway * 2.4f + arrivalSide * 3.5f + Vector3.up * 1.2f, 57f);
            }
            else if (arrivalCue <= 4)
            {
                Vector3 focus = arrivalWall + arrivalAway * 1.8f + Vector3.up * 1.45f;
                FrameSquadArrival(focus, focus + arrivalAway * 4.1f + arrivalSide * 2.5f, 48f);
            }
            else if (arrivalKills < arrivalCivilians.Length && arrivalCivilians[arrivalKills] &&
                Time.unscaledTime >= arrivalNextCue - .32f)
            {
                var witness = arrivalCivilians[arrivalKills];
                Vector3 focus = witness.position + Vector3.up * 1.3f;
                float side = arrivalKills % 2 == 0 ? 1f : -1f;
                Vector3 eye = focus + arrivalAway * (side > 0f ? 3f : 1.9f) + arrivalSide * side * 2.6f;
                FrameSquadArrival(focus + arrivalAway * .4f, eye, side > 0f ? 46f : 56f);
            }
            else
            {
                Vector3 focus = arrivalWall + arrivalAway * 1.35f + Vector3.up * 1.15f;
                FrameSquadArrival(focus, focus + arrivalAway * 1.65f - arrivalSide * 3.7f + Vector3.up * .32f, 61f);
            }

            if (Time.unscaledTime < arrivalNextCue) return;
            if (arrivalCue < 5)
            {
                Transform actor = arrivalCue switch
                {
                    1 => arrivalCivilians[0],
                    3 => arrivalCivilians[1],
                    2 => arrivalSquad[1]?.Body ? arrivalSquad[1].Body.transform : null,
                    _ => arrivalSquad[0].Body.transform
                };
                SpeakSquadCue(arrivalCue++, actor);
                ScheduleSquadCue();
                return;
            }

            if (arrivalKills < arrivalCivilians.Length)
            {
                int index = arrivalKills++;
                ExecuteArrivalCivilian(index, true);
                arrivalNextCue = Time.unscaledTime + .82f;
                return;
            }
            if (arrivalCue == 5)
            {
                SpeakSquadCue(arrivalCue++, arrivalSquad[0].Body.transform);
                ScheduleSquadCue();
                return;
            }
            FinishSquadArrival();
        }

        void ScheduleSquadCue()
        {
            float now = Time.unscaledTime;
            arrivalNextCue = Mathf.Clamp(subtitleUntil + .15f, now + .45f, now + MaximumSquadLineSeconds);
        }

        void FrameSquadArrival(Vector3 focus, Vector3 perch, float fieldOfView)
        {
            Vector3 delta = perch - focus;
            if (Physics.Raycast(focus, delta.normalized, out var hit, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.collider.GetComponentInParent<Damageable>())
                perch = focus + delta.normalized * Mathf.Max(.65f, hit.distance - .18f);
            cinema.fieldOfView = fieldOfView;
            cinema.transform.SetPositionAndRotation(perch, Quaternion.LookRotation(focus - perch));
        }

        void ExecuteArrivalCivilian(int index, bool showImpact)
        {
            var victim = arrivalCivilians[index];
            if (!victim || !streetResidents.TryGetValue(victim, out var resident) ||
                resident.Lost || !resident.Health) return;
            var soldier = arrivalSquad != null && index < arrivalSquad.Length ? arrivalSquad[index] : null;
            if (showImpact && soldier?.Body)
            {
                var head = StreetTargetPoint(victim, HumanHitRegion.Head);
                Face(soldier.Body.transform, head);
                soldier.Motion?.Fire();
                Beam(soldier.Aim, head, false);
                ApplyResidentImpact(victim, resident, HumanHitRegion.Head, head, head - soldier.Aim, true);
            }
            resident.Health.Kill();
            LoseResident(victim, resident);
        }

        void FinishSquadArrival()
        {
            var root = squadArrivalRoot;
            squadArrivalRoot = null;
            try
            {
                if (arrivalCivilians != null)
                    for (int i = arrivalKills; i < arrivalCivilians.Length; i++)
                        ExecuteArrivalCivilian(i, false);
            }
            finally
            {
                StopStoryDialogue();
                subtitleUntil = 0f;
                ReleaseCamera();
                if (root)
                {
                    root.gameObject.SetActive(false);
                    Destroy(root.gameObject);
                }
            }
            nextBarkAt = Time.unscaledTime + 11f;
            foreach (var attacker in attackers)
                attacker.NextShot = Mathf.Max(attacker.NextShot, Time.time + 1.2f);
            Announce("Earth infantry are targeting residents · Protect the avenue");
        }

        void SpeakSquadCue(int cue, Transform actor)
        {
            var line = SquadComms[cue];
            var clip = Resources.Load<AudioClip>("InvasionDialogue/" + line.Key);
            Speak(null, line.Speaker, line.Caption, actor: actor, recordedTake: clip);
        }

        bool PrepareStreetExecution(Combatant enemy, Transform victim, float distance, int lane)
        {
            if (phase != Phase.Battle || rooftopStarted || !cityAssaultRoot || distance > 7.5f ||
                !streetResidents.TryGetValue(victim, out var state) || state.Lost ||
                !state.Health || state.Health.CurrentHealth > 42f ||
                CivilianEvacuation.IsSheltered(victim)) return false;

            if (!state.Pleaded && Time.unscaledTime >= nextCivilianPlea && Time.unscaledTime >= subtitleUntil)
            {
                state.Pleaded = true;
                nextCivilianPlea = Time.unscaledTime + 7f;
                SpeakSquadCue(9 + lane % 2, victim);
            }
            return true;
        }

        void TickEarthSquadBarks()
        {
            if (!squadArrivalSeen || !cityAssaultRoot || Time.unscaledTime < nextBarkAt ||
                Time.unscaledTime < subtitleUntil) return;
            int cue = 6 + nextCombatBark % 3;
            Combatant speaker = null;
            float nearest = 38f * 38f;
            for (int i = 1; i < attackers.Length; i++)
            {
                var enemy = attackers[i];
                if (!enemy.Alive || !enemy.Body.activeSelf || enemy.Rooftop ||
                    (i % 2 == 0) != (cue == 6)) continue;
                float distance = (enemy.Aim - player.transform.position).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                speaker = enemy;
            }
            if (speaker == null) return;
            nextCombatBark++;
            nextBarkAt = Time.unscaledTime + 15f;
            SpeakSquadCue(cue, speaker.Body.transform);
        }
    }
}
