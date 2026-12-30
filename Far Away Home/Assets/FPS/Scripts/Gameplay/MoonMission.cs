using System;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    // Runtime-authored lunar district, with the campaign player remaining the sole input owner.
    public sealed partial class MoonMission : MonoBehaviour
    {
        public enum Phase { Briefing, Patrol, PatrolFight, Landing, Market, Naomi, Gift, Training, Intel, Guards, Bots, Mech, Launch, Escape, Debrief, Departure, MarsLanding, Surface, MarketReturn, Survey, Uplink, Power, Evacuation, AirDefense }
        [Serializable]
        public sealed class Checkpoint
        {
            public Phase phase;
            public bool encounterCleared;
            public bool spaceportCleared;
            public bool highAlert, giftReceived, ledgerReceived, inviteNaomi;
            public Vector3 marsPosition;
            public Quaternion marsRotation;

            internal bool IsAccepted => phase != Phase.Briefing && Enum.IsDefined(typeof(Phase), phase);
            internal bool HasReturnPose => float.IsFinite(marsPosition.x) && float.IsFinite(marsPosition.y) &&
                float.IsFinite(marsPosition.z) && float.IsFinite(marsRotation.x) && float.IsFinite(marsRotation.y) &&
                float.IsFinite(marsRotation.z) && float.IsFinite(marsRotation.w) &&
                Quaternion.Dot(marsRotation, marsRotation) > .5f;

            internal static Checkpoint Restore(Checkpoint saved, Vector3 position, Quaternion rotation)
            {
                // JsonUtility materializes null nested classes as default instances.
                if (saved == null || !saved.IsAccepted) return null;
                if (!saved.HasReturnPose)
                {
                    saved.marsPosition = position;
                    saved.marsRotation = rotation;
                }
                return saved.HasReturnPose ? saved : null;
            }
        }

        static readonly Vector3 LunarOrigin = new(-1450f, 3740f, -1450f);
        // Keep skinned face vertices below 0.25 mm transform spacing. Mars stays
        // beyond the lunar camera and the 2.5 km source filter. Saves store phases,
        // never the lunar transform. The largest visible Earth limb is under 1.5 km.
        const float LunarViewDistance = 2400f;
        readonly List<MoonHostile> hostiles = new();
        readonly List<Material> materials = new();
        readonly Dictionary<Material, Material> convertedMaterials = new();
        readonly Dictionary<string, Avatar> avatars = new();
        readonly List<(Transform craft, Vector3 center, float radius, float offset)> lunarTraffic = new();
        readonly List<(Transform actor, Vector3 start, Vector3 end, float offset)> marketResidents = new();
        readonly List<Light> marsDirectionalLights = new();
        FreeRoamSession session;
        PlayerCharacterController player;
        PlayerInputHandler input;
        Checkpoint checkpoint;
        Transform district, objective, max, kai;
        Transform naomiRoot, moonProjection;
        float reinforcementAt;
        readonly List<Mesh> terrainMeshes = new();
        HomeUmaCompanion naomiAppearance;
        Material steel, dark, cyan, amber, stone;
        string dialogue, prompt, subtitle;
        GUIStyle panelStyle, labelStyle;
        bool modal;
        int choice;
        float subtitleUntil, allyShotAt, fadeStarted = -10f;
        bool lunarPresentation, savedFog;
        bool savedSpacesuitRequirement;
        CameraClearFlags savedClear;
        Color savedBackground;
        Skybox lunarSky;
        Material previousSky, starField;
        bool addedSky, previousSkyEnabled;
        CursorLockMode previousLock;
        bool previousCursor;
        static MoonMission current;
        internal static bool OnLunarSurface(PlayerCharacterController actor) =>
            current && current.player == actor && current.checkpoint != null && Exterior(current.checkpoint.phase) && !current.InSpaceport;

        internal static bool AirCombat => InFlight && current.checkpoint.phase is Phase.PatrolFight or Phase.Escape or Phase.AirDefense;
        public static bool CinematicActive => current && (current.projectedVoss || current.sceneShot != SceneShot.None || current.returnShot || current.flightIntro || current.flightLanding);
        public static bool InFlight => current && current.flyingMission;
        internal static bool AtDebrief => current && current.checkpoint?.phase == Phase.Debrief;
        internal static bool AwayFromMars => current && current.checkpoint != null && !current.OnMars;
        public static bool CapturesInput => current && (current.modal || current.flyingMission || current.cyclingGate || current.sceneShot != SceneShot.None);
        internal Checkpoint SavedCheckpoint => checkpoint;
        internal Vector3 ReturnPosition => checkpoint.marsPosition;
        internal Quaternion ReturnRotation => checkpoint.marsRotation;
        bool OnMars => checkpoint.phase is Phase.Briefing or Phase.Departure or Phase.Debrief or Phase.MarsLanding;

        internal void Begin(FreeRoamSession owner, Transform entrance, Checkpoint saved, bool incomingCall = false)
        {
            session = owner;
            player = owner.Player;
            savedSpacesuitRequirement = player.RequiresSpacesuit;
            input = player.GetComponent<PlayerInputHandler>();
            current = this;
            var health = player.GetComponent<Health>();
            health.OnDamaged += TraceSurfaceDamage;
            health.RejectDamageSource = IsOffWorldSource;
            saved = Checkpoint.Restore(saved, player.transform.position, player.transform.rotation);
            checkpoint = saved ?? new Checkpoint
            {
                phase = Phase.Briefing,
                marsPosition = player.transform.position,
                marsRotation = player.transform.rotation
            };
            if (saved == null)
            {
                var voss = entrance.parent.Find("Briefing Anchor/Dr. Voss");
                objective = voss ? voss : entrance;
                dialogueActor = voss;
                SetInteraction("Talk to Dr. Voss", OpenBriefing, objective, 5f);
                if (incomingCall && voss) OfferVossCall();
                else OpenBriefing();
            }
            else Enter(checkpoint.phase);
        }

        bool IsOffWorldSource(GameObject source)
        {
            // Mars is still simulated below the lunar district. Keep local hits and falls.
            return this && checkpoint != null && !OnMars && source &&
                (source.transform.position - LunarOrigin).sqrMagnitude > 2500f * 2500f;
        }

        void TraceSurfaceDamage(float damage, GameObject source)
        {
            if (OnLunarSurface(player))
                Debug.LogWarning($"Lunar EVA damage {damage:F1} at {player.transform.position - LunarOrigin}, source {(source ? source.name : "environment")}, velocity {player.CharacterVelocity}");
        }

        internal void OpenBriefing()
        {
            if (checkpoint.phase != Phase.Briefing) return;
            ShowModal("VOSS  The decrypted files link Kron's shipments to a lunar supplier. His position is unknown.\n\nKAI  The supplier is Naomi. She'll know what he bought.\n\nMAXIME  We're going for answers, Maxim.\n\nVOSS  Take three craft. I'll guide you over the com-link. The survivors are safe here.",
                "Investigate the lunar lead", "Return to free roam");
        }

        void OpenDebrief()
        {
            pendingVossCall = 0;
            ShowModal("VOSS  The signatures match. Kron bought guidance systems for an entire fleet. I can trace their calibration signals from orbit.\n\nMAXIMUS  Come aboard, Doctor. I need a tech engineer and someone who will tell me when I am wrong.\n\nVOSS  Then give me a bench in Engineering and a seat at your briefings. I'm in.", "Welcome Dr. Voss aboard");
        }

        void SetInteraction(string title, Action action, Transform anchor, float range = 3.5f, Func<bool> ready = null)
        {
            if (!input || !anchor) return;
            Phase expected = checkpoint.phase;
            input.RegisterContextInteraction(this, anchor, title, range, 90,
                () => this && checkpoint.phase == expected && !player.IsDead && !modal && (!IsCombat(expected) || hostiles.Count == 0) && (ready?.Invoke() ?? true),
                action, requiresFocus: false, useOnPress: true);
        }

        void Enter(Phase phase)
        {
            CloseModal();
            bool recovering = checkpoint.phase == phase;
            if (!recovering) checkpoint.encounterCleared = false;
            checkpoint.phase = phase;
            fadeStarted = Time.unscaledTime;
            ClearDistrict(phase == Phase.Escape && naomiRoot && naomiRoot.parent == transform);
            player.RequiresSpacesuit = Exterior(phase) && !InSpaceport || savedSpacesuitRequirement;
            SetLunarPresentation(!OnMars);
            if (phase == Phase.Briefing) { OpenBriefing(); return; }
            if (phase == Phase.Departure)
            {
                BuildMarsDeparture();
                if (recovering)
                {
                    Vector3 approach = district.position + Vector3.back * 5.6f;
                    if (CityStreet.LocalGround(player.transform, approach, 3f, 6f, out var floor)) approach = floor;
                    session.MoveMoonPlayer(approach + Vector3.up * .12f, Quaternion.identity);
                }
                session.SaveNow();
                return;
            }
            if (phase == Phase.Debrief)
            {
                Vector3 landing = new(-168.5f,-13.2f,60f);
                if (CityStreet.LocalGround(player.transform, landing, 3f, 6f, out var surface)) landing = surface;
                var port = MarsInvasion.MeridianDeck();
                if (port)
                {
                    landing = port.bounds.center + port.transform.rotation * new Vector3(12,0,-8);
                    landing.y = port.bounds.max.y + .12f;
                }
                session.TravelOnMars(landing, port ? port.transform.rotation * Quaternion.Euler(0,-90,0) : Quaternion.identity);
                if (port)
                {
                    district = new GameObject("Meridian • arrived fighter").transform;
                    district.SetParent(transform,false);
                    district.SetPositionAndRotation(port.bounds.center + Vector3.up*port.bounds.extents.y, port.transform.rotation);
                    steel = MakeMaterial("Fighter steel", new Color(.30f,.39f,.48f));
                    ParkJet("Maximus's craft", new Vector3(14,0,0));
                }
                var entrance = PrisonVossOutpost.Build(session.gameObject.scene, player, session);
                objective = entrance ? entrance.parent.Find("Briefing Anchor/Dr. Voss") : null;
                if (!objective) objective = entrance;
                dialogueActor = objective != entrance ? objective : null;
                SetInteraction("Deliver Naomi's ledger to Voss", OpenDebrief, objective, 5f);
                if (!recovering && dialogueActor) pendingVossCall = Time.time + 1.5f;
                if (pendingVossCall<=0) Say("Safe landing on Mars. Deliver the evidence to Voss.");
                session.SaveNow();
                return;
            }

            if (phase is Phase.Patrol or Phase.PatrolFight or Phase.AirDefense or Phase.Escape or Phase.Landing or Phase.MarsLanding)
            {
                BeginFlight(phase);
                session.SaveNow();
                return;
            }

            if (Raid(phase))
            {
                (raidGate,raidPanel)=BuildSurfaceGeometry(true);
                Vector3 start = phase switch
                {
                    Phase.Survey => new Vector3(0,0,109),
                    Phase.Uplink => HabitatSite(0) + Vector3.back*17,
                    Phase.Power => HabitatSite(1) + Vector3.back*17,
                    _ => HabitatSite(2) + Vector3.back*17
                };
                if (checkpoint.encounterCleared && phase != Phase.Evacuation)
                    start = HabitatSite(phase == Phase.Survey ? 0 : phase == Phase.Uplink ? 1 : 2) + Vector3.back * 18;
                Physics.SyncTransforms();
                session.MoveMoonPlayer(LunarOrigin + start + Vector3.up*.2f, Quaternion.LookRotation(RaidPoint(phase)-start));
                BuildParty();
                kai.localPosition = start + Vector3.right*2;
                max.localPosition = start - Vector3.right*2;
                StartRaidLeg(phase);
                return;
            }
            if (phase is Phase.Surface or Phase.Launch)
            {
                BuildLunarSurface(phase == Phase.Launch);
                // Generate the passenger while the player crosses the apron. The
                // same instance moves to the cabin when the formation launches.
                if (phase == Phase.Launch)
                    PlaceNaomi(Vector3.down*250f);
                session.SaveNow();
                return;
            }

            BuildDistrict(phase == Phase.MarketReturn ? Phase.Market : phase);
            Vector3 spawn = LunarOrigin + new Vector3(0, .15f, -21);
            session.MoveMoonPlayer(spawn, Quaternion.identity);
            player.GetComponent<Health>().Restore(player.GetComponent<Health>().MaxHealth);
            BuildParty();
            switch (phase)
            {
                case Phase.MarketReturn:
                    Say("Market secured. Naomi has a copy of the ledger at the far counter. The apron exit is behind you.");
                    Terminal("Return to the landing apron", Phase.Launch);
                    Merchant("Review Naomi's ledger", () => ShowModal(LedgerBriefing, "Close ledger"));
                    break;
                case Phase.Market:
                    if (!checkpoint.encounterCleared)
                    {
                        StartRescue();
                        rescue.localPosition = new Vector3(3.35f,0,-10.25f);
                        rescue.rotation = Quaternion.identity;
                        Spawn("Market sentry", new Vector3(2f,2.4f,3f), true,false,false);
                        SpawnWave(checkpoint.highAlert ? 5 : 2, "Private security", false);
                    }
                    Terminal("Enter Naomi's workshop", Phase.Naomi);
                    if (!checkpoint.encounterCleared) StartScene(SceneShot.Market);
                    break;
                case Phase.Naomi:
                    Say("Find Naomi at her workshop counter.");
                    Merchant("Talk to Naomi", () => ShowModal("NAOMI  Kai. Last time I saw you, you were in trouble.\n\nKAI  Captain Kron. Did he come through here?\n\nNAOMI  He bought a shitload of guns. Paid up front. I thought it was hired protection. I heard about Mars. I didn't know what he planned, but I'm sorry.\n\nMAXIMUS  Help us stop him from doing it again.", "Ask Naomi for help"));
                    break;
                case Phase.Gift:
                    OfferHellraizer();
                    break;
                case Phase.Training:
                    Say("Test Hellraizer on clustered holographic targets. Six pulses, then allow its heat to recover.");
                    SpawnWave(4, "Training drone", false, true);
                    Terminal("Finish training", Phase.Intel, true);
                    break;
                case Phase.Intel:
                    Merchant("Locate the signed ledger", () => ShowModal("NAOMI  This is a copy. The signed ledger is in Kepler. I can open the vault, but Kron has the freight lift surrounded.\n\nMAXIMUS  Stay on my flank. Once we get you out, there's a berth on my ship if you want it.", "Invite Naomi aboard after the rescue"));
                    break;
                case Phase.Guards:
                case Phase.Bots:
                case Phase.Mech:
                    StartRescue();
                    BeginFreightWave(phase);
                    break;
                case Phase.Launch:
                    Say("VOSS  I've received the first transmission. The return route is marked.");
                    Terminal("Board the formation and launch", Phase.Escape);
                    break;
            }
            session.SaveNow();
        }

        readonly Transform[] shutters=new Transform[2];
        MoonHostile breacher;
        bool breachPending;
        float breachTime;
        Light breachLight;

        void BuildFreightGate()
        {
            // A real opening and a short pressure tunnel keep the exit usable after the breach.
            Block("Blast lintel",new Vector3(0,6.6f,27),new Vector3(34,3.2f,.8f),dark);
            Block("Freight sill",new Vector3(0,-.5f,31),new Vector3(7,1,8),steel);
            Block("Lift backstop",new Vector3(0,2.5f,35),new Vector3(7,5,.5f),dark);
            Sign("KEPLER   /   SURVEY",new Vector3(0,2.4f,34.65f));
            Block("Exit light",new Vector3(0,2.88f,34.62f),new Vector3(4,.05f,.06f),cyan);
            Block("Lift ceiling",new Vector3(0,5.25f,31),new Vector3(7,.5f,8),steel);
            for (int i=0;i<2;i++)
            {
                int side=2*i-1;
                Block("Gate abutment",new Vector3(side*10,2.5f,27),new Vector3(14,5,.8f),dark);
                Block("Lift side",new Vector3(side*3.25f,2.5f,31),new Vector3(.5f,5,8),steel);
                Block("Emergency strip",new Vector3(side*2.85f,2.5f,31),new Vector3(.1f,.12f,8),amber);
                var leaf=Block("Blast shutter",new Vector3(side*1.5f,2.5f,26.35f),new Vector3(3,5,.4f),steel);
                shutters[i]=leaf;
                for(int j=0;j<5;j++)
                    Block("Shutter reinforcement",new Vector3(side*1.5f,.5f+j,26.1f),new Vector3(2.94f,.16f,.16f),
                        j==2 ? amber : dark).SetParent(leaf,true);
                Block("Shutter seal",new Vector3(side*.1f,2.5f,26),new Vector3(.12f,5,.12f),amber).SetParent(leaf,true);
            }
            breachLight=new GameObject("Gate alarm").AddComponent<Light>();
            breachLight.transform.SetParent(district,false);
            breachLight.transform.localPosition=new Vector3(0,3,24);
            breachLight.type=LightType.Point;
            breachLight.color=new Color(1,.21f,.035f);
            breachLight.range=14;
            breachLight.intensity=0;
        }

        void UpdateBreach()
        {
            float prior=breachTime;
            breachTime+=Time.deltaTime;
            float t=breachTime;
            bool crash=prior<2 && t>=2;
            if (crash || prior<.45f && t>=.45f || prior<1.28f && t>=1.28f)
            {
                Vector3 blast=LunarOrigin+new Vector3(0,2.35f,25.9f);
                FAHProceduralCombatFX.EmitSparks(blast,Vector3.back,new Color(1,.48f,.1f),crash ? 64 : 18,crash ? 11 : 5);
                var sound=breachLight.GetComponent<AudioSource>();
                if (!sound)
                {
                    sound=breachLight.gameObject.AddComponent<AudioSource>();
                    sound.spatialBlend=.75f; sound.minDistance=18; sound.maxDistance=65;
                }
                sound.pitch=crash ? .88f : .63f;
                sound.PlayOneShot(crash ? Resources.Load<AudioClip>("FAHSoundFX/explosion") :
                    FAHArmoryPresentation.CombatReport(false), crash ? .95f : .7f);
            }
            breachLight.intensity=t<2 ? 18+18*Mathf.Sin(t*14) : 180*Mathf.Exp(-4*(t-2));
            if (crash)
            {
                if (sceneShot != SceneShot.Breach) Say("KAI  Two drones! Watch the flanks!");
                for(int side=-1;side<=1;side+=2)
                    Spawn("Mech escort",new Vector3(side*2.6f,3.4f,23),true,false,false);
            }
            for(int i=0;i<2;i++)
            {
                var door=shutters[i];
                int side=i*2-1;
                float bend=Mathf.SmoothStep(0,1,(t-2)/.48f);
                if (crash) foreach(var c in door.GetComponentsInChildren<Collider>()) c.enabled=false;
                float shake=t<2 ? Mathf.Max(0,1-Mathf.Min(Mathf.Abs(t-.45f),Mathf.Abs(t-1.28f))*4) : 0;
                door.localPosition=new Vector3(side*(1.5f+3.65f*bend),2.5f-.34f*bend,26.35f-2.55f*bend-.22f*shake);
                door.localRotation=Quaternion.Euler(9*bend,side*(49*bend+6*shake),side*13*bend);
            }
            float approach=Mathf.SmoothStep(31,28.6f,t/2);
            breacher.transform.localPosition=Vector3.forward*Mathf.Lerp(approach,18,Mathf.Clamp01((t-2)/2.35f));
            breacher.StepMech(t < 2f ? 1.2f : 4.5f);
            if(t<4.35f)return;
            breachPending=false;
            breachLight.intensity=0;
            breacher.FinishBreach();
            if (sceneShot != SceneShot.Breach) Say("MAXIME  Take the cargo walker. I'll cover Naomi.");
        }

        void BeginFreightWave(Phase phase)
        {
            if (checkpoint.phase != phase) checkpoint.encounterCleared = false;
            checkpoint.phase = phase;
            reinforcementAt = 0f;
            if (phase == Phase.Guards)
            {
                Say("NAOMI  The district is in lockdown. I'm sealing the shop. Get that ledger off the Moon!");
                SpawnWave(checkpoint.highAlert ? 7 : 4, "Kron's hired guard", false);
            }
            else if (phase == Phase.Bots)
            {
                Say("KAI  Bots overhead. Something big is coming through the freight gate.");
                SpawnWave(5, "Security bot", true);
            }
            else
            {
                if (checkpoint.encounterCleared)
                {
                    foreach (var door in shutters) door.gameObject.SetActive(false);
                    breachLight.intensity = 0;
                    Terminal("Rescue Naomi and exit to Kepler", Phase.Survey);
                    return;
                }
                Say("MAXIME  Get clear of the freight doors!");
                Spawn("Security mech",new Vector3(0,0,31),false,false,true);
                breacher=hostiles[hostiles.Count-1];
                breacher.transform.localRotation=Quaternion.Euler(0,180,0);
                breacher.BeginBreach();
                PrepareDuel();
                breachTime=0;
                breachPending=true;
                StartScene(SceneShot.Breach);
                Terminal("Rescue Naomi and exit to Kepler", Phase.Survey);
            }
        }

        internal static bool LunarCombatActive => current && current.checkpoint != null &&
            (current.duel != null || current.hostiles.Exists(enemy => enemy && enemy.Alive));

        static bool IsCombat(Phase phase) => Raid(phase) || phase is Phase.PatrolFight or Phase.Market or Phase.Training or
            Phase.Guards or Phase.Bots or Phase.Mech or Phase.Escape;

        void Terminal(string text, Phase next, bool optional = false)
        {
            objective = new GameObject(text).transform;
            objective.SetParent(district, false);
            bool returning = checkpoint.phase == Phase.MarketReturn;
            objective.localPosition = new Vector3(0, 1.2f, returning ? -25.6f : 22);
            if (returning) objective.localRotation = Quaternion.Euler(0,180,0);
            if (next==Phase.Survey) objective.localPosition=new Vector3(0,1.2f,30);
            if (next is Phase.Naomi or Phase.Launch)
            {
                var door = Resources.Load<GameObject>("WorldAdditions/AirlockVisuals/Door");
                if (door)
                {
                    var model = DisplayModel(door, "Freight access door", new Vector3(0, 0, returning ? -26.4f : 26.4f), 3.6f);
                    if (returning) model.transform.localRotation = objective.localRotation;
                }
            }
            var expected = checkpoint.phase;
            input.RegisterContextInteraction(objective, objective, text, 4f, 90,
                () => this && checkpoint.phase == expected && !player.IsDead && !modal && (optional || hostiles.Count == 0) && (next != Phase.Survey || !naomiDown),
                () => Enter(next), requiresFocus: false, useOnPress: true);
        }

        void OfferHellraizer()
        {
            Say("Naomi has prepared three Hellraizers at no cost.");
            Merchant("Accept Hellraizer", () => ShowModal("NAOMI  Three Hellraizers. One for each of you. No charge. They regenerate their charge, so you won't run out of ammo. Keep an eye on heat.\n\nMAXIME  We'll put them to good use.", "Accept and equip"));
        }

        const string LedgerBriefing = "NAOMI  Kron talks about one government for Earth. Whoever controls water, food, fuel and minerals controls the people. There are rumors of non-human help, but nobody knows who or what they want.\n\nKAI  Earth's governments are gone. There's no united force to stop him.\n\nMAXIME  Mars and the other colonies have their own societies. We won't surrender our freedom.\n\nVOSS  Send the signed sales ledger and suspicious shipment routing record. The alien claim needs verification.";

        Transform PlaceNaomi(Vector3 position)
        {
            var settings = Resources.Load<HomeUmaCompanionSettings>("CompanionDesigner/UMA Options");
            if (!settings || !settings.FemaleModel) return Actor("Naomi", position, "HelixResidents/Valentine", amber);
            if (!naomiRoot)
            {
                naomiRoot = new GameObject("Naomi · weapons engineer").transform;
                naomiRoot.SetParent(transform,false);
                var model = Instantiate(settings.FemaleModel,naomiRoot,false);
                if (Exterior(checkpoint.phase) && !InSpaceport) FAHPlayerSpacesuit.Attach(model, player);
                naomiAppearance = CarrierCrewContact.ConfigureNaomi(model, settings);
            }
            naomiRoot.SetPositionAndRotation(LunarOrigin+position,Quaternion.LookRotation(Vector3.back));
            naomiRoot.gameObject.SetActive(true);
            return naomiRoot;
        }

        // Align the generated rig to the conversation axis once the avatar has finished building.
        void LateUpdate()
        {
            foreach (var member in squad)
            {
                if (!member.grip || !member.actor) continue;
                var hand=member.grip.parent.position;
                var aim=member.target && member.target.Alive ? member.target.AimPoint-hand :
                    member.actor.forward-Vector3.up*.25f;
                if (aim.sqrMagnitude<.001f) continue;
                var orientation=Quaternion.LookRotation(aim);
                member.grip.SetPositionAndRotation(hand-orientation*FAHArmoryPresentation.HandGrip,orientation);
            }
            if (!naomiRoot || !naomiRoot.gameObject.activeInHierarchy || !naomiAppearance.Ready) return;
            if (rescue && armed)
            {
                // In-place rifle clips can still move a generated avatar's root between poses.
                var visual=naomiAppearance.transform;
                visual.localPosition=Vector3.up*visual.localPosition.y;
                if (rescueGrip && !naomiDown)
                {
                    Vector3 grip=rescueGrip.parent.position;
                    var aim=rescueAim && rescueAim.Alive ? rescueAim.AimPoint-grip : rescue.forward-Vector3.up*.3f;
                    var rotation=Quaternion.LookRotation(aim);
                    rescueGrip.SetPositionAndRotation(grip-rotation*FAHArmoryPresentation.HandGrip,rotation);
                }
                return;
            }
            var rig = naomiRoot.GetComponentInChildren<Animator>();
            if (!rig || !rig.isHuman) return;
            var left = rig.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var right = rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (left && right && Vector3.Dot(Vector3.Cross(right.position-left.position,Vector3.up),naomiRoot.forward)<0)
                naomiAppearance.transform.Rotate(0,180,0,Space.World);
        }

        Transform rescue, rescueGrip;
        sealed class SquadMember
        {
            internal Transform actor, grip;
            internal MoonHostile target;
            internal InvasionCombatMotion motion;
            internal AudioSource rifle;
        }
        readonly List<SquadMember> squad = new();
        MoonHostile rescueAim;
        int rescueHealth;
        bool naomiDown, armed;
        InvasionCombatMotion rescueCombat;
        AudioSource rescueRifle;
        enum Tactic { Withdraw, Hold, Peek, Burst, Advance }
        Tactic tactic;
        float nextCoverShot, tacticUntil;
        int rounds, volleys, flank;
        internal Transform RescueTarget(Vector3 from, GameObject shooter)
        {
            if (!rescue || naomiDown || (naomiAppearance && !naomiAppearance.Ready)) return null;
            var delta=rescue.position+Vector3.up*1.35f-from;
            if (delta.sqrMagnitude>(player.transform.position-from).sqrMagnitude) return null;
            // Do not let an occluded ally absorb the whole squad's targeting priority.
            if (HellraizerPulse.FirstHit(from,delta.normalized,delta.magnitude-.05f,shooter,out _)) return null;
            return rescue;
        }

        void StartRescue()
        {
            rescue = PlaceNaomi(new Vector3(2,0,-7));
            // Cover points are in freight hall space, while the workshop actor belongs to the session.
            rescue.SetParent(district,true);
            flank=1;
            tactic=Tactic.Withdraw;
            rounds=volleys=0;
            nextCoverShot=0;
            rescueHealth = 100;
            input.RegisterContextInteraction(rescue,rescue,"Stabilize Naomi",3.5f,100,
                () => this && rescue && naomiDown && !player.IsDead && !modal,
                () => { rescueHealth=100; naomiDown=false; tactic=Tactic.Withdraw; rescue.rotation=Quaternion.identity;
                    Say("NAOMI  I'm back. Watch the lift!"); },requiresFocus:false,useOnPress:true);
            Say("KAI  Naomi is pinned down at the lift! Get to her and cover the exit.");
        }

        internal void HitNaomi(int amount)
        {
            rescueHealth = Mathf.Max(0,rescueHealth-amount);
            if (rescueCombat) rescueCombat.Flinch();
            if (tactic==Tactic.Burst && rounds>0) tactic=Tactic.Withdraw;
            if (rescueHealth>0) return;
            naomiDown=true;
            rescue.rotation=Quaternion.Euler(78,0,0);
            Say("MAXIME  Naomi is down! I'll cover you. Get her back on her feet.");
        }

        bool MoveNaomi(Vector3 goal)
        {
            Vector3 away=Vector3.ProjectOnPlane(rescue.position-player.transform.position,Vector3.up);
            if (away.sqrMagnitude<2.25f && away.sqrMagnitude>.001f)
                goal=rescue.localPosition+away.normalized*1.6f;
            Vector3 delta=goal-rescue.localPosition;
            if (delta.sqrMagnitude<.015f) return true;
            Vector3 step=Vector3.ClampMagnitude(delta,Time.deltaTime*4.1f);
            if (!CityStreet.ClearBody(rescue,rescue.position+step)) return false;
            rescue.localPosition+=step;
            if (rescueCombat)
            {
                var local=rescue.InverseTransformDirection(step);
                rescueCombat.Step(Mathf.Abs(local.x)>Mathf.Abs(local.z) ?
                    (local.x>0 ? InvasionCombatMotion.Pose.Right : InvasionCombatMotion.Pose.Left) :
                    (local.z>0 ? InvasionCombatMotion.Pose.Walk : InvasionCombatMotion.Pose.Back));
            }
            return false;
        }

        void UpdateRescue()
        {
            if (naomiDown || naomiAppearance && !naomiAppearance.Ready) return;
            if (!armed)
            {
                EquipAlly(rescue);
                var rig=rescue.GetComponentInChildren<Animator>();
                if (rig)
                {
                    // The generated conversation idle faces backward relative to the rifle clips.
                    if (naomiAppearance) rig.transform.localRotation=Quaternion.identity;
                    rescueCombat=InvasionCombatMotion.Attach(rescue.gameObject,rig.transform);
                }
                rescueRifle=rescue.gameObject.AddComponent<AudioSource>();
                rescueRifle.spatialBlend=1; rescueRifle.minDistance=5; rescueRifle.maxDistance=40;
                rescueRifle.clip=FAHArmoryPresentation.CombatReport(true);
                armed=true;
            }
            if (sceneShot == SceneShot.Market) return;
            // Each pair shares a clear lateral lane just behind a container's near edge.
            Vector3 covered=flank>0 ? new Vector3(6,0,-10.25f) : new Vector3(-5.65f,0,-13.1f);
            Vector3 corner=flank>0 ? new Vector3(3.35f,0,-10.25f) : new Vector3(-2.95f,0,-13.1f);
            Vector3 muzzle=rescue.position+Vector3.up*1.35f;
            MoonHostile target=null;
            float best=float.MaxValue;
            foreach (var enemy in hostiles)
            {
                if (!enemy || !enemy.Alive || enemy.Shielded) continue;
                var ray=enemy.AimPoint-muzzle;
                float score=enemy.Heavy ? 0 : ray.sqrMagnitude;
                if (score>=best || !HellraizerPulse.FirstHit(muzzle,ray.normalized,ray.magnitude+.3f,rescue.gameObject,out var hit)
                    || hit.collider.GetComponentInParent<MoonHostile>()!=enemy) continue;
                target=enemy; best=score;
            }
            rescueAim=target;
            Vector3 forward=target ? Vector3.ProjectOnPlane(target.AimPoint-muzzle,Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude>.001f)
                rescue.rotation=Quaternion.RotateTowards(rescue.rotation,Quaternion.LookRotation(forward),Time.deltaTime*460);
            if (checkpoint.phase == Phase.Market && hostiles.Count == 0) return;
            if (checkpoint.phase==Phase.Mech && !breachPending && hostiles.Count==0)
            {
                // Step out into the central aisle before advancing to the broken gate.
                if (tactic!=Tactic.Advance && !MoveNaomi(corner)) return;
                tactic=Tactic.Advance;
                MoveNaomi(new Vector3(1.9f,0,23));
                return;
            }
            if (breachPending && breachTime<2.1f) tactic=Tactic.Withdraw;
            switch (tactic)
            {
                case Tactic.Withdraw:
                    if (!MoveNaomi(covered)) return;
                    tactic=Tactic.Hold;
                    tacticUntil=Time.time+.75f;
                    if (rescueCombat && volleys%2==1) rescueCombat.Reload();
                    return;
                case Tactic.Hold:
                    if (Time.time<tacticUntil || hostiles.Count==0) return;
                    if (volleys==2) { flank=-flank; volleys=0; }
                    tactic=Tactic.Peek;
                    return;
                case Tactic.Peek:
                    if (!MoveNaomi(corner)) return;
                    tactic=Tactic.Burst;
                    tacticUntil=Time.time+1.6f;
                    rounds=0;
                    return;
                case Tactic.Burst:
                    if (Time.time>=tacticUntil || rounds>=3)
                    {
                        volleys++;
                        tactic=Tactic.Withdraw;
                        return;
                    }
                    if (!target)
                    {
                        MoveNaomi(new Vector3(flank*.85f,0,corner.z));
                        return;
                    }
                    if (Time.time<nextCoverShot || Vector3.Dot(rescue.forward,forward.normalized)<.94f) return;
                    nextCoverShot=Time.time+.28f;
                    rounds++;
                    if (rescueCombat) rescueCombat.Fire();
                    rescueRifle.PlayOneShot(rescueRifle.clip,.38f);
                    var origin=rescueGrip ? rescueGrip.TransformPoint(new Vector3(0,-.015f,.53f)) : muzzle;
                    HellraizerPulse.DrawArc(origin,target.AimPoint);
                    FAHProceduralCombatFX.EmitSparks(origin,forward.normalized,Color.cyan,5,3f,shortFlash:true);
                    target.Hit(target.Heavy ? 15 : 10,player.gameObject);
                    return;
            }
        }

        void Merchant(string title, Action use)
        {
            var counter = checkpoint.phase == Phase.Gift && objective ? objective : Block("Naomi's workbench", new Vector3(0, .55f, 19), new Vector3(5, 1.1f, 1.5f), dark);
            dialogueActor = PlaceNaomi(new Vector3(0,0,20.5f));
            objective = counter;
            SetInteraction(title, use, counter.transform, 4.5f, () => !naomiAppearance || naomiAppearance.Ready);
        }

        void BuildMarsDeparture()
        {
            district = new GameObject("Mission 03 · Voss launch apron").transform;
            district.SetParent(transform, false);
            Vector3 pad = new(-168.5f,-13.2f,60f);
            if (CityStreet.LocalGround(player.transform, pad, 3f, 6f, out var surface)) pad = surface;
            district.position = pad;
            steel = MakeMaterial("Mars craft stand", new Color(.26f,.31f,.36f));
            cyan = MakeMaterial("Launch beacon", new Color(.10f,.72f,.83f), true);
            for (int i = 0; i < 3; i++)
            {
                var point = new Vector3(-9 + i * 9, 0, 0);
                if (CityStreet.LocalGround(player.transform, pad + point, 3f, 6f, out var ground))
                    point.y = ground.y - pad.y;
                ParkJet(new[] { "Maxime's craft", "Maximus's craft", "Kai's craft" }[i], point);
            }
            objective = new GameObject("Board Maximus’s fighter at the lunar beacon").transform;
            objective.SetParent(district, false);
            objective.localPosition = new Vector3(0, .85f, 0);
            moonProjection = Block("Lunar route projection", new Vector3(0, 5, -4), Vector3.one * 2.4f,
                MakeMaterial("Projected regolith", new Color(.15f,.44f,.56f), true), PrimitiveType.Sphere);
            moonProjection.GetComponent<Collider>().enabled = false;
            var map = Resources.Load<Texture2D>("LunarAlbedo");
            if (map)
            {
                var projection = moonProjection.GetComponent<Renderer>().sharedMaterial;
                projection.SetTexture("_BaseMap", map);
                projection.SetTexture("_EmissionMap", map);
            }
            for (int i = 0; i < 9; i++)
            {
                var orbit = new GameObject("Lunar survey contour").AddComponent<LineRenderer>();
                orbit.transform.SetParent(moonProjection, false);
                orbit.transform.localRotation = Quaternion.Euler(i == 0 ? 70 : 0, i * 22.5f, 0);
                orbit.loop = true;
                orbit.useWorldSpace = false;
                orbit.sharedMaterial = cyan;
                orbit.startWidth = orbit.endWidth = i == 0 ? .045f : .012f;
                orbit.positionCount = 48;
                for (int j = 0; j < 48; j++)
                {
                    float angle = j * Mathf.PI / 24;
                    orbit.SetPosition(j, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * (i == 0 ? .74f : .505f));
                }
            }
            // Reachable beside either wing, the nose and the tail, but not from a wingmate's cockpit.
            SetInteraction("Board the fighter and launch", () => Enter(Phase.Patrol), objective, 6.8f,
                () => Mathf.Abs(player.transform.position.x-objective.position.x) < 5.2f);
            Say("VOSS  Departure approved. Board the designated craft on the launch apron.");
        }

        void BuildDistrict(Phase phase)
        {
            district = new GameObject("Mission 03 · Lunar district · " + phase).transform;
            district.SetParent(transform, false);
            district.position = LunarOrigin;
            steel = MakeMaterial("Pressure hull", new Color(.26f,.31f,.36f));
            dark = MakeMaterial("Graphite structure", new Color(.10f,.13f,.16f));
            cyan = MakeMaterial("Pressurized route", new Color(.10f,.72f,.83f), true);
            amber = MakeMaterial("Warning amber", new Color(.95f,.48f,.10f), true);
            stone = MakeMaterial("Regolith", new Color(.28f,.29f,.30f));
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (cast)
            {
                ApplySurface(steel,cast.SteelAlbedo,cast.SteelNormal,5f);
                ApplySurface(dark,cast.SteelAlbedo,cast.SteelNormal,3f);
                ApplySurface(stone,cast.ConcreteAlbedo,cast.ConcreteNormal,7f,false);
            }
            var floor = MakeMaterial("Scuffed deck",new Color(.38f,.37f,.35f));
            if(cast) ApplySurface(floor,cast.ConcreteAlbedo,cast.ConcreteNormal,1f,false);
            floor.SetTextureScale("_BaseMap",new Vector2(8,13));
            floor.SetTextureScale("_BumpMap",new Vector2(8,13));
            floor.SetFloat("_Metallic",.17f);
            floor.SetFloat("_Smoothness",.27f);
            Block("Pressure floor", new Vector3(0,-.5f,0), new Vector3(34,1,55), floor);
            FitConcourse(phase,cast);
            Block("Roof", new Vector3(0,8.5f,0), new Vector3(34,.6f,55), dark);
            Block("Port lower hull", new Vector3(-17,1.2f,0), new Vector3(.8f,2.5f,55), dark);
            Block("Port upper hull", new Vector3(-17,6.9f,0), new Vector3(.8f,3.8f,55), dark);
            var glass = Block("Pressure-safe viewport", new Vector3(-17,3.7f,0), new Vector3(.35f,2.8f,55), cyan);
            glass.GetComponent<Renderer>().enabled = false;
            for (int z = -25; z <= 25; z += 5)
                Block("Viewport mullion", new Vector3(-17,3.7f,z), new Vector3(.9f,2.8f,.3f), steel);
            Block("External lunar surface", new Vector3(-55,-7,-5), new Vector3(78,12,100), stone);
            for (int i = 0; i < 9; i++)
                Block("Crater ridge", new Vector3(-42-i*4,-5f,-40+i*10), new Vector3(11 + i%3*3,11,15), stone, PrimitiveType.Sphere);
            MakeEarth(new Vector3(-105,16,5), 28f);
            AddLunarTraffic(new Vector3(-70,12,0),35,3);
            Block("Starboard pressure wall", new Vector3(17,4,0), new Vector3(.8f,9,55), dark);
            Block("Aft pressure wall", new Vector3(0,4,-27), new Vector3(34,9,.8f), dark);
            if (phase is Phase.Guards or Phase.Bots or Phase.Mech) BuildFreightGate();
            else Block("Forward pressure wall", new Vector3(0,4,27), new Vector3(34,9,.8f), dark);
            var key = new GameObject("Habitat bounced daylight").AddComponent<Light>();
            key.transform.SetParent(district,false);
            key.type=LightType.Directional;
            key.transform.rotation=Quaternion.Euler(38,28,0);
            key.color=new Color(.91f,.94f,1);
            key.intensity=.62f;
            key.shadows=LightShadows.Soft;
            key.shadowStrength=.64f;
            SurfaceLight(new Vector3(0,3.8f,17.4f),new Color(1,.74f,.52f),12,16);
            for (int z = -22; z <= 22; z += 11)
            {
                Block("Overhead service beam", new Vector3(0,7.8f,z), new Vector3(33,.6f,.55f), steel);
                var light = new GameObject("Ceiling luminaire").AddComponent<Light>();
                light.transform.SetParent(district, false);
                light.transform.localPosition = new Vector3(0,7.1f,z);
                light.type = LightType.Point;
                light.color = z==0 || z==22 ? new Color(1,.74f,.51f) : new Color(.65f,.82f,1f);
                light.range = 14; light.intensity = 21;
                for (int side=-1;side<=1;side+=2)
                {
                    if (Mathf.Abs(z)==22) OrbitalAirlock.FitVisual(district,"Wall12",new Vector3(side*10,3.8f,z<0 ? -26.4f : 26.4f),
                        new Vector3(11,7.5f,.32f),Quaternion.Euler(0,z<0 ? 180 : 0,0));
                }
                if (phase is Phase.Market or Phase.Guards or Phase.Bots or Phase.Mech)
                {
                    Block("Cargo and cover", new Vector3(-6,1,z), new Vector3(4,2,2.4f), steel);
                    Block("Freight container", new Vector3(7,1.3f,z+3), new Vector3(5,2.6f,2), dark);
                }
            }
            if (phase == Phase.Market)
            {
                for (int z = -17; z <= 17; z += 11)
                {
                    Block("Market stall counter", new Vector3(-12,.6f,z), new Vector3(4,1.2f,2.1f), steel);
                    Block("Market stall canopy", new Vector3(-12,3.5f,z), new Vector3(5,.25f,3), dark);
                    Block("Shop fascia",new Vector3(-9.48f,3.45f,z),new Vector3(.06f,.09f,3),amber);
                    for(int i=-1;i<=1;i+=2)
                        Block("Counter post",new Vector3(-13,2.25f,z+i),new Vector3(.12f,2.5f,.12f),steel);
                    SurfaceLight(new Vector3(-11,3.1f,z),new Color(1,.65f,.4f),9,9);
                    Block("Service kiosk", new Vector3(13,.8f,z), new Vector3(2.4f,1.6f,2), dark);
                }
                Sign("INDUSTRIAL MARKET  /  FREIGHT LIFTS", new Vector3(0,4.7f,25.8f));
            }
            if (phase is Phase.Naomi or Phase.Gift or Phase.Intel)
            {
                for (int z = -14; z < 17; z += 9)
                {
                    Block("Copper fabrication table", new Vector3(-10,.65f,z), new Vector3(4,1.3f,2), steel);
                    Block("Bench power cell", new Vector3(-10,1.65f,z), new Vector3(1,.7f,1), amber);
                    Block("Tool cabinet", new Vector3(12,1.45f,z), new Vector3(2.4f,2.9f,1.7f), steel);
                }
                for (int i = 0; i < 3; i++)
                {
                    var rack = Block("Hellraizer display " + (i+1), new Vector3(-2+i*2,1.4f,24), new Vector3(1.7f,.28f,.8f), dark);
                    Block("Wall mount",new Vector3(-2+i*2,1.4f,25.47f),new Vector3(.42f,.22f,2.38f),steel);
                    Block("Cradle light",new Vector3(-2+i*2,1.46f,23.58f),new Vector3(1.48f,.032f,.05f),cyan);
                    var grip = new GameObject("Display weapon").transform;
                    grip.SetParent(district, false);
                    grip.localPosition = rack.localPosition + Vector3.up*.28f;
                    grip.localRotation = Quaternion.Euler(0,90,0);
                    FAHArmoryPresentation.Build(grip, "Hellraizer");
                }
            }
            if (phase is Phase.Guards or Phase.Bots or Phase.Mech)
            {
                Block("Freight lift gantry", new Vector3(0,6.9f,18), new Vector3(18,1,6), steel);
                Block("Lift pillar left", new Vector3(-9,3.4f,18), new Vector3(1.1f,6.8f,1.1f), steel);
                Block("Lift pillar right", new Vector3(9,3.4f,18), new Vector3(1.1f,6.8f,1.1f), steel);
                Sign("FREIGHT LOCKDOWN", new Vector3(0,5.8f,15));
            }
            if (phase is Phase.Intel)
            {
                Sign("EARTH  •  MARS  •  COLONIES", new Vector3(0,4.4f,25.6f));
                Sign("WATER    FUEL    FOOD    MINERALS", new Vector3(0,3.8f,25.6f));
            }
            if (phase == Phase.Launch) Sign("FREIGHT PAD   |   PRESSURE LOCK", new Vector3(0,4.2f,25.6f));
            if (phase==Phase.Training)
            {
                Sign("07   /   LIVE FIRE RANGE",new Vector3(0,4.7f,26));
                for (int i=-1;i<=1;i+=2)
                {
                    Block("Ballistic baffle",new Vector3(i*7,2.2f,14),new Vector3(4.6f,4.4f,.35f),steel);
                    Block("Lane indicator",new Vector3(i*7,4.35f,13.8f),new Vector3(4.6f,.08f,.05f),amber);
                    Sign("0"+(i+2),new Vector3(i*7,3.4f,13.7f));
                }
            }
            DressDistrict(phase);
            if (phase is Phase.Patrol or Phase.PatrolFight or Phase.Landing or Phase.Launch or Phase.Escape)
            {
                var fighter = PlayerJet.LoadPrefab();
                if (fighter)
                    for (int i = 0; i < 3; i++)
                    {
                        var craft = DisplayModel(fighter, "Mars craft " + (i + 1), new Vector3(-11 + i * 11,0,-12), 5f);
                        craft.transform.localRotation = Quaternion.identity;
                    }
            }
            Physics.SyncTransforms();
        }

        // Static trim shares meshes by material. Collision stays on the structural hull.
        sealed class Fittings
        {
            readonly MoonMission owner;
            readonly Vector3 origin;
            readonly Dictionary<Material,List<CombineInstance>> groups = new();
            readonly Mesh box, pipe;
            public Fittings(MoonMission mission, Vector3 at)
            {
                owner=mission;
                origin=at;
                box=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                pipe=Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            }
            public void Panel(Material m, Vector3 p, Vector3 size, float roll=0) =>
                Add(m,box,p,Quaternion.Euler(0,0,roll),size);
            public void Tube(Material m, Vector3 a, Vector3 b, float diameter)
            {
                Vector3 d=b-a;
                Add(m,pipe,(a+b)*.5f,Quaternion.FromToRotation(Vector3.up,d),
                    new Vector3(diameter,d.magnitude*.5f,diameter));
            }
            void Add(Material m,Mesh shape,Vector3 p,Quaternion q,Vector3 size)
            {
                if (!shape || !m) return;
                if(!groups.TryGetValue(m,out var list))groups.Add(m,list=new List<CombineInstance>());
                list.Add(new CombineInstance {mesh=shape,transform=Matrix4x4.TRS(p,q,size)});
            }
            public void Finish(string title)
            {
                foreach(var group in groups)
                {
                    var mesh=new Mesh{name=title+" / "+group.Key.name};
                    mesh.CombineMeshes(group.Value.ToArray());
                    mesh.UploadMeshData(true);
                    owner.terrainMeshes.Add(mesh);
                    var go=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                    go.transform.SetParent(owner.district,false);
                    go.transform.localPosition=origin;
                    go.GetComponent<MeshFilter>().sharedMesh=mesh;
                    go.GetComponent<MeshRenderer>().sharedMaterial=group.Key;
                }
            }
        }

        void FitConcourse(Phase phase, PenalColonyCast cast)
        {
            bool shop=phase is Phase.Naomi or Phase.Gift or Phase.Intel;
            bool bazaar=phase is Phase.Market or Phase.MarketReturn;
            var trim=MakeMaterial("Brushed aluminium",new Color(.57f,.57f,.53f));
            var enamel=MakeMaterial("Enamel",shop?new Color(.19f,.44f,.42f):
                bazaar?new Color(.6f,.22f,.095f):new Color(.64f,.43f,.12f));
            if(cast){
                ApplySurface(trim,cast.SteelAlbedo,cast.SteelNormal,1);
                ApplySurface(enamel,cast.SteelAlbedo,cast.SteelNormal,1);
            }
            var lamps=MakeMaterial("Porcelain diffusers",new Color(1,.8f,.55f),true);
            var f=new Fittings(this,Vector3.zero);
            for(int side=-1;side<=1;side+=2)
            {
                for(int n=0;n<3;n++)
                {
                    float x=side*(11.2f+n*.65f);
                    f.Tube(n==1?enamel:steel,new Vector3(x,7,-26),new Vector3(x,7,26),n==1?.46f:.29f);
                    for(int z=-24;z<=24;z+=6)
                        f.Tube(trim,new Vector3(x,7,z-.08f),new Vector3(x,7,z+.08f),n==1?.55f:.38f);
                }
                for(int z=-22;z<=22;z+=11)
                {
                    f.Panel(steel,new Vector3(side*14.75f,6.42f,z),new Vector3(4.4f,.42f,.66f),side*35);
                    f.Panel(enamel,new Vector3(side*16.36f,3.8f,z),new Vector3(.38f,5.5f,.64f));
                    f.Panel(trim,new Vector3(side*16.25f,.54f,z),new Vector3(.64f,1.08f,1));
                    f.Panel(dark,new Vector3(side*5.5f,7.36f,z),new Vector3(7,.25f,.77f));
                    f.Panel(lamps,new Vector3(side*5.5f,7.21f,z),new Vector3(6.7f,.06f,.32f));
                    for(int i=-1;i<=1;i++)
                        f.Panel(enamel,new Vector3(side*(2.2f+i*.21f),.009f,z),new Vector3(.13f,.016f,.8f));
                }
                for(int z=-24;z<=24;z+=3)
                {
                    f.Panel(dark,new Vector3(side*8.3f,.004f,z),new Vector3(16.45f,.008f,.034f));
                    f.Panel(trim,new Vector3(side*3.23f,.008f,z+1.5f),new Vector3(.09f,.016f,2.88f));
                    f.Panel(enamel,new Vector3(side*3.42f,.01f,z+1.5f),new Vector3(.15f,.02f,2.6f));
                    f.Panel(dark,new Vector3(side*9.5f,8.13f,z),new Vector3(12,.1f,.12f));
                }
            }
            if(phase==Phase.Market)
            {
                string[] names={"SALT   /   PROVISIONS","APOGEE   /   OPTICS","RIFT   /   PARTS","POLAR   /   OXYGEN"};
                for(int j=0;j<4;j++)
                {
                    int z=-17+11*j;
                    var stripe=j%2==0?enamel:trim;
                    f.Panel(stripe,new Vector3(-9.94f,.65f,z),new Vector3(.15f,.86f,2.04f));
                    f.Panel(dark,new Vector3(-9.53f,3.13f,z),new Vector3(.13f,.51f,3));
                    var sign=Sign(names[j],new Vector3(-9.44f,3.14f,z));
                    sign.localRotation=Quaternion.Euler(0,-90,0);
                    sign.localScale=Vector3.one*.32f;
                    for(int n=0;n<4;n++)
                    {
                        float x=-10.64f-n*.58f;
                        f.Panel(stripe,new Vector3(x,1.25f,z),new Vector3(.49f,.1f,1.88f));
                        for(int i=0;i<5;i++)
                        {
                            float h=.18f+.07f*((j*3+i+n)%4)+.09f*j;
                            Vector3 p=new Vector3(x,1.3f,z-.72f+i*.36f);
                            f.Tube((n+i)%2==0?dark:trim,p,p+Vector3.up*h,.26f);
                            f.Tube(i==2?cyan:stripe,p+Vector3.up*h,p+Vector3.up*(h+.034f),.28f);
                        }
                    }
                    f.Panel(lamps,new Vector3(-11,3.32f,z),new Vector3(.32f,.08f,2.4f));
                }
            }
            if (phase is Phase.Guards or Phase.Bots or Phase.Mech or Phase.Market)
            {
                for(int z=-22;z<=22;z+=11)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        float x=side<0 ? -6f : 7f;
                        float length=side<0 ? 2.4f : 2f;
                        float height=side<0 ? 2f : 2.6f;
                        float width=side<0 ? 4f : 5f;
                        float center=side<0 ? z : z+3;
                        var crate=new Vector3(x,height*.5f,center);
                        for(int end=-1;end<=1;end+=2)
                        {
                            float face=center+end*(length*.5f+.045f);
                            f.Panel(steel,new Vector3(x,height*.5f,face),new Vector3(width-.26f,height-.24f,.1f));
                            for(int rib=-3;rib<=3;rib++)
                                f.Panel(dark,new Vector3(x+rib*width*.13f,height*.5f,face+end*.07f),
                                    new Vector3(.075f,height-.35f,.08f));
                            f.Panel(enamel,new Vector3(x,height-.35f,face+end*.125f),new Vector3(width-.35f,.18f,.035f));
                            f.Panel(amber,new Vector3(x+side*width*.36f,.25f,face+end*.125f),new Vector3(.24f,.09f,.04f));
                        }
                        for(int edge=-1;edge<=1;edge+=2)
                        {
                            f.Panel(trim,crate+Vector3.right*edge*(width*.5f+.035f),new Vector3(.1f,height,.16f));
                            f.Panel(dark,crate+Vector3.up*edge*(height*.5f+.025f),new Vector3(width+.1f,.08f,length+.12f));
                            f.Panel(enamel,crate+Vector3.right*edge*(width*.5f+.062f)+Vector3.up*(height*.5f-.35f),
                                new Vector3(.07f,.18f,length+.12f));
                        }
                    }
                }
            }
            if (shop)
            {
                for (int z=-14;z<17;z+=9)
                {
                    for(int i=0;i<5;i++)
                    {
                        var pos=new Vector3(-11.5f+i*.71f,1.31f,z-.55f);
                        f.Tube(dark,pos,pos+Vector3.up*(.28f+i*.08f),.31f);
                        f.Tube(trim,pos+Vector3.up*.21f,pos+Vector3.up*.25f,.34f);
                        f.Tube(cyan,pos+Vector3.up*.25f,pos+Vector3.up*.28f,.29f);
                    }
                    for(int j=0;j<5;j++)
                    {
                        f.Panel(dark,new Vector3(10.77f,.39f+j*.52f,z),new Vector3(.12f,.44f,1.58f));
                        f.Panel(trim,new Vector3(10.68f,.39f+j*.52f,z),new Vector3(.09f,.08f,.58f));
                    }
                }
                f.Panel(steel,new Vector3(0,1.1f,19),new Vector3(5.1f,.09f,1.6f));
                f.Panel(enamel,new Vector3(0,.71f,18.22f),new Vector3(4.85f,.48f,.05f));
                f.Panel(cyan,new Vector3(0,.94f,18.18f),new Vector3(4.65f,.025f,.03f));
                for(int i=-2;i<=2;i++)
                    f.Panel(dark,new Vector3(i*.94f,.7f,18.16f),new Vector3(.07f,.48f,.08f));
                SurfaceLight(new Vector3(0,2.9f,18),new Color(.83f,.92f,1),5f,5f);
            }
            f.Finish("Colony service spine");
        }

        void FitStation(Vector3 site,int index)
        {
            var f=new Fittings(this,site);
            var paint=MakeMaterial("Station livery",index==0?new Color(.62f,.34f,.13f):
                index==1?new Color(.12f,.4f,.52f):new Color(.64f,.13f,.065f));
            for(int s=-1;s<=1;s+=2)
            {
                f.Panel(paint,new Vector3(s*10,4.62f,-12.1f),new Vector3(15.7f,.62f,.19f));
                for(int n=0;n<4;n++)
                {
                    float x=s*(4+n*3.9f);
                    f.Panel(dark,new Vector3(x,4.09f,-12.55f),new Vector3(3.55f,.13f,1.1f));
                    f.Panel(index==2?amber:cyan,new Vector3(x,3.99f,-12.96f),new Vector3(2.56f,.06f,.08f));
                }
                if(index==0)
                {
                    for(int i=0;i<5;i++){
                        float x=s*(4+i*1.95f);
                        f.Tube(steel,new Vector3(x,6,6),new Vector3(x,10,6),1.75f);
                        f.Tube(paint,new Vector3(x,8.6f,6),new Vector3(x,9.3f,6),1.8f);
                        f.Tube(dark,new Vector3(x,10,6),new Vector3(x,10.36f,6),1.16f);
                    }
                }
                else if(index==1)
                {
                    var pin=new Vector3(s*10,6,7);
                    f.Tube(steel,pin,pin+Vector3.up*15,.5f);
                    for(int i=0;i<7;i++)
                    {
                        var cross=pin+Vector3.up*(4+i*1.48f);
                        f.Panel(paint,cross,new Vector3(6-i*.6f,.24f,.45f));
                        f.Tube(steel,cross-Vector3.up*1.35f,cross+Vector3.right*s*(3-i*.3f),.14f);
                    }
                    f.Tube(amber,pin+Vector3.up*15,pin+Vector3.up*15.6f,.38f);
                }
                else
                {
                    for(int i=0;i<12;i++)
                        f.Panel(i%4==0?paint:dark,new Vector3(s*(5+i*.62f),8.65f,3),new Vector3(.33f,5,12),s*14);
                    f.Tube(steel,new Vector3(s*4,7.5f,-3.3f),new Vector3(s*13,7.5f,-3.3f),.84f);
                }
            }
            f.Finish("Outpost systems");
        }

        Material MakeMaterial(string title, Color color, bool glow = false)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = title };
            material.color = color;
            if (glow) { material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor", color * 2f); }
            materials.Add(material);
            return material;
        }

        void ApplySurface(Material material, Texture2D albedo, Texture2D normal, float tiling, bool metal=true)
        {
            if (albedo) { material.SetTexture("_BaseMap",albedo); material.SetTextureScale("_BaseMap",Vector2.one*tiling); }
            if (normal)
            {
                material.SetTexture("_BumpMap",normal);
                material.SetTextureScale("_BumpMap",Vector2.one*tiling);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Metallic",metal ? .68f : 0f);
            material.SetFloat("_Smoothness",metal ? .64f : .27f);
            material.SetTexture("_MetallicGlossMap",FinishMap(metal));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
        }

        Texture2D steelFinish, stoneFinish;
        Texture2D FinishMap(bool metal)
        {
            var map = metal ? steelFinish : stoneFinish;
            if (map) return map;
            map = new Texture2D(128,128,TextureFormat.RGBA32,true,true) { name="Surface wear",wrapMode=TextureWrapMode.Repeat };
            var pixels = new Color32[128*128];
            var rng = new System.Random(2230);
            for (int i=0;i<pixels.Length;i++)
            {
                float u=(i%128)*Mathf.PI/64, v=(i/128)*Mathf.PI/64;
                float wear = .5f+.24f*Mathf.Sin(u*3+Mathf.Sin(v*5))+.16f*Mathf.Cos(v*7-u*2)+.18f*((float)rng.NextDouble()-.5f);
                pixels[i]=new Color(metal ? .86f-.32f*wear : 0,0,0,.94f-.46f*wear);
            }
            map.SetPixels32(pixels);
            map.Apply(true,true);
            if (metal) steelFinish=map; else stoneFinish=map;
            return map;
        }

        Transform Block(string title, Vector3 position, Vector3 size, Material material, PrimitiveType shape = PrimitiveType.Cube)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.name = title;
            obj.transform.SetParent(district, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj.transform;
        }

        Transform Sign(string title, Vector3 point)
        {
            var obj = new GameObject(title);
            obj.transform.SetParent(district, false);
            obj.transform.localPosition = point;
            var text = obj.AddComponent<TextMesh>();
            var shader=Resources.Load<Shader>("FAHDepthSign");
            var letters=text.GetComponent<MeshRenderer>();
            if(shader && letters && letters.sharedMaterial)
            {
                var sign=new Material(shader){mainTexture=letters.sharedMaterial.mainTexture};
                materials.Add(sign);
                letters.sharedMaterial=sign;
            }
            text.text = title; text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
            text.fontSize = 48; text.characterSize = .09f; text.color = new Color(.78f,.94f,1f);
            return obj.transform;
        }

        GameObject DisplayModel(GameObject prefab, string title, Vector3 position, float height)
        {
            // Retain imported meshes but avoid activating unrelated prefab scripts or colliders.
            var result = new GameObject(title);
            result.transform.SetParent(district, false);
            result.transform.localPosition = position;
            result.SetActive(false);
            var model = Instantiate(prefab, result.transform);
            model.transform.localPosition = Vector3.zero;
            foreach (var behaviour in model.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled = false;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
            model.SetActive(true);
            result.SetActive(true);
            MarsInvasion.RepairOutpostMaterials(model, convertedMaterials, materials.Add);
            // Ignore effects and inactive LOD helpers. Imported pivots can be offset by metres.
            Bounds bounds = default;
            bool found = false;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                if (found) bounds.Encapsulate(renderer.bounds);
                else { bounds = renderer.bounds; found = true; }
            }
            if (!found) return result;
            float scale = height / Mathf.Max(.1f, bounds.size.y);
            model.transform.localScale *= scale;
            model.transform.position += (result.transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)) * scale;
            return result;
        }

        Transform Actor(string title, Vector3 point, string resource, Material fallback)
        {
            var model = string.IsNullOrEmpty(resource) ? null : Resources.Load<GameObject>(resource);
            Transform body = model ? DisplayModel(model, title, point, 1.8f).transform :
                Block(title, point + Vector3.up * .9f, new Vector3(.6f,.9f,.6f), fallback, PrimitiveType.Capsule);
            if (model) AnimateHuman(body, resource);
            return body;
        }

        void BuildParty(bool cabinPortraits=false)
        {
            kai = Actor("Kai", new Vector3(2,0,-19), "HelixResidents/Gio", cyan);
            if (kai && kai.childCount > 0)
            {
                var model = kai.GetChild(0).gameObject;
                // Kai's original face shares a skeleton with the imported workwear.
                // Keep his fitted flight uniform even during indoor scenes.
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.name == "male_worksuit01") skin.forceRenderingOff = true;
                FAHPlayerSpacesuit.AttachOpenHelmet(model, new Color(.065f,.105f,.16f), new Color(.24f,.68f,.78f),permitClosedFallback:true);
                model.GetComponent<FAHPlayerSpacesuit>().HideLifeSupport = cabinPortraits || !Exterior(checkpoint.phase) || InSpaceport;
            }
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            max = cast && cast.Mara ? DisplayModel(cast.Mara, "Maxime", new Vector3(-2,0,-19), 1.8f).transform :
                Actor("Maxime", new Vector3(-2,0,-19), "", cyan);
            if (cast && cast.Mara) AnimateHuman(max, "Maxime");
            if (!cabinPortraits && Exterior(checkpoint.phase) && !InSpaceport && max && max.childCount > 0)
                FAHPlayerSpacesuit.AttachOpenHelmet(max.GetChild(0).gameObject, new Color(.22f,.27f,.34f), new Color(.78f,.42f,.25f),permitClosedFallback:true);
            foreach (var actor in new[] { kai, max })
            {
                // A second cel pass redraws the exposed skins at the same depth as the
                // original face. Keep the suit and expression meshes in one render pass.
                foreach (var cel in actor.GetComponentsInChildren<HeroCelLighting>(true)) cel.enabled = false;
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skin.updateWhenOffscreen = true;
            }
            if (!cabinPortraits && (checkpoint.giftReceived || checkpoint.phase==Phase.Market))
            {
                EquipAlly(kai);
                EquipAlly(max);
            }
        }

        void AnimateHuman(Transform root, string identity)
        {
            var model = root.childCount > 0 ? root.GetChild(0).gameObject : root.gameObject;
            var rig = model.GetComponentInChildren<Animator>(true);
            if (!rig) rig = model.AddComponent<Animator>();
            if (!rig.avatar || !rig.avatar.isValid || !rig.avatar.isHuman)
            {
                if (!avatars.TryGetValue(identity, out var avatar))
                {
                    avatar = HelixResidentDialogue.BuildMakeHumanAvatar(model, model.GetComponentsInChildren<Transform>(true));
                    avatars[identity] = avatar;
                }
                if (avatar && avatar.isValid && avatar.isHuman) rig.avatar = avatar;
            }
            if (!rig.isHuman || !rig.avatar || !rig.avatar.isValid) return;
            rig.enabled = true;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                rig.Rebind();
                return;
            }
#endif
            var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            if (locomotion && locomotion.Idle && locomotion.Walk)
                root.gameObject.AddComponent<PenalColonyActor>().Bind(rig, locomotion.Idle, locomotion.Walk, null,
                    root.name != "Kai" && root.name != "Maxime");
        }

        void EquipAlly(Transform ally)
        {
            var rig = ally.GetComponentInChildren<Animator>();
            if (!rig || !rig.isHuman) return;
            var hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
            if (!hand) return;
            var grip = new GameObject("Hellraizer · ally").transform;
            grip.SetParent(hand, false);
            grip.localPosition = new Vector3(.02f,-.04f,.08f);
            var scale = hand.lossyScale;
            grip.localScale = new Vector3(1f/Mathf.Max(.001f,Mathf.Abs(scale.x)),1f/Mathf.Max(.001f,Mathf.Abs(scale.y)),1f/Mathf.Max(.001f,Mathf.Abs(scale.z)));
            FAHArmoryPresentation.Build(grip, checkpoint.giftReceived ? "Hellraizer" : "Blaster");
            if (ally==rescue) rescueGrip=grip;
            else if (IsCombat(checkpoint.phase))
            {
                var previous=ally.GetComponent<PenalColonyActor>();
                if (previous) previous.enabled=false;
                var motion=InvasionCombatMotion.Attach(ally.gameObject,rig.transform);
                if (previous && (!motion || !motion.HasRig)) previous.enabled=true;
                var rifle=grip.gameObject.AddComponent<AudioSource>();
                rifle.spatialBlend=1f;
                rifle.minDistance=2f;
                rifle.maxDistance=23f;
                rifle.playOnAwake=false;
                rifle.clip=FAHArmoryPresentation.CombatReport(false);
                squad.Add(new SquadMember { actor=ally, grip=grip, motion=motion, rifle=rifle });
            }
        }

        readonly Dictionary<Material,Material> lunarArmor=new();
        void SpawnWave(int count, string title, bool flying, bool training = false)
        {
            for (int i = 0; i < count; i++)
                Spawn(title + " " + (i + 1), new Vector3((i % 3 - 1) * 4.5f, flying ? 2f : 0f, 5f + i / 3 * 5f), flying, training, false);
        }

        void Spawn(string title, Vector3 point, bool flying, bool training, bool heavy)
        {
            var obj = new GameObject(title);
            obj.transform.SetParent(district, false);
            obj.transform.localPosition = point;
            var body = GameObject.CreatePrimitive(heavy ? PrimitiveType.Cube : flying ? PrimitiveType.Sphere : PrimitiveType.Capsule);
            body.name = "Damageable hull";
            body.transform.SetParent(obj.transform, false);
            body.transform.localPosition = Vector3.up * (heavy ? 1.6f : .85f);
            body.transform.localScale = heavy ? new Vector3(3.2f,3.2f,2.5f) : flying ? new Vector3(1.25f, .8f, 1.1f) : new Vector3(.65f,.85f,.65f);
            body.GetComponent<Renderer>().sharedMaterial = heavy ? amber : training ? cyan : steel;
            GameObject prefab = null;
            if (heavy)
            {
                var assets = Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
                if (assets) prefab = assets.MarsMech;
            }
            else if (flying || training) prefab = Resources.Load<GameObject>("WorldAdditions/invasion-recon-drone");
            else if (!flying && !training)
            {
                var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
                if (cast && cast.Guard)
                {
                    obj.transform.localRotation=Quaternion.Euler(0,180,0);
                    var soldier=Instantiate(cast.Guard,obj.transform,false);
                    InvasionCombatMotion.BindGuard(obj.transform,soldier,cast,lunarArmor);
                    body.GetComponent<Renderer>().enabled=false;
                }
            }
            if (prefab)
            {
                var visual = DisplayModel(prefab, title + " model", point, heavy ? 3.2f : flying || training ? 1.2f : 1.8f);
                visual.transform.SetParent(obj.transform, true);
                if (visual.GetComponentsInChildren<Renderer>().Length > 0) body.GetComponent<Renderer>().enabled = false;
            }
            if (heavy)
            {
                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "Exposed power core";
                core.transform.SetParent(obj.transform,false);
                core.transform.localPosition = new Vector3(0f,1.8f,.78f);
                core.transform.localScale = Vector3.one*.38f;
                core.GetComponent<Renderer>().sharedMaterial = cyan;
                core.AddComponent<Damageable>();
            }
            var hp = obj.AddComponent<Health>();
            hp.MaxHealth = heavy ? 340f : training ? 24f : 68f;
            hp.Restore(hp.MaxHealth);
            body.AddComponent<Damageable>();
            if (!flying && !heavy && !training) obj.AddComponent<Damageable>();
            var hostile = obj.AddComponent<MoonHostile>();
            hostile.Initialize(this, player, hp, flying, training, heavy, body.transform);
            hostiles.Add(hostile);
        }

        internal void Defeated(MoonHostile hostile)
        {
            if (hostile == breacher && duel != null)
            {
                EndDuel();
                // The escorts lose their command signal with the security walker.
                foreach (var escort in hostiles.ToArray())
                    if (escort && escort != hostile && escort.Alive) escort.Hit(1000f,player.gameObject);
            }
            if (hostile.Heavy)
            {
                blastPoint = hostile.AimPoint;
                if (checkpoint.phase == Phase.Mech) damagedMech = hostile.transform;
            }
            if (!hostiles.Remove(hostile) || hostiles.Count != 0) return;
            if (checkpoint.phase is Phase.Market or Phase.Mech or Phase.Survey or Phase.Uplink or Phase.Power)
            {
                checkpoint.encounterCleared = true;
                session.SaveNow();
                if (checkpoint.phase == Phase.Market) StartScene(SceneShot.Thanks);
                if (checkpoint.phase == Phase.Mech) StartScene(SceneShot.Aftermath);
            }
            if (checkpoint.phase is Phase.Guards or Phase.Bots)
            {
                reinforcementAt = Time.time + 3f;
                Say(checkpoint.phase == Phase.Guards ? "Incoming drones · take cover" : "Heavy lift active · clear the central aisle");
            }
        }

        Vector3 apronAnchor;
        float blockedSince, offerUntil;

        // Only offer assistance when the pilot is trying to move but making no progress.
        // Never teleport on a timer or bypass a fight, airlock or launch requirement.
        void CheckApronMovement(Vector3 local)
        {
            if (checkpoint.phase != Phase.Surface || !input || player.IsDead || cyclingGate ||
                Mathf.Abs(local.x)>38 || local.z < -38 || local.z>48 || Mathf.Abs(local.y)>3)
            {
                blockedSince = offerUntil = 0;
                return;
            }
            if ((local-apronAnchor).sqrMagnitude > .16f || input.GetMoveInput().sqrMagnitude < .25f)
            {
                apronAnchor = local;
                blockedSince = 0;
            }
            else if (blockedSince == 0) blockedSince = Time.time;
            else if (Time.time-blockedSince > 2f) offerUntil = Time.time+3f;
            if (offerUntil <= Time.time || !input.Pressed(UnifiedControl.Interact)) return;
            offerUntil = blockedSince = 0;
            // Flat, rock-free aisle just outside the pad, facing the pressure gate.
            session.MoveMoonPlayer(LunarOrigin+new Vector3(0,.25f,49),Quaternion.identity);
        }

        internal void RetryCheckpoint()
        {
            if (checkpoint == null) return;
            if (InSpaceport && district)
            {
                ArriveInLobby();
                return;
            }
            if (OnLunarSurface(player) && district && !cyclingGate)
            {
                // Keep the loaded exterior and the accepted phase when recovering at a nearby airlock.
                Vector3 safe = new(8,.18f,-20);
                var local = player.transform.position - LunarOrigin;
                void Consider(Vector3 point)
                {
                    if ((point-local).sqrMagnitude < (safe-local).sqrMagnitude) safe = point;
                }
                Consider(new Vector3(0,.1f,111));
                for (int i = 0; i < 3; i++) Consider(HabitatSite(i) + new Vector3(0,.1f,-18));
                session.MoveMoonPlayer(LunarOrigin+safe,Quaternion.identity);
                kai.localPosition = safe + Vector3.right*2;
                max.localPosition = safe - Vector3.right*2;
                return;
            }
            Enter(checkpoint.phase);
        }

        void Update()
        {
            if (checkpoint == null || !player) return;
            if (sceneShot != SceneShot.None)
            {
                UpdateScene();
                return;
            }
            if (duel != null && !breachPending && !modal && !FieldTerminal.CapturesInput && Time.timeScale>0f)
            {
                TickDuel();
                if (duel != null && duel.mounted)
                {
                    if (rescue && !naomiDown) UpdateRescue();
                    UpdateSquad(true);
                    return;
                }
            }
            UpdateLunarLife();
            if (OnLunarSurface(player)) UpdateSurfaceDoors();
            if (moonProjection) moonProjection.Rotate(Vector3.up, 16f * Time.deltaTime);
            if (BoardingRequested())
            {
                Enter(Phase.Patrol);
                return;
            }
            if (pendingVossCall > 0 && Time.time >= pendingVossCall && !modal && !player.IsDead &&
                !FieldTerminal.CapturesInput && !player.PickupSeat && !player.IsSwimming)
            {
                pendingVossCall = 0;
                OfferVossCall();
            }
            if (modal)
            {
                var key = Keyboard.current; var pad = Gamepad.current;
                if (key?.upArrowKey.wasPressedThisFrame == true || key?.downArrowKey.wasPressedThisFrame == true ||
                    pad?.dpad.up.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
                    choice = prompt == null ? 0 : 1 - choice;
                if (key?.enterKey.wasPressedThisFrame == true || key?.numpadEnterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true) Choose(choice);
                else if (incomingVoss && (key?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)) Choose(1);
                else if (flightPaused && (key?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)) Choose(0);
                return;
            }
            if (flyingMission) { UpdateFlight(); return; }
            if (FieldTerminal.CapturesInput || Time.timeScale <= 0f) return;
            if (!OnMars && district)
            {
                if (Raid(checkpoint.phase)) UpdateRaid();
                if (breachPending && !player.IsDead) UpdateBreach();
                if (rescue && !player.IsDead) UpdateRescue();
                if (reinforcementAt > 0 && Time.time >= reinforcementAt && !player.IsDead)
                {
                    BeginFreightWave(checkpoint.phase == Phase.Guards ? Phase.Bots : Phase.Mech);
                    session.SaveNow();
                }
                bool outdoors = Exterior(checkpoint.phase) && !InSpaceport;
                var local = player.transform.position - LunarOrigin;
                if (InSpaceport && local.z > 153f && Mathf.Abs(local.x) < 4f) OpenMarketGate();
                if (outdoors)
                {
                    CheckMarketApproach(local);
                    CheckApronMovement(local);
                    float edge = Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z));
                    if (edge > 700 && Time.unscaledTime >= subtitleUntil)
                        Say("Survey boundary ahead. Turn back toward the colony.");
                    if (edge > 775 || local.y < -100)
                    {
                        Vector3 inward = Vector3.ProjectOnPlane(local, Vector3.up) * (700f / Mathf.Max(700f,edge));
                        Vector3 point = LunarOrigin + inward;
                        if (!CityStreet.LocalGround(player.transform, point, 90, 180, out var safe))
                            safe = LunarOrigin + new Vector3(8,.2f,-20);
                        session.MoveMoonPlayer(safe, inward.sqrMagnitude > 1 ? Quaternion.LookRotation(-inward) : Quaternion.identity);
                        Say("Survey boundary reached. Returning to mapped terrain.");
                    }
                }
                else if (!InSpaceport && local.sqrMagnitude > 85f*85f)
                    session.MoveMoonPlayer(LunarOrigin + new Vector3(0,.1f,-21), Quaternion.identity);
                UpdateSquad(false);
            }
        }

        void UpdateSquad(bool mounted)
        {
            if (mounted)
            {
                // Keep the escorts beside the freight lanes instead of chasing a moving hull.
                foreach (var member in squad)
                {
                    if (!member.actor) continue;
                    var target=member.target && member.target.Alive ? member.target : breacher;
                    if (!target) continue;
                    var facing=Vector3.ProjectOnPlane(target.AimPoint-member.actor.position,Vector3.up);
                    if (facing.sqrMagnitude>.001f)
                        member.actor.rotation=Quaternion.RotateTowards(member.actor.rotation,Quaternion.LookRotation(facing),Time.deltaTime*220f);
                }
            }
            else
            {
                Follow(kai,1.8f);
                Follow(max,-1.8f);
            }
            if (checkpoint.phase==Phase.Training || Time.time<allyShotAt) return;
            allyShotAt=Time.time+1.4f;
            foreach (var member in squad) SupportFire(member);
        }

        // Boarding must never soft-lock: standing near the craft and pressing E or X is enough,
        // even if the shared prompt system or the cursor lock is in a bad state.
        bool BoardingRequested()
        {
            if (checkpoint.phase != Phase.Departure || modal || !objective || player.IsDead ||
                FieldTerminal.CapturesInput || PhotoMode.CapturesInput || Time.timeScale <= 0f) return false;
            if (Vector3.ProjectOnPlane(player.transform.position - objective.position, Vector3.up).magnitude > 8f)
                return false;
            if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
            return Keyboard.current?.eKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonWest.wasPressedThisFrame == true ||
                input && input.Pressed(UnifiedControl.Interact);
        }

        void Follow(Transform ally, float side)
        {
            if (!ally || player.IsDead) return;
            if (CityStreet.LocalGround(ally, ally.position, .25f, .8f, out var foot))
                ally.position = foot;
            // Maintain a stable position while the player turns or jumps. Only move toward
            // a grounded, unobstructed target; avoid walking through counters and walls.
            Vector3 offset = Vector3.ProjectOnPlane(player.transform.position - ally.position, Vector3.up);
            var other = ally == kai ? max : kai;
            bool crowded=offset.sqrMagnitude<2.15f*2.15f ||
                (other && (other.position-ally.position).sqrMagnitude<1.6f*1.6f);
            if (!crowded && offset.sqrMagnitude < 3.5f * 3.5f)
            {
                if (ally.TryGetComponent<PenalColonyActor>(out var idle)) idle.SetLocomotion(0f);
                return;
            }
            // Follow the direction of travel, independent of camera yaw. Try short detours
            // around stalls and keep both companions on their own side of the path.
            var previous = ally.position;
            Vector3 direction = offset.sqrMagnitude>.001f ? offset.normalized : player.transform.forward;
            Vector3 lateral = Vector3.Cross(Vector3.up, direction);
            Vector3 goal = offset - direction * 2.8f + lateral * side;
            if (crowded) goal=-direction*2.4f+lateral*side;
            if (other && (other.position - previous).sqrMagnitude < 1.5f)
                goal += lateral * side;
            float stride = Mathf.Min(goal.magnitude, (offset.magnitude > 9 ? 8f : 3.8f) * Time.deltaTime);
            for (int i = 0; i < 5; i++)
            {
                float angle = ((i+1)/2) * 42f * (i%2 == 0 ? -1 : 1) * Mathf.Sign(side);
                Vector3 next = previous + Quaternion.AngleAxis(angle, Vector3.up) * goal.normalized * stride;
                if (other && (other.position-next).sqrMagnitude<(other.position-previous).sqrMagnitude &&
                    (other.position-next).sqrMagnitude<2.56f) continue;
                if (rescue && (rescue.position-next).sqrMagnitude<2.25f) continue;
                if (!CityStreet.LocalGround(ally, next, .4f, .8f, out var grounded) || !CityStreet.ClearBody(ally, grounded)) continue;
                ally.position = grounded;
                break;
            }
            Vector3 step = Vector3.ProjectOnPlane(ally.position - previous, Vector3.up);
            if (ally.TryGetComponent<PenalColonyActor>(out var motion))
                motion.SetLocomotion(step.magnitude / Mathf.Max(.0001f, Time.deltaTime));
            var member=squad.Find(s=>s.actor==ally);
            if (member!=null && member.motion && step.sqrMagnitude>.00001f)
            {
                var local=ally.InverseTransformDirection(step);
                member.motion.Step(Mathf.Abs(local.x)>Mathf.Abs(local.z) ?
                    (local.x>0 ? InvasionCombatMotion.Pose.Right : InvasionCombatMotion.Pose.Left) :
                    (local.z>0 ? InvasionCombatMotion.Pose.Walk : InvasionCombatMotion.Pose.Back));
            }
            if (member!=null && member.target && member.target.Alive)
                step=Vector3.ProjectOnPlane(member.target.AimPoint-ally.position,Vector3.up);
            if (step.sqrMagnitude > .00001f)
                ally.rotation = Quaternion.RotateTowards(ally.rotation, Quaternion.LookRotation(step), 360f * Time.deltaTime);
        }

        void SupportFire(SquadMember member)
        {
            var ally=member.actor;
            if (!ally || player.IsDead || !IsCombat(checkpoint.phase)) return;
            member.target=null;
            Vector3 start = member.grip.position+member.grip.forward*.53f;
            foreach (var target in hostiles)
            {
                if (!target || !target.Alive || target.Shielded) continue;
                Vector3 delta = target.AimPoint - start;
                var pilot=player.transform.position+Vector3.up*1.3f;
                float fraction=Mathf.Clamp01(Vector3.Dot(pilot-start,delta)/Mathf.Max(.01f,delta.sqrMagnitude));
                if ((pilot-start-delta*fraction).sqrMagnitude<.81f) continue;
                if (delta.magnitude > 19f || !HellraizerPulse.FirstHit(start, delta.normalized, delta.magnitude + .3f,
                    ally.gameObject, out var hit) || hit.collider.GetComponentInParent<MoonHostile>() != target) continue;
                member.target=target;
                if (Vector3.Dot(ally.forward,Vector3.ProjectOnPlane(delta,Vector3.up).normalized)<.8f) break;
                if (member.motion) member.motion.Fire();
                if (member.rifle.clip) member.rifle.PlayOneShot(member.rifle.clip,.38f);
                HellraizerPulse.DrawArc(start, hit.point);
                target.Hit(checkpoint.giftReceived ? 13f : 7f, player.gameObject);
                break;
            }
        }

        void SetLunarPresentation(bool active)
        {
            if (active == lunarPresentation || !player || !player.PlayerCamera) return;
            lunarPresentation = active;
            var camera = player.PlayerCamera;
            if (active)
            {
                foreach (var light in FindObjectsByType<Light>())
                {
                    if (!light.enabled || light.type != LightType.Directional) continue;
                    marsDirectionalLights.Add(light);
                    light.enabled = false;
                }
                savedAmbientMode = RenderSettings.ambientMode;
                savedAmbientColor = RenderSettings.ambientLight;
                savedAmbientKnown = true;
                savedFarClip = camera.farClipPlane;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.08f,.085f,.10f);
                camera.farClipPlane = LunarViewDistance;
                savedFog = RenderSettings.fog;
                savedClear = camera.clearFlags;
                savedBackground = camera.backgroundColor;
                RenderSettings.fog = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.008f,.012f,.026f);
                var panorama = Resources.Load<Material>("WorldAdditions/invasion-galaxy-sky");
                if (panorama && panorama.shader.isSupported)
                {
                    starField = new Material(panorama);
                    starField.SetFloat("_Exposure", .32f);
                    addedSky = !camera.TryGetComponent(out lunarSky);
                    if (addedSky) lunarSky = camera.gameObject.AddComponent<Skybox>();
                    previousSky = lunarSky.material;
                    previousSkyEnabled = lunarSky.enabled;
                    lunarSky.material = starField;
                    lunarSky.enabled = true;
                    camera.clearFlags = CameraClearFlags.Skybox;
                }
            }
            else
            {
                foreach (var light in marsDirectionalLights) if (light) light.enabled = true;
                marsDirectionalLights.Clear();
                if (savedAmbientKnown)
                {
                    RenderSettings.ambientMode = savedAmbientMode;
                    RenderSettings.ambientLight = savedAmbientColor;
                    camera.farClipPlane = savedFarClip;
                    savedAmbientKnown = false;
                }
                RenderSettings.fog = savedFog;
                if (lunarSky)
                {
                    lunarSky.material = previousSky;
                    lunarSky.enabled = !addedSky && previousSkyEnabled;
                    if (addedSky) Destroy(lunarSky);
                    lunarSky = null;
                }
                if (starField) Destroy(starField);
                camera.clearFlags = savedClear;
                camera.backgroundColor = savedBackground;
            }
        }

        void Say(string line)
        {
            subtitle = line;
            subtitleUntil = Time.unscaledTime + 12;
            PlayNarration(line);
        }

        void ShowModal(string text, string first, string second = null)
        {
            if (!modal) { previousLock = Cursor.lockState; previousCursor = Cursor.visible; }
            dialogue = text;
            firstOption = first; prompt = second; choice = 0; modal = true;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            BeginSceneDialogue(text);
        }

        string firstOption;
        void CloseModal()
        {
            if (!modal) return;
            EndSceneDialogue();
            modal = false; Cursor.lockState = previousLock; Cursor.visible = previousCursor;
        }

        void Choose(int index)
        {
            if (!modal) return;
            if (incomingVoss)
            {
                incomingVoss = false;
                if (index == 0)
                {
                    if (checkpoint.phase == Phase.Briefing) OpenBriefing();
                    else OpenDebrief();
                    return;
                }
                CloseModal();
                if (checkpoint.phase == Phase.Briefing)
                {
                    session.VossMeetingPending = true;
                    Finish(false);
                }
                else Say("Deliver Naomi’s ledger to Dr. Voss at her research outpost.");
                return;
            }
            CloseModal();
            if (flightPaused)
            {
                flightPaused = false;
                if (index == 1) { session.SaveNow(); FreeRoamSession.ReturnToMissionMenu(); }
                return;
            }
            switch (checkpoint.phase)
            {
                case Phase.Briefing:
                    if (index == 1) { Finish(false); return; }
                    Enter(Phase.Departure); break;
                case Phase.Patrol:
                    checkpoint.highAlert = index == 1;
                    Enter(checkpoint.highAlert ? Phase.PatrolFight : Phase.Landing);
                    PlayNarration(checkpoint.highAlert ?
                        "MAXIMUS  We're landing. Clear the approach.\n\nKAI  All right, then. I'll cover your wing." :
                        "MAXIMUS  Independent salvage crew. We're here to replace a damaged power regulator.\n\nPATROL LEAD  Fine. Dock at the commercial apron. Keep your transponders active.");
                    break;
                case Phase.Naomi:
                    // Keep the conversation at the same counter, including the player's pose.
                    checkpoint.phase = Phase.Gift;
                    OfferHellraizer();
                    session.SaveNow();
                    break;
                case Phase.Gift:
                    if (session.GrantHellraizer(true)) { checkpoint.giftReceived = true; Enter(Phase.Training); }
                    break;
                case Phase.Intel:
                    checkpoint.inviteNaomi = true; Enter(Phase.Guards); break;
                case Phase.Debrief:
                    if (checkpoint.ledgerReceived && checkpoint.giftReceived)
                    {
                        Finish(true);
                    }
                    break;
            }
        }

        void Finish(bool completed)
        {
            ClearDistrict();
            player.RequiresSpacesuit = savedSpacesuitRequirement;
            SetLunarPresentation(false);
            session.EndMoonMission(this, completed);
            Destroy(this);
        }

        void ClearDistrict(bool keepPassenger=false)
        {
            EndDuel();
            EndScene();
            StopNarration();
            StopFlight();
            pendingVossCall = 0;
            dialogueActor = null;
            reinforcementAt = 0f;
            blockedSince = offerUntil = 0;
            breachPending=false;
            breacher=null;
            damagedMech=null;
            rescueCombat=null;
            rescueGrip=null;
            rescueAim=null;
            rescueRifle=null;
            rescue = null; naomiDown = false;
            squad.Clear();
            hostiles.Clear();
            surfaceDoors.Clear();
            marketGate = raidGate=raidPanel=null;
            cyclingGate = false;
            moonProjection = null;
            foreach (var mesh in terrainMeshes) if (mesh) Destroy(mesh);
            terrainMeshes.Clear();
            lunarTraffic.Clear();
            marketResidents.Clear();
            if (naomiRoot && !keepPassenger)
            {
                naomiRoot.gameObject.SetActive(false);
                Destroy(naomiRoot.gameObject);
                naomiRoot=null;
                naomiAppearance=null;
                armed=false;
            }
            if (district) { district.gameObject.SetActive(false); Destroy(district.gameObject); }
            foreach (var material in materials) if (material) Destroy(material);
            materials.Clear();
            convertedMaterials.Clear();
            foreach (var surface in lunarArmor.Values) if (surface) Destroy(surface);
            lunarArmor.Clear();
            district = null; objective = null;
        }

        void AddLunarTraffic(Vector3 center, float radius, int count)
        {
            var asset = PlayerJet.LoadPrefab();
            if (!asset) return;
            for (int i = 0; i < count; i++)
            {
                var shuttle = DisplayModel(asset, "Civilian shuttle", center, 5f).transform;
                lunarTraffic.Add((shuttle,center,radius,i*2.15f));
            }
        }

        void UpdateLunarLife()
        {
            if (!district || Time.timeScale <= 0f) return;
            foreach (var item in lunarTraffic)
            {
                if (!item.craft) continue;
                float phase = Time.time*.055f + item.offset;
                item.craft.localPosition = item.center + new Vector3(Mathf.Cos(phase)*item.radius,Mathf.Sin(phase*.7f)*8,Mathf.Sin(phase)*item.radius);
                item.craft.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(phase),0,Mathf.Cos(phase)));
            }
            foreach (var item in marketResidents)
            {
                if (!item.actor) continue;
                float phase = Time.time*.24f+item.offset;
                float t = .5f+.5f*Mathf.Sin(phase);
                item.actor.localPosition = Vector3.Lerp(item.start,item.end,t);
                var path=item.end-item.start;
                float speed=.12f*Mathf.Cos(phase);
                if(path.sqrMagnitude>.0001f)
                    item.actor.localRotation=Quaternion.RotateTowards(item.actor.localRotation,
                        Quaternion.LookRotation(path*Mathf.Sign(speed)),Time.deltaTime*172f);
                if(item.actor.TryGetComponent<PenalColonyActor>(out var motion))
                    motion.SetLocomotion(path.magnitude*Mathf.Abs(speed));
            }
        }

        void DressDistrict(Phase phase)
        {
            var assets = Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
            var computer = Resources.Load<GameObject>("WorldAdditions/scifi-computer");
            var workbench = assets ? assets.VossDesk : null;
            var cargo = assets ? assets.CargoCase : null;
            var wall = assets ? assets.VossWallPanel : null;
            for (int z = -23; z <= 22; z += 9)
            {
                if (wall) DisplayModel(wall,"Pressure wall panel",new Vector3(16.2f,0,z),5.4f).transform.localRotation = Quaternion.Euler(0,-90,0);
                Block("Service pipe",new Vector3(-15.6f,6.6f,z),new Vector3(.25f,.25f,8.5f),steel);
                Block("Floor trim",new Vector3(-16.1f,.12f,z),new Vector3(.15f,.2f,8.5f),amber);
            }
            if (phase == Phase.Market)
            {
                for (int i = 0; i < 5; i++)
                {
                    float side = i%2 == 0 ? -1 : 1;
                    float z = -18+i*8;
                    var start = new Vector3(side<0 ? -8.85f : 10.7f,0,z);
                    if (i == 1 || i == 0 && Resources.Load<HomeUmaCompanionSettings>("CompanionDesigner/UMA Options")?.FemaleModel)
                    {
                        var resident = Actor("Market civilian " + i,start,i==0 ? "HelixResidents/Valentine" : "Genesis/Scientist",steel);
                        marketResidents.Add((resident,start,start+Vector3.forward*3,i*1.1f));
                    }
                    if (cargo) DisplayModel(cargo,"Merchant supplies",new Vector3(side*13,side<0 ? 1.2f : 1.6f,-17+(i%4)*11),.7f);
                }
            }
            else if (phase is Phase.Naomi or Phase.Gift or Phase.Intel)
            {
                for (int z = -10; z < 17; z += 9)
                {
                    if (workbench) DisplayModel(workbench,"Engineering bench",new Vector3(9,0,z),1f);
                    if (computer) DisplayModel(computer,"Workshop diagnostic terminal",new Vector3(9,1,z),.8f);
                    if (cargo) DisplayModel(cargo,"Tool storage",new Vector3(-10,1.3f,z),.55f);
                }
                if (phase == Phase.Intel)
                {
                    var display = Resources.Load<GameObject>("WorldAdditions/scifi-display-earth");
                    if (display) DisplayModel(display,"Shipment intelligence display",new Vector3(0,1.1f,23),2.1f);
                }
            }
            else if (phase is Phase.Guards or Phase.Bots or Phase.Mech)
            {
                var fittings=new Fittings(this,Vector3.zero);
                var painted=MakeMaterial("Freight · enamel",new Color(.31f,.39f,.42f));
                var cast=Resources.Load<PenalColonyCast>("PenalColonyCast");
                if (cast) ApplySurface(painted,cast.SteelAlbedo,cast.SteelNormal,2f);
                for (int z=-22;z<=22;z+=11)
                {
                    for (int side=-1;side<=1;side+=2)
                    {
                        float x=side<0 ? -6 : 7;
                        float depth=side<0 ? 1.2f : 1f;
                        float half=side<0 ? 2f : 2.5f;
                        float height=side<0 ? 2f : 2.6f;
                        float center=z+(side<0 ? 0 : 3);
                        var face=new Vector3(x,height*.5f,center-depth-.032f);
                        fittings.Panel(painted,face,new Vector3(half*2-.12f,height-.16f,.06f));
                        for (int i=-3;i<=3;i++)
                            fittings.Panel(dark,face+new Vector3(i*half*.27f,0,-.045f),new Vector3(.085f,height-.24f,.08f));
                        for (int i=-1;i<=1;i+=2)
                        {
                            fittings.Panel(steel,face+new Vector3(i*(half-.13f),0,-.07f),new Vector3(.19f,height,.15f));
                            fittings.Panel(amber,face+new Vector3(i*(half-.27f),height*.35f,-.08f),new Vector3(.11f,.22f,.075f));
                        }
                        fittings.Panel(dark,face+new Vector3(0,-height*.35f,-.095f),new Vector3(half*1.94f,.16f,.12f));
                        fittings.Panel(cyan,face+new Vector3(0,-height*.35f,-.16f),new Vector3(.46f,.036f,.02f));
                        fittings.Panel(steel,new Vector3(x,height+.05f,center),new Vector3(half*2,.1f,depth*2));
                        fittings.Panel(steel,new Vector3(x-side*half,height*.5f,center),new Vector3(.07f,height-.16f,depth*1.9f));
                    }
                }
                fittings.Finish("Freight armor and tie-downs");
                for (int z = -18; z < 20; z += 9)
                {
                    Block("Drone charging station",new Vector3(13,1.4f,z),new Vector3(2.4f,2.8f,1.5f),steel);
                }
                if (computer) DisplayModel(computer,"Freight gate controls",new Vector3(3,0,22),1.3f);
            }
        }

        void OnDestroy()
        {
            if (steelFinish) Destroy(steelFinish);
            if (stoneFinish) Destroy(stoneFinish);
            if (player) player.RequiresSpacesuit = savedSpacesuitRequirement;
            CloseModal(); ClearDistrict(); SetLunarPresentation(false); DisposeDialogue();
            foreach (var avatar in avatars.Values) if (avatar) Destroy(avatar);
            if (naomiRoot) Destroy(naomiRoot.gameObject);
            if (starField && !player) Destroy(starField);
            if (player && player.TryGetComponent<Health>(out var hp))
            {
                hp.OnDamaged -= TraceSurfaceDamage;
                if (hp.RejectDamageSource == IsOffWorldSource) hp.RejectDamageSource = null;
            }
            if (current == this) current = null;
        }

        void OnGUI()
        {
            if (checkpoint == null || !player || FieldTerminal.CapturesInput || PhotoMode.IsActive) return;
            if (sceneShot != SceneShot.None || returnShot)
            {
                DrawScene();
                return;
            }
            if (duel != null && duel.mounted)
            {
                DrawDuel();
                return;
            }
            panelStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.UpperLeft, wordWrap = true, padding = new RectOffset(14,14,10,10) };
            labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true, normal = { textColor = Color.white } };
            var objectiveText = checkpoint.phase switch
            {
                Phase.Departure => "Board your jet",
                Phase.Survey => defendersDeployed ? "Kepler / Secure the archive" :
                    "Launch locked / Reach Kepler on foot or by EVA pack",
                Phase.Uplink => "Tycho / Jetpack to the roof",
                Phase.Power => "Faraday / Cut the jammer",
                Phase.Evacuation => "Return to your fighter",
                Phase.Surface => InSpaceport ? "Cross the spaceport · Market exit" : "Reach the industrial market",
                Phase.Market => checkpoint.encounterCleared ? "Meet Naomi in her workshop" : "Help Naomi clear the market",
                Phase.MarketReturn => "Review ledger or exit through the entrance",
                Phase.Naomi => "Speak with Naomi",
                Phase.Gift => "Collect the Hellraizer",
                Phase.Training => "Test the Hellraizer",
                Phase.Intel => "Recover the shipment records",
                Phase.Guards or Phase.Bots or Phase.Mech => "Escape the freight lockdown",
                Phase.Launch => "Reach the formation",
                Phase.Debrief when OrbitalPrisonWalkthrough.CampaignTransportActive => "Return to the carrier bridge",
                Phase.Debrief when MarsInvasion.OnShadowsEarth => "Fly back to Mars",
                Phase.Debrief when player.transform.position.y>1500 => "Land at the Mars spaceport",
                Phase.Debrief when objective && (player.transform.position-objective.position).sqrMagnitude>36 => "Reach Voss’s Mars outpost",
                Phase.Debrief => "Hand Naomi’s ledger to Voss",
                _ => "Investigate Kron's shipments"
            };
            if (flyingMission && !modal) { DrawFlightHud(); DrawFade(); return; }
            if (breachPending) objectiveText="Freight gate breach · Take cover";
            else if (duel != null) objectiveText="Board the cargo walker · " + Mathf.CeilToInt(Vector3.Distance(player.transform.position,duel.hatch.position)) + " m";
            else if (naomiDown) objectiveText = "Revive Naomi at the freight lift";
            else if (reinforcementAt > 0) objectiveText = "Reinforcements inbound";
            else if (IsCombat(checkpoint.phase) && hostiles.Count > 0) objectiveText += "  [" + hostiles.Count + "]";
            var objRect=ReadableGameText.Objective(Screen.width,Screen.height);
            if (!modal) objRect.height=Mathf.Max(objRect.height,panelStyle.CalcHeight(new GUIContent("GHOSTS OF THE MOON\n"+objectiveText),objRect.width)+4);
            if (!modal) GUI.Box(objRect, "GHOSTS OF THE MOON\n" + objectiveText, panelStyle);
            if (!modal && checkpoint.giftReceived && player.TryGetComponent<PlayerWeaponsManager>(out var weapons))
            {
                var gun = weapons.GetActiveWeapon();
                if (gun && gun.WeaponName == "Hellraizer")
                {
                    float heat = 1f - Mathf.Clamp01(gun.CurrentAmmoRatio);
                    float left = Screen.width - 278;
                    GUI.Box(new Rect(left,110,260,76), $"Hellraizer  ·  {gun.GetCurrentAmmo()} / {gun.MaxAmmo}",panelStyle);
                    var tint = GUI.color;
                    GUI.color = new Color(.12f,.18f,.22f);
                    GUI.DrawTexture(new Rect(left+14,154,232,6),Texture2D.whiteTexture);
                    GUI.color = Color.Lerp(Color.cyan,new Color(1f,.32f,.08f),heat);
                    GUI.DrawTexture(new Rect(left+14,154,232*heat,6),Texture2D.whiteTexture);
                    GUI.color = tint;
                    if (gun.GetCurrentAmmo() == 0) GUI.Label(new Rect(left+14,187,230,34),"Cooling",labelStyle);
                }
            }
            if (!modal && rescue && (naomiDown || hostiles.Count>0 || reinforcementAt>0))
                GUI.Box(new Rect(18,180,340,44),naomiDown ? "NAOMI   /   MEDICAL ASSIST" : $"NAOMI   /   Suit {rescueHealth}%",labelStyle);
            if (!modal && duel == null && checkpoint.phase is Phase.Mech or Phase.Power)
            {
                var mech = hostiles.Find(target => target && target.Heavy);
                if (mech)
                    GUI.Box(new Rect(18,naomiDown ? 270 : 240,380,72), "SECURITY MECH  ·  " + Mathf.CeilToInt(mech.HullRatio*100f) + "%\n" +
                        (mech.Shielded ? "POWER CORE SEALED" : "POWER CORE EXPOSED"), panelStyle);
            }
            if (naomiDown && !modal)
            {
                string key=input.BindingName(UnifiedControl.Interact,input.UsesGamepad);
                GUI.Label(new Rect(20,215,420,42),$"Naomi  /  {Vector3.Distance(player.transform.position,rescue.position):F0} m  ·  {key} to revive",labelStyle);
                var point=player.PlayerCamera.WorldToScreenPoint(rescue.position+Vector3.up);
                if (point.z>0) GUI.Label(new Rect(point.x-12,Screen.height-point.y-16,40,36),"✚",labelStyle);
            }
            if (duel != null && !modal)
            {
                var marker=player.PlayerCamera.WorldToScreenPoint(duel.hatch.position+Vector3.up*1.1f);
                string key=input.UsesGamepad ? "X" : "E";
                string label=$"[{key}]  Board freight walker";
                if (marker.z>0 && marker.x>0 && marker.x<Screen.width)
                    GUI.Box(ReadableGameText.Marker(marker.x, Screen.height-marker.y,250,42,Screen.width,Screen.height),label,labelStyle);
                else
                {
                    var local=player.transform.InverseTransformPoint(duel.hatch.position);
                    GUI.Label(new Rect(22,objRect.yMax+12,410,40),label+"   "+(local.x<0 ? "←" : "→"),labelStyle);
                }
            }
            if (objective && !modal && !naomiDown && (Raid(checkpoint.phase) || !IsCombat(checkpoint.phase) || hostiles.Count == 0 || checkpoint.phase == Phase.Training))
            {
                float distance = Vector3.Distance(player.transform.position, objective.position);
                string label=Raid(checkpoint.phase) && hostiles.Count>0 ? "Clear the perimeter" : objective.name;
                if (checkpoint.phase == Phase.Surface && offerUntil > Time.time && input)
                    label = "[" + input.BindingName(UnifiedControl.Interact,input.UsesGamepad) + "] Regain footing outside pad";
                if (checkpoint.phase == Phase.Surface && input && !cyclingGate && input.OwnsContextInteraction(this))
                    label = input.UsesGamepad ? "[X] Open market gate" : "[E] Open market gate";
                if (checkpoint.phase == Phase.Departure && input && input.OwnsContextInteraction(this))
                    label = "[" + input.BindingName(UnifiedControl.Interact,input.UsesGamepad) +
                        (input.UsesGamepad ? " / X" : "") + "] Board and launch";
                GUI.Label(new Rect(28, objRect.yMax+4, 470, 50), label + " · " + Mathf.RoundToInt(distance) + " m", labelStyle);
                Vector3 marker = player.PlayerCamera.WorldToScreenPoint(objective.position + Vector3.up);
                if (marker.z > 0 && marker.x >= 0 && marker.x <= Screen.width && marker.y >= 0 && marker.y <= Screen.height)
                    GUI.Label(ReadableGameText.Marker(marker.x, Screen.height-marker.y,28,36,Screen.width,Screen.height), "◇", labelStyle);
                else
                {
                    Vector3 local = player.transform.InverseTransformPoint(objective.position);
                    float bearing = Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
                    GUI.Label(new Rect(28,objRect.yMax+40,470,40), "Objective bearing " + Mathf.RoundToInt(bearing) + "°", labelStyle);
                }
            }
            if (!modal && Time.unscaledTime < subtitleUntil)
            {
                ReadableGameText.DrawSubtitle(subtitle);
            }
            if (!modal) { DrawFade(); return; }
            bool cinematic = incomingVoss || (!string.IsNullOrEmpty(spokenLine) && !flightPaused);
            float w = Mathf.Min(Screen.width*.85f, 800);
            int buttons = prompt == null ? 1 : 2;
            var content = new GUIContent(incomingVoss ? dialogue : cinematic ? spokenLine : dialogue);
            float h = Mathf.Min(Screen.height - 32, labelStyle.CalcHeight(content, w-48) + buttons*52 + 46);
            var rect = new Rect((Screen.width-w)/2, cinematic ? Screen.height-h-16f : (Screen.height-h)/2, w, h);
            GUI.Box(rect, GUIContent.none, panelStyle);
            GUI.Label(new Rect(rect.x+24, rect.y+14, w-48, h-buttons*52-22), content, labelStyle);
            if (GUI.Button(new Rect(rect.x+24,rect.yMax-buttons*52-8,w-48,44), (choice == 0 ? "▶  " : "") + firstOption)) Choose(0);
            else if (prompt != null && GUI.Button(new Rect(rect.x+24,rect.yMax-60,w-48,44), (choice == 1 ? "▶  " : "") + prompt)) Choose(1);
            DrawFade();
        }

        void DrawFade()
        {
            float opacity = 1f - (Time.unscaledTime - fadeStarted)/.6f;
            if (opacity <= 0f) return;
            Color previous = GUI.color;
            GUI.color = new Color(0,0,0,Mathf.Clamp01(opacity));
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }

    public sealed partial class MoonHostile : MonoBehaviour
    {
        MoonMission mission;
        PlayerCharacterController player;
        Health health;
        bool flying, training;
        Transform body;
        float nextShot, exposedUntil;
        float hoverHeight;
        Transform powerCore;
        InvasionCombatMotion combat;
        PenalColonyActor motion;
        AudioSource report;
        Vector3 lastKnown, post;
        float alertUntil, seenFor;
        int burst;
        readonly RaycastHit[] sight = new RaycastHit[16];
        bool Soldier => !Heavy && !flying && !training;
        Transform[] legs;
        Quaternion[] legRest;
        float stridePhase, strideWeight;

        internal void StepMech(float speed)
        {
            if (legs == null)
            {
                legs = new Transform[4];
                legRest = new Quaternion[4];
                foreach (var joint in GetComponentsInChildren<Transform>())
                {
                    int i = joint.name switch
                    {
                        "UpperLeg_L" => 0, "LowerLeg_L" => 1,
                        "UpperLeg_R" => 2, "LowerLeg_R" => 3, _ => -1
                    };
                    if (i < 0) continue;
                    legs[i] = joint;
                    legRest[i] = joint.localRotation;
                }
            }
            stridePhase += Time.deltaTime*speed*3.1f;
            strideWeight = Mathf.MoveTowards(strideWeight, Mathf.Clamp01(speed),Time.deltaTime*6);
            for (int i=0;i<legs.Length;i++)
            {
                if (!legs[i]) continue;
                float swing = Mathf.Sin(stridePhase + (i<2 ? 0 : Mathf.PI));
                float angle = i%2==0 ? 23*swing : -32*Mathf.Max(0,swing);
                var axis = legs[i].InverseTransformDirection(transform.right);
                legs[i].localRotation = legRest[i]*Quaternion.AngleAxis(angle*strideWeight,axis);
            }
        }

        bool entering;
        internal void BeginBreach()
        {
            entering=true;
            health.Invincible=true;
        }

        internal void FinishBreach()
        {
            entering=false;
            health.Invincible=mission && mission.HandlesMechCombat(this);
            exposedUntil=Time.time+3;
            nextShot=Time.time+2.7f;
        }

        public bool Heavy { get; private set; }
        internal bool Shielded => health && health.Invincible;
        internal float HullRatio => health ? health.GetRatio() : 0f;
        public bool Alive => health && health.CurrentHealth > 0 && gameObject.activeInHierarchy;
        public Vector3 AimPoint => body.position;

        internal void Initialize(MoonMission owner, PlayerCharacterController target, Health hp, bool air, bool practice, bool heavy, Transform visual)
        {
            if (!practice) hp.OnDamaged += (amount,source) => { if (target) target.CombatHit(hp,amount,source); };
            mission = owner; player = target; health = hp; flying = air; training = practice; Heavy = heavy; body = visual;
            hoverHeight = transform.position.y;
            if (heavy) powerCore = transform.Find("Exposed power core");
            if (Soldier)
            {
                combat=GetComponent<InvasionCombatMotion>();
                motion=GetComponent<PenalColonyActor>();
                post=transform.position;
                report=gameObject.AddComponent<AudioSource>();
                report.spatialBlend=1; report.minDistance=5; report.maxDistance=40;
                report.clip=FAHArmoryPresentation.CombatReport(true);
                health.OnDamaged+=(_,source)=>{
                    if (combat) combat.Flinch();
                    if (source) { lastKnown=source.transform.position; alertUntil=Time.time+InvasionCombatMotion.AlertMemory; }
                };
            }
            health.OnDie += OnDefeat;
            if (heavy) exposedUntil = Time.time + 4f;
            nextShot = Time.time + 2f + UnityEngine.Random.value;
        }

        public float Hit(float amount, GameObject source)
        {
            float before = health.CurrentHealth;
            health.TakeDamage(amount, source);
            return before - health.CurrentHealth;
        }

        void ReloadGuard() { if (Alive && combat) combat.Reload(); }

        void OnDefeat()
        {
            if (mission) mission.Defeated(this);
            if (Heavy && mission && mission.KeepWreck(transform))
            {
                foreach (var shape in GetComponentsInChildren<Collider>()) shape.enabled = false;
                if (powerCore) powerCore.gameObject.SetActive(false);
                return;
            }
            if (combat && combat.enabled)
            {
                combat.Fall();
                body.GetComponent<Collider>().enabled=false;
                Destroy(gameObject,2.4f);
                return;
            }
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void Update()
        {
            if (entering || !Alive || training || !player || player.IsDead || MoonMission.CapturesInput || FieldTerminal.CapturesInput) return;
            if (mission && mission.HandlesMechCombat(this)) return;
            bool walkerTarget = mission.TargetWalker(out var hull);
            var defender = walkerTarget ? null : mission.RescueTarget(AimPoint,gameObject);
            Vector3 target = walkerTarget ? hull.position + Vector3.up*1.65f :
                defender ? defender.position + Vector3.up*1.25f : player.PlayerCamera.transform.position;
            Vector3 delta = target - AimPoint;
            Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            float speed = 0f;
            bool sees=true;
            if (Soldier)
            {
                bool alerted=Time.time<alertUntil;
                var origin=transform.position+Vector3.up*1.46f;
                var ray=target-origin;
                sees=InvasionCombatMotion.InGuardView(transform,ray.normalized,ray.magnitude,alerted,alerted ? 30 : 23)
                    && InvasionCombatMotion.ClearSight(transform,defender ? defender : player.transform,origin,ray.normalized,ray.magnitude,sight);
                seenFor=sees ? seenFor+Time.deltaTime : 0;
                if (sees)
                {
                    lastKnown=target;
                    alertUntil=Time.time+InvasionCombatMotion.AlertMemory;
                }
                else
                {
                    var search=alerted ? lastKnown : post + Vector3.right*(2*Mathf.Sin(Time.time*.65f+post.x));
                    flat=Vector3.ProjectOnPlane(search-transform.position,Vector3.up);
                }
            }
            if (flat.sqrMagnitude>.01f) transform.rotation=Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(flat),Time.deltaTime*(sees ? 540 : 300));
            var heading = TacticalMove(flat, sees);
            bool blocked = heading.sqrMagnitude > .01f && Physics.Raycast(AimPoint,heading,.8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            var wish = heading;
            if (wish.sqrMagnitude > .01f)
            {
                float stride=Heavy ? 1.6f : Soldier ? (Time.time<alertUntil ? 2f : 1.25f) : 2.8f;
                Vector3 move = wish * stride * Time.deltaTime;
                if (blocked && !Heavy && !flying)
                {
                    // Try both sides of cover without crossing an obstruction or walking off a ledge.
                    var side=Vector3.Cross(Vector3.up,wish);
                    if (Physics.Raycast(AimPoint,side,1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) side=-side;
                    blocked=Physics.Raycast(AimPoint,side,1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                        !Physics.Raycast(AimPoint+side,Vector3.down,3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    move=side*move.magnitude;
                }
                if (!blocked && !flying && MoonMission.OnLunarSurface(player))
                {
                    if (CityStreet.LocalGround(transform,transform.position+move,.6f,1.5f,out var ground))
                        move.y = ground.y-transform.position.y;
                    else blocked = true;
                }
                if (!blocked)
                {
                    transform.position += move;
                    speed = stride;
                }
            }
            TickSpecial(sees, delta.magnitude);
            if (Heavy) StepMech(speed);
            if (combat && speed>0) combat.Step(InvasionCombatMotion.Pose.Walk);
            if (motion) motion.SetLocomotion(speed);
            if (flying)
            {
                var position = transform.position;
                position.y = hoverHeight + Mathf.Sin(Time.time*2 + position.x)*.4f;
                transform.position = position;
            }
            if (Heavy)
            {
                health.Invincible = Time.time >= exposedUntil;
                if (powerCore) powerCore.localScale = Vector3.one*(health.Invincible ? .32f : .48f);
            }
            if (Time.time < nextShot || delta.magnitude > 30f || Soldier && (seenFor<InvasionCombatMotion.AcquireTime ||
                Vector3.Dot(transform.forward,flat.normalized)<.85f)) { aimUntil = 0f; return; }
            if (!Telegraph(ref target, defender)) return;
            nextShot = Time.time + .18f;
            bool contact = HellraizerPulse.FirstHit(AimPoint,delta.normalized,delta.magnitude+(defender ? -.05f : .3f),gameObject,out var hit);
            if (defender && contact)
            {
                defender=null;
                target=player.PlayerCamera.transform.position;
                delta=target-AimPoint;
                if (delta.magnitude>30) return;
                contact=HellraizerPulse.FirstHit(AimPoint,delta.normalized,delta.magnitude+.3f,gameObject,out hit);
            }
            if (!defender && (!contact || !hit.collider.transform.IsChildOf(walkerTarget ? hull : player.transform))) return;
            nextShot = Time.time + (Heavy ? 4.5f : 1.8f);
            if (Soldier)
            {
                if (combat) combat.Fire();
                report.PlayOneShot(report.clip,.52f);
                nextShot=Time.time+InvasionCombatMotion.GuardInterval;
                if (++burst==4) { burst=0; nextShot+=1.3f; Invoke(nameof(ReloadGuard),.24f); }
            }
            if (Heavy) exposedUntil = Time.time + 2.5f;
            HellraizerPulse.DrawArc(AimPoint, defender ? target : hit.point);
            if (defender) { mission.HitNaomi(Heavy ? 14 : 5); return; }
            if (walkerTarget)
            {
                mission.HitWalkerFromEscort(hit.point);
                return;
            }
            player.GetComponent<Health>().TakeDamage(Heavy ? 18f : 8f, gameObject);
        }
    }
}
