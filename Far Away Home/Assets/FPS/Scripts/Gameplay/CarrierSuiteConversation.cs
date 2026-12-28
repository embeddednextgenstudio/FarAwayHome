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
                if (PreviewMode) FindAnyObjectByType<FreeRoamSession>()?.Notify("Preview unavailable Â· Maximusâ€™s avatar could not load.");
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
                Quaternion.LookRotation(between + cameraSide, transform.up), "Maximus Â· suite dialogue portrait",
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
            MaximusLook.Attach(actor);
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
            if (Time.unscaledTime > startedAt + 1.2f) ReadableGameText.DrawNotice("Enter / A Â· Skip", .075f);
        }
    }

    [DefaultExecutionOrder(1100)]
    internal sealed class MaximusDialogueIdle : MonoBehaviour
    {
        AnimatorOverrideController dialogueController;
        Animator rig;
        Transform head, collar, shades;
        Quaternion steadyHead;
        bool dialogue, poseBound;
        readonly System.Collections.Generic.List<Material> finishes = new();
        readonly System.Collections.Generic.List<Mesh> panels = new();

        internal static void Attach(GameObject actor) => Attach(actor, true);

        internal static void Attach(GameObject actor, bool speaking)
        {
            if (!actor.TryGetComponent<MaximusDialogueIdle>(out var look))
                look = actor.AddComponent<MaximusDialogueIdle>();
            look.dialogue = speaking;
            look.enabled = true;
        }

        void LateUpdate()
        {
            if (!rig || !rig.isHuman || !rig.avatar || !rig.avatar.isValid)
                rig = GetComponentInChildren<Animator>();
            if (!rig || !rig.avatar || !rig.avatar.isValid || !rig.isHuman) return;
            var currentHead = rig.GetBoneTransform(HumanBodyBones.Head);
            if (!currentHead) return;
            if (head != currentHead || !shades || !collar)
            {
                ClearLook();
                head = currentHead;
                poseBound = false;
                ApplyUniform();
            }
            if (!dialogue) return;
            if (!poseBound)
            {
                poseBound = true;
                steadyHead = Quaternion.Inverse(rig.transform.rotation) * head.rotation;
                var profile = Resources.Load<CityLocomotionProfile>("CityLocomotion");
                var controller = rig.runtimeAnimatorController;
                if (controller && profile && profile.Idle && profile.Idle.isHumanMotion && !dialogueController)
                {
                    foreach (var clip in controller.animationClips)
                    {
                        if (!clip || clip.name != "Chal_Idle") continue;
                        dialogueController = new AnimatorOverrideController(controller);
                        dialogueController[clip] = profile.Idle;
                        rig.runtimeAnimatorController = dialogueController;
                        break;
                    }
                }
            }
            // Keep the head steady relative to the actor while the jaw and lips animate independently.
            head.rotation = rig.transform.rotation * steadyHead;
        }

        void ApplyUniform()
        {
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var material = slots[i];
                    if (!material) continue;
                    bool hair = material.name.IndexOf("hair", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        material.shader.name.IndexOf("hair", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    bool jacket = material.name.Contains("male_jacket_hive");
                    if (!hair && !jacket) continue;
                    renderer.GetPropertyBlock(properties,i);
                    var color = hair ? new Color(.015f,.017f,.021f) : new Color(.045f,.075f,.125f);
                    if (jacket && !dialogue) color = FreeRoamEconomy.PlayerJacketColor(color);
                    properties.SetColor("_Color",color);
                    properties.SetColor("_BaseColor",color);
                    properties.SetColor("_RootColor",color*.65f);
                    properties.SetColor("_Tip_Color",color*1.25f);
                    properties.SetColor("_SpecularTint",new Color(.035f,.04f,.05f));
                    properties.SetFloat("_Smoothness",hair ? .16f : .27f);
                    properties.SetFloat("_BumpScale",.28f);
                    renderer.SetPropertyBlock(properties,i);
                }
            }
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return;
            var navy = Finish(shader,"Fleet navy",new Color(.035f,.065f,.105f),.16f,.32f);
            var graphite = Finish(shader,"Graphite",new Color(.018f,.022f,.027f),.42f,.38f);
            var gold = Finish(shader,"Brushed brass",new Color(.78f,.51f,.18f),.72f,.42f);
            var lens = Finish(shader,"Smoked polarised glass",new Color(.009f,.016f,.023f),.35f,.74f);
            var signal = Finish(shader,"Command insignia",new Color(.14f,.62f,.72f),.32f,.45f);
            shades = new GameObject("Maximus · tactical sunglasses").transform;
            shades.SetParent(head,false);
            var fit = shades.gameObject.AddComponent<HeadWearMount>();
            fit.Bind(rig,head,false,Vector3.one);
            fit.Fit();
            for (int side=-1;side<=1;side+=2)
            {
                var center = new Vector3(side*.035f,0,.006f);
                Plate(shades,center,new Vector3(.066f,.041f,.007f),graphite,side*12f);
                Plate(shades,center+Vector3.forward*.004f,new Vector3(.059f,.034f,.003f),lens,side*12f);
                Plate(shades,new Vector3(side*.069f,.021f,-.056f),new Vector3(.006f,.009f,.12f),graphite,0);
                // Angle the side arm up so it rests on top of the ear.
                shades.GetChild(shades.childCount-1).localRotation = Quaternion.Euler(10f,0f,0f);
                Plate(shades,new Vector3(side*.065f,.013f,.003f),new Vector3(.007f,.004f,.006f),gold,0);
            }
            Plate(shades,new Vector3(0,.009f,.012f),new Vector3(.018f,.006f,.006f),graphite,0);
            // Sit the sunglasses over the eyes rather than above them.
            foreach (Transform piece in shades) piece.localPosition += new Vector3(0f, -.01f, .006f);
            var chest = rig.GetBoneTransform(HumanBodyBones.UpperChest) ?? rig.GetBoneTransform(HumanBodyBones.Chest);
            if (!chest) chest = rig.GetBoneTransform(HumanBodyBones.Spine);
            if (!chest) return;
            collar = new GameObject("Maximus · fleet command uniform").transform;
            collar.SetParent(chest,false);
            var neck = rig.GetBoneTransform(HumanBodyBones.Neck);
            var anchor = neck ? neck.position : head.position - rig.transform.up*.11f;
            collar.SetPositionAndRotation(anchor,rig.transform.rotation);
            float scale = Mathf.Max(.001f,rig.transform.TransformVector(Vector3.up).magnitude);
            var parentScale = chest.lossyScale;
            collar.localScale = new Vector3(scale/Mathf.Max(.001f,Mathf.Abs(parentScale.x)),
                scale/Mathf.Max(.001f,Mathf.Abs(parentScale.y)),scale/Mathf.Max(.001f,Mathf.Abs(parentScale.z)));
            for (int side=-1;side<=1;side+=2)
            {
                Plate(collar,new Vector3(side*.108f,-.105f,.098f),new Vector3(.157f,.135f,.024f),navy,side*22f);
                Plate(collar,new Vector3(side*.112f,-.048f,.104f),new Vector3(.157f,.009f,.016f),gold,side*22f);
                Plate(collar,new Vector3(side*.09f,-.18f,.118f),new Vector3(.145f,.07f,.018f),graphite,side*16f);
            }
            Plate(collar,new Vector3(0,-.116f,.128f),new Vector3(.052f,.155f,.015f),graphite,0);
            Plate(collar,new Vector3(0,-.088f,.138f),new Vector3(.018f,.045f,.006f),signal,0);
            for (int i=0;i<3;i++)
                Plate(collar,new Vector3(-.104f+i*.023f,-.1f,.122f+i*.007f),new Vector3(.017f,.036f,.006f),gold,-18);
            Plate(collar,new Vector3(.096f,-.095f,.125f),new Vector3(.065f,.023f,.009f),graphite,18);
            Plate(collar,new Vector3(.096f,-.095f,.13f),new Vector3(.049f,.006f,.004f),signal,18);
        }

        Material Finish(Shader shader,string title,Color color,float metal,float smoothness)
        {
            var material = new Material(shader) { name=title, color=color };
            material.SetFloat("_Metallic",metal);
            material.SetFloat("_Smoothness",smoothness);
            finishes.Add(material);
            return material;
        }

        void Plate(Transform parent,Vector3 center,Vector3 size,Material finish,float yaw)
        {
            var piece = new GameObject(finish.name);
            piece.layer = gameObject.layer;
            piece.transform.SetParent(parent,false);
            piece.transform.SetLocalPositionAndRotation(center,Quaternion.Euler(0,yaw,0));
            var mesh = new Mesh { name="Bevelled uniform panel" };
            panels.Add(mesh);
            float x=size.x*.5f, y=size.y*.5f, z=size.z*.5f;
            float corner=Mathf.Min(x,y)*.35f;
            var outline = new[] { new Vector2(-x+corner,-y),new Vector2(x-corner,-y),
                new Vector2(x,-y+corner),new Vector2(x,y-corner),new Vector2(x-corner,y),
                new Vector2(-x+corner,y),new Vector2(-x,y-corner),new Vector2(-x,-y+corner) };
            var points = new Vector3[16];
            var indices = new System.Collections.Generic.List<int>(84);
            for (int i=0;i<8;i++)
            {
                points[i] = new Vector3(outline[i].x,outline[i].y,z);
                points[i+8] = new Vector3(outline[i].x,outline[i].y,-z);
                int next=(i+1)%8;
                indices.AddRange(new[]{i,i+8,next,next,i+8,next+8});
                if (i>=2) indices.AddRange(new[]{0,i-1,i,8,i+8,i+7});
            }
            mesh.vertices=points;
            mesh.triangles=indices.ToArray();
            mesh.RecalculateNormals();
            piece.AddComponent<MeshFilter>().sharedMesh=mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial=finish;
        }

        void ClearLook()
        {
            if (shades) Destroy(shades.gameObject);
            if (collar) Destroy(collar.gameObject);
            foreach (var mesh in panels) if (mesh) Destroy(mesh);
            foreach (var finish in finishes) if (finish) Destroy(finish);
            panels.Clear();
            finishes.Clear();
        }

        void OnDestroy()
        {
            ClearLook();
            if (dialogueController) Destroy(dialogueController);
        }
    }
}
