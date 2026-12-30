using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using Unity.FPS.Gameplay;
using System.Collections.Generic;

namespace FarAwayHome.Gameplay
{
    // Non-explicit two-character home vignette using the selected companion visual.
    [DefaultExecutionOrder(250)]
    public sealed class RoseyKissCutscene : MonoBehaviour
    {
        public static bool IsActive => active;
        static RoseyKissCutscene active;
        RoseyKissSceneProfile profile;
        CompanionBedSleep owner;
        PlayerCharacterController player;
        MainHubFemaleSoldierCompanion follower;
        NavMeshAgent agent;
        Camera view;
        GameObject male, female, weapons;
        Animator maleAnimator, femaleAnimator;
        PlayableGraph graph;
        AnimationClipPlayable kiss;
        AnimationMixerPlayable femaleMixer;
        Renderer[] hidden;
        bool[] hiddenStates;
        bool movementEnabled, followerEnabled, agentEnabled, weaponEnabled, ready;
        Vector3 cameraPosition, center;
        Quaternion cameraRotation, facing;
        float cameraFov, elapsed, loadingTime;
        const string NaomiLine = "Thank you for saving me, Maximus.";
        const string MaximusLine = "No need to thank me, the moment I saw you, I feel deeply in love.";
        AudioSource dialogue;
        CompanionAudioLipSync naomiLip, maximusLip;
        int spoken;
        Transform blanket;
        Mesh blanketMesh;
        Renderer originalDuvet;
        bool NaomiScene => owner && owner.CompanionName == "Naomi";
        BoxCollider sceneBed;
        Transform maleHead, femaleHead;
        Quaternion maleHeadRest, femaleHeadRest;
        CompanionRinseMotion.Limb leftArm, rightArm, femaleLeftArm, femaleRightArm;
        readonly RaycastHit[] hits = new RaycastHit[24];
        Canvas[] hud;
        bool[] hudStates;
        readonly List<(MainHubFemaleSoldierCompanion follower, bool followEnabled, NavMeshAgent agent, bool agentEnabled)> bystanders = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => active = null;

        internal static bool IsRosey(CompanionBedSleep ally)
        {
            if (!ally) return false;
            var dialogue = ally.GetComponent<CompanionDialogue>();
            string identity = ally.name + " " + ally.CompanionName + " " +
                (dialogue && dialogue.Profile ? dialogue.Profile.name : "");
            return identity.IndexOf("Rosey", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                identity.IndexOf("Undressed", System.StringComparison.OrdinalIgnoreCase) < 0;
        }

        internal static bool CanUseCompanion(CompanionBedSleep ally)
        {
            if(!ally||ally.UsesStaticModel||ally.GetComponent<PoseAwareResident>())return false;
            var animator=ally.GetComponent<Animator>();
            if(!Valid(animator))return false;
            foreach(var bone in new[]{HumanBodyBones.Head,HumanBodyBones.Spine,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot})
                if(!animator.GetBoneTransform(bone))return false;
            return ally.GetComponentInChildren<SkinnedMeshRenderer>()!=null;
        }
        public static bool TryBegin(CompanionBedSleep ally)
        {
            if (IsActive || !CanUseCompanion(ally) || PhotoMode.CapturesInput || LeisureVenue.IsActive ||
                PlayerCompanionActivities.IsActive || HomeArcade.IsActive || HomePoolGame.IsAnyActive) return false;
            var config = Resources.Load<RoseyKissSceneProfile>("RoseyKissScene");
            var player = FindAnyObjectByType<PlayerCharacterController>();
            if (!config || !config.DressedPlayer || !config.Idle || !config.Kiss ||
                !player || !player.PlayerCamera || player.IsDead || player.IsSwimming ||
                (player.transform.position - ally.transform.position).sqrMagnitude > 16f) return false;
            var go = new GameObject("Companion · third-person kiss vignette");
            var scene = go.AddComponent<RoseyKissCutscene>();
            active = scene;
            scene.profile = config; scene.owner = ally; scene.player = player;
            try { scene.Open(); } catch(System.Exception error) { Debug.LogException(error); scene.Finish(); return false; }
            return true;
        }

        void Open()
        {
            view = player.PlayerCamera;
            cameraPosition = view.transform.localPosition;
            cameraRotation = view.transform.localRotation; cameraFov = view.fieldOfView;
            movementEnabled = player.enabled; player.enabled = false;
            hud = FindObjectsByType<Canvas>(); hudStates = new bool[hud.Length];
            for (int i = 0; i < hud.Length; i++)
            {
                hudStates[i] = hud[i].enabled;
                if (hud[i].renderMode != RenderMode.WorldSpace) hud[i].enabled = false;
            }
            var manager = player.GetComponent<PlayerWeaponsManager>();
            weapons = manager && manager.WeaponCamera ? manager.WeaponCamera.gameObject : null;
            weaponEnabled = weapons && weapons.activeSelf;
            if (weapons) weapons.SetActive(false);
            follower = owner.GetComponent<MainHubFemaleSoldierCompanion>();
            followerEnabled = follower && follower.enabled;
            if (follower) follower.enabled = false;
            agent = owner.GetComponent<NavMeshAgent>(); agentEnabled = agent && agent.enabled;
            if (agent) agent.enabled = false;
            female = CompanionCinematicVisual.Create(owner.gameObject);
            var hiddenList = new List<Renderer>(owner.GetComponentsInChildren<Renderer>(true));
            foreach (var other in FindObjectsByType<CompanionBedSleep>())
            {
                if (other == owner || (other.transform.position-owner.transform.position).sqrMagnitude > 36f) continue;
                hiddenList.AddRange(other.GetComponentsInChildren<Renderer>(true));
                var follow = other.GetComponent<MainHubFemaleSoldierCompanion>();
                var nav = other.GetComponent<NavMeshAgent>();
                bystanders.Add((follow, follow && follow.enabled, nav, nav && nav.enabled));
                if (follow) follow.enabled = false;
                if (nav) nav.enabled = false;
            }
            hidden = hiddenList.ToArray();
            hiddenStates = new bool[hidden.Length];
            for (int i = 0; i < hidden.Length; i++) { hiddenStates[i] = hidden[i].enabled; hidden[i].enabled = false; }
            center = owner.transform.position;
            float floorDistance = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(center + Vector3.up * 1.5f, Vector3.down, 4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y < .65f || hit.collider.GetComponentInParent<CompanionBedSleep>() ||
                    hit.transform.IsChildOf(player.transform) || hit.distance >= floorDistance) continue;
                floorDistance = hit.distance; center.y = hit.point.y + .01f;
            }
            facing = Quaternion.Euler(0, owner.transform.eulerAngles.y, 0);
            female.transform.SetPositionAndRotation(center, facing);
            male = Instantiate(profile.DressedPlayer, center + facing * Vector3.forward * 1.05f,
                facing * Quaternion.Euler(0, 180, 0));
            female.name = owner.CompanionName + " — cinematic"; male.name = "Maximus — cinematic";
            Sanitize(female); Sanitize(male);
            if (NaomiScene)
            {
                sceneBed = owner.AssignedHomeMattress;
                dialogue = gameObject.AddComponent<AudioSource>();
                dialogue.playOnAwake = false;
                dialogue.spatialBlend = 0f;
                naomiLip = female.AddComponent<CompanionAudioLipSync>();
                naomiLip.UseNaomiRig();
                maximusLip = male.GetComponentInChildren<CompanionAudioLipSync>();
                if (!maximusLip) maximusLip = male.AddComponent<CompanionAudioLipSync>();
                maximusLip.enabled = true;
                CreateBlanket();
            }
            PhotoMode.BeginMounted(view, player);
        }

        static void Sanitize(GameObject model)
        {
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var a in model.GetComponentsInChildren<AudioSource>(true)) { a.Stop(); a.enabled = false; }
            foreach (var b in model.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string ns = b ? b.GetType().Namespace : null;
                if (ns != null && (ns.StartsWith("FarAwayHome") || ns.StartsWith("Unity.FPS"))) b.enabled = false;
            }
        }

        bool Bind()
        {
            maleAnimator = male.GetComponentInChildren<Animator>();
            femaleAnimator = female.GetComponentInChildren<Animator>();
            if (!Valid(maleAnimator) || !Valid(femaleAnimator)) return false;
            graph = PlayableGraph.Create("Companion kiss vignette");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            maleAnimator.runtimeAnimatorController = null; femaleAnimator.runtimeAnimatorController = null;
            maleAnimator.applyRootMotion = femaleAnimator.applyRootMotion = false;
            maleAnimator.cullingMode = femaleAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var maleIdle = AnimationClipPlayable.Create(graph, profile.Idle);
            var femaleIdle = AnimationClipPlayable.Create(graph, profile.Idle);
            kiss = AnimationClipPlayable.Create(graph, profile.Kiss);
            femaleMixer = AnimationMixerPlayable.Create(graph, 2);
            graph.Connect(femaleIdle, 0, femaleMixer, 0); graph.Connect(kiss, 0, femaleMixer, 1);
            femaleMixer.SetInputWeight(0, 1); femaleMixer.SetInputWeight(1, 0);
            AnimationPlayableOutput.Create(graph, "Maximus", maleAnimator).SetSourcePlayable(maleIdle);
            AnimationPlayableOutput.Create(graph, owner.CompanionName, femaleAnimator).SetSourcePlayable(femaleMixer);
            graph.Play(); graph.Evaluate(0);
            MountedVehicleCrew.ConfigurePlayerVisual(male);
            HeroCelLighting.Attach(male);
            maleHead = maleAnimator.GetBoneTransform(HumanBodyBones.Head);
            femaleHead = femaleAnimator.GetBoneTransform(HumanBodyBones.Head);
            if (!maleHead || !femaleHead) return false;
            leftArm = new CompanionRinseMotion.Limb(maleAnimator, HumanBodyBones.LeftUpperArm,
                HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            rightArm = new CompanionRinseMotion.Limb(maleAnimator, HumanBodyBones.RightUpperArm,
                HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            femaleLeftArm = new CompanionRinseMotion.Limb(femaleAnimator, HumanBodyBones.LeftUpperArm,
                HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            femaleRightArm = new CompanionRinseMotion.Limb(femaleAnimator, HumanBodyBones.RightUpperArm,
                HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            float maleHeight = maleHead.position.y - FeetY(maleAnimator);
            float femaleHeight = femaleHead.position.y - FeetY(femaleAnimator);
            if (maleHeight > .8f && femaleHeight > .8f)
                male.transform.localScale *= Mathf.Clamp((femaleHeight + .015f) / maleHeight, .75f, 1.20f);
            ready = true; return true;
        }

        static bool Valid(Animator a) => a && a.avatar && a.avatar.isValid && a.isHuman;

        void Update()
        {
            if (!owner || !player || player.IsDead || Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonEast.wasPressedThisFrame == true) { Finish(); return; }
            if (!ready)
            {
                loadingTime += Time.unscaledDeltaTime;
                if (!Bind() && loadingTime > 10f) Finish();
                return;
            }
            if (PhotoMode.CapturesInput || Time.timeScale <= 0) return;
            elapsed += Time.deltaTime;
            if (NaomiScene && spoken < 2 && elapsed >= (spoken == 0 ? .4f : 3.65f))
            {
                bool reply = spoken++ == 1;
                dialogue.clip = Resources.Load<AudioClip>(reply ? "Mission03Voice/MAXIMUS/CabinReply" :
                    "Mission03Voice/NAOMI/07afd868669ae779b64b514a7aeab664c89cf4d95b13bb83d53dc8a7ccd8ad70");
                if (dialogue.clip)
                {
                    dialogue.Play();
                    (reply ? maximusLip : naomiLip).NotifyVoiceStarted(dialogue, dialogue.clip);
                }
            }
            if (elapsed >= profile.Duration) { owner.CompleteCinematicKiss(); Finish(); return; }
            float blend = Embrace(elapsed);
            float clipTime = elapsed < 16f ? Mathf.Clamp(elapsed - 5f, 0f, 7f) : Mathf.Clamp(elapsed - 17f, 0f, 7f);
            kiss.SetTime(clipTime);
            // The imported solo gesture bows too far for a paired kiss. Keep its
            // small facial/body motion while the paired shoulder contacts own the embrace.
            femaleMixer.SetInputWeight(0, 1f - blend * .08f); femaleMixer.SetInputWeight(1, blend * .08f);
            graph.Evaluate(Time.deltaTime);
        }

        float Embrace(float t)
        {
            float approach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, 6, t));
            if (owner.CompanionName != "Naomi")
                return approach * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(25, 29, t)));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8.7f, 11.6f, t)) *
                (1f - .35f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(13f, 15f, t)));
        }

        void LateUpdate()
        {
            if (!ready || !owner || !view || PhotoMode.IsActive || Time.timeScale <= 0) return;
            if (NaomiScene && sceneBed && elapsed >= 16f)
            {
                FrameBed();
                return;
            }
            float embrace = Embrace(elapsed);
            female.transform.SetPositionAndRotation(center, facing);
            male.transform.SetPositionAndRotation(center + facing * Vector3.forward * Mathf.Lerp(1.05f, .50f, embrace),
                facing * Quaternion.Euler(0, 180, 0));
            GroundFeet(femaleAnimator, female.transform); GroundFeet(maleAnimator, male.transform);
            // Align the faces horizontally while preserving floor contact and avoiding face penetration.
            Vector3 separation = Vector3.ProjectOnPlane(maleHead.position - femaleHead.position, Vector3.up);
            float desired = Mathf.Lerp(.85f, .23f, embrace);
            if (separation.sqrMagnitude > .001f)
                male.transform.position += separation.normalized * (desired - separation.magnitude);
            maleHeadRest = maleHead.localRotation; femaleHeadRest = femaleHead.localRotation;
            maleHead.rotation = Quaternion.AngleAxis(-8f * embrace, male.transform.forward) * maleHead.rotation;
            femaleHead.rotation = Quaternion.AngleAxis(-8f * embrace, female.transform.forward) * femaleHead.rotation;
            var left = femaleAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var right = femaleAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftArm.Restore(); rightArm.Restore();
            var pelvis = femaleAnimator.GetBoneTransform(HumanBodyBones.Hips);
            if (owner.CompanionName == "Naomi" && pelvis && embrace > .01f)
            {
                Vector3 contact = pelvis.position - female.transform.forward * .095f + Vector3.up * .025f;
                HoldHip(leftArm, contact - male.transform.right * .18f, true, embrace);
                HoldHip(rightArm, contact + male.transform.right * .18f, false, embrace);
            }
            else if (left && right && embrace > .01f)
            {
                leftArm.Reach(Vector3.Lerp(leftArm.End.Bone.position, ShoulderPoint(left, femaleAnimator), embrace),
                    -male.transform.right + Vector3.down, true, ShoulderGrip(maleAnimator,leftArm.End.Bone,true,left,femaleAnimator));
                rightArm.Reach(Vector3.Lerp(rightArm.End.Bone.position, ShoulderPoint(right, femaleAnimator), embrace),
                    male.transform.right + Vector3.down, true, ShoulderGrip(maleAnimator,rightArm.End.Bone,false,right,femaleAnimator));
            }
            femaleLeftArm.Restore(); femaleRightArm.Restore();
            var maleLeft = maleAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var maleRight = maleAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (maleLeft && maleRight && embrace > .01f)
            {
                femaleLeftArm.Reach(Vector3.Lerp(femaleLeftArm.End.Bone.position, ShoulderPoint(maleLeft,maleAnimator), embrace),
                    -female.transform.right + Vector3.down, true, ShoulderGrip(femaleAnimator,femaleLeftArm.End.Bone,true,maleLeft,maleAnimator));
                femaleRightArm.Reach(Vector3.Lerp(femaleRightArm.End.Bone.position, ShoulderPoint(maleRight,maleAnimator), embrace),
                    female.transform.right + Vector3.down, true, ShoulderGrip(femaleAnimator,femaleRightArm.End.Bone,false,maleRight,maleAnimator));
            }
            Vector3 focus = (maleHead.position + femaleHead.position) * .5f - Vector3.up * .25f;
            float yaw = Mathf.Lerp(-8f, 12f, elapsed / profile.Duration);
            Vector3 offset = facing * Quaternion.Euler(0, yaw, 0) * new Vector3(2.1f, .35f, .4f);
            if (owner.CompanionName == "Naomi")
            {
                float close = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7f, 12f, elapsed));
                float reverse = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 5f, elapsed));
                if (elapsed < 8.7f)
                {
                    var speaker = elapsed < 3.65f ? femaleHead : maleHead;
                    focus = speaker.position - Vector3.up * .06f;
                    offset = facing * new Vector3(-1.15f, .04f, elapsed < 3.65f ? .5f : -.5f);
                }
                else
                {
                focus += Vector3.up * (.19f * close);
                offset = facing * Quaternion.Euler(0f, Mathf.Lerp(-12f, 15f, reverse), 0f) *
                    Vector3.Lerp(new Vector3(-2.1f, .3f, .4f), new Vector3(-1.22f, .06f, .12f), close);
                }
            }
            Vector3 camera = ClearCamera(focus, offset);
            view.transform.SetPositionAndRotation(camera, Quaternion.LookRotation(focus - camera));
            view.fieldOfView = 48f;
        }

        void CreateBlanket()
        {
            var suite = CarrierPrivateSuite.Active;
            if (!suite || sceneBed != suite.Mattress) return;
            var duvet = suite.transform.Find("Duvet");
            if (!duvet) return;
            originalDuvet = duvet.GetComponent<Renderer>();
            blanket = new GameObject("Cabin blanket").transform;
            blanket.SetParent(suite.transform, false);
            blanketMesh = new Mesh { name = "Folded cabin blanket" };
            blanket.gameObject.AddComponent<MeshFilter>().sharedMesh = blanketMesh;
            blanket.gameObject.AddComponent<MeshRenderer>().sharedMaterial = originalDuvet.sharedMaterial;
            const int width = 32, depth = 22;
            var vertices = new Vector3[(width+1)*(depth+1)];
            var indices = new int[width*depth*6];
            int n = 0;
            for (int z = 0; z <= depth; z++)
            for (int x = 0; x <= width; x++)
            {
                float u = (float)x / width, v = (float)z / depth;
                float drape = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 7f);
                float height = .37f + .055f * Mathf.Cos(u * 15f) + .022f * Mathf.Sin(u * 51f + v * 3f);
                int i = z * (width + 1) + x;
                vertices[i] = new Vector3((u - .5f) * 2.62f, .02f + height * drape, v * 1.77f);
                if (x == width || z == depth) continue;
                indices[n++] = i; indices[n++] = i + width + 1; indices[n++] = i + 1;
                indices[n++] = i + 1; indices[n++] = i + width + 1; indices[n++] = i + width + 2;
            }
            blanketMesh.vertices = vertices;
            blanketMesh.triangles = indices;
            blanketMesh.RecalculateNormals();
            blanket.gameObject.SetActive(false);
        }

        void FrameBed()
        {
            var bed = sceneBed.transform;
            Vector3 right = bed.right, up = bed.up, length = bed.forward;
            Vector3 surface = sceneBed.bounds.center;
            surface.y = sceneBed.bounds.max.y + .055f;
            float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(17f, 21f, elapsed));
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 25f, elapsed));
            if (blanket)
            {
                originalDuvet.enabled = false;
                blanket.gameObject.SetActive(true);
                blanket.position = surface + length * Mathf.Lerp(.08f, -.32f, pull);
                blanket.localScale = new Vector3(1f, .85f, Mathf.Lerp(.66f, .87f, pull));
            }
            PlaceOnSide(femaleAnimator, female.transform, surface - right * .23f, right, -length);
            PlaceOnSide(maleAnimator, male.transform, surface + right * .23f, -right, -length);
            var neck = femaleAnimator.GetBoneTransform(HumanBodyBones.Neck);
            Vector3 target = Vector3.Lerp(femaleHead.position + right * .235f,
                (neck ? neck.position : femaleHead.position + length * .12f) + right * .19f, turn);
            target += up * (.018f * Mathf.Sin(elapsed * 2f));
            // Move the entire rig to the contact point. Translating just the head
            // stretches the collar and separates the neck from the shoulders.
            var chest = maleAnimator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest) chest.rotation = Quaternion.AngleAxis(8f * turn, up) * chest.rotation;
            male.transform.position += target - maleHead.position;
            maleHead.rotation = Quaternion.AngleAxis(6f * turn, up) * maleHead.rotation;
            var shoulder = maleAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (shoulder)
                femaleLeftArm.Reach(shoulder.position + up * .05f, up + length, true);
            var upperBack = femaleAnimator.GetBoneTransform(HumanBodyBones.Chest);
            if (upperBack)
            {
                // Keep the near arm above the blanket as it rises to the shoulders.
                Vector3 contact = upperBack.position - right * .13f + up * .13f;
                rightArm.Reach(contact, up - length * .35f, true,
                    MountedVehicleCrew.HandOrientation(maleAnimator, rightArm.End.Bone, false, -right, -up));
            }
            Vector3 focus = (femaleHead.position + maleHead.position) * .5f + length * .11f;
            Vector3 camera = ClearCamera(focus, up * Mathf.Lerp(1.7f, 1.2f, pull) +
                length * .14f + right * Mathf.Lerp(-.65f, -.24f, turn));
            view.transform.SetPositionAndRotation(camera, Quaternion.LookRotation(focus - camera, -length));
            view.fieldOfView = Mathf.Lerp(49f, 43f, pull);
        }

        static void PlaceOnSide(Animator animator, Transform actor, Vector3 surface, Vector3 face, Vector3 headDirection)
        {
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (!hips || !head || !left || !right) return;
            Vector3 spine = (left.position + right.position) * .5f - hips.position;
            Vector3 front = Vector3.Cross(right.position - left.position, spine);
            actor.rotation = Quaternion.LookRotation(face, headDirection) *
                Quaternion.Inverse(Quaternion.LookRotation(front, spine)) * actor.rotation;
            actor.position += surface + Vector3.up * .16f - hips.position;
        }

        static readonly float[] CameraAngles = { 0, 180, 45, -45, 135, -135, 90, -90 };
        Vector3 ClearCamera(Vector3 focus, Vector3 preferred)
        {
            float best = 0;
            Vector3 position = focus + preferred;
            foreach (float angle in CameraAngles)
            {
                var offset = Quaternion.Euler(0,angle,0)*preferred;
                float distance = offset.magnitude;
                int count = Physics.SphereCastNonAlloc(focus,.16f,offset.normalized,hits,distance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for (int i=0;i<count;i++)
                    if (!hits[i].collider.GetComponentInParent<CompanionBedSleep>() &&
                        !hits[i].transform.IsChildOf(player.transform) &&
                        !hits[i].transform.IsChildOf(male.transform) && !hits[i].transform.IsChildOf(female.transform))
                        distance=Mathf.Min(distance,Mathf.Max(.65f,hits[i].distance-.15f));
                if(distance>best){best=distance;position=focus+offset.normalized*distance;}
                if(distance>=preferred.magnitude-.01f)break;
            }
            return position;
        }

        void GroundFeet(Animator a, Transform model)
        {
            var l = a.GetBoneTransform(HumanBodyBones.LeftFoot); var r = a.GetBoneTransform(HumanBodyBones.RightFoot);
            if (l && r) model.position += Vector3.up * (center.y + .08f - Mathf.Min(l.position.y, r.position.y));
        }

        static float FeetY(Animator a) => Mathf.Min(a.GetBoneTransform(HumanBodyBones.LeftFoot).position.y,
            a.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
        void HoldHip(CompanionRinseMotion.Limb arm, Vector3 contact, bool left, float blend)
        {
            Vector3 outward = male.transform.right * (left ? -1f : 1f);
            var hand = arm.End.Bone;
            var rotation = MountedVehicleCrew.HandOrientation(maleAnimator, hand, left,
                male.transform.forward - Vector3.up * .4f, -outward);
            arm.Reach(Vector3.Lerp(hand.position, contact, blend), outward + Vector3.down, true, rotation);
        }

        static Vector3 ShoulderPoint(Transform shoulder, Animator partner)
        {
            var outward = Vector3.ProjectOnPlane(shoulder.position-partner.GetBoneTransform(HumanBodyBones.Spine).position,Vector3.up).normalized;
            return shoulder.position + outward*.09f + Vector3.up*.12f;
        }
        static Quaternion? ShoulderGrip(Animator wearer,Transform hand,bool left,Transform shoulder,Animator partner)
        {
            var inward=Vector3.ProjectOnPlane(partner.GetBoneTransform(HumanBodyBones.Spine).position-shoulder.position,Vector3.up).normalized;
            return MountedVehicleCrew.HandOrientation(wearer,hand,left,Vector3.down,inward);
        }

        public void Finish()
        {
            if (active != this) return;
            active = null;
            if (dialogue) dialogue.Stop();
            if (originalDuvet) originalDuvet.enabled = true;
            if (blanketMesh) Destroy(blanketMesh);
            PhotoMode.EndMounted(view);
            if (graph.IsValid()) graph.Destroy();
            if (hidden != null) for (int i = 0; i < hidden.Length; i++) if (hidden[i]) hidden[i].enabled = hiddenStates[i];
            if (agent) agent.enabled = agentEnabled;
            if (follower) follower.enabled = followerEnabled;
            foreach (var state in bystanders)
            {
                if (state.agent) state.agent.enabled = state.agentEnabled;
                if (state.follower) state.follower.enabled = state.followEnabled;
            }
            bystanders.Clear();
            if (weapons) weapons.SetActive(weaponEnabled);
            if (view) { view.transform.SetLocalPositionAndRotation(cameraPosition, cameraRotation); view.fieldOfView = cameraFov; }
            if (player) player.enabled = movementEnabled;
            if (hud != null) for (int i = 0; i < hud.Length; i++) if (hud[i]) hud[i].enabled = hudStates[i];
            if (male) Destroy(male); if (female) Destroy(female);
            Destroy(gameObject);
        }

        void OnDisable() => Finish();
        void OnGUI()
        {
            if (PhotoMode.IsActive) return;
            if (ready && owner && owner.CompanionName == "Naomi")
            {
                if (elapsed >= .4f && elapsed < 8.8f)
                    ReadableGameText.DrawNotice(elapsed < 3.65f ? "NAOMI  ·  " + NaomiLine : "MAXIMUS  ·  " + MaximusLine, .86f);
                float fade = Mathf.Max(sceneBed ? 1f - Mathf.SmoothStep(0f, .6f, Mathf.Abs(elapsed - 16f)) : 0f,
                    Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26.5f, 29.5f, elapsed)));
                if (fade > 0f)
                {
                    int depth = GUI.depth;
                    GUI.depth = -10000;
                    var tint = GUI.color;
                    GUI.color = new Color(0f, 0f, 0f, fade);
                    GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                    GUI.color = tint;
                    GUI.depth = depth;
                }
                return;
            }
            GUI.Box(new Rect((Screen.width - 360) * .5f, Screen.height - 58, 360, 30),
                ready ? (owner ? owner.CompanionName : "Companion") + " · Esc / B to skip" : "Preparing companion cutscene…");
        }
    }
}
