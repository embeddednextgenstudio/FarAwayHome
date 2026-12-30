using System.Linq;
using UnityEngine.Playables;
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
        int arrivalCue, nextCombatBark;
        float arrivalStarted, arrivalNextCue, nextCivilianPlea, nextBarkAt;
        const float MaximumSquadArrivalSeconds = 42f;
        const float MaximumSquadLineSeconds = 4.5f;

        bool TryBeginSquadArrival()
        {
            if (squadArrivalSeen || !cityAssaultRoot || approachingMeridian || rooftopStarted ||
                !player.PlayerCamera || FieldTerminal.CapturesInput || PhotoMode.IsActive) return false;
            if (!TryCastRescue()) return false;
            squadArrivalSeen = true;

            Vector3 street = SelectInvasionGround(raidCenter + Vector3.left * 10f);
            if (!TryFindRoundupWall(street))
            {
                RestoreRescueCast();
                return false;
            }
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
            StageRescue();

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
            arrivalCue = 0;
            rescueStarted = -1f;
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
            else
            {
                TickRescue();
                return;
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

            TickRescue();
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

        void FinishSquadArrival()
        {
            var root = squadArrivalRoot;
            try
            {
                for (int i = 0; arrivalSquad != null && i < arrivalSquad.Length; i++)
                    ResolveGuard(i);
            }
            finally
            {
                squadArrivalRoot = null;
                RestoreRescueCast();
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
            Announce("Both residents are safe · Protect the avenue");
        }

        readonly TitleAssault.Actor[] rescuers = new TitleAssault.Actor[2];
        readonly TitleAssault.Round[] rescueRounds = new TitleAssault.Round[4];
        readonly float[] rescueShots = { 4.12f, 4.65f, 1.65f, 2.26f };
        const float RescueFlight = .6f;
        TitleAssault rescueFilm;
        Material rescueGlow, rescueTracer;
        Light rescueFlash, rescueRim, rescueFill;
        readonly Transform[] rescueResidents = new Transform[2];
        readonly System.Collections.Generic.List<Renderer> rescueHidden = new();
        float rescueStarted, nextRescueCast;
        Transform pilotSource;

        bool TryCastRescue()
        {
            if (!may) return false;
            if (pilotSource)
            {
                var rig = pilotSource.GetComponentInChildren<Animator>();
                if (!rig || !rig.isHuman || !rig.GetComponentInChildren<SkinnedMeshRenderer>()) return false;
                if (rescueResidents.All(r => r && r.gameObject.activeInHierarchy)) return true;
                Destroy(pilotSource.gameObject);
                pilotSource = null;
            }
            if (Time.unscaledTime < nextRescueCast) return false;
            var transport = InvasionTransportAsset.LoadTandem();
            if (!transport || !transport.MountedPlayerAvatar) return false;
            nextRescueCast = Time.unscaledTime + 1f;
            rescueFilm = Resources.Load<TitleAssault>("IntroMenu/TitleAssault");
            if (!rescueFilm || !rescueFilm.run || !rescueFilm.pistol) return false;
            var identities = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            int count = 0;
            foreach (var rig in FindObjectsByType<Animator>())
            {
                if (!rig.isHuman || !rig.avatar || !rig.avatar.isValid || !rig.GetComponentInChildren<SkinnedMeshRenderer>() ||
                    rig.GetComponentInParent<CompanionBedSleep>() || rig.GetComponentInParent<MainHubFemaleSoldierCompanion>() ||
                    rig.transform.IsChildOf(player.transform) || rig.transform.IsChildOf(may)) continue;
                var identity = rig.GetComponentInParent<Social.SocialIdentity>();
                var recruit = rig.GetComponentInParent<MeridianRecruitable>();
                var civilian = rig.GetComponentInParent<MarsUmaCivilian>();
                if (identity ? !identity.Female : recruit ? !recruit.Female : !civilian || !civilian.DialogueFemale) continue;
                if (recruit && (recruit.ManagedByCarrier || CompanionRecruitmentRules.IsEventRole(recruit))) continue;
                var person = identity ? identity.transform : recruit ? recruit.transform : civilian.transform;
                if (CivilianMedicalResponse.IsDowned(person) || person.GetComponentInParent<RecruitedCompanionOrigin>() ||
                    (person.position - raidCenter).sqrMagnitude > StreetAssaultRadius * StreetAssaultRadius) continue;
                string name = identity ? identity.DisplayName : recruit ? recruit.ResidentId : person.name;
                if (string.IsNullOrWhiteSpace(name) || !identities.Add(name) ||
                    name == "Maxime" || name == "Kai" || name == "Dr. Voss" || name == "Naomi") continue;
                rescueResidents[count++] = rig.transform;
                if (count == 2)
                {
                    pilotSource = CarrierSuiteConversation.StageMaximus(transport.MountedPlayerAvatar,
                        cityAssaultRoot, raidCenter - Vector3.up * 12f, Quaternion.identity, "Maximus · Meridian rescue");
                    return false;
                }
            }
            return false;
        }

        Transform RescueDouble(Transform original)
        {
            var visual = CompanionCinematicVisual.Create(original.gameObject).transform;
            visual.SetParent(squadArrivalRoot, true);
            foreach (var renderer in original.GetComponentsInChildren<Renderer>())
            {
                if (renderer.forceRenderingOff) continue;
                renderer.forceRenderingOff = true;
                rescueHidden.Add(renderer);
            }
            return visual;
        }

        void StageRescue()
        {
            arrivalCivilians = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var resident = RescueDouble(rescueResidents[i]);
                resident.SetPositionAndRotation(SelectInvasionGround(arrivalWall + arrivalAway * 1.1f + arrivalSide * (.85f * side)),
                    Quaternion.LookRotation(arrivalAway));
                resident.gameObject.AddComponent<PenalColonyActor>().Bind(resident.GetComponent<Animator>(),
                    cast.CivilianIdle, cast.CivilianWalk, null, groundFeet:true);
                arrivalCivilians[i] = resident;
                var source = i == 0 ? pilotSource.GetComponentInChildren<Animator>().transform : may;
                rescuers[i] = new TitleAssault.Actor { root = RescueDouble(source) };
                var hero = rescuers[i].root;
                if (i == 0) MaximusLook.Attach(hero.gameObject);
                foreach (var skin in hero.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.enabled = true;
                    skin.updateWhenOffscreen = true;
                }
                hero.rotation = Quaternion.LookRotation(-arrivalAway);
                // Keep both doubles outside the roundup shot until their entrance.
                hero.position = arrivalWall - Vector3.up * 12f;
            }
            rescueRim = RescueLight("Meridian cyan rim", new Color(.09f,.94f,1f), 3.2f);
            rescueFill = RescueLight("Meridian amber fill", new Color(1f,.48f,.15f), 1.65f);
            rescueGlow = new Material(Resources.Load<Shader>("IntroMenu/ShotWake")) { color = new Color(1f,.32f,.06f,1f) };
            rescueTracer = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f,.73f,.32f) };
            rescueFlash = new GameObject("Meridian muzzle flash").AddComponent<Light>();
            rescueFlash.transform.SetParent(squadArrivalRoot, false);
            rescueFlash.color = new Color(1f,.51f,.21f);
            rescueFlash.range = 4f;
            rescueFlash.intensity = 0f;
            for (int i = 0; i < rescueRounds.Length; i++)
            {
                rescueRounds[i] = new TitleAssault.Round
                {
                    owner = i % 2, target = i, time = rescueShots[i],
                    tracer = CreateRescueEffect(PrimitiveType.Cube, rescueTracer),
                    wake = CreateRescueEffect(PrimitiveType.Quad, rescueGlow),
                    flare = CreateRescueEffect(PrimitiveType.Quad, rescueGlow)
                };
            }
        }

        Light RescueLight(string label, Color color, float intensity)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(squadArrivalRoot, false);
            light.type = LightType.Point;
            light.color = color;
            light.range = 5f;
            light.intensity = intensity;
            light.enabled = false;
            return light;
        }

        Transform CreateRescueEffect(PrimitiveType type, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.SetActive(false);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(squadArrivalRoot, false);
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        void TickRescue()
        {
            if (rescueStarted < 0f)
            {
                rescueStarted = Time.unscaledTime;
                rescueRim.enabled = rescueFill.enabled = true;
                StopStoryDialogue();
                subtitleUntil = 0f;
                foreach (var guard in arrivalSquad)
                    if (guard.Motion) guard.Motion.FilmSpeed = .32f;
            }
            float t = Time.unscaledTime - rescueStarted;
            for (int i = 0; i < 2; i++)
            {
                var lead = rescuers[i];
                float sign = i == 0 ? -1f : 1f;
                float local = Mathf.Max(0f, t - i * .38f);
                float advance = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 5.6f, local));
                lead.root.position = Ground(arrivalWall + arrivalAway * Mathf.Lerp(11.8f, 6.7f, advance) +
                    arrivalSide * (sign * Mathf.Lerp(2.15f, 1.35f, advance)));
                Face(lead.root, arrivalSquad[local < 3.2f ? i+2 : i].Body.transform.position);
                if (t > 5.8f)
                {
                    var survivor = arrivalCivilians[i];
                    float escape = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.8f, 8.6f, t));
                    survivor.position = Ground(arrivalWall + arrivalAway * 1.1f + arrivalSide * (sign * (.85f + 2.7f * escape)));
                    Face(survivor, survivor.position + arrivalSide * sign);
                    survivor.GetComponent<PenalColonyActor>().SetLocomotion(1.7f);
                }
            }
            if (t >= 8.6f) { FinishSquadArrival(); return; }
            var midpoint = (rescuers[0].root.position + rescuers[1].root.position) * .5f;
            rescueRim.transform.position = midpoint + arrivalAway * 1.55f + Vector3.up * 2.45f;
            rescueFill.transform.position = midpoint - arrivalAway * 1.35f + arrivalSide * 1.9f + Vector3.up * 1.9f;
            Vector3 focus, eye;
            if (t < 1.45f)
            {
                focus = midpoint + Vector3.up * 1.22f;
                eye = focus - arrivalAway * 3.4f + arrivalSide * 1.1f - Vector3.up * .32f;
            }
            else if (t < 4.4f)
            {
                int index = t < 2.46f ? 0 : 1;
                float side = index == 0 ? -1f : 1f;
                var round = rescueRounds[index+2];
                focus = rescuers[index].root.position + Vector3.up * 1.34f - arrivalAway * .44f;
                if (round.tracer.gameObject.activeSelf) focus = Vector3.Lerp(focus, round.tracer.position, .65f);
                eye = focus + arrivalSide * side * 2.15f + arrivalAway * (t - 2.8f) * .8f;
            }
            else if (t < 6.1f)
            {
                focus = arrivalWall + arrivalAway * 5.5f + Vector3.up * 1.2f;
                eye = focus + arrivalSide * 4.2f + arrivalAway * 1.25f + Vector3.up * .3f;
            }
            else
            {
                focus = arrivalWall + arrivalAway * 1.2f + Vector3.up * 1.25f;
                eye = focus + arrivalAway * 4.7f + Vector3.up * .45f;
            }
            FrameSquadArrival(focus, eye, t < 4.4f ? 54f : 62f);
        }

        void BindRescuer(TitleAssault.Actor lead)
        {
            lead.rig = lead.root.GetComponentsInChildren<Animator>().FirstOrDefault(rig => rig.isHuman);
            if (!TitleAssault.BindSidearm(lead, rescueFilm.pistol)) return;
            lead.rig.applyRootMotion = false;
            lead.rig.fireEvents = false;
            lead.graph = PlayableGraph.Create("Meridian rescue");
            lead.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            lead.clip = UnityEngine.Animations.AnimationClipPlayable.Create(lead.graph, rescueFilm.run);
            UnityEngine.Animations.AnimationPlayableOutput.Create(lead.graph,"Rescue",lead.rig).SetSourcePlayable(lead.clip);
            lead.graph.Play();
        }

        void PoseRescue()
        {
            if (!cinema) return;
            float time = Time.unscaledTime - rescueStarted;
            for (int i = 0; i < rescuers.Length; i++)
            {
                var lead = rescuers[i];
                if (!lead.muzzle) BindRescuer(lead);
                if (!lead.muzzle) continue;
                if (rescueStarted < 0f) continue;
                float stride = Mathf.Repeat(Mathf.Min(time,5.6f)*.24f+i*.53f, rescueFilm.run.length);
                lead.clip.SetTime(stride);
                var foot = lead.root.position;
                var heading = lead.root.rotation;
                lead.graph.Evaluate(0f);
                lead.root.SetPositionAndRotation(foot, heading);
                float recoil = 0f;
                foreach (var round in rescueRounds)
                {
                    float age = time - round.time;
                    if (round.owner == i && age >= 0f && age < .65f)
                        recoil = Mathf.Sin(age * 4.8f) * .16f;
                }
                Vector3 aim = arrivalSquad[time < 3.2f ? i+2 : i].Aim;
                TitleAssault.AimSidearm(lead, aim, recoil);
                TitleAssault.FreeArm(lead, Mathf.Sin(stride/rescueFilm.run.length * Mathf.PI * 2f), false);
            }
            if (rescueStarted < 0f) return;
            rescueFlash.intensity = 0f;
            foreach (var round in rescueRounds)
            {
                float age = time - round.time;
                if (age < 0f) continue;
                if (!round.hitPipe)
                {
                    var gun = rescuers[round.owner].muzzle;
                    if (!gun) continue;
                    round.hitPipe = true;
                    round.start = gun.position + gun.forward * .15f;
                    round.end = arrivalSquad[round.target].Aim;
                    PlayEnemySound(rescueFilm.shot, round.start, .74f, 1f);
                }
                bool traveling = age < RescueFlight;
                bool flash = age < .2f || !traveling && age < RescueFlight + .28f;
                round.tracer.gameObject.SetActive(traveling);
                round.wake.gameObject.SetActive(traveling);
                round.flare.gameObject.SetActive(flash);
                if (traveling || flash) TitleAssault.DrawRound(round,cinema.transform,age,RescueFlight);
                if (flash)
                {
                    rescueFlash.transform.position = round.flare.position;
                    rescueFlash.intensity = 5f;
                }
                if (!traveling && arrivalSquad[round.target].Alive)
                {
                    groundGunfire?.Impact(round.end, (round.start-round.end).normalized);
                    ResolveGuard(round.target);
                }
            }
        }

        void ResolveGuard(int index)
        {
            var guard = arrivalSquad[index];
            if (guard != null && guard.Alive) guard.Health.Kill();
        }

        void RestoreRescueCast()
        {
            if (pilotSource) Destroy(pilotSource.gameObject);
            pilotSource = null;
            foreach (var renderer in rescueHidden) if (renderer) renderer.forceRenderingOff = false;
            rescueHidden.Clear();
            if (rescueGlow) Destroy(rescueGlow);
            if (rescueTracer) Destroy(rescueTracer);
            rescueGlow = rescueTracer = null;
            rescueFlash = rescueRim = rescueFill = null;
            for (int i = 0; i < rescuers.Length; i++)
            {
                if (rescuers[i] != null && rescuers[i].graph.IsValid()) rescuers[i].graph.Destroy();
                if (rescuers[i]?.root) Destroy(rescuers[i].root.gameObject);
                rescuers[i] = null;
                rescueResidents[i] = null;
            }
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
