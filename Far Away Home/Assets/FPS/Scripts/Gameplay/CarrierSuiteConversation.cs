using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierSuiteConversation : MonoBehaviour
    {
        internal const string BriefingKey = "FAH.Mission02.VossBriefed";
        internal const string SeenKey = "FAH.Mission02.CarrierSuiteConversation";
        static CarrierSuiteConversation active;
        internal static bool CapturesInput => active;
        static readonly (bool Maxime, string Text, SuiteExpression Expression)[] Lines =
        {
            (false, "Do you like our new room?", SuiteExpression.None),
            (true, "Yes honey, I like the design.", SuiteExpression.Pleased),
            (false, "Babe, when I look at you all my stress goes away", SuiteExpression.None),
            (true, "Me too honey, I love you so much", SuiteExpression.Affectionate),
            (false, "Love you too babe", SuiteExpression.None),
            (false, "Do you trust Dr. Voss? She seems kinda strange.", SuiteExpression.None),
            (true, "I don't trust anybody except you to be honest. I agree, she seems a bit strange. We have to be careful with her.", SuiteExpression.Wary),
            (false, "What about Kai?", SuiteExpression.None),
            (true, "I dunno, i don't trust spies. Like I said, i don't trust anybody except you my love.", SuiteExpression.Skeptical),
            (false, "Me too babe, I only trust you and no one else.", SuiteExpression.None),
        };

        CarrierPrivateSuite suite;
        PlayerCharacterController traveler;
        MainHubFemaleSoldierCompanion guest;
        Transform maximus;
        CompanionAudioLipSync maximusLip, maximeLip;
        AudioSource dialogue;
        Camera view;
        GameObject hud, weaponView;
        bool hudWasActive, weaponWasActive, attempted;
        Vector3 guestPosition, cameraPosition, maximusMark, maximeMark;
        Quaternion guestRotation, cameraRotation;
        float oldFov, oldNear, startedAt, nextLineAt, lineStartedAt;
        int line = -1;

        internal bool PreviewMode { get; set; }
        bool previewFinished;
        internal void RestartPreview() { if (PreviewMode && active != this) { previewFinished = false; attempted = false; } }
        internal bool Pending => !attempted && (PreviewMode ? !previewFinished :
            MarsInvasion.CarrierConversationUnlocked && !FreeRoamSession.Progress.suiteSeen);

        internal void Install(CarrierPrivateSuite room, PlayerCharacterController player)
        {
            suite = room;
            traveler = player;
        }

        internal bool TryStart(MainHubFemaleSoldierCompanion ally)
        {
            if (active == this) return true;
            if (!Pending ||
                !ally || !suite.IsHosting || active || Time.timeScale <= 0f ||
                !traveler.PlayerCamera || !traveler.PlayerCamera.isActiveAndEnabled) return false;

            if (!PreviewMode)
            {
                var input = traveler.GetComponent<PlayerInputHandler>();
                if (!input || !input.CanProcessInput() || input.ActivityCapturesInput || CarrierSuiteAccess.CapturesInput ||
                    DialogueCloseUp.IsActive || PhotoMode.CapturesInput || MarsInvasion.HasStoryCaption) return false;
            }
            var prefab = ResolveMaximusAvatar(traveler);
            if (!prefab)
            {
                attempted = true;
                Debug.LogWarning("The carrier suite conversation could not find Maximus's cinematic avatar.", this);
                if (PreviewMode) FindAnyObjectByType<FreeRoamSession>()?.Notify("Preview unavailable · Maximus’s avatar could not load.");
                return false;
            }

            guest = ally;
            if (suite.Leisure) suite.Leisure.PrepareSuiteArrival(ally);
            guestPosition = ally.transform.position;
            guestRotation = ally.transform.rotation;
            maximusMark = transform.TransformPoint(new Vector3(-11.45f, .03f, .16f));
            maximeMark = transform.TransformPoint(new Vector3(-9.8f, .03f, .16f));
            Vector3 cameraSide = -transform.forward * .52f;
            Vector3 between = (maximeMark - maximusMark).normalized;
            ally.ArriveWithPlayer(maximeMark, Quaternion.LookRotation(-between + cameraSide, transform.up));
            maximus = StageMaximus(prefab, transform, maximusMark,
                Quaternion.LookRotation(between + cameraSide, transform.up), "Maximus · suite dialogue portrait",
                MaximusDialogueIdle.Attach);
            maximusLip = CaptureLipSync(maximus);
            maximeLip = CaptureLipSync(ally.transform);

            view = traveler.PlayerCamera;
            cameraPosition = view.transform.localPosition;
            cameraRotation = view.transform.localRotation;
            oldFov = view.fieldOfView;
            oldNear = view.nearClipPlane;
            view.nearClipPlane = .045f;
            traveler.CharacterVelocity = Vector3.zero;
            hud = GameObject.Find("GameHUD");
            hudWasActive = hud && hud.activeSelf;
            if (hudWasActive) hud.SetActive(false);
            var guns = traveler.GetComponent<PlayerWeaponsManager>();
            weaponView = guns && guns.WeaponCamera ? guns.WeaponCamera.gameObject : null;
            weaponWasActive = weaponView && weaponView.activeSelf;
            if (weaponWasActive) weaponView.SetActive(false);

            if (!dialogue)
            {
                dialogue = gameObject.AddComponent<AudioSource>();
                dialogue.playOnAwake = false;
                dialogue.spatialBlend = 0f;
                dialogue.volume = .88f;
            }
            active = this;
            line = -1;
            startedAt = Time.unscaledTime;
            nextLineAt = startedAt + 1.0f;
            return true;
        }

        internal static GameObject ResolveMaximusAvatar(PlayerCharacterController traveler)
        {
            var activities = traveler.GetComponent<PlayerCompanionActivities>();
            if (activities && activities.Avatar) return activities.Avatar;
            var tandem = InvasionTransportAsset.LoadTandem();
            return tandem ? tandem.MountedPlayerAvatar : null;
        }

        internal static Transform StageMaximus(GameObject prefab, Transform parent, Vector3 position,
            Quaternion rotation, string stageName, System.Action<GameObject> configureActor = null)
        {
            var stage = new GameObject(stageName);
            stage.transform.SetParent(parent, false);
            stage.transform.SetPositionAndRotation(position, rotation);
            stage.SetActive(false);
            var actor = Instantiate(prefab, stage.transform, false);
            actor.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in actor.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour.GetType().Namespace?.StartsWith("UMA", System.StringComparison.Ordinal) != true)
                    behaviour.enabled = false;
            foreach (var collider in actor.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var camera in actor.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var listener in actor.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            foreach (var source in actor.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
            foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.updateWhenOffscreen = true;
                renderer.forceRenderingOff = false;
            }
            foreach (var animator in actor.GetComponentsInChildren<Animator>(true))
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            foreach (var body in actor.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
            configureActor?.Invoke(actor);
            stage.SetActive(true);
            return stage.transform;
        }

        static CompanionAudioLipSync CaptureLipSync(Transform actor)
        {
            var lip = actor.GetComponentInChildren<CompanionAudioLipSync>();
            if (!lip) lip = actor.gameObject.AddComponent<CompanionAudioLipSync>();
            lip.enabled = true;
            if (lip.Jaw) lip.JawLocalAxis = lip.Jaw.InverseTransformDirection(actor.right);
            return lip;
        }

        void Update()
        {
            if (active != this) return;
            if (!view || !traveler || traveler.IsDead || !guest || !suite.IsHosting)
            {
                Finish(false);
                return;
            }
            if (Time.timeScale <= 0f) return;
            float now = Time.unscaledTime;
            if (now > startedAt + 1.2f && (Keyboard.current?.enterKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonSouth.wasPressedThisFrame == true))
            {
                Finish(true);
                return;
            }
            if (now < nextLineAt) return;
            if (++line >= Lines.Length) { Finish(true); return; }

            StopLine();
            var cue = Lines[line];
            var clip = cue.Maxime ? MaximeVoice.Resolve(cue.Text, null) : MaximeVoice.Player(cue.Text);
            if (clip)
            {
                dialogue.clip = clip;
                dialogue.Play();
                var lips = cue.Maxime ? maximeLip : maximusLip;
                if (lips)
                {
                    lips.SetStoryVoice(dialogue);
                    lips.NotifyVoiceStarted(clip);
                }
            }
            lineStartedAt = now;
            nextLineAt = now + (clip ? Mathf.Max(clip.length + .30f, 1.7f) : Mathf.Clamp(cue.Text.Length / 17f, 2.2f, 8f));
            if (cue.Maxime && maximeLip)
                maximeLip.BeginSuiteExpression(cue.Expression, clip ? clip.length : nextLineAt - now);
        }

        static Vector3 FacePoint(Transform subject, Vector3 mark, Vector3 up)
        {
            var animator = subject.GetComponentInChildren<Animator>();
            if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
            {
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head && (head.position - (mark + up * 1.55f)).sqrMagnitude < .65f * .65f)
                    return head.position + up * .03f;
            }
            return mark + up * 1.55f;
        }

        void LateUpdate()
        {
            if (active != this || !view || !guest || !maximus) return;
            Vector3 first = FacePoint(maximus, maximusMark, transform.up);
            Vector3 second = FacePoint(guest.transform, maximeMark, transform.up);
            bool maximeSpeaks = line >= 0 && Lines[line].Maxime;
            // Keep the shared reactions in shot for Maximus and use two close-ups for Maxime.
            bool closeUp = maximeSpeaks && (line == 1 || line == 3);
            float drift = Mathf.Clamp01((Time.unscaledTime - lineStartedAt) / 5f);
            ComposeShot(first, second, closeUp, maximeSpeaks, drift, view.aspect,
                out Vector3 camera, out Quaternion orientation, out float fov);
            view.fieldOfView = fov;
            view.transform.SetPositionAndRotation(camera, orientation);
        }

        void ComposeShot(Vector3 first, Vector3 second, bool closeUp, bool maximeSpeaks, float drift, float aspect,
            out Vector3 camera, out Quaternion orientation, out float fov)
        {
            Vector3 middle = (first + second) * .5f;
            if (closeUp)
            {
                camera = second - transform.right * Mathf.Lerp(.64f, .55f, drift) +
                    -transform.forward * 1.18f + transform.up * .05f;
                orientation = Quaternion.LookRotation(second - transform.up * .09f - camera, transform.up);
                fov = 39f;
                return;
            }

            float lateral = maximeSpeaks ? -.28f : .38f;
            camera = middle - transform.forward * Mathf.Lerp(2.82f, 2.67f, drift) +
                transform.right * lateral + transform.up * .06f;
            Vector3 target = Vector3.Lerp(first, second, maximeSpeaks ? .54f : .46f) - transform.up * .22f;
            orientation = Quaternion.LookRotation(target - camera, transform.up);
            Quaternion inverse = Quaternion.Inverse(orientation);
            float Framing(Vector3 point)
            {
                float depth = Mathf.Max(.2f, point.z);
                return Mathf.Max((Mathf.Abs(point.x) + .25f) / (depth * Mathf.Max(.4f, aspect)),
                    (Mathf.Abs(point.y) + .23f) / depth);
            }
            float tangent = Mathf.Max(.42f, Mathf.Max(Framing(inverse * (first - camera)), Framing(inverse * (second - camera))));
            fov = Mathf.Clamp(2f * Mathf.Atan(tangent) * Mathf.Rad2Deg + 4f, 45f, 74f);
        }

        void StopLine()
        {
            if (maximeLip)
            {
                maximeLip.EndSuiteExpression();
                maximeLip.ClearStoryVoice(dialogue);
            }
            if (maximusLip) maximusLip.ClearStoryVoice(dialogue);
            if (dialogue) dialogue.Stop();
        }

        void Finish(bool completed)
        {
            if (active != this) return;
            active = null;
            StopLine();
            if (view)
            {
                view.transform.SetLocalPositionAndRotation(cameraPosition, cameraRotation);
                view.fieldOfView = oldFov;
                view.nearClipPlane = oldNear;
            }
            if (hud && hudWasActive) hud.SetActive(true);
            if (weaponView && weaponWasActive) weaponView.SetActive(true);
            if (guest) guest.ArriveWithPlayer(guestPosition, guestRotation);
            if (maximus) { maximus.gameObject.SetActive(false); Destroy(maximus.gameObject); }
            if (completed && PreviewMode) previewFinished = true;
            else if (completed)
            {
                FreeRoamSession.Progress.suiteSeen = true;
                FreeRoamSession.PersistCampaign();
            }
            guest = null;
        }

        void OnDisable() => Finish(false);

        void OnGUI()
        {
            if (active != this) return;
            float width = Screen.width, height = Screen.height;
            Color previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, width, height * .105f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, height * .88f, width, height * .12f), Texture2D.whiteTexture);
            GUI.color = previous;
            if (line >= 0 && line < Lines.Length)
            {
                var cue = Lines[line];
                ReadableGameText.DrawSubtitle(cue.Text, cue.Maxime ? "Maxime" : "Maximus", .98f);
            }
            if (Time.unscaledTime > startedAt + 1.2f) ReadableGameText.DrawNotice("Enter / A · Skip", .075f);
        }
    }

    internal sealed class MaximusDialogueIdle : MonoBehaviour
    {
        AnimatorOverrideController dialogueController;

        internal static void Attach(GameObject actor) => actor.AddComponent<MaximusDialogueIdle>();

        void LateUpdate()
        {
            var animator = GetComponentInChildren<Animator>();
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman ||
                !animator.runtimeAnimatorController) return;

            // UMA generates a separate jacket atlas for this actor at runtime.
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            foreach (var material in renderer.sharedMaterials)
                if (material && material.name.Contains("male_jacket_hive") && material.HasProperty("_BumpScale"))
                    material.SetFloat("_BumpScale", .22f);

            enabled = false;
            var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            if (!locomotion || !locomotion.Idle || !locomotion.Idle.isHumanMotion) return;
            var controller = animator.runtimeAnimatorController;
            foreach (var clip in controller.animationClips)
            {
                if (!clip || clip.name != "Chal_Idle") continue;
                dialogueController = new AnimatorOverrideController(controller) { name = "Maximus dialogue idle" };
                dialogueController[clip] = locomotion.Idle;
                animator.runtimeAnimatorController = dialogueController;
                break;
            }
        }

        void OnDestroy()
        {
            if (dialogueController) Destroy(dialogueController);
        }
    }
}
