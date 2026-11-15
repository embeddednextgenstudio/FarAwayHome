using System;
using System.Linq;
using FarAwayHome.LivingWorld;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class FAHLivingWorldNPCManager : EditorWindow
{
    const string LivingRoot = "FAH_LivingWorld_NPCs";
    const string PilotZones = "V2 Pilot Destinations";
    const string Generated = "Assets/FAHLivingWorldV2Generated";
    static readonly string[] Fields = {
        "EnableRoutineV2", "PersistentId", "DisplayName", "Profession", "Traits", "Home", "Workplace",
        "PreferredSocialLocation", "Schedule", "Clock", "PilotNavigation", "WalkSpeed", "ArrivalDistance",
        "SocialDistance", "DetailedSimulationRadius", "EnableSocializing", "EnableNightlife", "CanTalkToPlayer",
        "ReactToDanger", "SecurityRole", "WalkingParameter", "SocialTrigger", "DanceTrigger", "SitTrigger"
    };

    FAHLivingWorldAgent agent;
    Vector2 scroll;

    [MenuItem("Tools/Far Away Home/World/Living World NPC Manager")]
    static void Open() => GetWindow<FAHLivingWorldNPCManager>("Living World NPC Manager");

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        agent = (FAHLivingWorldAgent)EditorGUILayout.ObjectField("NPC", agent, typeof(FAHLivingWorldAgent), true);
        if (GUILayout.Button("Use selected NPC") && Selection.activeGameObject)
            agent = Selection.activeGameObject.GetComponentInParent<FAHLivingWorldAgent>();

        if (agent)
        {
            if (Application.isPlaying)
            {
                EditorGUILayout.LabelField("State", agent.State.ToString());
                EditorGUILayout.LabelField("Activity", agent.CurrentActivity.ToString());
                EditorGUILayout.LabelField("Location", agent.CurrentZone ? agent.CurrentZone.name : "In transit");
                EditorGUILayout.LabelField("Planned", agent.PlannedZone ? agent.PlannedZone.name : "None");
                EditorGUILayout.LabelField("Social encounters this session", agent.SocialInteractions.ToString());
                EditorGUILayout.LabelField("Player meetings", agent.PlayerMeetings.ToString());
                Repaint();
            }

            var settings = new SerializedObject(agent);
            settings.Update();
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                foreach (string name in Fields)
                    EditorGUILayout.PropertyField(settings.FindProperty(name), true);
            settings.ApplyModifiedProperties();
        }

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("The pilot uses Living NPC 01–03 and existing Helix and nightclub destinations. Pilot navigation is built in Play Mode. Scene changes are saved manually.", MessageType.Info);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            if (GUILayout.Button("Configure three-civilian pilot")) ConfigurePilot();
        EditorGUILayout.EndScrollView();
    }

    [MenuItem("Tools/Far Away Home/World/Configure Living World V2 Pilot")]
    public static void ConfigurePilot()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = SceneManager.GetActiveScene();
        var root = scene.GetRootGameObjects().SingleOrDefault(o => o.name == LivingRoot);
        var club = scene.GetRootGameObjects().SingleOrDefault(o => o.name == "FAH_NeonDisco_Building");
        if (!root || !club || !root.TryGetComponent<FAHLivingWorldClock>(out var clock))
            throw new InvalidOperationException("Open Main_Scene with the existing living-world group and nightclub.");
        var agents = new[] { "01", "02", "03" }.Select(x => root.transform.Find("Living NPC " + x))
            .Select(x => x ? x.GetComponent<FAHLivingWorldAgent>() : null).ToArray();
        if (agents.Any(x => !x)) throw new InvalidOperationException("The three existing pilot NPCs are missing.");
        var original = new[] { "Habitat - Home", "Habitat - Day", "Public Social Space", "Club Dance Area - Night" }
            .Select(x => root.transform.Find(x)).ToArray();
        if (original.Any(x => !x)) throw new InvalidOperationException("One or more existing destination markers are missing.");

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Configure Living World V2 pilot");
        var zoneGroup = root.transform.Find(PilotZones);
        if (zoneGroup == null)
        {
            var holder = new GameObject(PilotZones);
            Undo.RegisterCreatedObjectUndo(holder, "Create pilot destination markers");
            holder.transform.SetParent(root.transform, false);
            zoneGroup = holder.transform;
        }

        var home = Place(zoneGroup, "Helix residential approach", Ground(original[0].position),
            FAHLivingWorldZone.ZoneKind.Home, 1.5f);
        var work = Place(zoneGroup, "Helix daytime workplace", Ground(original[1].position),
            FAHLivingWorldZone.ZoneKind.Daytime, 1.35f);
        var social = Place(zoneGroup, "Public Social Space", Ground(original[2].position),
            FAHLivingWorldZone.ZoneKind.Social, 1.3f);
        var dance = Place(zoneGroup, "Nightclub dance floor", original[3].position,
            FAHLivingWorldZone.ZoneKind.Nightlife, .80f);

        var navigation = root.GetComponent<FAHLivingWorldPilotNavigation>();
        if (!navigation) navigation = Undo.AddComponent<FAHLivingWorldPilotNavigation>(root);
        Undo.RecordObject(navigation, "Assign pilot nightclub entrance");
        navigation.Club = club.transform;
        if (!root.GetComponent<FAHLivingWorldInteraction>()) Undo.AddComponent<FAHLivingWorldInteraction>(root);

        var controller = GetAnimationController(club);
        Assign(agents[0], clock, navigation, "helix-resident-01", "Mira Vale", "colony resident",
            FAHLivingWorldAgent.Personality.Curious, home, null, social, controller,
            Entry(0, FAHLivingWorldAgent.Activity.Rest, home),
            Entry(7*60, FAHLivingWorldAgent.Activity.Home, home),
            Entry(8*60, FAHLivingWorldAgent.Activity.Public, social),
            Entry(18*60, FAHLivingWorldAgent.Activity.Nightlife, dance),
            Entry(22*60, FAHLivingWorldAgent.Activity.Rest, home));
        Assign(agents[1], clock, navigation, "helix-worker-02", "Ilan Moss", "maintenance technician",
            FAHLivingWorldAgent.Personality.Cautious, home, work, social, controller,
            Entry(0, FAHLivingWorldAgent.Activity.Rest, home),
            Entry(7*60, FAHLivingWorldAgent.Activity.Home, home),
            Entry(8*60, FAHLivingWorldAgent.Activity.Work, work),
            Entry(17*60+30, FAHLivingWorldAgent.Activity.Social, social),
            Entry(21*60+30, FAHLivingWorldAgent.Activity.Rest, home));
        Assign(agents[2], clock, navigation, "helix-social-03", "Tavi Reed", "events coordinator",
            FAHLivingWorldAgent.Personality.Friendly, home, work, social, controller,
            Entry(0, FAHLivingWorldAgent.Activity.Rest, home),
            Entry(7*60, FAHLivingWorldAgent.Activity.Home, home),
            Entry(10*60, FAHLivingWorldAgent.Activity.Work, work),
            Entry(16*60, FAHLivingWorldAgent.Activity.Social, social),
            Entry(18*60, FAHLivingWorldAgent.Activity.Nightlife, dance),
            Entry(22*60, FAHLivingWorldAgent.Activity.Rest, home));

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(group);
    }

    static Vector3 Ground(Vector3 point)
    {
        var ground = Physics.RaycastAll(point + Vector3.up * 4f, Vector3.down, 9f, ~0, QueryTriggerInteraction.Ignore)
            .OrderBy(x => x.distance).FirstOrDefault(x => x.collider.name.Contains("Mars Hills") || x.collider.name.Contains("Street"));
        return ground.collider ? ground.point : point;
    }

    static FAHLivingWorldZone Place(Transform parent, string name, Vector3 point, FAHLivingWorldZone.ZoneKind kind, float radius)
    {
        var marker = parent.Find(name);
        if (marker == null)
        {
            var obj = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(obj, "Add pilot zone");
            obj.transform.SetParent(parent, false);
            marker = obj.transform;
        }
        Undo.RecordObject(marker, "Place pilot destination");
        marker.position = point;
        var zone = marker.GetComponent<FAHLivingWorldZone>();
        if (!zone) zone = Undo.AddComponent<FAHLivingWorldZone>(marker.gameObject);
        Undo.RecordObject(zone, "Configure pilot destination");
        zone.Kind = kind;
        zone.Radius = radius;
        return zone;
    }

    static FAHLivingWorldAgent.RoutineEntry Entry(int minute, FAHLivingWorldAgent.Activity activity, FAHLivingWorldZone zone) =>
        new FAHLivingWorldAgent.RoutineEntry { StartMinute = minute, Activity = activity, Location = zone };

    static void Assign(FAHLivingWorldAgent agent, FAHLivingWorldClock clock, FAHLivingWorldPilotNavigation navigation,
        string id, string display, string job, FAHLivingWorldAgent.Personality traits, FAHLivingWorldZone home,
        FAHLivingWorldZone work, FAHLivingWorldZone social, AnimatorController controller,
        params FAHLivingWorldAgent.RoutineEntry[] schedule)
    {
        Undo.RecordObject(agent, "Configure civilian routine");
        agent.EnableRoutineV2 = true;
        agent.Clock = clock;
        agent.PilotNavigation = navigation;
        agent.PersistentId = id;
        agent.DisplayName = display;
        agent.Profession = job;
        agent.Traits = traits;
        agent.Home = home;
        agent.Workplace = work;
        agent.PreferredSocialLocation = social;
        agent.Schedule = schedule;
        agent.ArrivalDistance = .55f;
        agent.SocialDistance = 3f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(agent);

        var animation = agent.GetComponentInChildren<Animator>(true);
        if (controller && animation && animation.avatar && animation.avatar.isHuman &&
            animation.runtimeAnimatorController == null)
        {
            Undo.RecordObject(animation, "Assign civilian humanoid locomotion");
            animation.runtimeAnimatorController = controller;
            animation.applyRootMotion = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animation);
        }
    }

    static AnimatorController GetAnimationController(GameObject club)
    {
        const string path = Generated + "/V2 Civilian Pilot.controller";
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (existing) return existing;
        var idle = Clip("Assets/FreeTestCharacterAsuna/FBX/Animations/001Idle.fbx", "Idle1");
        var walk = Clip("Assets/FreeTestCharacterAsuna/FBX/Animations/002Walk.fbx", "Walk");
        if (!idle || !walk) return null;
        var social = Clip("Assets/FreeTestCharacterAsuna/FBX/Animations/001Idle.fbx", "IdleVariation3");
        var sit = Clip("Assets/civilian_girl/Animations/Sitting.fbx", "sitting");
        var dance = club.GetComponentsInChildren<Animator>(true)
            .Where(a => a.runtimeAnimatorController)
            .SelectMany(a => a.runtimeAnimatorController.animationClips)
            .FirstOrDefault(c => c != null && c.isHumanMotion && c.name == "dancing");

        if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder("Assets", "FAHLivingWorldV2Generated");
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
        var graph = controller.layers[0].stateMachine;
        var rest = graph.AddState("Idle"); rest.motion = idle; graph.defaultState = rest;
        var locomotion = graph.AddState("Walk"); locomotion.motion = walk;
        var start = rest.AddTransition(locomotion);
        ConfigureTransition(start, false);
        start.AddCondition(AnimatorConditionMode.If, 0, "IsWalking");
        var stop = locomotion.AddTransition(rest);
        ConfigureTransition(stop, false);
        stop.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWalking");

        Gesture(controller, graph, rest, locomotion, "Social", social);
        Gesture(controller, graph, rest, locomotion, "Dance", dance);
        Gesture(controller, graph, rest, locomotion, "Sit", sit);
        AssetDatabase.SaveAssetIfDirty(controller);
        return controller;
    }

    static AnimationClip Clip(string path, string name) => AssetDatabase.LoadAllAssetsAtPath(path)
        .OfType<AnimationClip>().FirstOrDefault(c => c.isHumanMotion && c.name == name);

    static void Gesture(AnimatorController controller, AnimatorStateMachine graph, AnimatorState idle,
        AnimatorState walk, string trigger, AnimationClip motion)
    {
        if (!motion) return;
        controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
        var state = graph.AddState(trigger);
        state.motion = motion;
        var enter = graph.AddAnyStateTransition(state);
        ConfigureTransition(enter, false);
        enter.canTransitionToSelf = false;
        enter.AddCondition(AnimatorConditionMode.If, 0, trigger);
        var exit = state.AddTransition(idle);
        ConfigureTransition(exit, true);
        var move = state.AddTransition(walk);
        ConfigureTransition(move, false);
        move.AddCondition(AnimatorConditionMode.If, 0, "IsWalking");
    }

    static void ConfigureTransition(AnimatorStateTransition transition, bool exitTime)
    {
        transition.hasExitTime = exitTime;
        transition.exitTime = .9f;
        transition.hasFixedDuration = true;
        transition.duration = .14f;
    }
}
