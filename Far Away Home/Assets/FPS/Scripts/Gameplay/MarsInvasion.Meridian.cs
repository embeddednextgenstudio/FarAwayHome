using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.Animations;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        static readonly Vector3 MeridianPost = new(1032f, -5.83f, -64f);
        static readonly Vector3 MeridianWreck = new(1051f, -5.83f, -65f);
        Transform recorder;
        GameObject meridianSector;
        GameObject recorderVisual;
        Material recorderMaterial;
        bool cityRecoveryConfigured;
        Transform analysisComputer, roseyAnalyst;
        float analysisStart;
        PlayableGraph analystGraph;
        Transform analysisRoom;
        Material roomMaterial;
        bool analysisSpeaking;
        const string AnalysisLine = "These attackers are from earth and they may not be the last, it's the beginning of a massive campaign against our colonies on Mars. They seem to be after natural resources on Mars. If we don't stop them, they will destroy our planet, just like they did on earth.";

        internal bool OpeningActive => mission && phase != Phase.Patrol;

        internal bool TryGetOpeningCheckpoint(out Vector3 position, out Quaternion rotation)
        {
            position = phase == Phase.Portals && portalCheckpoint != Vector3.zero ? portalCheckpoint : battleStart;
            if (phase == Phase.CarrierDeck && carrierDeck) position = CarrierCheckpoint();
            if (phase == Phase.Runway && landingBoardingMarker) position = Ground(landingBoardingMarker.position);
            rotation = phase == Phase.CarrierDeck ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            return OpeningActive && battleStart != Vector3.zero;
        }

        void BeginMeridianRecovery()
        {
            if (cityRecoveryConfigured || !mission || !may) return;
            cityRecoveryConfigured = true;
            if (!group)
            {
                group = new GameObject("Glass Meridian opening recovery");
                group.transform.SetParent(transform, false);
            }

            var city = FindCity();
            if (city) city.SetActive(true);
            Physics.SyncTransforms();

            if (battleStart == Vector3.zero) battleStart = Ground(Opening);
            mayAI = may.GetComponent<MainHubFemaleSoldierCompanion>();
            mayAnimator = may.GetComponent<MainHubCompanionAnimatorDriver>();
            mayAgent = may.GetComponent<NavMeshAgent>();
            if (mayAgent) mayAgent.enabled = false;
            if (mayAI) mayAI.enabled = false;
            may.SetPositionAndRotation(Ground(MeridianPost), Quaternion.Euler(0, 90, 0));
            mayAnimator?.SetShooting(false);

            raidCenter = Ground(MeridianWreck);
            var wreckPoint = Marker("Downed pod cordon", raidCenter);
            var aidPoint = Marker("Maxime's emergency command post", Ground(MeridianPost));
            var post = Resources.Load<GameObject>("WorldAdditions/meridian-emergency-command-post");
            if (post)
            {
                var postPosition = Ground(new Vector3(1028f, -5.83f, -62f));
                Instantiate(post, postPosition, Quaternion.Euler(0f, 180f, 0f), city ? city.transform : transform);
            }
            var computer = Resources.Load<GameObject>("WorldAdditions/scifi-computer");
            if (computer)
            {
                var console = Instantiate(computer, group.transform);
                console.transform.position = Ground(MeridianPost + new Vector3(-2,0,0));
                analysisComputer = console.transform;
                foreach(var collider in console.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            }
            var profile = Resources.Load<RoseyKissSceneProfile>("RoseyKissScene");
            var roseyModel = profile ? profile.DressedRosey : null;
            if (roseyModel)
            {
                var actor = new GameObject("Rosey - intelligence specialist");
                actor.SetActive(false);
                actor.transform.SetParent(group.transform, false);
                actor.transform.position = Ground(MeridianPost + new Vector3(-2,0,-1.5f));
                var visual = Instantiate(roseyModel, actor.transform, false);
                ResortHumanMotion.PrepareVisual(visual);
                roseyAnalyst = actor.transform;
                if (analysisComputer)
                {
                    var facing = analysisComputer.position - roseyAnalyst.position;
                    facing.y = 0;
                    if (facing.sqrMagnitude > .01f) roseyAnalyst.rotation = Quaternion.LookRotation(facing);
                }
                actor.SetActive(true);
                var animator = visual.GetComponentInChildren<Animator>();
                if (animator && animator.avatar && animator.avatar.isValid && profile.Idle)
                {
                    animator.runtimeAnimatorController = null;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    analystGraph = PlayableGraph.Create("Rosey mission idle");
                    var idle = AnimationClipPlayable.Create(analystGraph, profile.Idle);
                    AnimationPlayableOutput.Create(analystGraph, "Rosey", animator).SetSourcePlayable(idle);
                    analystGraph.Play();
                }
            }
            else Debug.LogError("Mission 1: dressed Rosey model not found in Imported Options.");
            recorder = Marker("Earth military flight recorder", Ground(new Vector3(1047f, -5.83f, -62f)));
            MakeRecorder(recorder);
            recorderVisual.SetActive(false);

            attackers = new[]
            {
                SpawnEnemy("Earth holdout · guard", soldierModel, Ground(new Vector3(1046f, -5.96f, -68f)), 75f, 1.65f),
                SpawnEnemy("Earth holdout · squad leader", commanderModel, raidCenter, 100f, 1.78f),
                SpawnEnemy("Earth holdout · sentry", soldierModel, Ground(new Vector3(1039f, -5.96f, -62f)), 75f, 1.65f)
            };

            foreach (var hostile in attackers)
                hostile.Health.OnDie += mission.ReportMeridianHostileDefeated;
            mission.ConfigureMeridianRecovery(roseyAnalyst, aidPoint, wreckPoint, recorder, attackers.Length);
            mission.StageChanged += OnMeridianStageChanged;
            SetPhase(Phase.Recovery);
            Announce("Invasion · Clear the crash site and recover the flight recorder");
        }

        GameObject FindCity()
        {
            if (meridianSector) return meridianSector;
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var candidate in root.GetComponentsInChildren<Transform>(true))
                    if (candidate.name == "Glass Meridian World Sector")
                    {
                        meridianSector = candidate.gameObject;
                        return meridianSector;
                    }
            return null;
        }

        Transform Marker(string label, Vector3 at)
        {
            var point = new GameObject(label).transform;
            point.SetParent(group.transform, false);
            point.position = at;
            return point;
        }

        void MakeRecorder(Transform anchor)
        {
            var model = Resources.Load<GameObject>("WorldAdditions/flight-recorder");
            if (model)
            {
                var imported = Instantiate(model, anchor, false);
                imported.name = "MSFP-12-96 Flight recorder";
                foreach (var collider in imported.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                var renderers = imported.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    float extent = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                    if (extent > .001f) imported.transform.localScale *= .65f / extent;
                    bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    imported.transform.position += anchor.position + Vector3.up * (bounds.extents.y + .035f) - bounds.center;
                }
                recorderVisual = imported;
                return;
            }
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = "Flight recorder";
            item.transform.SetParent(anchor, false);
            item.transform.localPosition = new Vector3(0f, .27f, 0f);
            item.transform.localRotation = Quaternion.Euler(0, 18f, -7f);
            item.transform.localScale = new Vector3(.52f, .25f, .35f);
            item.GetComponent<Collider>().enabled = false;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader)
            {
                recorderMaterial = new Material(shader) { color = new Color(.13f, .63f, .79f) };
                recorderMaterial.EnableKeyword("_EMISSION");
                recorderMaterial.SetColor("_EmissionColor", new Color(.12f, .71f, 1.1f));
                item.GetComponent<Renderer>().sharedMaterial = recorderMaterial;
            }
            recorderVisual = item;
        }

        void TickMeridianRecovery()
        {
            if (mission && mission.CurrentStage == HomecomingMission.Stage.RecorderAnalysis)
            {
                TickRecorderAnalysis();
                return;
            }
            if (!mission || !player || player.IsDead || mission.CurrentStage != HomecomingMission.Stage.ClearStation)
            {
                if (streetBattle) RetireStreetBattle();
                return;
            }
            if (!streetBattle) BeginStreetBattle();
            if (!MayInPickup)
            {
                BeginMayCombatMotion();
                TickMayFootwork();
                Support(may, true);
            }
            RaiseResidentAlarm();
            TickStreetBattle();
            TickAttackers(may);
        }

        void OnMeridianStageChanged(HomecomingMission.Stage stage)
        {
            if (stage == HomecomingMission.Stage.RetrieveCore)
            {
                EndMayCombatMotion();
                if (recorderVisual) recorderVisual.SetActive(true);
                Speak(null, "Maxime", "Look at the routing log. The orders came from Earth, but a relay on Mars let the fleet through. We need to get this to command.", true);
                TakeCamera();
                SetPhase(Phase.RecorderReveal);
                TickRecorderReveal(0f, false);
            }
            else if (stage == HomecomingMission.Stage.Debrief)
            {
                if (recorderVisual) recorderVisual.SetActive(false);
                Announce("Flight recorder recovered · Return to Rosey and press E / X to hand it over");
            }
            else if (stage == HomecomingMission.Stage.RecorderAnalysis)
            {
                BuildAnalysisRoom();
                analysisStart = Time.unscaledTime;
                analysisSpeaking = false;
                if (!cinema) TakeCamera();
                SetPhase(Phase.RecorderAnalysis);
                if (roseyAnalyst && analysisComputer)
                {
                    var direction = analysisComputer.position - roseyAnalyst.position;
                    direction.y = 0;
                    if (direction.sqrMagnitude > .01f) roseyAnalyst.rotation = Quaternion.LookRotation(direction);
                    if (recorderVisual)
                    {
                        recorderVisual.transform.position = analysisComputer.position + Vector3.up * 1.05f;
                        recorderVisual.SetActive(true);
                    }
                }
            }
            else if (stage == HomecomingMission.Stage.Complete)
            {
                mission.StageChanged -= OnMeridianStageChanged;
                RestoreMayInMeridian();
                SetPhase(Phase.Patrol);
                Announce("MISSION 1 COMPLETE · Flight recorder delivered to Rosey");
                nextRaid = Time.time + 95f;
                if (analystGraph.IsValid()) analystGraph.Destroy();
                if (roomMaterial) Destroy(roomMaterial);
                if (group) Destroy(group);
                group = null;
            }
        }

        void BuildAnalysisRoom()
        {
            if (!roseyAnalyst) return;
            analysisRoom = new GameObject("Intelligence briefing room").transform;
            analysisRoom.SetParent(group.transform, false);
            analysisRoom.position = new Vector3(1032, 350, -64);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader) roomMaterial = new Material(shader) { color = new Color(.22f,.28f,.34f) };
            void Panel(string label, Vector3 pos, Vector3 size)
            {
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = label; panel.transform.SetParent(analysisRoom,false);
                panel.transform.localPosition = pos; panel.transform.localScale = size;
                if (roomMaterial) panel.GetComponent<Renderer>().sharedMaterial = roomMaterial;
            }
            Panel("Floor",new Vector3(0,-.15f,0),new Vector3(8,.3f,8));
            Panel("Ceiling",new Vector3(0,3.4f,0),new Vector3(8,.2f,8));
            Panel("Rear wall",new Vector3(0,1.65f,-4),new Vector3(8,3.5f,.2f));
            Panel("Front wall",new Vector3(0,1.65f,4),new Vector3(8,3.5f,.2f));
            Panel("Left wall",new Vector3(-4,1.65f,0),new Vector3(.2f,3.5f,8));
            Panel("Right wall",new Vector3(4,1.65f,0),new Vector3(.2f,3.5f,8));
            var lamp = new GameObject("Briefing key light").AddComponent<Light>();
            lamp.transform.SetParent(analysisRoom,false); lamp.transform.localPosition = new Vector3(0,2.9f,1);
            lamp.type = LightType.Point; lamp.range = 10; lamp.intensity = 4; lamp.color = new Color(.85f,.93f,1);
            roseyAnalyst.position = analysisRoom.position + new Vector3(0,0,-.8f);
            if (analysisComputer) analysisComputer.position = analysisRoom.position + new Vector3(0,0,.65f);
        }

        void TickRecorderAnalysis()
        {
            if (!cinema) TakeCamera();
            if (player && player.PlayerCamera) player.PlayerCamera.enabled = false;
            if (cinema) { cinema.enabled = true; cinema.depth = 100f; cinema.targetTexture = null; }
            float elapsed = Time.unscaledTime - analysisStart;
            if (cinema && roseyAnalyst)
            {
                Vector3 focus = roseyAnalyst.position + Vector3.up * 1.35f;
                if (elapsed < 3f && analysisComputer) focus = Vector3.Lerp(focus, analysisComputer.position + Vector3.up, .5f);
                Vector3 offset = roseyAnalyst.forward * Mathf.Lerp(3.2f, 1.8f, Mathf.Clamp01(elapsed/20f)) + roseyAnalyst.right * 1.4f + Vector3.up * .45f;
                cinema.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
            }
            if (!analysisSpeaking && elapsed >= 3f)
            {
                analysisSpeaking = true;
                Speak("rosey_recorder_analysis", "Rosey", AnalysisLine, true, roseyAnalyst);
                subtitleUntil = Mathf.Max(subtitleUntil, Time.unscaledTime + 22f);
                storyCaptionUntil = subtitleUntil;
            }
            if (!analysisSpeaking || Time.unscaledTime < subtitleUntil) return;
            StopStoryDialogue();
            ReleaseCamera();
            mission.CompleteRecorderAnalysis();
        }

        void RestoreMayInMeridian()
        {
            if (!may || !mayAgent || !mayAgentEnabled) return;
            var filter = new NavMeshQueryFilter { agentTypeID = mayAgent.agentTypeID, areaMask = mayAgent.areaMask };
            if (!NavMesh.SamplePosition(may.position, out var ground, 2.2f, filter)) return;
            may.position = ground.position;
            mayAgent.enabled = true;
            if (mayAI && mayAgent.isOnNavMesh) mayAI.enabled = mayAIEnabled;
        }

        void TickRecorderReveal(float elapsed, bool skip)
        {
            if (cinema && recorder)
            {
                var focus = recorder.position + Vector3.up * .5f;
                float dolly = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 4.25f));
                var offset = Vector3.Lerp(new Vector3(-6.1f, 2.25f, -2.2f), new Vector3(-2.5f, 1.45f, -1.6f), dolly);
                SetStreetFlightCamera(focus, offset);
            }
            if (elapsed < 4.25f && (!skip || elapsed < .9f)) return;
            ReleaseCamera();
            SetPhase(Phase.Recovery);
        }

        void ReleaseCityRecovery()
        {
            if (mission) mission.StageChanged -= OnMeridianStageChanged;
            if (analystGraph.IsValid()) analystGraph.Destroy();
            if (roomMaterial) Destroy(roomMaterial);
            if (recorderMaterial) Destroy(recorderMaterial);
        }
    }
}
