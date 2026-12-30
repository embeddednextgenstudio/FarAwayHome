using System.Linq;
using System.Collections.Generic;
using FarAwayHome.Gameplay.Social;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierCrewContact : MonoBehaviour
    {
        MeridianRecruitable recruitable;
        CompanionBedSleep follower;
        PlayerCharacterController traveler;
        PlayerInputHandler input;
        Transform interaction;
        string displayName;
        bool merchant, advisor, restoreAttempted;
        bool callingNaomi;
        float callDeadline;
        int nextAdvice;
        AudioSource voice;
        readonly List<PlayerInputHandler.ContextInteraction> options = new();

        string SocialId => SocialWorld.FemaleId(displayName);
        bool Following => follower && follower.isActiveAndEnabled && !follower.IsSeparated;
        bool Married => FreeRoamEconomy.Instance && FreeRoamEconomy.Instance.Data.carrierSpouse == displayName;

        internal static void BoardAll(Transform owner, Transform ship, PlayerCharacterController player)
        {
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            var stores = ship.Find("Engineering Lab");
            var operations = ship.Find("Operations Hub");
            if (cast && stores)
                Board(owner, stores, player, cast, cast.CarrierMara, "Mara Vale", new Vector3(3.15f, .04f, -2.35f), -35f, merchant: true);
            if (cast && operations)
                Board(owner, operations, player, cast, cast.CarrierAsuna, "Asuna", new Vector3(-1.75f, .04f, .82f), 35f, advisor: true);
            if (cast && stores && FreeRoamSession.MissionThreeComplete)
            {
                Board(owner, stores, player, cast, Resources.Load<GameObject>("HelixResidents/Valentine"),
                    "Dr. Voss", new Vector3(-3.15f,.04f,-2.35f),35f,advisor:true);
                var settings=Resources.Load<HomeUmaCompanionSettings>("CompanionDesigner/UMA Options");
                if (settings)
                    Board(owner, stores, player, cast, settings.FemaleModel, "Naomi",
                        new Vector3(3.15f,.04f,1.35f),-90f);
            }
            var quarters = ship.Find("Crew Beds");
            if (cast && quarters)
                Board(owner, quarters, player, cast, cast.CarrierRosey, "Rosey", new Vector3(3.15f, .04f, .92f), 90f);
        }

        internal const string NaomiKey = "FAH.Campaign.GhostsOfTheMoon.NaomiCrew";
        Avatar doctorRig;
        readonly List<Object> uniformAssets=new();
        internal static HomeUmaCompanion ConfigureNaomi(GameObject model, HomeUmaCompanionSettings settings,
            RuntimeAnimatorController locomotion = null)
        {
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (!model.TryGetComponent<HomeUmaCompanion>(out var appearance))
                appearance=model.AddComponent<HomeUmaCompanion>();
            appearance.enabled = true;
            appearance.Configure(settings, locomotion ? locomotion : cast ? cast.CarrierIdle : null, false, hideUntilReady:true);
            appearance.UseNaomiWardrobe();
            if (!model.TryGetComponent<CompanionAudioLipSync>(out var lip))
                lip = model.AddComponent<CompanionAudioLipSync>();
            lip.enabled = true;
            lip.UseNaomiRig();
            appearance.Queue(new HomeCompanionDesign
            {
                Name="Naomi", UmaSkin=3, UmaHair=1, UmaFace=2, HairColor=0,
                Outfit=0, Height=.98f, Build=1.04f, ShapeVersion=1
            },null);
            return appearance;
        }

        void OnDestroy()
        {
            if (doctorRig) Destroy(doctorRig);
            foreach (var asset in uniformAssets) if (asset) Destroy(asset);
        }

        static void Board(Transform owner, Transform station, PlayerCharacterController player, PenalColonyCast cast, GameObject prefab,
            string person, Vector3 position, float yaw, bool merchant = false, bool advisor = false)
        {
            if (!prefab) return;
            var name = "Carrier crew · " + person;
            var previous = owner.Find(name);
            var contact = previous ? previous.GetComponent<CarrierCrewContact>() : null;
            if (!contact && person == "Naomi")
            {
                contact = FindNaomiPost(player);
                if (contact) contact.transform.SetParent(owner, true);
            }
            if (!contact)
            {
                var group = new GameObject(name);
                group.SetActive(false);
                group.transform.SetParent(owner, false);
                contact = group.AddComponent<CarrierCrewContact>();
                contact.Configure(cast, prefab, player, person, merchant, advisor);
            }
            contact.transform.SetPositionAndRotation(station.TransformPoint(position),
                station.rotation * Quaternion.Euler(0f, yaw, 0f));
            contact.gameObject.SetActive(true);
        }

        void Configure(PenalColonyCast cast, GameObject prefab, PlayerCharacterController player, string person, bool sells, bool advises)
        {
            traveler = player;
            displayName = person;
            merchant = sells;
            advisor = advises;
            var source = new GameObject(person);
            source.transform.SetParent(transform, false);
            var model = Instantiate(prefab, source.transform, false);
            if (person == "Dr. Voss")
            {
                model.transform.localPosition=Vector3.zero;
                doctorRig=HelixResidentDialogue.BuildMakeHumanAvatar(model,model.GetComponentsInChildren<Transform>(true));
                if (!model.TryGetComponent<Animator>(out var animatorRig)) animatorRig=model.AddComponent<Animator>();
                animatorRig.avatar=doctorRig;
                if (doctorRig && doctorRig.isValid && doctorRig.isHuman)
                    ResortHumanMotion.FitStandingRig(animatorRig,model.transform);
                VossResearchFacility.FitUniform(source.transform,uniformAssets);
            }
            if (person == "Rosey")
            {
                foreach (var part in model.GetComponentsInChildren<Transform>(true))
                    part.gameObject.layer = gameObject.layer;
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    renderer.updateWhenOffscreen = true;
                    renderer.forceRenderingOff = false;
                    if (renderer.name == "Rosey Body")
                    {
                        var slots = renderer.sharedMaterials;
                        if (slots.Length > 8 && !slots[8]) slots[8] = cast.CarrierRoseyPupils;
                        renderer.sharedMaterials = slots;
                        continue;
                    }
                    if (renderer.name == "Casual Camisole")
                    {
                        renderer.sharedMesh = cast.CarrierRoseyTop;
                        renderer.sharedMaterial = cast.CarrierRoseyTopMaterial;
                    }
                    else if (renderer.name == "Casual Shorts")
                    {
                        renderer.sharedMesh = cast.CarrierRoseyShorts;
                        renderer.sharedMaterial = cast.CarrierRoseyShortsMaterial;
                    }
                    else continue;
                    renderer.enabled = renderer.sharedMesh && renderer.bones.Length == renderer.sharedMesh.bindposeCount;
                }
                RestoreRoseyHair(model, cast);
            }
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (person=="Naomi" && behaviour.GetType().Namespace?.StartsWith("UMA")==true) continue;
                behaviour.enabled=false;
            }
            foreach (var agent in model.GetComponentsInChildren<NavMeshAgent>(true)) agent.enabled = false;
            foreach (var listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            foreach (var camera in model.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var speaker in model.GetComponentsInChildren<AudioSource>(true)) speaker.enabled = false;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true))
            {
                if (animator.avatar && animator.avatar.isHuman && cast.CarrierIdle)
                {
                    animator.runtimeAnimatorController = cast.CarrierIdle;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
                animator.applyRootMotion = false;
                animator.fireEvents = false;
            }

            if (person=="Naomi")
                ConfigureNaomi(model,Resources.Load<HomeUmaCompanionSettings>("CompanionDesigner/UMA Options"));
            recruitable = source.AddComponent<MeridianRecruitable>();
            recruitable.ManagedByCarrier = true;
            recruitable.ResidentId = person;
            recruitable.ReturnedToCarrier = RestorePost;
            interaction = new GameObject("Crew interaction").transform;
            interaction.SetParent(transform, false);
            interaction.localPosition = Vector3.up * 1.3f;
            if (advisor && person=="Asuna")
            {
                voice = interaction.gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = .25f;
                voice.volume = .72f;
            }
            if (!player || !player.TryGetComponent(out input)) return;
            input.RegisterContextInteraction(this, interaction, "Speak with " + person, 3f, 65,
                Available, () => FieldTerminal.Instance?.ShowContextChoices(input, options
                    .Where(option => option.Available()).ToList()), useOnPress: true);

            Add(person + " · " + (person=="Naomi" ? "Weapons engineer" : person=="Dr. Voss" ? "Tech engineer and advisor" : sells ? "Quartermaster" : advises ? "Advisor" : "Girlfriend"), 65, Talk);
            if (sells)
            {
                Add("Browse clothing", 64, () => FieldTerminal.Instance?.OpenCarrierClothingShop());
                Add("Browse weapons", 63, () => FieldTerminal.Instance?.OpenWeaponShop());
            }
            Add("Ask " + person + " to join", 62, () => Join(false), () => !Following);
            Add("Ally commands", 61, () =>
            {
                follower.SelectForCommands();
                FieldTerminal.Instance?.OpenCompanionMenu();
            }, () => Following);
            Add("Spend time with " + person, 61, SpendTime);
            Add("Ask " + person + " to marry you", 60, Propose, () => Following && !Married);
        }

        static void RestoreRoseyHair(GameObject model, PenalColonyCast cast)
        {
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (renderer.name.Trim() == "Rosey Hair" && renderer.sharedMesh && renderer.enabled)
                    return;

            var rig = model.GetComponentInChildren<Animator>(true);
            var head = rig && rig.avatar && rig.avatar.isValid && rig.avatar.isHuman
                ? rig.GetBoneTransform(HumanBodyBones.Head) : null;
            if (!head) head = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(bone => bone.name == "head");
            if (!head || !cast.CarrierRoseyHair || !cast.CarrierRoseyHairMaterial) return;

            var hair = new GameObject("Rosey carrier hair");
            hair.layer = model.layer;
            hair.transform.SetParent(model.transform, false);
            var mesh = cast.CarrierRoseyHair;
            // The first submesh is the scalp cap. The longer strands extend well behind and below it.
            var cap = mesh.GetSubMesh(0).bounds;
            var scale = new Vector3(1.24f, .97f, 1.18f);
            var pivot = model.transform.InverseTransformPoint(head.position);
            var crown = new Vector3(cap.center.x, cap.max.y, cap.center.z);
            // Sophia's face opening points opposite Rosey's forward axis.
            var orientation = Quaternion.Euler(0f, 180f, 0f);
            hair.transform.localRotation = orientation;
            hair.transform.localPosition = pivot + new Vector3(0f, .196f, .018f)
                - orientation * Vector3.Scale(crown, scale);
            hair.transform.localScale = scale;
            // Bind the fitted mesh to Rosey's head, so the idle and companion rigs both carry it.
            hair.transform.SetParent(head, true);
            hair.AddComponent<MeshFilter>().sharedMesh = mesh;
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++) materials[i] = cast.CarrierRoseyHairMaterial;
            hair.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        void Add(string label, int priority, System.Action action, System.Func<bool> condition = null)
        {
            options.Add(new PlayerInputHandler.ContextInteraction
            {
                Owner = this, Anchor = interaction, Label = label, Range = 3f, Priority = priority,
                Available = () => Available() && (condition == null || condition()), Use = action
            });
        }

        static CarrierCrewContact FindNaomiPost(PlayerCharacterController player) =>
            FindObjectsByType<CarrierCrewContact>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(c => c.traveler == player && c.displayName == "Naomi");

        internal static bool CallNaomi(FreeRoamSession session, out string message)
        {
            message = "Naomi is unavailable during the mission.";
            if (!session || !session.Player || !FreeRoamSession.MissionThreeComplete || session.MoonMission)
                return false;
            var player = session.Player;
            var contact = FindNaomiPost(player);
            var ally = CompanionBedSleep.ActiveResidents.FirstOrDefault(a => a && a.CompanionName == "Naomi");
            if (ally && (ally.IsSeparated || ally.VehicleSeated))
            {
                message = "Naomi is unavailable right now.";
                return false;
            }
            if (!ally && !CompanionRecruitmentRules.HasCapacity(out message)) return false;
            if (!FindArrival(player, ally ? ally.transform : contact ? contact.transform : null, out var point))
            {
                message = "Move to a clear spot and call Naomi again.";
                return false;
            }
            if (ally)
            {
                message = "Naomi cannot move right now.";
                if (!ally.TryGetComponent<MainHubFemaleSoldierCompanion>(out var actor)) return false;
                if (ally.IsResting) ally.WakeUp();
                actor.ArriveWithPlayer(point, Quaternion.LookRotation(Vector3.ProjectOnPlane(
                    player.transform.position - point, Vector3.up)));
                if (contact) contact.gameObject.SetActive(true);
                ally.SelectForCommands();
                message = "Naomi is here.";
                return true;
            }
            if (!contact)
            {
                var settings = Resources.Load<HomeUmaCompanionSettings>("CompanionDesigner/UMA Options");
                var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
                message = "Naomi's equipment is unavailable.";
                if (!settings || !settings.FemaleModel || !cast) return false;
                Board(session.transform, session.transform, player, cast, settings.FemaleModel, "Naomi",
                    session.transform.InverseTransformPoint(point), 0);
                contact = FindNaomiPost(player);
            }
            if (!contact || !contact.recruitable.gameObject.activeSelf)
            {
                message = "Naomi is unavailable right now.";
                return false;
            }
            contact.callingNaomi = true;
            contact.callDeadline = Time.unscaledTime + 30f;
            contact.gameObject.SetActive(true);
            message = "Calling Naomi…";
            return true;
        }

        static bool FindArrival(PlayerCharacterController player, Transform ignore, out Vector3 point)
        {
            var origin = player.transform.position;
            var forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            for (int i = 0; i < 8; i++)
            {
                var offset = Quaternion.AngleAxis(45f * i, Vector3.up) * forward * 1.65f;
                if (!Physics.Raycast(origin + offset + Vector3.up, Vector3.down, out var floor, 2.4f,
                    ~0, QueryTriggerInteraction.Ignore) || floor.normal.y < .74f) continue;
                if (Physics.Linecast(origin + Vector3.up, floor.point + Vector3.up, ~0,
                    QueryTriggerInteraction.Ignore)) continue;
                if (Physics.OverlapCapsule(floor.point + Vector3.up * .37f, floor.point + Vector3.up * 1.52f,
                    .32f, ~0, QueryTriggerInteraction.Ignore).Any(c => !ignore || !c.transform.IsChildOf(ignore)))
                    continue;
                point = floor.point + Vector3.up * .03f;
                return true;
            }
            point = default;
            return false;
        }

        bool Available() => !callingNaomi && (!Following || (follower.transform.position - transform.position).sqrMagnitude < 900f);

        void Update()
        {
            if (callingNaomi)
            {
                if (!traveler || traveler.IsDead || Time.unscaledTime >= callDeadline)
                {
                    callingNaomi = false;
                    FindAnyObjectByType<FreeRoamSession>()?.Notify("Naomi couldn't reach you. Try again.");
                    return;
                }
                if (recruitable.GetComponentInChildren<HomeUmaCompanion>() is not { Ready:true } ||
                    !TryPrepareRecruit()) return;
                callingNaomi = false;
                restoreAttempted = true;
                if (FindArrival(traveler, transform, out var point))
                {
                    follower = recruitable.RestoreCarrierRecruit();
                    if (follower && follower.TryGetComponent<MainHubFemaleSoldierCompanion>(out var actor))
                    {
                        actor.ArriveWithPlayer(point, Quaternion.LookRotation(Vector3.ProjectOnPlane(
                            traveler.transform.position - point, Vector3.up)));
                        follower.SelectForCommands();
                        FreeRoamSession.Progress.naomiCrew = true;
                        SaveRecruit();
                        FindAnyObjectByType<FreeRoamSession>()?.Notify("Naomi is here.");
                        return;
                    }
                }
                FindAnyObjectByType<FreeRoamSession>()?.Notify("Naomi couldn't reach you. Try again.");
                return;
            }
            Vector3 position = Following ? follower.transform.position : transform.position;
            interaction.position = position + Vector3.up * 1.3f;
            var economy = FreeRoamEconomy.Instance;
            if (displayName=="Naomi" && !Following && recruitable.gameObject.activeSelf &&
                recruitable.GetComponentInChildren<HomeUmaCompanion>() is { Ready:false }) return;
            if (!restoreAttempted && traveler && economy && (economy.Data.carrierRecruits?.Contains(displayName) ?? false))
            {
                if (TryPrepareRecruit())
                {
                    restoreAttempted = true;
                    Join(true);
                }
            }
            else if (!Following && recruitable.gameObject.activeSelf) TryPrepareRecruit();
        }

        bool TryPrepareRecruit()
        {
            if (recruitable.HomeTemplate && recruitable.CompanionController) return true;
            var template = CompanionBedSleep.ActiveResidents.FirstOrDefault(x => x && x.isActiveAndEnabled &&
                x.GetComponent<MainHubFemaleSoldierCompanion>() && x.GetComponentInChildren<Animator>()?.runtimeAnimatorController);
            if (!template && displayName == "Naomi")
                template = FindObjectsByType<CompanionBedSleep>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .FirstOrDefault(x => x.GetComponentInChildren<Animator>(true)?.runtimeAnimatorController);
            if (!template) return false;
            var controller = template.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            recruitable.HomeTemplate = template;
            recruitable.CompanionController = controller;
            return true;
        }

        void Join(bool restoring)
        {
            if (Following) return;
            if (!TryPrepareRecruit())
            {
                if (!restoring) Say("I'm not ready to leave my post yet.");
                return;
            }
            var world = SocialWorld.Instance;
            if (!restoring)
            {
                if (!world) { Say("Let's get to know each other first."); return; }
                if (!CompanionRecruitmentRules.CanJoin(recruitable, false, out var reason)) { Say(reason); return; }
            }
            follower = restoring ? recruitable.RestoreCarrierRecruit() : recruitable.Recruit();
            if (!follower) return;
            if (FreeRoamEconomy.Instance && !restoring)
            {
                SaveRecruit();
                follower.SelectForCommands();
                Say("I'm with you, Maximus.", "Join");
            }
        }

        void SaveRecruit()
        {
            var economy = FreeRoamEconomy.Instance;
            if (!economy) return;
            var joined = economy.Data.carrierRecruits ??= new();
            if (!joined.Contains(displayName)) joined.Add(displayName);
            economy.Commit();
        }

        void RestorePost()
        {
            follower = null;
            restoreAttempted = true;
            var economy = FreeRoamEconomy.Instance;
            if (economy && (economy.Data.carrierRecruits?.Remove(displayName) ?? false)) economy.Commit();
        }

        void Talk()
        {
            Record(SocialAct.Conversation, "Caught up aboard the carrier.");
            if (displayName=="Naomi")
                Say("I kept the tool roll you pulled out of the freight lift. Give the Hellraizer a second to cool between bursts and it'll outlast anything Kron throws at us.");
            else if (displayName=="Dr. Voss")
                Say("I've isolated a second carrier signal in the ledger. Keep the receiver on while we travel. A few more bearings should give us a fix.");
            else if (advisor)
            {
                int advice = nextAdvice++ % 3;
                string tip = advice switch
                {
                    0 => "Check Progress for the active mission before we leave orbit.",
                    1 => "If we're heading planetside, bring supplies and pick a landing site first.",
                    _ => "For a quick surface insertion, leave the jet over clear terrain and use your jetpack to descend."
                };
                Say(tip, "Advice" + advice);
            }
            else if (merchant) Say(Married
                ? "Good to see you, love. I have clothes and weapons ready if you need them."
                : "I handle supplies aboard. I've got clothes and weapons if you're stocking up.");
            else Say(Married ? "I'm glad we have a moment together, love." : "Hey, Maximus. I'm glad you're back.");
        }

        void SpendTime()
        {
            var world = SocialWorld.Instance;
            if (!world || world.HasBoundary(SocialId)) { Say("I'd like a little space right now."); return; }
            bool shared = Record(SocialAct.TimeTogether, "Spent time together aboard the carrier.");
            if (shared) Record(SocialAct.SharedInterest, "Shared stories about life on the carrier.");
            Say(shared ? "I enjoyed that. Let's do it again." : "We only just caught up. Let's talk again later.");
        }

        bool Record(SocialAct act, string detail)
        {
            var world = SocialWorld.Instance;
            if (!world || world.HasBoundary(SocialId) || !world.Ledger.Record(SocialId, "player", act, detail)) return false;
            world.Save();
            return true;
        }

        void Propose()
        {
            var economy = FreeRoamEconomy.Instance;
            var world = SocialWorld.Instance;
            if (!Following || !economy || !world || Married) return;
            if (!string.IsNullOrEmpty(economy.Data.carrierSpouse))
            {
                Say("You're already married to " + economy.Data.carrierSpouse + ".");
                return;
            }
            if (!world.Ledger.CanInvite(SocialId, "player", out var reason, romance: true)) { Say(reason); return; }
            economy.Data.carrierSpouse = displayName;
            economy.Commit();
            Say("Yes, Maximus. I'd like to marry you.", "Proposal");
        }

        void Say(string line, string recording = null)
        {
            float subtitleDuration = 5f;
            if (voice && recording != null)
            {
                var clip = Resources.Load<AudioClip>("CarrierAsunaVoice/" + recording);
                if (clip)
                {
                    voice.Stop();
                    voice.clip = clip;
                    voice.Play();
                    subtitleDuration = Mathf.Max(subtitleDuration, clip.length + .25f);
                }
            }
            if (SocialWorld.Instance) SocialWorld.Instance.Subtitle(displayName + " · " + line, 5f);
            else FindAnyObjectByType<FreeRoamSession>()?.Notify(displayName + " · " + line);
        }

        void OnGUI()
        {
            if (input && input.OwnsContextInteraction(this))
                ReadableGameText.DrawNotice(input.BindingName(UnifiedControl.Interact, input.UsesGamepad) +
                    " · Speak with " + displayName, .75f);
        }

        internal static bool NearClothingPost(Vector3 position) =>
            FindObjectsByType<CarrierCrewContact>().Any(c => c.merchant && c.traveler &&
                (c.interaction.position - position).sqrMagnitude < 20f);

        internal static void LeaveAll(Transform owner, Vector3 arrival)
        {
            int offset = 0;
            foreach (var contact in owner.GetComponentsInChildren<CarrierCrewContact>(true))
            {
                if (contact.Following && (contact.follower.transform.position - contact.transform.position).sqrMagnitude < 14400f &&
                    contact.follower.TryGetComponent<MainHubFemaleSoldierCompanion>(out var actor))
                    actor.ArriveWithPlayer(arrival + Vector3.right * (2f + offset++ * 1.5f), actor.transform.rotation);
                contact.gameObject.SetActive(false);
            }
        }
    }
}
