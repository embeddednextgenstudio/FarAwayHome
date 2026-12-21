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
        public enum Phase { Briefing, Patrol, PatrolFight, Landing, Market, Naomi, Gift, Training, Intel, Guards, Bots, Mech, Launch, Escape, Debrief, Departure, MarsLanding, Surface, MarketReturn }
        [Serializable]
        public sealed class Checkpoint
        {
            public Phase phase;
            public bool highAlert, giftReceived, ledgerReceived;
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
            current && current.player == actor && current.checkpoint?.phase is Phase.Surface or Phase.Launch;

        internal static bool InFlight => current && current.flyingMission;
        internal static bool AwayFromMars => current && current.checkpoint != null && !current.OnMars;
        public static bool CapturesInput => current && (current.modal || current.flyingMission || current.cyclingGate);
        internal Checkpoint SavedCheckpoint => checkpoint;
        internal Vector3 ReturnPosition => checkpoint.marsPosition;
        internal Quaternion ReturnRotation => checkpoint.marsRotation;
        bool OnMars => checkpoint.phase is Phase.Briefing or Phase.Departure or Phase.Debrief;

        internal void Begin(FreeRoamSession owner, Transform entrance, Checkpoint saved)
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
                OpenBriefing();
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
            checkpoint.phase = phase;
            fadeStarted = Time.unscaledTime;
            ClearDistrict();
            player.RequiresSpacesuit = phase is Phase.Surface or Phase.Launch || savedSpacesuitRequirement;
            SetLunarPresentation(!OnMars);
            if (phase == Phase.Briefing) { OpenBriefing(); return; }
            if (phase == Phase.Departure)
            {
                BuildMarsDeparture();
                session.SaveNow();
                return;
            }
            if (phase == Phase.Debrief)
            {
                Vector3 landing = new(-168.5f,-13.2f,60f);
                if (CityStreet.LocalGround(player.transform, landing, 3f, 6f, out var surface)) landing = surface;
                session.TravelOnMars(landing, Quaternion.identity);
                var entrance = PrisonVossOutpost.Build(session.gameObject.scene, player, session);
                objective = entrance ? entrance.parent.Find("Briefing Anchor/Dr. Voss") : null;
                if (!objective) objective = entrance;
                dialogueActor = objective != entrance ? objective : null;
                SetInteraction("Deliver Naomi's ledger to Voss", () =>
                    ShowModal("VOSS  The ledger is genuine. It shows a network, not Kron's current position. The alien connection needs verification.\n\nMAXIME  He wants to decide who gets to live free.\n\nMAXIMUS  Then we make sure he doesn't.", "Archive ledger and complete mission"), objective, 5f);
                Say("Safe landing on Mars. Deliver the evidence to Voss.");
                session.SaveNow();
                return;
            }

            if (phase is Phase.Patrol or Phase.PatrolFight or Phase.Escape or Phase.Landing or Phase.MarsLanding)
            {
                BeginFlight(phase);
                session.SaveNow();
                return;
            }

            if (phase is Phase.Surface or Phase.Launch)
            {
                BuildLunarSurface(phase == Phase.Launch);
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
                    Say("KAI  Someone paid for extra security. Keep the residents out of this.");
                    SpawnWave(checkpoint.highAlert ? 5 : 2, "Private security", false);
                    Terminal("Enter Naomi's workshop", Phase.Naomi);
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
                    Merchant("Review Naomi's ledger", () => ShowModal(LedgerBriefing, "Transmit evidence"));
                    break;
                case Phase.Guards:
                case Phase.Bots:
                case Phase.Mech:
                    BeginFreightWave(phase);
                    break;
                case Phase.Launch:
                    Say("VOSS  I've received the first transmission. The return route is marked.");
                    Terminal("Board the formation and launch", Phase.Escape);
                    break;
            }
            session.SaveNow();
        }

        void BeginFreightWave(Phase phase)
        {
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
                Say("MAXIME  Clear the adds and hit the mech's power core during its recovery.");
                SpawnWave(2, "Mech support bot", true);
                float z = player.transform.position.z - LunarOrigin.z > 7 ? -12 : 15;
                Spawn("Security mech", new Vector3(0, 0, z), false, false, true);
                Terminal("Restore landing pad power", Phase.Launch);
            }
        }

        static bool IsCombat(Phase phase) => phase is Phase.PatrolFight or Phase.Market or Phase.Training or
            Phase.Guards or Phase.Bots or Phase.Mech or Phase.Escape;

        void Terminal(string text, Phase next, bool optional = false)
        {
            objective = new GameObject(text).transform;
            objective.SetParent(district, false);
            bool returning = checkpoint.phase == Phase.MarketReturn;
            objective.localPosition = new Vector3(0, 1.2f, returning ? -25.6f : 22);
            if (returning) objective.localRotation = Quaternion.Euler(0,180,0);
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
                () => this && checkpoint.phase == expected && !player.IsDead && !modal && (optional || hostiles.Count == 0),
                () => Enter(next), requiresFocus: false, useOnPress: true);
        }

        void OfferHellraizer()
        {
            Say("Naomi has prepared three Hellraizers at no cost.");
            Merchant("Accept Hellraizer", () => ShowModal("NAOMI  Three Hellraizers. One for each of you. No charge. They regenerate their charge, so you won't run out of ammo. Keep an eye on heat.\n\nMAXIME  We'll put them to good use.", "Accept and equip"));
        }

        const string LedgerBriefing = "NAOMI  Kron talks about one government for Earth. Whoever controls water, food, fuel and minerals controls the people. There are rumors of non-human help, but nobody knows who or what they want.\n\nKAI  Earth's governments are gone. There's no united force to stop him.\n\nMAXIME  Mars and the other colonies have their own societies. We won't surrender our freedom.\n\nVOSS  Send the signed sales ledger and suspicious shipment routing record. The alien claim needs verification.";

        void Merchant(string title, Action use)
        {
            var counter = checkpoint.phase == Phase.Gift && objective ? objective : Block("Naomi's workbench", new Vector3(0, .55f, 19), new Vector3(5, 1.1f, 1.5f), dark);
            var settings = Resources.Load<HomeUmaCompanionSettings>("CompanionDesigner/UMA Options");
            if (settings && settings.FemaleModel)
            {
                if (!naomiRoot)
                {
                    naomiRoot = new GameObject("Naomi · weapons engineer").transform;
                    naomiRoot.SetParent(transform,false);
                    naomiRoot.position = LunarOrigin + new Vector3(0,0,20.5f);
                    var model = Instantiate(settings.FemaleModel,naomiRoot,false);
                    var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
                    naomiAppearance = model.GetComponent<HomeUmaCompanion>();
                    if (!naomiAppearance) naomiAppearance = model.AddComponent<HomeUmaCompanion>();
                    naomiAppearance.Configure(settings,cast ? cast.CarrierIdle : null,false,hideUntilReady:true);
                    naomiAppearance.Queue(new HomeCompanionDesign
                    {
                        Name = "Naomi", UmaSkin = 6, UmaHair = 1, UmaFace = 2, HairColor = 0,
                        Outfit = 0, Height = .98f, Build = 1.04f, ShapeVersion = 1
                    },null);
                    naomiRoot.rotation = Quaternion.LookRotation(Vector3.back);
                }
                naomiRoot.gameObject.SetActive(true);
                dialogueActor = naomiRoot;
            }
            else dialogueActor = Actor("Naomi", new Vector3(0, 0, 20.5f), "HelixResidents/Valentine", amber);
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
            objective = new GameObject("Fly to the Moon to meet Naomi").transform;
            objective.SetParent(district, false);
            objective.localPosition = new Vector3(0, .65f, -4);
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
            SetInteraction("Board the fighter and launch", () => Enter(Phase.Patrol), objective, 4f);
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
                ApplySurface(stone,cast.ConcreteAlbedo,cast.ConcreteNormal,7f);
            }
            Block("Pressure floor", new Vector3(0,-.55f,0), new Vector3(34,1,55), steel);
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
            Block("Forward pressure wall", new Vector3(0,4,27), new Vector3(34,9,.8f), dark);
            for (int z = -22; z <= 22; z += 11)
            {
                Block("Overhead service beam", new Vector3(0,7.8f,z), new Vector3(33,.6f,.55f), steel);
                Block("Deck marker", new Vector3(0,.01f,z), new Vector3(1,.035f,3.8f), cyan);
                var light = new GameObject("Ceiling luminaire").AddComponent<Light>();
                light.transform.SetParent(district, false);
                light.transform.localPosition = new Vector3(0,7.1f,z);
                light.type = LightType.Point;
                light.color = Color.Lerp(Color.white, checkpoint.highAlert ? Color.red : Color.cyan,.25f);
                light.range = 18; light.intensity = 3.8f;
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
                    Block("Market stall canopy", new Vector3(-12,3.5f,z), new Vector3(5,.25f,3), amber);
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

        Material MakeMaterial(string title, Color color, bool glow = false)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = title };
            material.color = color;
            if (glow) { material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor", color * 2f); }
            materials.Add(material);
            return material;
        }

        static void ApplySurface(Material material, Texture2D albedo, Texture2D normal, float tiling)
        {
            if (albedo) { material.SetTexture("_BaseMap",albedo); material.SetTextureScale("_BaseMap",Vector2.one*tiling); }
            if (normal)
            {
                material.SetTexture("_BumpMap",normal);
                material.SetTextureScale("_BumpMap",Vector2.one*tiling);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Metallic",.42f);
            material.SetFloat("_Smoothness",.36f);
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

        void Sign(string title, Vector3 point)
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
            text.fontSize = 48; text.characterSize = .09f; text.color = Color.cyan;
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

        void BuildParty()
        {
            kai = Actor("Kai", new Vector3(2,0,-19), "HelixResidents/Gio", cyan);
            if (kai && kai.childCount > 0)
                FAHPlayerSpacesuit.AttachOpenHelmet(kai.GetChild(0).gameObject, new Color(.15f,.26f,.30f), new Color(.26f,.78f,.80f),permitClosedFallback:true);
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            max = cast && cast.Mara ? DisplayModel(cast.Mara, "Maxime", new Vector3(-2,0,-19), 1.8f).transform :
                Actor("Maxime", new Vector3(-2,0,-19), "", cyan);
            if (cast && cast.Mara) AnimateHuman(max, "Maxime");
            if (max && max.childCount > 0)
                FAHPlayerSpacesuit.AttachOpenHelmet(max.GetChild(0).gameObject, new Color(.22f,.27f,.34f), new Color(.78f,.42f,.25f),permitClosedFallback:true);
            foreach (var actor in new[] { kai, max })
            {
                // A second cel pass redraws the exposed skins at the same depth as the
                // original face. Keep the suit and expression meshes in one render pass.
                foreach (var cel in actor.GetComponentsInChildren<HeroCelLighting>(true)) cel.enabled = false;
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skin.updateWhenOffscreen = true;
            }
            if (checkpoint.giftReceived)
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
            FAHArmoryPresentation.Build(grip, "Hellraizer");
        }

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
                if (cast) prefab = cast.Guard;
            }
            if (prefab)
            {
                var visual = DisplayModel(prefab, title + " model", point, heavy ? 3.2f : flying || training ? 1.2f : 1.8f);
                visual.transform.SetParent(obj.transform, true);
                if (!heavy && !flying && !training) AnimateHuman(visual.transform, "Guard");
                if (visual.GetComponentsInChildren<Renderer>().Length > 0) body.GetComponent<Renderer>().enabled = false;
            }
            if (heavy)
            {
                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "Exposed power core";
                core.transform.SetParent(obj.transform,false);
                core.transform.localPosition = new Vector3(0f,1.8f,1.35f);
                core.transform.localScale = Vector3.one*.55f;
                core.GetComponent<Renderer>().sharedMaterial = cyan;
                core.AddComponent<Damageable>();
            }
            var hp = obj.AddComponent<Health>();
            hp.MaxHealth = heavy ? 340f : training ? 24f : 68f;
            hp.Restore(hp.MaxHealth);
            body.AddComponent<Damageable>();
            var hostile = obj.AddComponent<MoonHostile>();
            hostile.Initialize(this, player, hp, flying, training, heavy, body.transform);
            hostiles.Add(hostile);
        }

        internal void Defeated(MoonHostile hostile)
        {
            if (!hostiles.Remove(hostile) || hostiles.Count != 0) return;
            if (checkpoint.phase is Phase.Guards or Phase.Bots)
            {
                reinforcementAt = Time.time + 3f;
                Say(checkpoint.phase == Phase.Guards ? "Incoming drones · take cover" : "Heavy lift active · clear the central aisle");
            }
        }

        internal void RetryCheckpoint()
        {
            if (checkpoint == null) return;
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
            UpdateLunarLife();
            if (OnLunarSurface(player)) UpdateSurfaceDoors();
            if (moonProjection) moonProjection.Rotate(Vector3.up, 16f * Time.deltaTime);
            if (modal)
            {
                var key = Keyboard.current; var pad = Gamepad.current;
                if (key?.upArrowKey.wasPressedThisFrame == true || key?.downArrowKey.wasPressedThisFrame == true ||
                    pad?.dpad.up.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
                    choice = prompt == null ? 0 : 1 - choice;
                if (key?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true) Choose(choice);
                else if (flightPaused && (key?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)) Choose(0);
                return;
            }
            if (flyingMission) { UpdateFlight(); return; }
            if (FieldTerminal.CapturesInput || Time.timeScale <= 0f) return;
            if (!OnMars && district)
            {
                if (reinforcementAt > 0 && Time.time >= reinforcementAt && !player.IsDead)
                {
                    BeginFreightWave(checkpoint.phase == Phase.Guards ? Phase.Bots : Phase.Mech);
                    session.SaveNow();
                }
                bool outdoors = checkpoint.phase is Phase.Surface or Phase.Launch;
                var local = player.transform.position - LunarOrigin;
                if (outdoors)
                {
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
                else if (local.sqrMagnitude > 85f*85f)
                    session.MoveMoonPlayer(LunarOrigin + new Vector3(0,.1f,-21), Quaternion.identity);
                Follow(kai, 1.8f); Follow(max, -1.8f);
                if (checkpoint.phase != Phase.Training && Time.time >= allyShotAt)
                {
                    allyShotAt = Time.time + 1.4f;
                    SupportFire(kai);
                    SupportFire(max);
                }
            }
        }

        void Follow(Transform ally, float side)
        {
            if (!ally || player.IsDead) return;
            if (CityStreet.LocalGround(ally, ally.position, .25f, .8f, out var foot))
                ally.position = foot;
            // Maintain a stable position while the player turns or jumps. Only move toward
            // a grounded, unobstructed target; avoid walking through counters and walls.
            Vector3 offset = Vector3.ProjectOnPlane(player.transform.position - ally.position, Vector3.up);
            if (offset.sqrMagnitude < 3.5f * 3.5f)
            {
                if (ally.TryGetComponent<PenalColonyActor>(out var idle)) idle.SetLocomotion(0f);
                return;
            }
            // Follow the direction of travel, independent of camera yaw. Try short detours
            // around stalls and keep both companions on their own side of the path.
            var other = ally == kai ? max : kai;
            var previous = ally.position;
            Vector3 direction = offset.normalized;
            Vector3 lateral = Vector3.Cross(Vector3.up, direction);
            Vector3 goal = offset - direction * 2.5f + lateral * side;
            if (other && (other.position - previous).sqrMagnitude < 1.5f)
                goal += lateral * side;
            float stride = Mathf.Min(goal.magnitude, (offset.magnitude > 9 ? 8f : 3.8f) * Time.deltaTime);
            for (int i = 0; i < 5; i++)
            {
                float angle = ((i+1)/2) * 42f * (i%2 == 0 ? -1 : 1) * Mathf.Sign(side);
                Vector3 next = previous + Quaternion.AngleAxis(angle, Vector3.up) * goal.normalized * stride;
                if (!CityStreet.LocalGround(ally, next, .4f, .8f, out var grounded) || !CityStreet.ClearBody(ally, grounded)) continue;
                ally.position = grounded;
                break;
            }
            Vector3 step = Vector3.ProjectOnPlane(ally.position - previous, Vector3.up);
            if (ally.TryGetComponent<PenalColonyActor>(out var motion))
                motion.SetLocomotion(step.sqrMagnitude > .00001f ? 3f : 0f);
            if (step.sqrMagnitude > .00001f)
                ally.rotation = Quaternion.RotateTowards(ally.rotation, Quaternion.LookRotation(step), 360f * Time.deltaTime);
        }

        void SupportFire(Transform ally)
        {
            if (!ally || player.IsDead || !IsCombat(checkpoint.phase)) return;
            Vector3 start = ally.position + Vector3.up * 1.3f;
            foreach (var target in hostiles.ToArray())
            {
                if (!target || !target.Alive) continue;
                Vector3 delta = target.AimPoint - start;
                if (delta.magnitude > 19f || !HellraizerPulse.FirstHit(start, delta.normalized, delta.magnitude + .3f,
                    ally.gameObject, out var hit) || hit.collider.GetComponentInParent<MoonHostile>() != target) continue;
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
                    checkpoint.ledgerReceived = true; Enter(Phase.Guards); break;
                case Phase.Debrief:
                    if (checkpoint.ledgerReceived && checkpoint.giftReceived) Finish(true);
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

        void ClearDistrict()
        {
            StopNarration();
            StopFlight();
            dialogueActor = null;
            reinforcementAt = 0f;
            hostiles.Clear();
            surfaceDoors.Clear();
            cyclingGate = false;
            moonProjection = null;
            foreach (var mesh in terrainMeshes) if (mesh) Destroy(mesh);
            terrainMeshes.Clear();
            lunarTraffic.Clear();
            marketResidents.Clear();
            if (naomiRoot) naomiRoot.gameObject.SetActive(false);
            if (district) { district.gameObject.SetActive(false); Destroy(district.gameObject); }
            foreach (var material in materials) if (material) Destroy(material);
            materials.Clear();
            convertedMaterials.Clear();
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
                item.actor.localRotation = Quaternion.LookRotation((item.end-item.start)*Mathf.Sign(Mathf.Cos(phase)));
                if (item.actor.TryGetComponent<PenalColonyActor>(out var motion)) motion.SetLocomotion(Mathf.Abs(Mathf.Cos(phase))*1.6f);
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
                    var start = new Vector3(side*10,0,z);
                    var resident = Actor("Market civilian " + i,start,i%2 == 0 ? "HelixResidents/Valentine" : "Genesis/Scientist",steel);
                    marketResidents.Add((resident,start,start+Vector3.forward*3,i*1.1f));
                    if (cargo) DisplayModel(cargo,"Merchant supplies",new Vector3(side*13,1.2f,z),.7f);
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
                for (int z = -18; z < 20; z += 9)
                {
                    if (cargo) DisplayModel(cargo,"Freight cargo",new Vector3(-6,2,z),1.2f);
                    if (cargo) DisplayModel(cargo,"Freight cargo",new Vector3(7,2.6f,z+3),1f);
                    Block("Drone charging station",new Vector3(13,1.4f,z),new Vector3(2.4f,2.8f,1.5f),steel);
                }
                var gate = Resources.Load<GameObject>("WorldAdditions/AirlockVisuals/Door");
                if (gate) DisplayModel(gate, "Freight access door", new Vector3(0, 0, 26.4f), 4.8f);
                if (computer) DisplayModel(computer,"Freight gate controls",new Vector3(3,0,22),1.3f);
            }
        }

        void OnDestroy()
        {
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
            if (checkpoint == null || !player || FieldTerminal.CapturesInput) return;
            panelStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.UpperLeft, wordWrap = true, padding = new RectOffset(14,14,10,10) };
            labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true, normal = { textColor = Color.white } };
            var objectiveText = checkpoint.phase switch
            {
                Phase.Departure => "Board your jet",
                Phase.Surface => "Reach the industrial market",
                Phase.Market => "Find Naomi",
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
            if (reinforcementAt > 0) objectiveText = "Reinforcements inbound";
            else if (IsCombat(checkpoint.phase) && hostiles.Count > 0) objectiveText += " · " + hostiles.Count + " hostiles remaining";
            var objRect=ReadableGameText.Objective(Screen.width,Screen.height);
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
            if (!modal && checkpoint.phase == Phase.Mech)
            {
                var mech = hostiles.Find(target => target && target.Heavy);
                if (mech)
                    GUI.Box(new Rect(18,240,380,72), "SECURITY MECH  ·  " + Mathf.CeilToInt(mech.HullRatio*100f) + "%\n" +
                        (mech.Shielded ? "POWER CORE SEALED" : "POWER CORE EXPOSED"), panelStyle);
            }
            if (objective && !modal && (!IsCombat(checkpoint.phase) || hostiles.Count == 0 || checkpoint.phase == Phase.Training))
            {
                float distance = Vector3.Distance(player.transform.position, objective.position);
                GUI.Label(new Rect(28, objRect.yMax+4, 470, 50), objective.name + " · " + Mathf.RoundToInt(distance) + " m", labelStyle);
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
            bool cinematic = !string.IsNullOrEmpty(spokenLine) && !flightPaused;
            float w = Mathf.Min(Screen.width*.85f, 800);
            int buttons = prompt == null ? 1 : 2;
            var content = new GUIContent(cinematic ? spokenLine : dialogue);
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

    public sealed class MoonHostile : MonoBehaviour
    {
        MoonMission mission;
        PlayerCharacterController player;
        Health health;
        bool flying, training;
        Transform body;
        float nextShot, exposedUntil;
        float hoverHeight;
        Transform powerCore;
        public bool Heavy { get; private set; }
        internal bool Shielded => health && health.Invincible;
        internal float HullRatio => health ? health.GetRatio() : 0f;
        public bool Alive => health && health.CurrentHealth > 0 && gameObject.activeInHierarchy;
        public Vector3 AimPoint => body.position;

        internal void Initialize(MoonMission owner, PlayerCharacterController target, Health hp, bool air, bool practice, bool heavy, Transform visual)
        {
            mission = owner; player = target; health = hp; flying = air; training = practice; Heavy = heavy; body = visual;
            hoverHeight = transform.position.y;
            if (heavy) powerCore = transform.Find("Exposed power core");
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

        void OnDefeat()
        {
            if (mission) mission.Defeated(this);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void Update()
        {
            if (!Alive || training || !player || player.IsDead || MoonMission.CapturesInput || FieldTerminal.CapturesInput) return;
            Vector3 target = player.PlayerCamera.transform.position;
            Vector3 delta = target - AimPoint;
            Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            float speed = 0f;
            if (flat.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(flat);
            bool blocked = Physics.Raycast(AimPoint,flat.normalized,.8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if (flat.magnitude > (Heavy ? 9f : 5f))
            {
                Vector3 move = flat.normalized * (Heavy ? 1.6f : 2.8f) * Time.deltaTime;
                if (blocked && !Heavy && !flying)
                {
                    // Try both sides of cover without crossing an obstruction or walking off a ledge.
                    var side=Vector3.Cross(Vector3.up,flat.normalized);
                    if (Physics.Raycast(AimPoint,side,1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) side=-side;
                    blocked=Physics.Raycast(AimPoint,side,1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                        !Physics.Raycast(AimPoint+side,Vector3.down,3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    move=side*move.magnitude;
                }
                if (!blocked)
                {
                    transform.position += move;
                    speed = Heavy ? 1.6f : 2.8f;
                }
            }
            var motion = GetComponentInChildren<PenalColonyActor>();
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
                if (powerCore) powerCore.localScale = Vector3.one*(health.Invincible ? .42f : .65f);
            }
            if (Time.time < nextShot || delta.magnitude > 30f) return;
            nextShot = Time.time + .18f;
            if (!HellraizerPulse.FirstHit(AimPoint, delta.normalized, delta.magnitude + .3f, gameObject, out var hit) ||
                !hit.collider.transform.IsChildOf(player.transform)) return;
            nextShot = Time.time + (Heavy ? 4.5f : 1.8f);
            if (Heavy) exposedUntil = Time.time + 2.5f;
            HellraizerPulse.DrawArc(AimPoint, hit.point);
            player.GetComponent<Health>().TakeDamage(Heavy ? 13f : 5f, gameObject);
        }
    }
}
