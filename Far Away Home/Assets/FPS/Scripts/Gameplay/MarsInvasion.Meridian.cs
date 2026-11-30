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
            // The cinematic prefab has failed visual wardrobe QA. Do not spawn it
            // until a verified dressed replacement is available.
            roseyAnalyst = Marker("Rosey intelligence terminal", Ground(MeridianPost + new Vector3(-2,0,-1.5f)));
            if (analysisComputer) analysisComputer.gameObject.SetActive(false);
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
                Announce("Flight recorder recovered · Return to the intelligence terminal and press E / X to upload it");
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
            var replacement = Resources.Load<GameObject>("WorldAdditions/rosey-uma");
            if (replacement)
            {
                var actor = Instantiate(replacement, roseyAnalyst, false);
                actor.transform.localPosition = Vector3.zero;
                actor.transform.localRotation = Quaternion.identity;
                foreach (var collider in actor.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                var animator = actor.GetComponentInChildren<Animator>();
                var profile = Resources.Load<RoseyKissSceneProfile>("RoseyKissScene");
                if (animator && !animator.runtimeAnimatorController && profile && profile.Idle)
                {
                    analystGraph = UnityEngine.Playables.PlayableGraph.Create("Rosey UMA idle");
                    var output = UnityEngine.Animations.AnimationPlayableOutput.Create(analystGraph, "Rosey", animator);
                    var clip = UnityEngine.Animations.AnimationClipPlayable.Create(analystGraph, profile.Idle);
                    output.SetSourcePlayable(clip);
                    analystGraph.Play();
                }
            }
            if (analysisComputer)
            {
                analysisComputer.position = analysisRoom.position + new Vector3(0,0,.65f);
                analysisComputer.gameObject.SetActive(true);
            }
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
                Speak("rosey_recorder_analysis", (roseyAnalyst && roseyAnalyst.childCount > 0) ? "Rosey" : "Rosey · remote briefing", AnalysisLine, false);
                subtitleUntil = Mathf.Max(subtitleUntil, Time.unscaledTime + 22f);
                storyCaptionUntil = subtitleUntil;
            }
            if (!analysisSpeaking || Time.unscaledTime < subtitleUntil) return;
            StopStoryDialogue();
            ReleaseCamera();
            mission.CompleteRecorderAnalysis();
            StartHomeEpilogue();
        }

        bool homeEpiloguePlayed;
        System.Collections.IEnumerator HomeEpilogue()
        {
            var profile = Resources.Load<RoseyKissSceneProfile>("RoseyKissScene");
            AtlantisFamilyTower tower = null;
            foreach (var candidate in FindObjectsByType<AtlantisFamilyTower>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (candidate.gameObject.name == "Glass Meridian Family Tower") { tower = candidate; break; }
            if (!tower || !profile || !profile.DressedPlayer || !may || !player || !player.PlayerCamera) yield break;
            var roof = tower.FloorOrigin(13);
            var returnPoint = roof + new Vector3(8f,.08f,-8f);
            if (!tower.EnsurePosition(returnPoint)) yield break;
            MovePlayer(returnPoint, Quaternion.identity);
            TakeCamera();
            var stage = new GameObject("A Moment of Peace");
            stage.transform.SetParent(transform, false);
            var max = Instantiate(profile.DressedPlayer, stage.transform);
            var maxime = Instantiate(may.gameObject, stage.transform);
            foreach (var actor in new[] { max, maxime })
            {
                foreach (var c in actor.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var b in actor.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    string ns = b.GetType().Namespace;
                    if (ns != null && (ns.StartsWith("FarAwayHome") || ns.StartsWith("Unity.FPS"))) b.enabled = false;
                }
                foreach (var agent in actor.GetComponentsInChildren<NavMeshAgent>(true)) agent.enabled = false;
                foreach (var audio in actor.GetComponentsInChildren<AudioSource>(true)) audio.enabled = false;
                foreach (var anim in actor.GetComponentsInChildren<Animator>(true)) anim.applyRootMotion = false;
                actor.SetActive(true);
            }
            max.transform.SetPositionAndRotation(roof + new Vector3(9f,0,-8f), Quaternion.Euler(0,-90,0));
            maxime.transform.SetPositionAndRotation(roof + new Vector3(7.5f,0,-8f), Quaternion.Euler(0,90,0));
            var lip = maxime.GetComponent<CompanionAudioLipSync>();
            if (lip) lip.enabled = true;
            var graph = PlayableGraph.Create("Home epilogue idle");
            foreach (var actor in new[] { max, maxime })
            {
                var animator = actor.GetComponentInChildren<Animator>();
                if (!animator || !profile.Idle) continue;
                var output = AnimationPlayableOutput.Create(graph, actor.name, animator);
                output.SetSourcePlayable(AnimationClipPlayable.Create(graph, profile.Idle));
            }
            graph.Play();
            try
            {
                yield return HomeFade(1f, .8f);
                yield return HomeCarArrival(tower, stage.transform, max.transform, maxime.transform);
                yield return HomeShower(roof, stage.transform, max, maxime);
                max.transform.SetPositionAndRotation(roof + new Vector3(9f,0,-8f), Quaternion.Euler(0,-90,0));
                maxime.transform.SetPositionAndRotation(roof + new Vector3(7.5f,0,-8f), Quaternion.Euler(0,90,0));
                HomeShot(maxime.transform, 2.8f);
                yield return HomeFade(0f, 1.2f);
                yield return new WaitForSecondsRealtime(3f);
                for (int line = 0; line < 12; line++)
                {
                    StopStoryDialogue();
                    HomeShot(line % 2 == 0 ? maxime.transform : max.transform, .85f);
                    switch (line)
                    {
                        case 0: Speak("", "Maxime", "That was one hell of a fight, Max. But it's time to relax tonight. Come on, get in the pool. Let's swim!", true, maxime.transform); break;
                        case 1: Speak("", "Maximus", "Yeah, it was a hell of a fight. I think my muscles could use some time to relax."); break;
                        case 2: Speak("", "Maxime", "Oh, come on. You survived an invasion, and now you're afraid of a little water?", true, maxime.transform); break;
                        case 3: Speak("", "Maximus", "Afraid? I'm just wondering where you get all that energy."); break;
                        case 4: Speak("", "Maxime", "What can I say? I love being alive.", true, maxime.transform); break;
                        case 5: Speak("", "Maximus", "You know, for a moment up there, I wasn't sure we'd make it home."); break;
                        case 6: Speak("", "Maxime", "But we did. And we're here, together. That's what matters.", true, maxime.transform); break;
                        case 7: Speak("", "Maximus", "I couldn't have done it without you, Maxime."); break;
                        case 8: Speak("", "Maxime", "I know. Especially with those flying skills of yours.", true, maxime.transform); break;
                        case 9: Speak("", "Maximus", "Oh, we're doing this again?"); break;
                        case 10: Speak("", "Maxime", "Come on, hero. The galaxy can wait until tomorrow.", true, maxime.transform); break;
                        case 11: Speak("", "Maximus", "For once, I think you're right."); break;
                    }
                    while (Time.unscaledTime < subtitleUntil + .4f) yield return null;
                }
                yield return HomeFade(1f, 1.1f);
                if (graph.IsValid()) graph.Destroy();
                yield return HomeSwim(tower, roof, max, maxime);
                yield return HomeFade(1f, 1.4f);
                stage.SetActive(false);
                ReleaseCamera();
                yield return HomeFade(0f, 1.4f);
            }
            finally
            {
                StopStoryDialogue();
                if (graph.IsValid()) graph.Destroy();
                if (stage) Destroy(stage);
                ReleaseCamera();
                homeFade = 0f;
                nextRaid = Time.time + 95f;
            }
        }

        float homeFade;

        System.Collections.IEnumerator HomeFade(float target, float duration)
        {
            float start = homeFade;
            float at = Time.unscaledTime;
            while (Time.unscaledTime - at < duration)
            {
                homeFade = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, (Time.unscaledTime-at)/duration));
                yield return null;
            }
            homeFade = target;
        }

        void DrawHomeFade()
        {
            if (homeFade <= 0f) return;
            var old = GUI.color;
            GUI.color = new Color(0,0,0,homeFade);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        System.Collections.IEnumerator HomeCarArrival(AtlantisFamilyTower tower, Transform stage, Transform max, Transform maxime)
        {
            MarsTwoSeatRover source = null;
            foreach (var rover in FindObjectsByType<MarsTwoSeatRover>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (rover.DriverSeat && rover.PassengerSeat && !rover.IsDriving) { source = rover; break; }
            if (!source) yield break;
            // Use a render-only copy, never move or board the live gameplay vehicle.
            var car = new GameObject("Cinematic home arrival car");
            car.transform.SetParent(stage, false);
            foreach (var mesh in source.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = mesh.GetComponent<MeshFilter>();
                if (!mesh.enabled || !filter || !filter.sharedMesh) continue;
                var part = new GameObject(mesh.name);
                part.transform.SetParent(car.transform, false);
                part.transform.localPosition = source.transform.InverseTransformPoint(mesh.transform.position);
                part.transform.localRotation = Quaternion.Inverse(source.transform.rotation)*mesh.transform.rotation;
                part.transform.localScale = mesh.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = mesh.sharedMaterials;
            }
            var home = tower.FloorOrigin(1) - new Vector3(0,99f,10f);
            var end = home + new Vector3(0,0,10f);
            var start = end + Vector3.forward * 22f;
            if (Physics.Raycast(end + Vector3.up*15f, Vector3.down, out var hit, 30f)) end.y = hit.point.y + source.GroundClearance;
            start.y = end.y;
            var rotation = Quaternion.LookRotation(end-start);
            car.transform.SetPositionAndRotation(start, rotation);
            var driver = source.transform.InverseTransformPoint(source.DriverSeat.position);
            var passenger = source.transform.InverseTransformPoint(source.PassengerSeat.position);
            max.SetParent(car.transform, false);
            maxime.SetParent(car.transform, false);
            max.localPosition = driver - Vector3.up*.85f;
            maxime.localPosition = passenger - Vector3.up*.85f;
            max.localRotation = maxime.localRotation = Quaternion.identity;
            if (cinema) cinema.transform.SetPositionAndRotation(start + new Vector3(6,3,7), Quaternion.LookRotation(new Vector3(-6,-2,-7)));
            yield return HomeFade(0f, 1.2f);
            float at = Time.unscaledTime;
            while (Time.unscaledTime-at < 10f)
            {
                float t = Mathf.SmoothStep(0,1,(Time.unscaledTime-at)/10f);
                car.transform.position = Vector3.Lerp(start,end,t);
                var focus = car.transform.position + Vector3.up*.6f;
                var offset = new Vector3(6,2.7f,5);
                if (cinema) cinema.transform.SetPositionAndRotation(focus+offset, Quaternion.LookRotation(-offset));
                yield return null;
            }
            max.SetParent(stage, true);
            maxime.SetParent(stage, true);
            max.SetPositionAndRotation(end + Vector3.right*2.2f - Vector3.up*source.GroundClearance, rotation);
            maxime.SetPositionAndRotation(end - Vector3.right*2.2f - Vector3.up*source.GroundClearance, rotation);
            max.gameObject.SetActive(true);
            maxime.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return HomeFade(1f, 1f);
            Destroy(car);
        }

        System.Collections.IEnumerator HomeShower(Vector3 roof, Transform stage, GameObject max, GameObject maxime)
        {
            // Dedicated shower prop at the tower bathroom; the gameplay shower is untouched.
            var shower = HomeCompanionShower.Create(stage, roof + new Vector3(12.55f,0,-21.7f), "Cinematic shower");
            if (!shower || !shower.StandingPoint) yield break;
            maxime.SetActive(false);
            max.transform.SetPositionAndRotation(shower.StandingPoint.position, shower.StandingPoint.rotation);
            var animator = max.GetComponentInChildren<Animator>();
            shower.RunWater(animator);
            HomeShot(max.transform, .85f);
            yield return HomeFade(0f, 1.2f);
            yield return new WaitForSecondsRealtime(12f);
            yield return HomeFade(1f, 1.2f);
            shower.StopWater();
            Destroy(shower.gameObject);
            maxime.SetActive(true);
        }

        System.Collections.IEnumerator HomeSwim(AtlantisFamilyTower tower, Vector3 roof, GameObject max, GameObject maxime)
        {
            CommunalPool pool = null;
            foreach (var candidate in tower.GetComponentsInChildren<CommunalPool>(true))
                if (candidate.gameObject.name == "Rooftop swimming pool") { pool = candidate; break; }
            if (!pool) yield break;
            var a = max.AddComponent<PoolActorSwimmer>();
            var b = maxime.AddComponent<PoolActorSwimmer>();
            a.Pool = b.Pool = pool;
            a.Phase = 0f;
            b.Phase = .45f;
            yield return null;
            float at = Time.unscaledTime;
            while (Time.unscaledTime-at < 17f)
            {
                var focus = (max.transform.position + maxime.transform.position)*.5f;
                var offset = Vector3.Lerp(new Vector3(4,3,5),new Vector3(12,9,13),Mathf.Clamp01((Time.unscaledTime-at)/17f));
                if (cinema) cinema.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                if (Time.unscaledTime-at < 1.2f) homeFade = 1f-Mathf.Clamp01((Time.unscaledTime-at)/1.2f);
                yield return null;
            }
        }

        void StartHomeEpilogue()
        {
            if (homeEpiloguePlayed) return;
            homeEpiloguePlayed = true;
            StartCoroutine(HomeEpilogue());
        }

        void HomeShot(Transform actor, float distance)
        {
            if (!cinema || !actor) return;
            var animator = actor.GetComponentInChildren<Animator>();
            var head = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            var focus = head ? head.position : actor.position + Vector3.up * 1.55f;
            var offset = actor.forward * distance + actor.right * .18f;
            cinema.fieldOfView = 45f;
            cinema.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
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
