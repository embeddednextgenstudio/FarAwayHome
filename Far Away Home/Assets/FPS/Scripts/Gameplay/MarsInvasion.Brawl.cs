using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        const float BrawlRadius = 4.8f;
        Transform brawlPlayer, disarmedWeapon;
        BrawlRig maximRig, maximeRig, commanderRig;
        Vector3 ringCenter;
        float brawlEnemyHealth, maximHealth, maximeHealth, nextTag, nextEnemyStrike, enemyWindup;
        bool maximeFighting, guarding, brawlLost;
        Strike playerStrike, commanderStrike;
        float commanderRecoverAt;
        int enemyAttackCount;
        GameObject brawlAllyWeapon;
        CharacterController brawlPlayerCollider;
        bool brawlPlayerColliderWasEnabled;
        bool brawlAllyWeaponWasVisible;
        float comboReady, strikeAt, punchChainUntil;
        int punchChain;

        enum BrawlMotion { Idle, Walk, Punch, Hook, Kick, MmaKick, DropKick }
        readonly struct Strike
        {
            internal readonly BrawlMotion Motion;
            internal readonly float Duration, Contact, Range, Damage;

            internal Strike(BrawlMotion motion, float duration, float contact, float range, float damage)
            {
                Motion = motion;
                Duration = duration;
                Contact = contact;
                Range = range;
                Damage = damage;
            }
        }
        static readonly Strike Punch = new(BrawlMotion.Punch, .50f, .53f, 1.36f, 17f);
        static readonly Strike Hook = new(BrawlMotion.Hook, .76f, .48f, 1.23f, 26f);
        static readonly Strike Kick = new(BrawlMotion.Kick, .79f, .38f, 1.64f, 28f);
        static readonly Strike MmaKick = new(BrawlMotion.MmaKick, .85f, .40f, 1.60f, 32f);
        static readonly Strike DropKick = new(BrawlMotion.DropKick, 1.28f, .48f, 1.36f, 42f);

        void DropCommanderWeapon(Transform commander)
        {
            foreach (var weapon in commander.GetComponentsInChildren<Unity.FPS.Game.WeaponController>(true))
                weapon.gameObject.SetActive(false);
            foreach (var mesh in commander.GetComponentsInChildren<Renderer>())
            {
                string label = mesh.name.ToLowerInvariant();
                if (!label.Contains("rifle") && !label.Contains("blaster") && !label.Contains("gun")) continue;
                if (mesh is MeshRenderer && mesh.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                {
                    disarmedWeapon = new GameObject("Disarmed commander rifle").transform;
                    disarmedWeapon.SetParent(group.transform);
                    disarmedWeapon.position = Ground(commander.position + commander.right * .8f) + Vector3.up * .12f;
                    disarmedWeapon.rotation = Quaternion.Euler(15, 70, 84);
                    disarmedWeapon.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    disarmedWeapon.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mesh.sharedMaterials;
                    disarmedWeapon.localScale = mesh.transform.lossyScale;
                }
                mesh.enabled = false;
            }
        }

        void BeginDisarm()
        {
            if (!escapeCommander || !may) { PreparePursuit(); return; }
            foreach (var bike in FindObjectsByType<FAHHoverbike>()) if (bike.IsDriving) bike.Exit();
            if (!player.gameObject.activeInHierarchy)
                foreach (var truck in FindObjectsByType<CombatPickupTruck>()) truck.Dismount();
            if (!player.gameObject.activeInHierarchy) return;
            EndMayCombatMotion();
            escapeCommander.GetComponent<InvasionCombatMotion>()?.HoldRigForBrawl();
            PrepareCommanderBrawlRig();
            ringCenter = battleStart;
            var donor = player.GetComponent<PlayerCompanionActivities>()?.Avatar;
            if (!donor) { BeginHoverPursuit(); return; }
            var standIn = Instantiate(donor, group.transform);
            standIn.name = "Maxim · unarmed stance";
            brawlPlayerCollider = player.GetComponent<CharacterController>();
            brawlPlayerColliderWasEnabled = brawlPlayerCollider && brawlPlayerCollider.enabled;
            if (brawlPlayerCollider) brawlPlayerCollider.enabled = false;
            ResortHumanMotion.PrepareVisual(standIn);
            brawlPlayer = standIn.transform;
            brawlAllyWeapon = mayAI ? mayAI.VisibleWeapon : null;
            brawlAllyWeaponWasVisible = brawlAllyWeapon && brawlAllyWeapon.activeSelf;
            if (brawlAllyWeapon) brawlAllyWeapon.SetActive(false);
            maximRig = new BrawlRig(brawlPlayer);
            maximeRig = new BrawlRig(may);
            commanderRig = new BrawlRig(escapeCommander);
            TakeCamera();
            SetPhase(Phase.Disarm);
            ResetBrawl();
            TickDisarm(0f);
        }

        void PrepareCommanderBrawlRig()
        {
            foreach (var animator in escapeCommander.GetComponentsInChildren<Animator>())
                if (animator.isHuman && animator.avatar && animator.avatar.isValid) return;
            if (!soldierModel) return;

            var exterior = escapeCommander.GetComponentsInChildren<Renderer>();
            var chassis = Instantiate(soldierModel, escapeCommander, false);
            chassis.name = "Commander · exposed combat chassis";
            chassis.transform.localScale *= 1.13f;
            var motion = InvasionCombatMotion.Attach(escapeCommander.gameObject, chassis.transform);
            var rig = chassis.GetComponentInChildren<Animator>();
            if (!rig || !rig.isHuman || !rig.avatar || !rig.avatar.isValid)
            {
                if (motion) motion.Release();
                Destroy(chassis);
                return;
            }

            motion?.HoldRigForBrawl();
            foreach (var renderer in exterior) renderer.enabled = false;
            HeroCelLighting.Attach(chassis);
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in chassis.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i] || !materials[i].HasProperty("_BaseColor")) continue;
                    renderer.GetPropertyBlock(properties, i);
                    properties.SetColor("_BaseColor", materials[i].GetColor("_BaseColor") * new Color(.79f,.57f,.52f,1f));
                    renderer.SetPropertyBlock(properties, i);
                }
            }
        }

        void ResetBrawl()
        {
            brawlEnemyHealth = 145f;
            maximHealth = maximeHealth = 100f;
            maximeFighting = brawlLost = guarding = false;
            nextTag = comboReady = strikeAt = enemyWindup = 0f;
            punchChain = enemyAttackCount = 0;
            commanderRecoverAt = punchChainUntil = 0f;
            nextEnemyStrike = Time.time + 1.65f;
            PlaceBrawler(brawlPlayer, ringCenter + Vector3.left * 1.5f, ringCenter);
            PlaceBrawler(escapeCommander, ringCenter + Vector3.right * 1.8f, ringCenter);
            PlaceBrawler(may, ringCenter + new Vector3(-1.6f, 0f, -2.5f), ringCenter);
        }

        static void PlaceBrawler(Transform actor, Vector3 at, Vector3 look)
        {
            actor.position = Ground(at);
            Face(actor, look);
        }

        void TickDisarm(float elapsed)
        {
            maximRig.Play(BrawlMotion.Idle);
            maximeRig.Play(BrawlMotion.Idle);
            commanderRig.Play(BrawlMotion.Idle);
            BrawlCamera(brawlPlayer, Mathf.SmoothStep(8f, 5f, Mathf.Clamp01(elapsed / 2.1f)));
            if (elapsed < 2.1f) return;
            nextEnemyStrike = Time.time + 1.25f;
            SetPhase(Phase.Brawl);
        }

        void TickBrawl()
        {
            if (Time.timeScale <= 0f || FieldTerminal.CapturesInput || !brawlPlayer || !may) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (brawlLost)
            {
                if (keys?.rKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true) ResetBrawl();
                return;
            }
            float now = Time.time;
            Transform active = maximeFighting ? may : brawlPlayer;
            Transform reserve = maximeFighting ? brawlPlayer : may;
            if (now > nextTag && now >= comboReady && (maximeFighting ? maximHealth : maximeHealth) > 0f &&
                (keys?.xKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true))
            {
                Vector3 previous = active.position;
                PlaceBrawler(active, reserve.position, escapeCommander.position);
                PlaceBrawler(reserve, previous, escapeCommander.position);
                (active, reserve) = (reserve, active);
                maximeFighting = !maximeFighting;
                nextTag = now + 2.3f;
                guarding = false;
            }

            var rig = maximeFighting ? maximeRig : maximRig;
            var rest = maximeFighting ? maximRig : maximeRig;
            Vector3 toward = Vector3.ProjectOnPlane(escapeCommander.position - active.position, Vector3.up);
            Vector3 direction = toward.sqrMagnitude > .01f ? toward.normalized : active.forward;
            Vector2 move = pad != null ? pad.leftStick.ReadValue() : Vector2.zero;
            if (keys != null)
                move += new Vector2((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0),
                    (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
            move = Vector2.ClampMagnitude(move, 1);
            guarding = now >= comboReady && (Mouse.current?.rightButton.isPressed == true ||
                (pad != null && pad.leftTrigger.ReadValue() > .35f));
            bool punch = Mouse.current?.leftButton.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true;
            bool kick = keys?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true;
            if (now >= comboReady && !guarding && (punch || kick))
            {
                bool powerKick = keys?.leftShiftKey.isPressed == true || keys?.rightShiftKey.isPressed == true ||
                    pad?.rightShoulder.isPressed == true;
                punchChain = kick ? 0 : now <= punchChainUntil ? punchChain + 1 : 1;
                playerStrike = kick ? (powerKick ? DropKick : move.y > .35f ? MmaKick : Kick) :
                    punchChain % 3 == 0 ? Hook : Punch;
                strikeAt = now + playerStrike.Duration * playerStrike.Contact;
                comboReady = now + playerStrike.Duration;
                punchChainUntil = comboReady + .42f;
                rig.Play(playerStrike.Motion, playerStrike.Duration);
            }

            if (strikeAt > now && playerStrike.Motion == BrawlMotion.DropKick)
                MoveBrawler(active, direction * (Time.deltaTime * .9f), escapeCommander, .96f);

            if (now >= comboReady)
            {
                var side = Vector3.Cross(Vector3.up, direction);
                MoveBrawler(active, (direction * move.y + side * move.x) * ((guarding ? 1.05f : 3.5f) * Time.deltaTime),
                    escapeCommander, 1.04f);
                rig.Play(move.sqrMagnitude > .06f ? BrawlMotion.Walk : BrawlMotion.Idle);
            }
            rest.Play(BrawlMotion.Idle);
            Face(active, escapeCommander.position);
            Face(escapeCommander, active.position);

            if (strikeAt > 0f && now >= strikeAt)
            {
                strikeAt = 0f;
                if (toward.magnitude <= playerStrike.Range)
                {
                    brawlEnemyHealth -= playerStrike.Damage;
                    enemyWindup = 0f;
                    commanderRecoverAt = 0f;
                    nextEnemyStrike = Mathf.Max(nextEnemyStrike, now + (playerStrike.Damage >= 28f ? .8f : .42f));
                    PlayEnemySound(soldierDeath, escapeCommander.position + Vector3.up, .26f, 1.12f);
                }
            }
            if (brawlEnemyHealth <= 0f)
            {
                MovePlayer(brawlPlayer.position, Quaternion.LookRotation(direction));
                ReleaseBrawl();
                ReleaseCamera();
                BeginHoverPursuit();
                return;
            }

            if (enemyWindup > 0f)
            {
                if (now < enemyWindup && commanderStrike.Motion == BrawlMotion.DropKick)
                    MoveBrawler(escapeCommander, -direction * (Time.deltaTime * .9f), active, .98f);
                if (now >= enemyWindup)
                {
                    enemyWindup = 0f;
                    nextEnemyStrike = now + Random.Range(1f, 1.55f);
                    if (toward.magnitude <= commanderStrike.Range)
                    {
                        float damage = Mathf.Round(commanderStrike.Damage * (guarding ? .16f : .76f));
                        if (maximeFighting) maximeHealth = Mathf.Max(0f, maximeHealth - damage);
                        else maximHealth = Mathf.Max(0f, maximHealth - damage);
                        PlayEnemySound(soldierDeath, active.position + Vector3.up, .21f, guarding ? .84f : .7f);
                        if ((maximeFighting ? maximeHealth : maximHealth) <= 0f)
                        {
                            brawlLost = (maximeFighting ? maximHealth : maximeHealth) <= 0f;
                            if (!brawlLost) { maximeFighting = !maximeFighting; strikeAt = 0f; }
                        }
                    }
                }
            }
            else if (now >= commanderRecoverAt)
            {
                bool drop = brawlEnemyHealth < 85f && enemyAttackCount % 4 == 3;
                Strike next = drop ? DropKick : (enemyAttackCount % 4) switch
                {
                    1 => Hook, 2 => Kick, 3 => MmaKick, _ => Punch
                };
                float startingRange = next.Range + (drop ? .39f : -.05f);
                if (now >= nextEnemyStrike && toward.magnitude <= startingRange)
                {
                    commanderStrike = next;
                    enemyAttackCount++;
                    float duration = commanderStrike.Duration * 1.2f;
                    commanderRig.Play(commanderStrike.Motion, duration);
                    enemyWindup = now + duration * commanderStrike.Contact;
                    commanderRecoverAt = now + duration;
                }
                else if (toward.magnitude > Mathf.Max(1.10f, startingRange - .08f))
                {
                    MoveBrawler(escapeCommander, -direction * Time.deltaTime * 2.85f, active, 1.02f);
                    commanderRig.Play(BrawlMotion.Walk);
                }
                else commanderRig.Play(BrawlMotion.Idle);
            }
            BrawlCamera(active, 5f);
        }

        void MoveBrawler(Transform actor, Vector3 step, Transform opponent, float separation)
        {
            if (step.sqrMagnitude < .000001f) return;
            Vector3 desired = actor.position + step;
            var offset = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(desired - ringCenter, Vector3.up), BrawlRadius);
            desired = Ground(ringCenter + offset);
            if (Mathf.Abs(desired.y - actor.position.y) > .38f) return;
            if ((desired - opponent.position).sqrMagnitude < separation * separation) return;
            if (Physics.SphereCast(actor.position + Vector3.up * .75f, .26f, step.normalized, out var hit,
                step.magnitude + .2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(actor)) return;
            actor.position = desired;
        }

        void BrawlCamera(Transform active, float distance)
        {
            if (!cinema) return;
            var axis = Vector3.ProjectOnPlane(escapeCommander.position - active.position, Vector3.up);
            var side = Vector3.Cross(axis.normalized, Vector3.up);
            if (side.z > 0) side = -side;
            Vector3 focus = Vector3.Lerp(active.position, escapeCommander.position, .48f) + Vector3.up * 1.1f;
            Vector3 offset = side * distance + Vector3.up * 1.05f - axis.normalized * 1.25f;
            float cameraDistance = offset.magnitude;
            foreach (var hit in Physics.RaycastAll(focus, offset.normalized, cameraDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(escapeCommander) && !hit.transform.IsChildOf(active) &&
                    (!may || !hit.transform.IsChildOf(may))) cameraDistance = Mathf.Min(cameraDistance, hit.distance - .16f);
            offset = offset.normalized * Mathf.Max(.85f, cameraDistance);
            cinema.fieldOfView = 54f;
            cinema.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
        }

        void LateUpdate()
        {
            if (ShadowsActive && may && mayAI && mayAI.VisibleWeapon && mayAI.VisibleWeapon.activeInHierarchy &&
                (phase == Phase.Shadows) && !(shadowsBike && shadowsBike.IsDriving))
                mayAI.PoseWeaponGrip((may.forward - Vector3.up * .32f).normalized, Vector3.up);
            TickRaidVisors();
            if (squadArrivalRoot) PoseRescue();
            if (phase != Phase.Brawl && phase != Phase.Disarm) return;
            maximRig?.PoseLate(guarding && !maximeFighting);
            maximeRig?.PoseLate(guarding && maximeFighting);
            commanderRig?.PoseLate(false);
        }

        void ReleaseBrawl()
        {
            if (brawlPlayerCollider) brawlPlayerCollider.enabled = brawlPlayerColliderWasEnabled;
            brawlPlayerCollider = null;
            if (brawlAllyWeapon) brawlAllyWeapon.SetActive(brawlAllyWeaponWasVisible);
            brawlAllyWeapon = null;
            maximRig?.Dispose();
            maximeRig?.Dispose();
            commanderRig?.Dispose();
            maximRig = maximeRig = commanderRig = null;
            if (brawlPlayer) Destroy(brawlPlayer.gameObject);
            brawlPlayer = null;
        }

        sealed class BrawlRig
        {
            static CityLocomotionProfile clips;
            readonly Transform actor;
            Animator animator;
            PlayableGraph graph;
            AnimationMixerPlayable mixer;
            AnimationClipPlayable[] players;
            CompanionRinseMotion.Limb left, right;
            bool rootMotion, animationEvents;
            int current = -1;
            float fallbackStrikeAt;
            float fallbackDuration;

            internal BrawlRig(Transform actor) => this.actor = actor;

            internal void Play(BrawlMotion motion, float duration = 0f)
            {
                int index = (int)motion;
                if (!EnsureRig() || (current == index && duration <= 0f)) return;
                current = index;
                if (duration > 0f)
                {
                    fallbackStrikeAt = Time.time;
                    fallbackDuration = duration;
                }
                if (!graph.IsValid() || !players[index].IsValid()) return;
                var clip = players[index];
                clip.SetTime(0);
                clip.SetSpeed(duration > 0f ? clip.GetAnimationClip().length / duration : 1f);
            }

            void BlendPose()
            {
                if (current < 0 || !graph.IsValid()) return;
                int chosen = players[current].IsValid() ? current : 0;
                float blend = 1f - Mathf.Exp(-24f * Time.deltaTime);
                for (int i = 0; i < players.Length; i++)
                {
                    var clip = players[i];
                    if (!clip.IsValid()) continue;
                    mixer.SetInputWeight(i, Mathf.Lerp(mixer.GetInputWeight(i), i == chosen ? 1f : 0f, blend));
                    float clipLength = clip.GetAnimationClip().length;
                    if (clip.GetTime() < clipLength) continue;
                    if (i < 2 && clipLength > 0f) clip.SetTime(clip.GetTime() % clipLength);
                    else
                    {
                        clip.SetTime(Mathf.Max(0f, clipLength - .002f));
                        clip.SetSpeed(0);
                    }
                }
            }

            bool EnsureRig()
            {
                if (animator && left != null) return true;
                foreach (var candidate in actor.GetComponentsInChildren<Animator>())
                {
                    if (!candidate.isHuman || !candidate.avatar || !candidate.avatar.isValid) continue;
                    animator = candidate;
                    break;
                }
                if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid) return false;
                left = new CompanionRinseMotion.Limb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
                right = new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                if (!clips) clips = Resources.Load<CityLocomotionProfile>("CityLocomotion");
                if (!clips || !clips.Idle) return true;
                rootMotion = animator.applyRootMotion;
                animationEvents = animator.fireEvents;
                animator.fireEvents = false;
                animator.applyRootMotion = false;
                graph = PlayableGraph.Create("Invasion unarmed motions");
                var set = new[] { clips.Idle, clips.Walk, clips.Punch, clips.Hook, clips.Kick, clips.MmaKick, clips.DropKick };
                mixer = AnimationMixerPlayable.Create(graph, set.Length);
                players = new AnimationClipPlayable[set.Length];
                for (int i = 0; i < set.Length; i++)
                {
                    if (!set[i] || !set[i].isHumanMotion) continue;
                    players[i] = AnimationClipPlayable.Create(graph, set[i]);
                    graph.Connect(players[i], 0, mixer, i);
                }
                mixer.SetInputWeight(0, 1f);
                AnimationPlayableOutput.Create(graph, "Unarmed fighter", animator).SetSourcePlayable(mixer);
                graph.Play();
                return true;
            }

            internal void PoseLate(bool guarding)
            {
                BlendPose();
                if (left == null) return;
                left.Restore();
                right.Restore();
                if (guarding)
                {
                    Reach(left, -.16f, .32f, 1.50f);
                    Reach(right, .16f, .30f, 1.43f);
                }
                else if (current > 1 && (!graph.IsValid() || !players[current].IsValid()))
                {
                    float stroke = Mathf.Sin(Mathf.PI * Mathf.Clamp01((Time.time - fallbackStrikeAt) / Mathf.Max(.01f, fallbackDuration)));
                    Reach(right, .25f, Mathf.Lerp(.24f, .67f, stroke), current >= (int)BrawlMotion.Kick ? 1f : 1.4f);
                }
            }

            void Reach(CompanionRinseMotion.Limb limb, float side, float forward, float height)
            {
                limb.Reach(actor.position + actor.right * side + actor.forward * forward + Vector3.up * height,
                    -actor.up + actor.right * Mathf.Sign(side), true);
            }

            internal void Dispose()
            {
                left?.Restore();
                right?.Restore();
                if (graph.IsValid())
                {
                    graph.Destroy();
                    if (animator)
                    {
                        animator.applyRootMotion = rootMotion;
                        animator.fireEvents = animationEvents;
                    }
                }
            }
        }
    }
}
