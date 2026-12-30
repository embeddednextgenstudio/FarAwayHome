#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FarAwayHome.Gameplay;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Runs the actual game in Play Mode. Navigation/aim are scripted for repeatability.
[InitializeOnLoad]
public static class FAHMission3PlayModeQA
{
    public static string PreviewSurface()
    {
        return MoonMission.CheckLunarGeometry(district =>
        {
            var lens = new GameObject("Lunar review camera").AddComponent<Camera>();
            lens.transform.SetParent(district,false);
            lens.enabled = false;
            lens.scene = district.gameObject.scene;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color(.008f,.012f,.026f);
            lens.farClipPlane = 3000;
            var target = RenderTexture.GetTemporary(960,540,24);
            var old = RenderTexture.active;
            var frame = new Texture2D(960,540,TextureFormat.RGB24,false);
            try
            {
                lens.targetTexture = target;
                void View(string name, Vector3 position, Vector3 look)
                {
                    lens.transform.localPosition = position;
                    lens.transform.rotation = Quaternion.LookRotation(look-position);
                    lens.Render();
                    RenderTexture.active = target;
                    frame.ReadPixels(new Rect(0,0,960,540),0,0);
                    frame.Apply();
                    File.WriteAllBytes("Temp/Mission3-"+name+".png",frame.EncodeToPNG());
                }
                View("gate",new Vector3(7,1.8f,94),new Vector3(0,5,120));
                View("habitat",new Vector3(-201,6,197),new Vector3(-230,3,240));
                View("crater",new Vector3(340,51,140),new Vector3(410,-12,260));
                View("party",new Vector3(0,1.35f,-21.6f),new Vector3(0,1.08f,-19));
                View("roof",new Vector3(17,26,126),new Vector3(0,27,145));
                View("solar",new Vector3(-208,5,280),new Vector3(-230,3,259));
                View("pad",new Vector3(8,1.8f,-20),new Vector3(0,2,0));
            }
            finally
            {
                lens.targetTexture = null;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(frame);
            }
        });
    }

    const string Running = "FAH.Mission3.QA.Running";
    const string SaveGuard = "FAH.CompanionRepair.Verification";
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly string[] Prefs = {
        "FAH.MusicEnabled",
        "FAH.Campaign.OrbitalPrison.Complete", "FAH.Campaign.GhostsOfTheMoon.Complete",
        "FAH.Campaign.GhostsOfTheMoon.Hellraizer", "FAH.Mission02.VossBriefed", "FAH.Mission02.MoonLead"
    };
    static int passes, failures;
    static bool quitting;
    static string Report => Path.GetFullPath("Logs/Mission3QA/results.txt");
    static Keyboard keyboard;
    static Mouse mouse;
    static Gamepad pad;
    static UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputDevice>? previousDevices;

    static FAHMission3PlayModeQA()
    {
        EditorApplication.playModeStateChanged += StateChanged;
    }

    [MenuItem("Tools/Far Away Home/QA/Mission 3 Campaign Handoff and Both Routes")]
    public static void RunBatch() => BeginTest(false);

    [MenuItem("Tools/Far Away Home/QA/Mission 3 Start Menu Replay")]
    public static void RunMenuReplay() => BeginTest(true);

    [MenuItem("Tools/Far Away Home/QA/Red Dunes Sandboarding")]
    public static void RunSandboard() => BeginTest(false, true);

    [MenuItem("Tools/Far Away Home/QA/Mission 3 Mech Duel")]
    public static void RunMechDuel() => BeginTest(false, false, true);

    [MenuItem("Tools/Far Away Home/QA/Mission 3 Naomi")]
    public static void RunNaomi() => BeginTest(false, false, false, true);

    [MenuItem("Tools/Far Away Home/QA/Call Naomi")]
    public static void RunCallNaomi() => BeginTest(false, false, false, false, true);

    [MenuItem("Tools/Far Away Home/QA/Mission 3 Return")]
    public static void RunReturn() => BeginTest(false, ending:true);

    [MenuItem("Tools/Far Away Home/QA/Jet Controls")]
    public static void RunJets() => BeginTest(false, jets:true);

    [MenuItem("Tools/Far Away Home/QA/Helix City")]
    public static void RunHelix() => BeginTest(false, helix:true);

    [MenuItem("Tools/Far Away Home/QA/Mission 1 Meridian Rescue")]
    public static void RunRescue() => BeginTest(false, rescue:true);

    static bool MenuReplay => SessionState.GetBool(Running + ".menu", false);

    static void BeginTest(bool menu, bool sandboard = false, bool mech = false, bool naomi = false, bool callNaomi = false, bool ending = false, bool jets = false, bool helix = false, bool rescue = false)
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Start this QA from Edit Mode."); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(Report));
        if (File.Exists(Report)) File.Copy(Report, Path.Combine(Path.GetDirectoryName(Report), "results-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"));
        File.WriteAllText(Report, "Mission 3 Play Mode integration QA\n");
        SessionState.SetBool(Running, true);
        SessionState.SetBool(Running + ".menu", menu);
        SessionState.SetBool(Running + ".sandboard", sandboard);
        SessionState.SetBool(Running + ".mech", mech || naomi || callNaomi || ending || jets || helix || rescue);
        SessionState.SetBool(Running + ".rescue", rescue);
        SessionState.SetBool(Running + ".helix", helix);
        SessionState.SetBool(Running + ".jets", jets);
        SessionState.SetBool(Running + ".ending", ending);
        SessionState.SetBool(Running + ".callNaomi", callNaomi);
        SessionState.SetBool(Running + ".naomi", naomi);
        SessionState.SetString(Running + ".previousStart", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetBool(Running + ".batch", Application.isBatchMode);
        SessionState.SetBool(Running + ".previousSaveGuard", SessionState.GetBool(SaveGuard, false));
        SessionState.SetBool(SaveGuard, true);
        foreach (var key in Prefs)
        {
            SessionState.SetBool(Running + "." + key + ".present", PlayerPrefs.HasKey(key));
            SessionState.SetInt(Running + "." + key, PlayerPrefs.GetInt(key));
        }
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
            menu ? "Assets/FPS/Scenes/IntroMenu.unity" : "Assets/Main_Scene.unity");
        EditorApplication.isPlaying = true;
    }

    static void StateChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Running, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            // Import workers can request a reload while the batch coroutine owns the session.
            if (Application.isBatchMode || SessionState.GetBool(Running + ".sandboard", false) || SessionState.GetBool(Running + ".mech", false))
                EditorApplication.LockReloadAssemblies();
            passes = failures = 0;
            quitting = false;
            if (MenuReplay) EditorApplication.update += StartAtMenu;
            else EditorApplication.update += StartWhenSessionExists;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            RestoreTestInput();
            if (Application.isBatchMode || SessionState.GetBool(Running + ".sandboard", false) || SessionState.GetBool(Running + ".mech", false))
                EditorApplication.UnlockReloadAssemblies();
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.update -= StartAtMenu;
            EditorApplication.update -= StartWhenSessionExists;
            string previousStart = SessionState.GetString(Running + ".previousStart", "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previousStart) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previousStart);
            SessionState.SetBool(Running + ".menu", false);
            SessionState.SetBool(Running + ".sandboard", false);
            SessionState.SetBool(Running + ".mech", false);
            SessionState.SetBool(Running + ".naomi", false);
            SessionState.SetBool(Running + ".rescue", false);
            SessionState.SetBool(Running + ".callNaomi", false);
            SessionState.SetBool(Running + ".ending", false);
            SessionState.SetBool(Running + ".jets", false);
            SessionState.SetBool(Running + ".helix", false);
            foreach (var key in Prefs)
            {
                if (SessionState.GetBool(Running + "." + key + ".present", false))
                    PlayerPrefs.SetInt(key, SessionState.GetInt(Running + "." + key, 0));
                else PlayerPrefs.DeleteKey(key);
            }
            PlayerPrefs.Save();
            SessionState.SetBool(SaveGuard, SessionState.GetBool(Running + ".previousSaveGuard", false));
            bool batch = SessionState.GetBool(Running + ".batch", false);
            int result = SessionState.GetInt(Running + ".result", 1);
            SessionState.SetBool(Running, false);
            if (batch) EditorApplication.Exit(result);
        }
    }

    static void StartAtMenu()
    {
        var intro = Object.FindAnyObjectByType<FarAwayHomeCinematicIntro>();
        if (!intro || !EditorApplication.isPlaying) return;
        EditorApplication.update -= StartAtMenu;
        intro.StartCoroutine(Guard(SessionState.GetBool("TitlePreview",false) ? PreviewTitle(intro) : Navigate(intro)));
    }

    static IEnumerator PreviewTitle(FarAwayHomeCinematicIntro intro)
    {
        SessionState.SetBool("TitlePreview",false);
        InstallInput();
        yield return Until(()=>Field<float>(intro,"m_Elapsed")>1f,25f);
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/TitleLogo.png");
        yield return Until(()=>Object.FindAnyObjectByType<TitleAssault>(),25f);
        var sequence=Object.FindAnyObjectByType<TitleAssault>();
        Require(sequence,"Assault started");
        foreach (float time in new[]{2f,4f,5.55f,7.5f,8.5f,11f,15f,17f,21f,24f,27.1f,28f})
        {
            yield return Until(()=>sequence && sequence.Elapsed>=time,30f);
            if(time==2f)
            {
                foreach(var rig in sequence.GetComponentsInChildren<Animator>())
                    File.AppendAllText(Report,rig.name+" human="+rig.isHuman+" ready="+rig.isInitialized+" layer="+rig.gameObject.layer+"\n");
                Record(sequence.CastReady && sequence.GetComponentsInChildren<Animator>().Count(a=>a.isHuman)>=4,"All four actors built");
            }
            ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Title"+time+".png");
            if(time==2f) Record(sequence.RupturedPipes==0 && sequence.WaterDrops==0,"Dry until first impact");
            if(time==8.5f) Record(sequence.RupturedPipes==2,"Two punctured pipes");
            if(time==17f)
            {
                Record(sequence.RupturedPipes==4 && sequence.WaterDrops>0,"All four breaches still spraying");
                Record(sequence.WetRunners==3,"Water contacts both leads");
                Record(sequence.HeadContacts==3,"Water reaches both heads");
                Record(sequence.ShoulderContacts==3,"Water reaches both shoulders");
                Record(sequence.FloorImpacts>0,"Splash contacts on the deck");
                File.AppendAllText(Report,$"Water {sequence.RupturedPipes} ruptures, {sequence.WaterDrops} drops, {sequence.WetRunners} contacts, {sequence.FloorImpacts} floor hits\n");
            }
            yield return null;
        }
        yield return Until(()=>Field<bool>(intro,"m_Menu"),10f);
        Require(sequence.Poster && Field<bool>(intro,"m_Menu"),"Title restored");
        yield return new WaitForSecondsRealtime(1.2f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Poster.png");
        float bootHeight=sequence.PosterBootHeight;
        File.AppendAllText(Report,$"Maximus sole height at rest {bootHeight:F4} m\n");
        foreach(var rig in sequence.GetComponentsInChildren<Animator>())
        {
            if(!rig.isHuman) continue;
            var head=rig.GetBoneTransform(HumanBodyBones.Head);
            Record(head.position.y>1.3f && head.position.y<2f && rig.GetComponentsInChildren<Renderer>().Any(r=>r.isVisible),rig.name+" in poster frame");
            File.AppendAllText(Report,rig.name+" "+head.position+" "+rig.transform.forward+" "+rig.GetComponentsInChildren<Renderer>().Count(r=>r.isVisible)+" visible\n");
        }
        var sources=Object.FindObjectsByType<AudioSource>().Where(a=>a.isPlaying && !a.mute && a.clip).ToArray();
        Record(sources.Length==1 && sources[0].clip.name=="TitleIntoTheAbyss","Single title track");
        var lead=sequence.GetComponentsInChildren<Animator>().First(a=>a.name=="Maximus");
        var wrist=lead.GetBoneTransform(HumanBodyBones.RightHand);
        var start=wrist.position;
        yield return new WaitForSecondsRealtime(2.6f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/PosterReady.png");
        float readyHeight=sequence.PosterBootHeight;
        File.AppendAllText(Report,$"Maximus sole height at ready pose {readyHeight:F4} m\n");
        Record(Mathf.Abs(bootHeight-.032f)<.005f && Mathf.Abs(readyHeight-bootHeight)<.002f,"Maximus boots planted through idle pose");
        Record(Vector3.Distance(start,wrist.position)>.12f,"Animated ready pose");
        Record(sequence.Discharges>0,"Live cable discharges on title screen");
        yield return Until(()=>sequence.GetComponentsInChildren<LineRenderer>().Any(l=>l.name=="Electrical discharge" && l.enabled),3f);
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/PosterArc.png");
        yield return Until(()=>!sequence,23f);
        yield return null;
        var replay=Object.FindAnyObjectByType<TitleAssault>();
        Require(replay && !replay.Poster && !Field<bool>(intro,"m_Menu"),"Idle replay after 20 seconds");
        Record(!Object.FindObjectsByType<AudioSource>().Any(a=>a.isPlaying && a.clip && !a.mute),"No title music during replay");
        pad.MakeCurrent();
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.South));
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        Require(replay.Poster && Field<bool>(intro,"m_GamepadPrompt"),"Xbox skip and prompt");
        yield return Tap(Key.Enter);
        Require(Field<bool>(intro,"m_ModeSelection"),"Start Menu");
    }

    static IEnumerator Tap(Key key)
    {
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
    }

    static IEnumerator Navigate(FarAwayHomeCinematicIntro intro)
    {
        InstallInput();
        var menuCamera=Camera.main;
        Record(menuCamera && menuCamera.clearFlags==CameraClearFlags.SolidColor &&
            menuCamera.backgroundColor.maxColorComponent<.06f,"IntroMenu clears dark before video");
        yield return Until(()=>Field<bool>(intro,"m_Menu"),60f);
        Require(Field<bool>(intro,"m_Menu"),"IntroMenu title appeared");
        foreach (var a in Object.FindObjectsByType<AudioSource>())
            if(a.isPlaying) File.AppendAllText(Report,$"TITLE {a.name} {a.clip?.name} mute={a.mute} gain={a.volume}\n");
        foreach (var v in Object.FindObjectsByType<UnityEngine.Video.VideoPlayer>())
            if(v.isPlaying) File.AppendAllText(Report,$"VIDEO {v.name} {v.audioOutputMode}\n");
        yield return Tap(Key.Enter);
        Require(Field<bool>(intro,"m_ModeSelection"),"Start Menu");
        yield return Tap(Key.DownArrow);
        Require(Field<bool>(intro,"m_ChapterMenu"),"Progress opened");
        yield return Tap(Key.UpArrow);
        yield return Tap(Key.UpArrow);
        int row = ((Array)typeof(FarAwayHomeCinematicIntro).GetField("Chapters",Static).GetValue(null)).Length + 1;
        Require(Field<int>(intro,"m_ChapterIndex")==row,"Mission 03 row selected");
        yield return Tap(Key.Enter);
        Require(Field<bool>(intro,"m_MoonReplay") && Field<bool>(intro,"m_Loading"),"Replay Mission 03 loading");
        EditorApplication.update += StartWhenSessionExists;
        yield return new WaitForSecondsRealtime(1.5f);
        ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetDirectoryName(Report),"lunar-loading.png"));
        // The title scene unloads this coroutine. Continue on the campaign session.
        yield return new WaitForSecondsRealtime(180);
        Require(false,"Title scene failed to unload");
    }

    static void StartWhenSessionExists()
    {
        var owner = Object.FindAnyObjectByType<FreeRoamSession>();
        if (!owner || !EditorApplication.isPlaying) return;
        EditorApplication.update -= StartWhenSessionExists;
        owner.StartCoroutine(Guard(Run()));
    }

    static IEnumerator Guard(IEnumerator run)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(run);
        while (stack.Count != 0)
        {
            var top = stack.Peek();
            object current = null;
            bool next = false;
            Exception error = null;
            try { next = top.MoveNext(); if (next) current = top.Current; }
            catch (Exception ex) { error = ex; }
            if (error != null)
            {
                Record(false, "Unhandled QA exception: " + error);
                break;
            }
            if (!next) { stack.Pop(); continue; }
            if (current is IEnumerator nested) stack.Push(nested);
            else yield return current;
        }
        Finish();
    }

    static void Finish()
    {
        if (quitting) return;
        quitting = true;
        if (InputSystem.actions) InputSystem.actions.devices = previousDevices;
        if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
        if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
        if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
        RestoreTestInput();
        Time.timeScale = 1f;
        File.AppendAllText(Report, $"COMPLETE {passes} passed, {failures} failed\n");
        SessionState.SetInt(Running + ".result", failures == 0 ? 0 : 1);
        EditorApplication.isPlaying = false;
    }

    static void Record(bool condition, string detail)
    {
        if (condition) passes++; else failures++;
        string line = (condition ? "PASS " : "FAIL ") + detail;
        File.AppendAllText(Report, line + "\n");
        Debug.Log(line);
    }

    static void Require(bool condition, string detail)
    {
        Record(condition, detail);
        if (!condition) throw new InvalidOperationException(detail);
    }

    static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Instance).GetValue(target);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Instance).SetValue(target, value);
    static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Instance).Invoke(target, args);
    static MoonMission Mission(FreeRoamSession session) => (MoonMission)typeof(FreeRoamSession).GetProperty("MoonMission", Instance).GetValue(session);
    static OrbitalPrisonWalkthrough Prison(FreeRoamSession session) => (OrbitalPrisonWalkthrough)typeof(FreeRoamSession).GetProperty("PrisonMission", Instance).GetValue(session);
    static MoonMission.Checkpoint State(MoonMission mission) => Field<MoonMission.Checkpoint>(mission, "checkpoint");
    static bool IsPhase(MoonMission mission, MoonMission.Phase phase) => mission && State(mission).phase == phase;

    static IEnumerator Until(Func<bool> condition, float timeout)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < end) yield return null;
    }

    static void Snapshot(FreeRoamSession session, MoonMission mission)
    {
        var captured = Call(session, "Capture");
        var json = JsonUtility.ToJson(captured);
        object[] args = { json, null };
        bool valid = (bool)typeof(FreeRoamSession).GetMethod("TryDecode", Static).Invoke(null,args);
        var saved = valid ? Field<MoonMission.Checkpoint>(args[1], "moon") : null;
        Require(valid && saved != null && saved.phase == State(mission).phase &&
            saved.highAlert == State(mission).highAlert && saved.giftReceived == State(mission).giftReceived &&
            saved.encounterCleared == State(mission).encounterCleared && saved.ledgerReceived == State(mission).ledgerReceived, "Valid checkpoint roundtrip: " + State(mission).phase);
    }

    static void CheckLegacySnapshot()
    {
        string sample = "{\"version\":1,\"position\":{\"x\":4,\"y\":3,\"z\":2},\"rotation\":{\"w\":1},\"health\":100,\"stamina\":100,\"maxStamina\":100,\"moon\":{\"phase\":0,\"marsRotation\":{\"w\":0}}}";
        object[] args = {sample,null};
        bool valid = (bool)typeof(FreeRoamSession).GetMethod("TryDecode", Static).Invoke(null,args);
        Require(valid && Field<MoonMission.Checkpoint>(args[1],"moon") == null, "Legacy empty Moon checkpoint is treated as no mission");
    }

    static IEnumerable<PlayerInputHandler.ContextInteraction> Interactions(PlayerInputHandler input) =>
        Field<IEnumerable<PlayerInputHandler.ContextInteraction>>(input,"interactions");

    static bool Interact(FreeRoamSession session, string label, Transform anchor = null)
    {
        var input = session.Player.GetComponent<PlayerInputHandler>();
        var context = Interactions(input).LastOrDefault(x => x.Label == label && Field<Transform>(x,"Anchor") &&
            (!anchor || Field<Transform>(x,"Anchor") == anchor) && Field<Func<bool>>(x, "Available")?.Invoke() != false);
        if (context == null) return false;
        var mark = Field<Transform>(context,"Anchor");
        Vector3 point = mark.position - mark.forward*1.6f;
        point.y = mark.position.y - .8f;
        Call(session,"MoveMoonPlayer",point,Quaternion.LookRotation(mark.position - point));
        Physics.SyncTransforms();
        if (!(bool)Call(input,"Eligible",context)) return false;
        Call(input,"SelectContextInteraction",context);
        return true;
    }

    static IEnumerator PressChoice(MoonMission mission, int option)
    {
        yield return Until(()=>mission && Field<bool>(mission,"modal"),12f);
        Require(Field<bool>(mission,"modal"), "Dialogue opens for " + State(mission).phase);
        keyboard.MakeCurrent();
        if (option == 1)
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.DownArrow));
            yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
        }
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Enter));
        yield return null;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
        Require(!Field<bool>(mission,"modal") || option == 0 && (State(mission).phase == MoonMission.Phase.Patrol ||
            Field<Transform>(mission,"projectedVoss") && !Field<bool>(mission,"incomingVoss")),
            "Keyboard confirms dialogue choice");
    }

    static IEnumerator CheckWardrobe(Transform actor, string label)
    {
        var suit = actor ? actor.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c=>c && c.GetType().Name=="FAHPlayerSpacesuit") : null;
        yield return Until(()=>suit && Field<bool>(suit,"suitVisible"),5f);
        Record(suit && Field<bool>(suit,"suitVisible"),label+" fitted pressure garment is visible");
        if (suit && !Field<bool>(suit,"suitVisible"))
        {
            var rig = actor.GetComponentInChildren<Animator>(true);
            File.AppendAllText(Report,$"  garment diagnostic: enabled={suit.enabled}, open={Field<bool>(suit,"openHelmet")}, animator={rig}, human={rig&&rig.isHuman}, avatar={rig&&rig.avatar&&rig.avatar.isValid}\n");
        }
    }

    static IEnumerator CheckNaomiPresentation(MoonMission mission)
    {
        var actor = Field<Transform>(mission,"dialogueActor");
        var wardrobe = actor ? actor.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c=>c && c.GetType().Name=="HomeUmaCompanion") : null;
        bool Ready() => wardrobe && (bool)wardrobe.GetType().GetProperty("Ready",Instance).GetValue(wardrobe);
        yield return Until(Ready,30f);
        Record(Ready() && actor.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r=>r && r.enabled && r.sharedMesh),"Naomi's distinct clothed UMA character renders");
        Require(Ready(),"Naomi's wardrobe is ready for conversation");
    }

    static IEnumerator CheckLipSync(MoonMission mission, string label)
    {
        var actor = Field<Transform>(mission,"dialogueActor");
        yield return Until(()=>actor && actor.GetComponentInChildren<CompanionAudioLipSync>() && actor.GetComponentInChildren<CompanionAudioLipSync>().HasMouthRig,3f);
        var lip = actor ? actor.GetComponentInChildren<CompanionAudioLipSync>() : null;
        Record(lip && lip.HasMouthRig,label+" voice-driven mouth rig is available");
    }

    static IEnumerator CheckWeapon(FreeRoamSession session, string name)
    {
        var player = session.Player;
        var weapons = player.GetComponent<PlayerWeaponsManager>();
        var input = player.GetComponent<PlayerInputHandler>();
        yield return Until(() => weapons.GetActiveWeapon() && weapons.GetActiveWeapon().IsWeaponActive, 5f);
        Require(player.enabled && weapons.enabled && weapons.WeaponCamera.enabled && weapons.GetActiveWeapon(), name + " player / weapons / camera active");
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        mouse.MakeCurrent();
        InputSystem.QueueStateEvent(mouse,new MouseState());
        yield return null;
        yield return null;
        Record(input.CanProcessInput() && !input.ActivityCapturesInput, name+" input gate clear");
        var weapon = weapons.GetActiveWeapon();
        var action = Field<InputAction>(input,"m_FireAction");
        File.AppendAllText(Report, $"  fire before: enabled={action.enabled} pressed={action.IsPressed()} release={Field<bool>(input,"m_FireNeedsRelease")} swimming={player.IsSwimming} driving={typeof(PlayerCharacterController).GetProperty("DrivingPickup",Instance).GetValue(player)} switch={Field<object>(weapons,"m_WeaponSwitchState")} ammo={weapon.SavedAmmo} time={Time.timeScale}\n");
        float last = weapons.LastFiredAt;
        InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
        yield return Until(()=>action.IsPressed(),2f);
        File.AppendAllText(Report, $"  fire held: inputAction={action.IsPressed()} mouse={mouse.leftButton.isPressed} release={Field<bool>(input,"m_FireNeedsRelease")} getHeld={input.GetFireInputHeld()} control={action.activeControl?.displayName} weapon={weapon.WeaponName} ammo={weapon.SavedAmmo}\n");
        yield return Until(()=>weapons.LastFiredAt>last,2f);
        InputSystem.QueueStateEvent(mouse,new MouseState());
        yield return null;
        Record(weapons.LastFiredAt > last, name + " real mouse fire reaches WeaponController");
        if (weapons.LastFiredAt <= last)
        {
            File.AppendAllText(Report,$"  fire failure: action={action.IsPressed()} release={Field<bool>(input,"m_FireNeedsRelease")} weaponActive={weapon.IsWeaponActive} switch={Field<object>(weapons,"m_WeaponSwitchState")} ammo={weapon.SavedAmmo}\n");
            pad.MakeCurrent();
            InputSystem.QueueStateEvent(pad,new GamepadState{rightTrigger=1f});
            yield return Until(()=>weapons.LastFiredAt>last,2f);
            InputSystem.QueueStateEvent(pad,new GamepadState());
            yield return null;
            Record(weapons.LastFiredAt > last,name+" real gamepad trigger fires as alternate");
        }
    }

    static IEnumerator Flight(FreeRoamSession session, MoonMission mission, MoonMission.Phase phase)
    {
        Require(IsPhase(mission,phase) && Field<bool>(mission,"flyingMission"), "Flight entry " + phase);
        var gunsView = session.Player.GetComponent<PlayerWeaponsManager>();
        Require(!gunsView.WeaponCamera.enabled && !gunsView.WeaponParentSocket.gameObject.activeInHierarchy,"No FPS arms or weapon during flight");
        Snapshot(session,mission);
        if (phase == MoonMission.Phase.Escape)
        {
            yield return new WaitForSecondsRealtime(.7f);
            ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Naomi-return.png");
            yield return Until(()=>!Field<bool>(mission,"returnShot"),10f);
        }
        var before = Field<Vector3>(mission,"flightPosition");
        yield return new WaitForSecondsRealtime(.2f);
        Require((Field<Vector3>(mission,"flightPosition")-before).sqrMagnitude > .01f,"Flight integrates movement " + phase);
        if (phase == MoonMission.Phase.Escape)
        {
            Require(!Field<bool>(mission,"returnShot"),"Return flight finishes crew portraits");
        }
        if (phase == MoonMission.Phase.MarsLanding)
        {
            Require(!Field<Transform>(mission,"beacon"),"Spaceport approach has no lunar ring");
            yield return Until(()=>IsPhase(mission,MoonMission.Phase.Debrief),30f);
            Require(IsPhase(mission,MoonMission.Phase.Debrief) && GameObject.Find("Meridian • arrived fighter"),
                "Meridian berth touchdown and disembarkation");
            yield break;
        }
        var enemies = Field<IList>(mission,"interceptors");
        var drive = Field<AudioSource>(mission,"drive");
        var guns = Field<AudioSource>(mission,"guns");
        var kill = Field<AudioSource>(mission,"killCue");
        var buffer = new float[1024];
        float motorPeak=0, gunPeak=0, killPeak=0;
        float Peak(AudioSource source)
        {
            if (!source || !source.isPlaying) return 0;
            source.GetOutputData(buffer,0);
            float peak=0;
            foreach (float sample in buffer) peak=Mathf.Max(peak,Mathf.Abs(sample));
            return peak;
        }
        float timeout = Time.realtimeSinceStartup+30f;
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Space));
        while (mission && IsPhase(mission,phase) && enemies.Count > 0 && Time.realtimeSinceStartup < timeout)
        {
            var craft = Field<Transform>(enemies[0],"craft");
            if (craft) Aim(mission,craft.position);
            motorPeak=Mathf.Max(motorPeak,Peak(drive));
            gunPeak=Mathf.Max(gunPeak,Peak(guns));
            killPeak=Mathf.Max(killPeak,Peak(kill));
            yield return null;
        }
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        if (phase==MoonMission.Phase.Landing)
        {
            yield return Until(()=>Peak(drive)>.00001f,1f);
            Record(drive && drive.isPlaying && Peak(drive)>.00001f,"Engine output on noncombat approach");
        }
        else Record(motorPeak>.00001f && gunPeak>.00001f && killPeak>.00001f,$"Audio {phase} drive={motorPeak:F5} cannon={gunPeak:F5} kill={killPeak:F5} listener={AudioListener.volume} paused={AudioListener.pause}");
        if (phase!=MoonMission.Phase.Landing) Require(enemies.Count == 0,"Scripted aiming and actual keyboard lasers disable all interceptors in "+phase);
        // Use the ordinary integration/arrival condition, aiming the ship at the beacon.
        timeout = Time.realtimeSinceStartup+25f;
        while (mission && IsPhase(mission,phase) && Time.realtimeSinceStartup < timeout)
        {
            Aim(mission,Field<Transform>(mission,"beacon").position);
            yield return null;
        }
        Require(mission && !IsPhase(mission,phase),"Beacon advances "+phase);
    }

    static void Aim(MoonMission mission,Vector3 target)
    {
        Vector3 delta = target - Field<Vector3>(mission,"flightPosition");
        if (delta.sqrMagnitude < .0001f) return;
        var euler = Quaternion.LookRotation(delta).eulerAngles;
        Set(mission,"shipYaw",euler.y);
        Set(mission,"shipPitch",Mathf.Clamp(euler.x>180 ? euler.x-360 : euler.x,-65,65));
    }

    static IEnumerator Ground(FreeRoamSession session,MoonMission mission,MoonMission.Phase phase,string terminal)
    {
        Require(IsPhase(mission,phase),"Ground entry "+phase);
        if (phase == MoonMission.Phase.Market || phase == MoonMission.Phase.Mech)
        {
            Require(Field<object>(mission,"sceneShot").ToString() == (phase == MoonMission.Phase.Market ? "Market" : "Breach"),"Opening cinematic "+phase);
            if (phase == MoonMission.Phase.Mech)
                ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Naomi-cover.png");
            yield return Until(()=>Field<object>(mission,"sceneShot").ToString()=="None",phase==MoonMission.Phase.Market?43f:12f);
            Require(session.Player.enabled && session.Player.GetComponent<PlayerWeaponsManager>().enabled,"Control restored "+phase);
        }
        Snapshot(session,mission);
        var hostiles = Field<IList>(mission,"hostiles");
        Require(hostiles.Count > 0,"Spawned mission hostiles "+phase+" ("+hostiles.Count+")");
        foreach (var target in hostiles.Cast<MoonHostile>().ToArray())
        {
            var hp = target.GetComponent<Health>();
            hp.Invincible = false;
            hp.TakeDamage(10000f,session.Player.gameObject);
        }
        yield return null;
        Require(hostiles.Count == 0,"Scripted damage resolves encounter "+phase);
        if (phase == MoonMission.Phase.Market || phase == MoonMission.Phase.Mech)
        {
            Require(Field<object>(mission,"sceneShot").ToString() == (phase == MoonMission.Phase.Market ? "Thanks" : "Aftermath"),"Victory cinematic "+phase);
            if (phase == MoonMission.Phase.Mech)
                Require(Field<Transform>(mission,"damagedMech"),"Mech remains visible during the explosion");
            yield return new WaitForSecondsRealtime(.42f);
            ScreenCapture.CaptureScreenshot("Logs/Mission3QA/"+phase+"-victory.png");
            yield return Until(()=>Field<object>(mission,"sceneShot").ToString()=="None",12f);
            Require(session.Player.enabled,"Victory returns control "+phase);
        }
        if (terminal == null)
        {
            var room = Field<Transform>(mission,"district");
            var next = phase == MoonMission.Phase.Guards ? MoonMission.Phase.Bots : MoonMission.Phase.Mech;
            yield return Until(()=>IsPhase(mission,next), 8f);
            Require(IsPhase(mission,next) && Field<Transform>(mission,"district") == room,
                "Freight reinforcements arrive without a room reset " + next);
            yield break;
        }
        if (MenuReplay && phase != MoonMission.Phase.Training)
        {
            Require(State(mission).encounterCleared,"Post-combat checkpoint "+phase);
            Snapshot(session,mission);
            Call(mission,"Enter",phase);
            yield return null;
            // Availability requires a player on the roof. Restoring puts them at the safe ground approach.
            if (phase==MoonMission.Phase.Uplink)
                Call(session,"MoveMoonPlayer",Field<Transform>(mission,"objective").position-Vector3.forward*3,Quaternion.identity);
            Require(IsPhase(mission,phase) && Field<IList>(mission,"hostiles").Count==0,
                "Rebuilding cleared sector retains victory "+phase);
        }
        if (MenuReplay && phase == MoonMission.Phase.Market)
        {
            var marker=Field<Transform>(mission,"objective");
            Call(session,"MoveMoonPlayer",marker.position-new Vector3(0,1.1f,2),Quaternion.identity);
            yield return new WaitForSecondsRealtime(.35f);
            yield return Tap(Key.E);
            Require(IsPhase(mission,MoonMission.Phase.Naomi),"E at the workshop opens Naomi's district");
        }
        else Require(Interact(session,terminal,Field<Transform>(mission,"objective")),"Registered objective interaction "+terminal);
        yield return null;
    }

    static IEnumerator WalkLandingPad(FreeRoamSession session, MoonMission mission)
    {
        var player = session.Player;
        var start = player.transform.position;
        Cursor.lockState = CursorLockMode.Locked;
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.LeftShift));
        float sprintEnd=Time.realtimeSinceStartup+15f;
        while(player.transform.position.z-start.z<=30f && Time.realtimeSinceStartup<sprintEnd)
        {
            if (!keyboard.wKey.isPressed) InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.LeftShift));
            yield return null;
        }
        File.AppendAllText(Report,$"Walk {start} -> {player.transform.position}, velocity={player.CharacterVelocity}, W={keyboard.wKey.isPressed}\n");
        Record(player.transform.position.z-start.z>30f,"Keyboard navigation crosses the landed craft apron");
        var health = player.GetComponent<Health>();
        float before = health.CurrentHealth;
        var pack = player.GetComponent<Jetpack>();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.Space));
        yield return Until(()=>pack && pack.IsThrusting,1f);
        Record(pack && pack.IsThrusting,"Single held jump engages the EVA pack");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
        float walkEnd=Time.realtimeSinceStartup+20f;
        while (player.transform.position.z-start.z<=65f && Field<float>(mission,"offerUntil")<=Time.time && Time.realtimeSinceStartup<walkEnd)
        {
            if (!keyboard.wKey.isPressed) InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
            yield return null;
        }
        File.AppendAllText(Report,$"Edge position={player.transform.position} forward={player.transform.forward} W={keyboard.wKey.isPressed} vel={player.CharacterVelocity} focus={Application.isFocused} timeScale={Time.timeScale}\n");
        if (Field<float>(mission,"offerUntil")>Time.time)
        {
            Record(false,"Pad walk required recovery");
            yield return Tap(Key.E);
        }
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return new WaitForSecondsRealtime(.2f);
        Require(player.transform.position.z-start.z>65f,"Player crosses the pad edge and can continue on lunar terrain");
        Require(IsPhase(mission,MoonMission.Phase.Surface),"Surface navigation preserves the mission state");
        Record(Mathf.Approximately(health.CurrentHealth,before),"EVA traversal causes no unexplained damage");
    }

    static IEnumerator CheckExterior(FreeRoamSession session, MoonMission mission)
    {
        var player = session.Player;
        var district = Field<Transform>(mission,"district");
        var kai = Field<Transform>(mission,"kai");
        var max = Field<Transform>(mission,"max");
        var hp = player.GetComponent<Health>();
        var before = hp.CurrentHealth;
        var origin = kai.position;
        int frames=0, missing=0;
        float gap=0;
        var faces = new[]{kai,max}.Select(a=>a.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(
            r=>r.sharedMesh && r.sharedMesh.name==(a==kai?"Kai · head and neck":"head_01"))).ToArray();
        var rig=kai.GetComponentInChildren<Animator>();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
        float deadline=Time.realtimeSinceStartup+9f;
        while (Time.realtimeSinceStartup<deadline && player.transform.position.z-district.position.z<94)
        {
            yield return new WaitForEndOfFrame();
            frames++;
            if (faces.Any(f=>!f || !f.enabled || f.forceRenderingOff || !f.gameObject.activeInHierarchy)) missing++;
            float ankle=Mathf.Min(rig.GetBoneTransform(HumanBodyBones.LeftFoot).position.y,rig.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
            gap=Mathf.Max(gap,Mathf.Abs(ankle-kai.position.y-.12f));
        }
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
        Record(frames>0 && missing==0,$"Faces active in motion {frames-missing}/{frames}");
        Record(Vector3.Distance(kai.position,origin)>1 && gap<.1f,$"Kai moved {Vector3.Distance(kai.position,origin):F1}m, peak ankle offset error {gap:F3}m");
        foreach(var site in new[]{new Vector3(26,18.3f,140),new Vector3(-230,.2f,223),new Vector3(0,.3f,298),new Vector3(230,.3f,223)})
        {
            Call(session,"MoveMoonPlayer",district.position+site,Quaternion.identity);
            yield return new WaitForSecondsRealtime(.9f);
            if(site.y>10)
            {
                yield return Tap(Key.Space);
                yield return new WaitForSecondsRealtime(2.5f);
                Record(!player.IsDead && Mathf.Approximately(hp.CurrentHealth,before),"Roof walk and jump with damage enabled");
                continue;
            }
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
            yield return Until(()=>player.transform.position.z-district.position.z>site.z+9,4f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
            Record(player.transform.position.z-district.position.z>site.z+9,"Walk through powered habitat door at "+site);
        }
        Record(!player.IsDead && Mathf.Approximately(hp.CurrentHealth,before),"Lunar traversal health "+hp.CurrentHealth);
        var remote = new GameObject("QA remote damage source");
        bool isolated = hp.RejectDamageSource != null && hp.RejectDamageSource(remote) &&
            !hp.RejectDamageSource(kai.gameObject) && !hp.RejectDamageSource(null);
        Object.Destroy(remote);
        Record(isolated,"Surface rejects distant Mars sources while keeping local and environmental damage");
        // Same empty stretch next to the former cargo cases. Compare the old Earth-gravity
        // landing to EVA descent assist with the actual motor, shield and damage listeners.
        foreach (bool control in new[]{false,true})
        {
            float initial=hp.CurrentHealth;
            player.CompareUnassistedLanding=control;
            Call(session,"MoveMoonPlayer",district.position+new Vector3(26,32f,57),Quaternion.identity);
            float peak=0, end=Time.realtimeSinceStartup+9;
            while (Time.realtimeSinceStartup<end && (player.transform.position.y >= district.position.y+1 || !player.IsGrounded))
            {
                yield return null;
                peak=Mathf.Max(peak,-player.CharacterVelocity.y);
            }
            yield return new WaitForSecondsRealtime(.25f);
            player.CompareUnassistedLanding=false;
            float lost=initial-hp.CurrentHealth;
            Record(player.IsGrounded && (control ? peak>player.MinSpeedForFallDamage : peak<player.MinSpeedForFallDamage && lost==0),
                $"32m {(control ? "unassisted control" : "EVA")} landing, peak {peak:F1} m/s, HP lost {lost:F1}, grounded={player.IsGrounded}, invincible={hp.Invincible}");
        }
        for (int attempt=0;attempt<3;attempt++)
        {
            var pack=player.GetComponent<Jetpack>();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Space));
            yield return Until(()=>pack.IsThrusting,1);
            Record(pack.IsThrusting,$"EVA restart {attempt+1}, fuel={pack.CurrentFillRatio:F2}, grounded={player.IsGrounded}");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return new WaitForSecondsRealtime(.4f);
            yield return Until(()=>player.IsGrounded,5);
        }
        Call(session,"MoveMoonPlayer",district.position+new Vector3(8,.15f,68),Quaternion.identity);
        kai.localPosition=new Vector3(7,.05f,71);
        max.localPosition=new Vector3(9,.05f,71);
        kai.rotation=max.rotation=Quaternion.Euler(0,180,0);
        int visible=0;
        for(int i=0;i<36;i++)
        {
            yield return new WaitForEndOfFrame();
            if(faces.All(f=>f && f.isVisible && f.enabled && !f.forceRenderingOff)) visible++;
            if(i==10 || i==22 || i==34)
                ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetDirectoryName(Report),"faces-"+i+".png"));
        }
        Record(visible>=34,$"Front-facing skins rendered {visible}/36 frames");
        var camera=player.PlayerCamera;
        float oldFov=camera.fieldOfView;
        foreach(var actor in new[]{kai,max})
        {
            Call(session,"MoveMoonPlayer",actor.position+Vector3.back*.86f+Vector3.up*.08f,Quaternion.identity);
            yield return new WaitForSecondsRealtime(.32f);
            for(int frame=0;frame<4;frame++)
            {
                camera.fieldOfView=35;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetDirectoryName(Report),
                    (actor==kai?"Kai":"Maxime")+"-close-"+frame+".png"));
            }
            camera.fieldOfView=oldFov;
        }
    }

    static IEnumerator UseGate(FreeRoamSession session, MoonMission mission)
    {
        Transform gate=Field<Transform>(mission,"district").Find("Market airlock");
        Call(session,"MoveMoonPlayer",gate.position-new Vector3(0,1.15f,13),Quaternion.identity);
        yield return new WaitForSecondsRealtime(.3f);
        pad.MakeCurrent();
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.West));
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return Until(()=>Field<bool>(mission,"cyclingGate"),1f);
        Require(Field<bool>(mission,"cyclingGate"),"Xbox X opens the market gate at 13 metres");
    }

    static InputSettings savedSettings, testSettings;
    static HideFlags originalFlags;

    static void RestoreTestInput()
    {
        if (!testSettings) return;
        if (savedSettings)
        {
            InputSystem.settings = savedSettings;
            savedSettings.hideFlags = originalFlags;
        }
        if (InputSystem.settings != testSettings) Object.Destroy(testSettings);
        testSettings = null;
    }

    static void InstallInput()
    {
        // Keep synthetic input in Play Mode when the editor loses Game view focus.
        savedSettings = InputSystem.settings;
        // The default settings need not be a project asset. Preserve them across
        // UnloadUnusedAssets when IntroMenu hands off to Main_Scene.
        if (!savedSettings)
        {
            savedSettings = ScriptableObject.CreateInstance<InputSettings>();
            savedSettings.hideFlags = HideFlags.HideAndDontSave;
            InputSystem.settings = savedSettings;
        }
        originalFlags = savedSettings.hideFlags;
        if (!EditorUtility.IsPersistent(savedSettings)) savedSettings.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        testSettings = Object.Instantiate(savedSettings);
        testSettings.hideFlags = HideFlags.HideAndDontSave;
        testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings = testSettings;
        keyboard=InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
        mouse=InputSystem.AddDevice<Mouse>(); mouse.MakeCurrent();
        pad=InputSystem.AddDevice<Gamepad>();
        previousDevices = InputSystem.actions.devices;
        InputSystem.actions.devices = new UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputDevice>(new InputDevice[] { keyboard, mouse, pad });
    }

    static IEnumerator CheckDefenseRoute(FreeRoamSession session,MoonMission mission,int route)
    {
            if(route==1)
            {
                yield return Flight(session,mission,MoonMission.Phase.PatrolFight);
                Require(IsPhase(mission,MoonMission.Phase.AirDefense),"Fight enters lunar defense run");
                Snapshot(session,mission);
                yield return Until(()=>Field<float>(mission,"shipHull")<150,15);
                Require(Field<float>(mission,"shipHull")<150,"Holding the same lane takes defense fire");
                var sites=Field<Vector3[]>(mission,"relaySites");
                var origin=Field<Transform>(mission,"district").position;
                yield return Until(()=>Field<Vector3>(mission,"flightPosition").z-origin.z>=sites[0].z-36,12);
                Require(Field<Vector3>(mission,"flightPosition").z-origin.z<sites[0].z,"Live defense stops straight flight");
                var deadline=Time.realtimeSinceStartup+80;
                while(IsPhase(mission,MoonMission.Phase.AirDefense) && Time.realtimeSinceStartup<deadline)
                {
                    int i=Field<int>(mission,"relayIndex");
                    Vector3 delta=(i<3?sites[i]:Vector3.forward*805)-(Field<Vector3>(mission,"flightPosition")-origin);
                    pad.MakeCurrent();
                    InputSystem.QueueStateEvent(pad,new GamepadState{rightStick=Vector2.ClampMagnitude(new Vector2(delta.x,delta.y)*.25f,1),rightTrigger=1});
                    yield return null;
                }
                InputSystem.QueueStateEvent(pad,new GamepadState());
                Require(Field<int>(mission,"relayIndex")==3 && IsPhase(mission,MoonMission.Phase.Landing),"Xbox stick and trigger clear all relays and reach landing");
            }
            else Require(IsPhase(mission,MoonMission.Phase.Landing),"Bluff skips the defense array");
    }

    static IEnumerator CheckSandboard(FreeRoamSession session)
    {
        Cursor.lockState = CursorLockMode.Locked;
        var type = typeof(FreeRoamSession).Assembly.GetType("FarAwayHome.Gameplay.MarsSandboard");
        type.GetProperty("IsolatedTest",Static).SetValue(null,true);
        var terminal = Object.FindAnyObjectByType<FieldTerminal>();
        Require(terminal && type != null,"Mars map and sandboarding available");
        var city = typeof(FreeRoamSession).Assembly.GetType("FarAwayHome.Gameplay.AtlantisCityRuntime");
        Require((bool)city.GetMethod("EnsureReady",Static).Invoke(null,null),"Atlantis valley initialized");
        Physics.SyncTransforms();
        var valley = GameObject.Find("Atlantis river valley");
        Require(valley && valley.GetComponentsInChildren<MeshCollider>().Any(c=>c.name=="Sandstone outcrop"),"Rock collision present");
        var wall = valley.GetComponentsInChildren<MeshCollider>().First(c=>c.name=="Desert perimeter");
        var center = valley.transform.TransformPoint(new Vector3(0,100,-410));
        Require(wall.Raycast(new Ray(center,Vector3.back),out _,20),"South perimeter stops flight");
        Call(terminal,"SetPage",Enum.Parse(terminal.GetType().GetNestedType("Page",BindingFlags.NonPublic),"Map"));
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R));
        yield return null;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
        var course = Object.FindAnyObjectByType(type);
        Require(course && !FieldTerminal.CapturesInput,"District map shortcut reaches Red Dunes");
        GameMusic.Enabled = true;
        Require(course && Interact(session,"Ride sandboard"),"Sandboard interaction");
        Require(Field<bool>(course,"riding"),"Mounted board");
        var stage = Field<Transform>(course,"rider");
        Require(stage,"Rider created");
        yield return Until(()=>Field<Animator>(course,"rig") || !Field<bool>(course,"riding"),60f);
        File.AppendAllText(Report,$"Rider active {stage && stage.gameObject.activeInHierarchy}, riding {Field<bool>(course,"riding")}, distance {Field<float>(course,"progress")}, time {Time.timeScale}\n");
        if (stage)
            foreach (var actor in stage.GetComponentsInChildren<Animator>(true))
                File.AppendAllText(Report,$"{actor.name} active {actor.gameObject.activeInHierarchy} human {actor.isHuman} avatar {actor.avatar}\n");
        var rig = Field<Animator>(course,"rig");
        Require(rig && rig.isHuman,"Maximus rider rig");
        var look = rig.GetComponentsInParent<MonoBehaviour>().FirstOrDefault(c=>c.GetType().Name=="MaximusDialogueIdle");
        Require(look && Field<Transform>(look,"shades") && Field<Transform>(look,"collar"),"Commander outfit and sunglasses attached");
        yield return new WaitForSecondsRealtime(.4f);
        Record(Vector3.Distance(session.Player.PlayerCamera.transform.position,stage.position)>3f,"Chase camera clears rider");
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Sandboard.png");
        var dust = Field<ParticleSystem>(course,"spray");
        var grains = Field<ParticleSystem>(course,"grains");
        Require(dust && grains && dust.GetComponent<ParticleSystemRenderer>().sharedMaterial.GetTexture("_BaseMap"),
            "Textured sand and grains");
        pad.MakeCurrent();
        InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=new Vector2(.85f,1)});
        yield return new WaitForSecondsRealtime(.55f);
        Record(dust.particleCount>0 && grains.particleCount>0,"Carving emits both sand layers");
        Record(Field<AudioSource>(course,"score").isPlaying && Field<AudioSource>(course,"wind").isPlaying &&
            Field<AudioSource>(course,"scrape").isPlaying && Field<AudioClip>(course,"landing"),"Ride score, wind, scrape and landing audio available");
        Record(Field<ParticleSystem>(course,"windSand").particleCount>0,"Windblown sand present");
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Carve.png");
        pad.MakeCurrent();
        InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=new Vector2(.5f,1)}.WithButton(GamepadButton.South));
        yield return new WaitForSecondsRealtime(.4f);
        Record(Field<float>(course,"across")>.05f && Field<float>(course,"height")>.05f,"Xbox carving and jump");
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.East));
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        Require(!Field<bool>(course,"riding") && session.Player.enabled,"Dismount restores player");
        Record(!Field<AudioSource>(course,"score").isPlaying && !Field<AudioSource>(course,"wind").isPlaying,"Ride audio stops on dismount");
        Require(Interact(session,"Ride sandboard"),"Second run starts");
        yield return Until(()=>Field<Animator>(course,"rig"),60f);
        Require(Field<Animator>(course,"rig"),"Second rider ready");
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.LeftCtrl));
        yield return new WaitForSecondsRealtime(.35f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return new WaitForSecondsRealtime(.25f);
        Require(Field<float>(course,"height")>.1f,"Crouch release ollie");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R));
        yield return null;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
        Require(Field<float>(course,"progress")<10f && Field<bool>(course,"grounded"),"Instant restart");
        Call(course,"Land",22f);
        Require(Field<bool>(course,"crashing") && Field<Transform>(course,"crashFocus").GetComponent<Rigidbody>(),"Ragdoll crash");
        yield return Until(()=>!Field<bool>(course,"crashing") && Field<Animator>(course,"rig"),60f);
        Require(Field<Animator>(course,"rig") && Field<bool>(course,"riding"),"Respawn and remount");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
        yield return Until(()=>!Field<bool>(course,"riding"),165f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        Require(!Field<bool>(course,"riding") && Field<int>(course,"gates")>=10,"Finish and at least ten gates");
        Require(Field<bool>(course,"newRecord"),"Personal best recorded");
        Require(session.Player.enabled && session.Player.GetComponent<PlayerWeaponsManager>().enabled,"Movement and weapons restored");
        Require(Interact(session,"Ride sandboard"),"Personal best rematch");
        var ghost = Field<Transform>(course,"ghost");
        Require(ghost && ghost.gameObject.activeSelf,"Personal best ghost visible");
        yield return Until(()=>Field<Animator>(course,"rig"),60f);
        Require(Field<Animator>(course,"rig"),"Rematch rider ready");
        yield return new WaitForSecondsRealtime(.8f);
        Record(Field<int>(course,"ghostFrame")>0,"Ghost advances with race time");
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Rematch.png");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));
        yield return null;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
        Require(!Field<bool>(course,"riding") && session.Player.enabled,"Keyboard exit restores walking");
    }

    static IEnumerator CheckCallNaomi(FreeRoamSession session)
    {
        var terminal=Object.FindAnyObjectByType<FieldTerminal>();
        var progress=typeof(FreeRoamSession).GetField("progress",Static);
        var state=progress.GetValue(null);
        Set(state,"moon",false);
        progress.SetValue(null,state);
        var unlocked=typeof(FieldTerminal).GetProperty("CanCallNaomi",Instance);
        Require(!(bool)unlocked.GetValue(terminal),"No call before Mission 3");
        Set(state,"moon",true);
        Set(state,"naomiCrew",false);
        progress.SetValue(null,state);
        Require((bool)unlocked.GetValue(terminal),"Completion unlocks Naomi without a prior invitation");
        Call(terminal,"OpenCompanionMenu");
        yield return Tap(Key.N);
        CompanionBedSleep[] Allies() => Object.FindObjectsByType<CompanionBedSleep>().Where(a=>a.CompanionName=="Naomi").ToArray();
        yield return Until(()=>Allies().Length==1,35f);
        var post=Object.FindObjectsByType<MeridianRecruitable>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(c=>c.ResidentId=="Naomi");
        var wardrobe=post ? post.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c=>c && c.GetType().Name=="HomeUmaCompanion") : null;
        Require(Allies().Length==1,"Keyboard summons a single Naomi on Mars: "+Field<string>(session,"message")+
            " / post "+post+" / template "+post?.HomeTemplate+" / wardrobe "+wardrobe?.GetType().GetProperty("Ready",Instance).GetValue(wardrobe));
        var ally=Allies()[0];
        var appearance=ally.GetComponentsInChildren<MonoBehaviour>(true).First(c=>c && c.GetType().Name=="HomeUmaCompanion");
        bool Ready() => (bool)appearance.GetType().GetProperty("Ready",Instance).GetValue(appearance);
        yield return Until(Ready,30f);
        Require(Ready() && ally.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r=>r.enabled && r.sharedMesh),
            "Summoned Naomi wears the generated outfit");
        Require(Vector3.Distance(ally.transform.position,session.Player.transform.position)<3f,"Naomi arrives nearby");
        yield return SceneManager.LoadSceneAsync("Assets/ShipInterior.unity",LoadSceneMode.Additive);
        var root=SceneManager.GetSceneByPath("Assets/ShipInterior.unity").GetRootGameObjects().First(g=>g.name=="Ship Interior").transform;
        var entry=root.Find("Boarding Airlock/Inbound arrival") ?? root.Find("Helm");
        var crew=typeof(FreeRoamSession).Assembly.GetType("FarAwayHome.Gameplay.CarrierCrewContact");
        crew.GetMethod("BoardAll",Static).Invoke(null,new object[]{session.transform,root,session.Player});
        yield return null;
        Require(Object.FindObjectsByType<MeridianRecruitable>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Count(c=>c.ResidentId=="Naomi")==1 && Allies().Length==1,"Carrier boarding reuses Naomi's original post");
        typeof(FreeRoamSession).GetMethod("TravelOnMars",Instance,null,new[]{typeof(Vector3),typeof(Quaternion)},null)
            .Invoke(session,new object[]{entry.position,entry.rotation});
        yield return null;
        Call(terminal,"OpenCompanionMenu");
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.North));
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        Require(Allies().Length==1 && Allies()[0]==ally && Vector3.Distance(ally.transform.position,session.Player.transform.position)<3f,
            "Xbox Y recalls the same Naomi inside the ship: "+Field<string>(terminal,"companionMenuMessage"));
        var assembly = typeof(FreeRoamSession).Assembly;
        var suiteType = assembly.GetType("FarAwayHome.Gameplay.CarrierPrivateSuite");
        var suite = (Component)suiteType.GetMethod("Install",Static).Invoke(null,new object[]{root,session.Player,false,true});
        Require(suite,"Captain’s quarters installed");
        var viewport = root.gameObject.AddComponent(assembly.GetType("FarAwayHome.Gameplay.CarrierViewport"));
        Call(viewport,"Connect",session.Player.PlayerCamera);
        if (!Application.isBatchMode)
        {
            yield return Tap(Key.P);
            Require(PhotoMode.CapturesInput && Time.timeScale==0,"Ship Photo Mode opens with P");
            yield return Tap(Key.Escape);
            Require(Time.timeScale>0,"Ship Photo Mode closes");
        }
        else File.AppendAllText(Report,"SKIP P and Q input checks require a locked cursor in the Game view.\n");
        var mark = (Transform)suiteType.GetProperty("GuestMark",Instance).GetValue(suite);
        typeof(FreeRoamSession).GetMethod("TravelOnMars",Instance,null,new[]{typeof(Vector3),typeof(Quaternion)},null)
            .Invoke(session,new object[]{mark.position + suite.transform.right * 2f,Quaternion.LookRotation(-suite.transform.right)});
        var access = suiteType.GetProperty("Access",Instance).GetValue(suite);
        var actor = ally.GetComponent<MainHubFemaleSoldierCompanion>();
        yield return Until(()=>Field<bool>(ally,"m_AtHome"),12f);
        Require((bool)Call(access,"HasGuestClearance",actor),"Naomi passed her own eye scan");
        Require(Field<bool>(ally,"m_AtHome"),"Naomi reached the captain's room: "+suite.transform.InverseTransformPoint(ally.transform.position)+
            " player "+suite.transform.InverseTransformPoint(session.Player.transform.position)+" door "+Field<float>(access,"opening")+
            " selected "+ally.GetType().GetProperty("CommandOwner",Static).GetValue(null)+" room "+ally.HomeInterior);
        var anim = ally.GetComponent<Animator>();
        File.AppendAllText(Report,$"Naomi controller {anim.runtimeAnimatorController.name} position {ally.transform.position} human {anim.isHuman}\n");
        if (!Application.isBatchMode)
        {
            yield return Tap(Key.Q);
            Require(Field<bool>(ally,"m_MenuOpen"),"Q opens companion commands");
            ScreenCapture.CaptureScreenshot("Logs/Mission3QA/NaomiCommands.png");
            yield return null;
            yield return Tap(Key.Escape);
        }
        int kiss = Enumerable.Range(0,(int)ally.GetType().GetProperty("ActivityCommandCount",Instance).GetValue(ally))
            .First(i=>(int)Call(ally,"DisplayedCommandIndex",i)==12);
        Call(ally,"RunCommand",kiss);
        yield return Until(()=>RoseyKissCutscene.IsActive,3f);
        Require(RoseyKissCutscene.IsActive,"Naomi and Maximus cinematic started");
        var scene = Object.FindAnyObjectByType<RoseyKissCutscene>();
        yield return Until(()=>Field<bool>(scene,"ready"),10f);
        Require(Field<bool>(scene,"ready"),"Both cinematic rigs bound");
        foreach (float time in new[]{2f,6f,12f,19f,22f,26f,28f})
        {
            yield return Until(()=>Field<float>(scene,"elapsed")>=time,10f);
            if (time == 2f || time == 6f)
            {
                var speech = Field<AudioSource>(scene,"dialogue");
                Require(speech && speech.clip && speech.isPlaying && (speech.clip.name=="CabinReply") == (time==6f),
                    time==2f ? "Naomi speaks first" : "Maximus delivers his reply");
            }
            yield return CaptureScene(session.Player.PlayerCamera,"NaomiScene"+time);
            yield return null;
        }
        yield return Until(()=>!RoseyKissCutscene.IsActive,5f);
        Require(!RoseyKissCutscene.IsActive && session.Player.enabled,"Cinematic returned player control after 30 seconds");
        ally.CommandRest();
        yield return new WaitForFixedUpdate();
        Require(Field<bool>(ally,"m_Sleeping") && anim.speed == 0,"Rest command holds one pose");
        var head = anim.GetBoneTransform(HumanBodyBones.Head);
        var before = head.position;
        var bed = ally.AssignedHomeMattress;
        var view = session.Player.PlayerCamera;
        var oldRotation = view.transform.localRotation;
        view.transform.rotation = Quaternion.LookRotation(bed.bounds.center - view.transform.position);
        yield return CaptureScene(view,"NaomiBed");
        yield return null;
        view.transform.localRotation = oldRotation;
        Require(bed && bed.bounds.SqrDistance(before)<.25f,"Naomi is on the king bed: head "+suite.transform.InverseTransformPoint(before)+
            " hips "+suite.transform.InverseTransformPoint(anim.GetBoneTransform(HumanBodyBones.Hips).position)+
            " target "+suite.transform.InverseTransformPoint(Field<Vector3>(ally,"m_RestPelvis")));
        yield return new WaitForSeconds(1f);
        yield return new WaitForFixedUpdate();
        Require(Vector3.Distance(before,head.position)<.02f,"Naomi stayed in the same position");
        ally.WakeUp();
        Require(!Field<bool>(ally,"m_Sleeping") && anim.speed>0,"Wake restores locomotion");
        var stall = suite.GetComponentInChildren(assembly.GetType("FarAwayHome.Gameplay.CarrierSuiteShower"));
        Require(stall,"Captain’s shower installed");
        var playerView = session.Player.PlayerCamera;
        var initialFov = playerView.fieldOfView;
        Call(stall,"Begin");
        var subject = Field<Transform>(stall,"subject");
        Require(subject && subject.name.Contains("Maximus"),"Player showers first");
        yield return new WaitForSeconds(2f);
        var playerAvatar = subject.GetComponentsInChildren<MonoBehaviour>().First(x=>x.GetType().Name=="DynamicCharacterAvatar");
        var recipes = playerAvatar.GetType().GetField("preloadWardrobeRecipes",Instance).GetValue(playerAvatar);
        var slots = (System.Collections.IEnumerable)recipes.GetType().GetField("recipes",Instance).GetValue(recipes);
        Require(slots.Cast<object>().Any(slot=>Field<string>(slot,"_recipeName").Contains("Military_Hair")),"Maximus retains his hair recipe");
        yield return CaptureScene(playerView,"MaximusShower");
        yield return Until(()=>Field<MainHubFemaleSoldierCompanion>(stall,"guest")==actor,15f);
        Require(Field<MainHubFemaleSoldierCompanion>(stall,"guest")==actor,"Naomi showers automatically");
        Require(!Field<Camera>(stall,"view") || Mathf.Approximately(playerView.fieldOfView,initialFov),"Player view restored during ally shower");
        yield return Until(()=>!Field<MainHubFemaleSoldierCompanion>(stall,"guest"),16f);
        Require(!Field<MainHubFemaleSoldierCompanion>(stall,"guest"),"Crew shower ends");
    }

    static IEnumerator CaptureScene(Camera camera, string name)
    {
        var target = RenderTexture.GetTemporary(960,540,24);
        var previous = camera.targetTexture;
        var frame = new Texture2D(960,540,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target;
            yield return null;
            var old = RenderTexture.active;
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0,0,960,540),0,0);
            RenderTexture.active = old;
            File.WriteAllBytes("Logs/Mission3QA/"+name+".png",frame.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(frame);
        }
    }

    static void CaptureCabin(Camera camera, string name)
    {
        var target = RenderTexture.GetTemporary(960,540,24);
        var old = RenderTexture.active;
        var previous = camera.targetTexture;
        var frame = new Texture2D(960,540,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0,0,960,540),0,0);
            File.WriteAllBytes("Logs/Mission3QA/"+name+".png",frame.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previous;
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(frame);
        }
    }

    static IEnumerator CheckNaomi(FreeRoamSession session)
    {
        var mission=session.gameObject.AddComponent<MoonMission>();
        typeof(FreeRoamSession).GetProperty("MoonMission",Instance).SetValue(session,mission);
        Call(mission,"Begin",session,null,new MoonMission.Checkpoint {phase=MoonMission.Phase.Naomi},false);
        yield return CheckNaomiPresentation(mission);
        var actor=Field<Transform>(mission,"dialogueActor");
        var rig=actor.GetComponentInChildren<Animator>();
        var head=rig.GetBoneTransform(HumanBodyBones.Head);
        var camera=session.Player.PlayerCamera;
        session.Player.enabled=false;
        foreach(var weapon in camera.GetComponentsInChildren<Renderer>()) weapon.enabled=false;
        var eyes=head.position+Vector3.up*.08f;
        var lip=actor.GetComponentInChildren<CompanionAudioLipSync>();
        Require(lip && lip.HasMouthRig,"Naomi has a facial rig before speaking");
        camera.transform.SetPositionAndRotation(eyes+actor.forward*.62f,Quaternion.LookRotation(-actor.forward));
        camera.fieldOfView=33;
        yield return new WaitForSecondsRealtime(.35f);
        CaptureCabin(camera,"NaomiPortrait");
        Call(mission,"PlayNarration","NAOMI  Kai. Last time I saw you, you were in trouble.");
        yield return CheckLipSync(mission,"Naomi");
        var source=Field<AudioSource>(mission,"dialogueSource");
        Require(source && source.isPlaying && lip,"Naomi's recorded line starts");
        float peak=0;
        while(source.isPlaying)
        {
            if (peak<.45f && lip.MouthAmount>=.45f)
                CaptureCabin(camera,"NaomiSpeech");
            peak=Mathf.Max(peak,lip.MouthAmount);
            yield return null;
        }
        Require(peak>.1f,"Mouth responds to recorded dialogue");
        camera.transform.position=eyes+actor.forward*1.45f-Vector3.up*.81f;
        camera.fieldOfView=84;
        yield return new WaitForSecondsRealtime(.4f);
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/NaomiOutfit.png");
        yield return new WaitForSecondsRealtime(.4f);
    }

    static IEnumerator CheckHelix(FreeRoamSession session)
    {
        var exchange=GameObject.Find("Cinder Exchange District");
        var rover=GameObject.Find("FAH Mars Exploration Rover").GetComponent<MarsTwoSeatRover>();
        yield return Until(()=>exchange.transform.Find("Cinder Exchange · living terraces"),20f);
        Require(exchange.transform.Find("Cinder Exchange · living terraces"),"Cinder Exchange planting built");
        var signs=exchange.GetComponentsInChildren<TextMesh>();
        Require(signs.Length>0 && signs.All(t=>t.GetComponent<Renderer>().sharedMaterial.shader.name=="FarAwayHome/Depth sign"),"Signs respect occlusion");
        yield return null;
        var roads=exchange.GetComponentsInChildren<CinderRoadSurface>(true);
        File.AppendAllText(Report,"Network: "+string.Join(" | ",exchange.GetComponentsInChildren<Transform>(true)
            .Where(t=>t.name.Contains("asphalt")||t.name=="Street Network"||t.name=="Sinter Bypass"||t.name=="Road surface")
            .Select(t=>t.name+" "+t.gameObject.activeInHierarchy))+"\n");
        foreach(var road in roads)
        {
            var m=road.GetComponent<Renderer>().sharedMaterial;
            File.AppendAllText(Report,road.name+" "+m.name+" "+m.shader.name+" "+m.GetTexture("_DetailAlbedoMap")+"\n");
        }
        Record(roads.Length>0 && roads.All(r=>r.gameObject.activeInHierarchy && r.GetComponent<Renderer>().sharedMaterial.GetTexture("_DetailAlbedoMap")),"Asphalt detail on every Cinder lane");
        var camera=session.Player.PlayerCamera;
        var player=session.Player;
        var origin=exchange.transform.position;
        player.enabled=false;
        foreach(var weapon in camera.GetComponentsInChildren<Renderer>()) weapon.enabled=false;
        IEnumerator Capture(string label,Vector3 position,Vector3 target)
        {
            camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
            yield return new WaitForSecondsRealtime(.35f);
            ScreenCapture.CaptureScreenshot("Logs/Mission3QA/"+label+".png");
            yield return new WaitForSecondsRealtime(.35f);
        }
        yield return Capture("HelixExchange",origin+new Vector3(-19,3,-10),origin+new Vector3(-5,2,-10));
        yield return Capture("HelixFlowers",origin+new Vector3(-8.1f,1.05f,-7.3f),origin+new Vector3(-6.3f,.6f,-7.3f));
        var park=GameObject.Find("Helix Commons");
        if (park)
        {
            var point=park.transform.position;
            yield return Capture("HelixPark",point+new Vector3(1,1.5f,-6.8f),point+new Vector3(3.4f,.55f,-4.5f));
        }
        Require(rover.transform.Find("Enamel bodywork and wheel arches"),"Upgraded rover trim installed");
        var basePoint=rover.transform.position;
        yield return Capture("HelixRover",basePoint+new Vector3(5,2.1f,5.6f),basePoint+Vector3.up*.62f);
        player.enabled=true;
        player.transform.position=basePoint+rover.transform.right*2.7f;
        Physics.SyncTransforms();
        Cursor.lockState=CursorLockMode.Locked;
        yield return Tap(Key.F);
        Require(rover.IsDriving && rover.CockpitCamera.enabled,"F boards the rover");
        var start=rover.transform.position;
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
        yield return new WaitForSecondsRealtime(1.25f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
        Require(Vector3.Distance(start,rover.transform.position)>1f,"Rover moves under keyboard input");
        yield return Tap(Key.F);
        Require(!rover.IsDriving && player.enabled,"Rover exit returns control");
    }

    static IEnumerator JetButton(GamepadButton button)
    {
        pad.MakeCurrent();
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(button));
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
    }

    static IEnumerator CheckJetTools(Transform craft)
    {
        Require(PlayerJet.FlightToolsActive,"Player controls flight");
        var menu=Object.FindAnyObjectByType<Unity.FPS.UI.InGameMenuManager>();
        yield return Tap(Key.Escape);
        Require(menu && menu.MenuRoot.activeSelf && Time.timeScale==0,"Escape opens the pause menu");
        var position=craft.position;
        yield return new WaitForSecondsRealtime(.25f);
        Require(craft.position==position,"Pause freezes the aircraft");
        yield return Tap(Key.Escape);
        Require(!menu.MenuRoot.activeSelf && Time.timeScale>0,"Escape resumes flight");
        yield return Tap(Key.P);
        var mounted=typeof(PhotoMode).GetField("s_Mounted",Static).GetValue(null) as PhotoMode;
        Require(PhotoMode.CapturesInput && Time.timeScale==0,"P opens flight Photo Mode: "+mounted+
            " active="+(mounted && mounted.isActiveAndEnabled)+" camera="+(mounted && mounted.GetComponent<Camera>().enabled)+
            " flight="+PlayerJet.FlightToolsActive+" cursor="+Cursor.lockState+" time="+Time.timeScale);
        yield return Tap(Key.P);
        Require(Time.timeScale>0,"Closing Photo Mode restores flight");
        yield return null;
        yield return JetButton(GamepadButton.Start);
        Require(menu.MenuRoot.activeSelf && Time.timeScale==0,"Xbox Menu pauses flight");
        yield return JetButton(GamepadButton.East);
        Require(!menu.MenuRoot.activeSelf && Time.timeScale>0,"Xbox B resumes flight");
        yield return JetButton(GamepadButton.RightStick);
        Require(PhotoMode.CapturesInput && Time.timeScale==0,"Xbox R3 opens Photo Mode");
        yield return JetButton(GamepadButton.RightStick);
        Require(Time.timeScale>0,"Xbox R3 restores flight");
    }

    static IEnumerator CheckRescue(FreeRoamSession session)
    {
        var type = typeof(FreeRoamSession).Assembly.GetType("FarAwayHome.Gameplay.MarsInvasion");
        var previous = session.GetComponent(type);
        if (previous) Object.Destroy(previous);
        yield return null;
        Call(session,"StartHomecoming",FreeRoamSession.MissionChapter.StreetBattle);
        var director = session.GetComponent(type);
        Require(director,"Meridian director installed");
        yield return Until(()=>Field<Transform>(director,"cityAssaultRoot"),20f);
        Require(Field<Transform>(director,"cityAssaultRoot"),"Street battle starts");
        var center = Field<Vector3>(director,"raidCenter");
        typeof(FreeRoamSession).GetMethod("TravelOnMars",Instance,null,new[]{typeof(Vector3),typeof(Quaternion)},null)
            .Invoke(session,new object[]{center,Quaternion.identity});
        yield return Until(()=>Field<Transform>(director,"squadArrivalRoot"),45f);
        Require(Field<Transform>(director,"squadArrivalRoot"),"Roundup starts with two residents");
        var heroes = Field<System.Array>(director,"rescuers").Cast<object>().Select(a=>Field<Transform>(a,"root")).ToArray();
        Require(heroes.All(a=>a && a.position.y < Field<Vector3>(director,"arrivalWall").y-10f),"Heroes stay offscreen during the roundup");
        yield return CaptureScene(Field<Camera>(director,"cinema"),"RescueMarch");
        var residents = Field<Transform[]>(director,"rescueResidents").ToArray();
        Require(residents.All(r=>r) && residents[0]!=residents[1],"Distinct residents staged");
        var guards = Field<System.Array>(director,"arrivalSquad").Cast<object>().Select(g=>Field<Health>(g,"Health")).ToArray();
        yield return Until(()=>Field<float>(director,"rescueStarted")>=0f,30f);
        Require(Field<float>(director,"rescueStarted")>=0f,"Rescue starts before the execution");
        yield return null;
        Record(heroes.All(a=>a.GetComponentsInChildren<Renderer>().Any(r=>!r.forceRenderingOff && r.enabled)),"Both heroes enter on the rescue cue");
        foreach (var hero in heroes)
            File.AppendAllText(Report,hero.name+" rig "+string.Join(", ",hero.GetComponentsInChildren<Animator>().Select(a=>a.name+" "+a.isHuman))+" sidearm "+hero.GetComponentsInChildren<Transform>().Any(t=>t.name=="Sidearm")+" renderers "+hero.GetComponentsInChildren<Renderer>(true).Length+"\n");
        foreach (float time in new[]{1f,1.95f,2.55f,4.4f,5.3f,7.4f})
        {
            yield return Until(()=>Time.unscaledTime-Field<float>(director,"rescueStarted")>=time,5f);
            yield return CaptureScene(Field<Camera>(director,"cinema"),"Rescue"+time);
            if (time == 1.95f || time == 2.55f || time == 4.4f)
            {
                var rounds = Field<System.Array>(director,"rescueRounds").Cast<object>().ToArray();
                int target = time == 1.95f ? 2 : time == 2.55f ? 3 : 0;
                Record(Field<Transform>(rounds[target],"tracer").gameObject.activeSelf,"Visible round in flight "+target);
            }
            if (time == 5.3f)
                Require(guards.All(g=>!g || g.CurrentHealth<=0),"Four impacts before the civilians escape");
        }
        yield return Until(()=>!Field<Transform>(director,"squadArrivalRoot"),5f);
        Require(guards.All(g=>!g || g.CurrentHealth<=0),"Four guards defeated");
        Require(residents.All(r=>r && r.GetComponentsInChildren<Renderer>().Any(v=>v.enabled && !v.forceRenderingOff)),"Residents restored alive");
        Require(session.Player.PlayerCamera.enabled,"Player camera restored");
        Set(director,"squadArrivalSeen",false);
        Set(director,"nextRescueCast",0f);
        yield return Until(()=>Field<Transform>(director,"squadArrivalRoot"),45f);
        Require(Field<Transform>(director,"squadArrivalRoot"),"Skip path staged");
        yield return new WaitForSecondsRealtime(1.3f);
        yield return Tap(Key.Enter);
        Require(!Field<Transform>(director,"squadArrivalRoot") && session.Player.PlayerCamera.enabled,"Skip restores control");
        Require(residents.All(r=>r && r.GetComponentsInChildren<Renderer>().Any(v=>v.enabled && !v.forceRenderingOff)),"Skip preserves both residents");
    }

    static IEnumerator CheckJets(FreeRoamSession session)
    {
        var type=typeof(MoonMission).Assembly.GetType("FarAwayHome.Gameplay.MarsInvasion");
        var director=session.GetComponent(type);
        Require(director,"Mars flight director present");
        Require((bool)Call(director,"TryCallFreeJet",false,false),"Free-roam launch");
        yield return Until(()=>PlayerJet.FlightToolsActive,12f);
        var craft=Field<Transform>(director,"freeJet");
        var camera=Field<Camera>(director,"cinema");
        yield return CheckJetTools(craft);
        yield return Tap(Key.V);
        Require(Field<bool>(director,"freeCockpitActive") && Field<GameObject>(director,"freeCockpit").activeSelf,"Free-roam cockpit");
        yield return new WaitForSecondsRealtime(.3f);
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/JetCockpit.png");
        yield return JetButton(GamepadButton.North);
        Require(!Field<bool>(director,"freeCockpitActive"),"Return to chase view");
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.D));
        yield return new WaitForSecondsRealtime(.45f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        Require(Field<float>(director,"freeJetPitch")<0 && Mathf.Abs(Mathf.DeltaAngle(0,craft.eulerAngles.z))>5,"Turn and climb with bank");
        yield return Until(()=>Mathf.Abs(Mathf.DeltaAngle(0,craft.eulerAngles.z))<2,3f);
        Require(Mathf.Abs(Mathf.DeltaAngle(0,craft.eulerAngles.z))<2,"Bank recovers after release: "+craft.eulerAngles);
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/JetChase.png");
        yield return new WaitForSecondsRealtime(.35f);
        var surfaces=Field<IList>(director,"flightSurfaces");
        File.AppendAllText(Report,"Hull "+Field<Bounds>(director,"flightHull")+" / mesh candidates "+surfaces.Count+"\n");
        var renderers=Object.FindObjectsByType<MeshRenderer>().Where(r=>r.bounds.size.y>20 && r.enabled);
        foreach (var group in renderers.GroupBy(r=>r.name).OrderByDescending(g=>g.Count()).Take(20))
            File.AppendAllText(Report,group.Key+" "+group.Count()+" colliders "+group.Count(r=>r.GetComponent<Collider>())+"\n");
        foreach (var surface in renderers.Where(r=>r.name.ToLowerInvariant().Contains("mountain") ||
            r.name.ToLowerInvariant().Contains("tower core")).Take(6))
            File.AppendAllText(Report,"Obstacle "+surface.name+" "+surface.bounds+" "+surface.GetComponent<Collider>()+"\n");
        foreach (var r in Object.FindObjectsByType<MeshRenderer>().Where(r=>r.bounds.size.y>45 && r.bounds.size.x>40).Take(20))
            File.AppendAllText(Report,"Large "+r.name+" "+r.bounds+" "+r.GetComponent<Collider>()+"\n");
        foreach (string name in new[]{"Tower core","Sandstone outcrop","MarsDetailChunk_","Terraces","Mesa"})
        {
            var surface=Object.FindObjectsByType<MeshRenderer>().FirstOrDefault(r=>r.name.StartsWith(name,StringComparison.Ordinal) && r.bounds.size.y>20);
            if (!surface)
            {
                File.AppendAllText(Report,"Unavailable in this scene: "+name+"\n");
                continue;
            }
            if (!surface.enabled) surface.enabled=true;
            var bounds=surface.bounds;
            craft.SetPositionAndRotation(bounds.center+Vector3.up*(bounds.extents.y+12),Quaternion.identity);
            Physics.SyncTransforms();
            object[] args={craft,Vector3.down*(bounds.size.y+25),null};
            Require((bool)Call(director,"SweepFlight",args),"Flight collision against "+name+" at "+((RaycastHit)args[2]).collider);
        }
        var tower=renderers.First(r=>r.name=="Tower core" && r.GetComponent<BoxCollider>());
        var target=tower.bounds;
        craft.SetPositionAndRotation(target.center-Vector3.forward*(target.extents.z+8f),Quaternion.identity);
        Set(director,"freeJetPitch",0f);
        Set(director,"freeJetYaw",0f);
        Set(director,"freeJetSpeed",55f);
        Physics.SyncTransforms();
        var health=craft.GetComponent<Health>();
        float initial=health.CurrentHealth;
        yield return Until(()=>health.CurrentHealth<initial,2f);
        Require(health.CurrentHealth<initial && craft.position.z<target.min.z,"Live tower impact stops the jet and damages the hull");
        Call(director,"EndFreeJet",false,true,false);
        yield return null;
        var battle=new GameObject("Isolated mission flight");
        Set(director,"group",battle);
        Call(director,"PreparePursuit");
        Call(director,"TakeCamera");
        Call(director,"BeginDogfight");
        yield return null;
        yield return CheckJetTools(Field<Transform>(director,"leadJet"));
        yield return JetButton(GamepadButton.North);
        Require(Field<bool>(director,"cockpitView"),"Mission 1 cockpit persists across frames");
        yield return Tap(Key.V);
        Require(!Field<bool>(director,"cockpitView"),"Mission 1 exterior view");
        Call(director,"ReleaseCamera");
        Set(director,"group",null);
        Object.Destroy(battle);
        director.GetType().GetMethod("SetPhase",Instance).Invoke(director,
            new[]{Enum.Parse(Field<object>(director,"phase").GetType(),"Patrol")});
        yield return null;
        var mission=session.gameObject.AddComponent<MoonMission>();
        typeof(FreeRoamSession).GetProperty("MoonMission",Instance).SetValue(session,mission);
        Call(mission,"Begin",session,null,new MoonMission.Checkpoint {phase=MoonMission.Phase.PatrolFight},false);
        yield return null;
        yield return CheckJetTools(Field<Transform>(mission,"ship"));
        yield return Tap(Key.V);
        Require(Field<bool>(mission,"chaseFlight"),"Mission 3 exterior view");
        yield return JetButton(GamepadButton.North);
        Require(Field<GameObject>(mission,"cockpit").activeSelf,"Mission 3 cockpit view");
    }

    static IEnumerator CheckReturn(FreeRoamSession session)
    {
        var mission=session.gameObject.AddComponent<MoonMission>();
        typeof(FreeRoamSession).GetProperty("MoonMission",Instance).SetValue(session,mission);
        Call(mission,"Begin",session,null,new MoonMission.Checkpoint {phase=MoonMission.Phase.Escape,
            giftReceived=true,ledgerReceived=true,inviteNaomi=true},false);
        for(int i=0;i<4;i++)
        {
            int shot=i;
            yield return Until(()=>Field<int>(mission,"lineIndex")==shot,35f);
            Require(Field<int>(mission,"lineIndex")==shot,"Crew portrait "+shot);
            yield return new WaitForSecondsRealtime(.42f);
            var camera=session.Player.PlayerCamera;
            var subject=Field<Transform[]>(mission,"returnCrew")[shot];
            var face=(Vector3)typeof(MoonMission).GetMethod("Face",Static).Invoke(null,new object[]{subject});
            var visible=subject.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r=>r.enabled && r.sharedMesh);
            Require(visible
                && camera.WorldToViewportPoint(face).z>0 &&
                !Physics.RaycastAll(camera.transform.position,face-camera.transform.position,
                    Vector3.Distance(face,camera.transform.position),~0,QueryTriggerInteraction.Ignore)
                    .Any(h=>h.collider.name=="Cockpit bulkhead"),"Portrait "+shot+" has a clear sightline (visible "+visible+
                    ", wait "+Field<float>(mission,"returnWait")+", view "+camera.WorldToViewportPoint(face)+")");
            ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Return-"+shot+".png");
        }
        yield return Until(()=>!Field<bool>(mission,"flightIntro"),10f);
        yield return Tap(Key.V);
        Require(Field<bool>(mission,"chaseFlight") && session.Player.PlayerCamera.transform.localPosition.z<0,"Keyboard exterior camera");
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Return-chase.png");
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.North));
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        Require(!Field<bool>(mission,"chaseFlight") && Field<GameObject>(mission,"cockpit").activeSelf,"Xbox cockpit camera");
        yield return Flight(session,mission,MoonMission.Phase.Escape);
        yield return Flight(session,mission,MoonMission.Phase.MarsLanding);
        yield return Until(()=>Field<bool>(mission,"incomingVoss"),8f);
        Require(Field<bool>(mission,"incomingVoss"),"Voss debrief offered after arrival");
        yield return new WaitForSecondsRealtime(.5f);
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Return-call.png");
        yield return new WaitForSecondsRealtime(.35f);
    }

    static IEnumerator CheckMech(FreeRoamSession session)
    {
        var mission=session.gameObject.AddComponent<MoonMission>();
        typeof(FreeRoamSession).GetProperty("MoonMission",Instance).SetValue(session,mission);
        Call(mission,"Begin",session,null,new MoonMission.Checkpoint {phase=MoonMission.Phase.Mech,giftReceived=true,ledgerReceived=true},false);
        yield return null;
        Require(IsPhase(mission,MoonMission.Phase.Mech),"Freight checkpoint loads");
        yield return Tap(Key.Enter);
        yield return Until(()=>Field<object>(mission,"sceneShot").ToString()=="None",12f);
        Require(!Field<bool>(mission,"breachPending"),"Breach completes");
        var duel=Field<object>(mission,"duel");
        var hatch=Field<Transform>(duel,"hatch");
        Require(hatch && Interact(session,"Board freight walker",hatch),"Board walker");
        yield return null;
        Require(Field<bool>(duel,"mounted") && !session.Player.enabled,"Mounted controls");
        Require(((IList)Field<object>(mission,"squad")).Count==2,"Kai and Maxime both have combat rigs");
        yield return Tap(Key.Escape);
        Require(Field<object>(mission,"duel")==duel && Field<bool>(duel,"mounted"),"A short cancel tap cannot restart the duel");
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.RightStick));
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        Require(!(bool)typeof(PhotoMode).GetProperty("IsActive",Static).GetValue(null),"Photo mode stays closed during combat");
        Require(Field<AudioClip>(duel,"cannon") && Field<AudioClip>(duel,"repeater"),"Cannon recordings loaded");
        Require(Field<AudioSource>(duel,"drive").isPlaying && Field<AudioClip>(duel,"lockCue") &&
            Field<AudioClip>(duel,"ventCue"),"Engine, lock and vent audio");
        var pilotHealth=session.Player.GetComponent<Health>();
        float hp=pilotHealth.CurrentHealth;
        var armor=Field<float>(duel,"armor");
        Call(mission,"HitWalkerFromEscort",hatch.position);
        Require(Field<float>(duel,"armor")<armor && pilotHealth.CurrentHealth==hp,"Escort hit damages armor only");
        Call(mission,"Say","KAI  Bots overhead. Something big is coming through the freight gate.");
        var voice=Field<AudioSource>(mission,"dialogueSource");
        Require(voice && voice.isPlaying && voice.GetComponent<AudioHighPassFilter>().enabled,"Recorded Kai radio call");
        Call(mission,"StopNarration");
        Require(Field<Light>(duel,"coreLight") && Field<Light>(duel,"muzzleLight"),"Walker lighting installed");
        yield return new WaitForSecondsRealtime(.35f);
        var view=session.Player.PlayerCamera;
        var ray=new Ray(view.transform.position,view.transform.forward);
        File.AppendAllText(Report,$"Camera {view.transform.position} forward {view.transform.forward} near {view.nearClipPlane} far {view.farClipPlane}\n");
        foreach (var renderer in Object.FindObjectsByType<Renderer>().Where(x=>x.enabled && x.bounds.IntersectRay(ray,out var distance) && distance<25f).Take(20))
            File.AppendAllText(Report,$"View: {renderer.name} {renderer.sharedMaterial?.name} {renderer.bounds.center} {renderer.bounds.size}\n");
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/WalkerCockpit.png");
        yield return Tap(Key.V);
        yield return new WaitForSecondsRealtime(.35f);
        Require(Field<bool>(duel,"chase"),"Chase camera");
        ScreenCapture.CaptureScreenshot("Logs/Mission3QA/WalkerChase.png");
        var walker=Field<Transform>(duel,"walker");
        var start=walker.localPosition;
        walker.localPosition=new Vector3(0,0,-23.5f);
        Physics.SyncTransforms();
        Call(mission,"UpdateMechCamera",true);
        Require(Field<Transform>(duel,"cockpit").gameObject.activeSelf,"Blocked chase camera switches to cockpit at the rear wall");
        walker.localPosition=start;
        Physics.SyncTransforms();
        Call(mission,"UpdateMechCamera",true);
        Require(!Field<Transform>(duel,"cockpit").gameObject.activeSelf,"Chase view returns when clear");
        var security=Field<MoonHostile>(mission,"breacher");
        Require(!(bool)Call(mission,"CanOccupy",security.transform.localPosition,1.15f,false),"Walkers cannot overlap");
        pad.MakeCurrent();
        InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=new Vector2(0,1)}.WithButton(GamepadButton.LeftStick));
        yield return new WaitForSecondsRealtime(.4f);
        Require(Field<float>(duel,"fuel")<99f,"Xbox boost consumes fuel");
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.South));
        yield return null;
        Require(Field<float>(duel,"height")>0,"Xbox hop");
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.LeftShoulder));
        yield return null;
        Require(Field<float>(duel,"missileAt")>Time.time,"Missile volley launched");
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return Tap(Key.V);
        var boss=Field<MoonHostile>(mission,"breacher");
        float timeout=Time.realtimeSinceStartup+42f;
        int maxPhase=1;
        while (boss && boss.Alive && Time.realtimeSinceStartup<timeout)
        {
            var core=Field<Transform>(duel,"core");
            var eye=session.Player.PlayerCamera.transform.position;
            var angles=Quaternion.LookRotation(core.position-eye).eulerAngles;
            Set(duel,"yaw",angles.y);
            Set(duel,"pitch",angles.x>180 ? angles.x-360 : angles.x);
            maxPhase=Mathf.Max(maxPhase,Field<int>(duel,"phase"));
            if (Time.time>=Field<float>(duel,"missileAt")) Call(mission,"LaunchRockets");
            if (Vector3.Distance(boss.transform.position,session.Player.transform.position)<4.5f) Call(mission,"Strike");
            Call(mission,"FireRepeater");
            yield return null;
        }
        Require(maxPhase==3,"Boss escalates through all three phases");
        Require(State(mission).encounterCleared,"Mech defeated with mounted weapons");
        yield return Until(()=>Field<object>(mission,"sceneShot").ToString()=="None",12f);
        Require(session.Player.enabled && session.Player.GetComponent<PlayerWeaponsManager>().enabled,"FPS controls restored");
        Require(Interact(session,"Rescue Naomi and exit to Kepler"),"Exit to Kepler");
        yield return null;
        Require(IsPhase(mission,MoonMission.Phase.Survey),"Kepler phase reached");
    }

    static IEnumerator CheckLobby(FreeRoamSession session)
    {
        var mission=session.gameObject.AddComponent<MoonMission>();
        typeof(FreeRoamSession).GetProperty("MoonMission",Instance).SetValue(session,mission);
        Call(mission,"Begin",session,null,new MoonMission.Checkpoint {phase=MoonMission.Phase.Landing},false);
        yield return Flight(session,mission,MoonMission.Phase.Landing);
        Require(Field<object>(mission,"sceneShot").ToString()=="Lobby","Touchdown starts spaceport shootout");
        foreach (float time in new[]{1f,2.52f,3.2f,4.6f,7.92f,8.5f,10.8f,15.6f,20f})
        {
            yield return Until(()=>Field<float>(mission,"sceneTime")>=time || !MoonMission.CinematicActive,32f);
            Require(MoonMission.CinematicActive,"Lobby shot "+time);
            if (time==2.52f)
            {
                var pillar=Field<System.Array>(mission,"lobbyPillars").GetValue(0);
                Record((int)pillar.GetType().GetProperty("Flying",Instance).GetValue(pillar)>0,"Flying fragments after incoming fire");
                Record(Field<float>(mission,"lobbySpeed")<.7f && Time.timeScale==1f,"Local slow motion");
            }
            Require(Field<System.Array>(mission,"lobbyPillars").Cast<Component>().All(p=>
            {
                var dust=p.GetComponentInChildren<ParticleSystem>();
                return dust.particleCount==0 || dust.GetComponent<Renderer>().bounds.size.magnitude<4f;
            }),"Dust stays local at "+time);
            yield return CaptureScene(session.Player.PlayerCamera,"Lobby"+time);
        }
        yield return Until(()=>!MoonMission.CinematicActive,5f);
        Require(State(mission).spaceportCleared && Field<int>(mission,"lobbyCue")==10,"All ten shots and lobby checkpoint");
        Record(Field<int>(mission,"lobbyImpacts")==10,"Every shot reached its impact");
        var pillars=Field<System.Array>(mission,"lobbyPillars").Cast<Component>().ToArray();
        Record(pillars.Take(4).All(p=>(int)p.GetType().GetProperty("Broken",Instance).GetValue(p)==1),"Four destructible sections opened");
        Require(session.Player.enabled && session.Player.GetComponent<PlayerWeaponsManager>().enabled,"Movement and weapons restored");
        yield return new WaitForSecondsRealtime(.5f);
        var player=session.Player;
        var lobby=player.transform.position;
        var weapons=player.GetComponent<PlayerWeaponsManager>();
        Require(weapons.WeaponCamera.enabled && weapons.GetActiveWeapon().WeaponRoot.activeInHierarchy,"FPS weapon restored after landing");
        var kai=Field<Transform>(mission,"kai");
        Require(kai.GetComponentsInChildren<SkinnedMeshRenderer>().All(r=>r.name!="male_worksuit01" || r.forceRenderingOff),"Kai workwear hidden");
        Require(kai.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r=>r.name=="Player EVA suit" && r.enabled),"Kai fitted uniform visible");
        Require(!pillars.Any(p=>p.GetComponentInChildren<ParticleSystem>().particleCount>0),"Lobby dust cleared");
        Require(Vector3.Distance(lobby,Field<Transform>(mission,"objective").position)<15f,"Player remains in lobby");
        yield return CaptureScene(player.PlayerCamera,"LobbyPlayable");
        var post=pillars[4];
        var gun=player.GetComponent<PlayerWeaponsManager>().GetActiveWeapon();
        var target=post.transform.position+Vector3.up*1.35f;
        var heading=Quaternion.LookRotation(Vector3.ProjectOnPlane(target-player.transform.position,Vector3.up));
        player.transform.rotation=heading;
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState{rightTrigger=1f});
        yield return new WaitForSecondsRealtime(1.6f);
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        Record(gun && (int)post.GetType().GetProperty("Broken",Instance).GetValue(post)>0,"Player fire breaks a pillar");
        Call(mission,"Enter",MoonMission.Phase.Surface);
        yield return null;
        Require(!MoonMission.CinematicActive && Vector3.Distance(lobby,player.transform.position)<1f,"Checkpoint reload stays inside");
        State(mission).spaceportCleared=false;
        Call(mission,"Enter",MoonMission.Phase.Landing);
        Set(mission,"flightLanding",true);
        Call(mission,"UpdateFlightCinematic",true);
        yield return null;
        yield return JetButton(GamepadButton.South);
        Require(!MoonMission.CinematicActive && State(mission).spaceportCleared && player.enabled,"Xbox skip restores lobby controls");
        yield return new WaitForSecondsRealtime(.6f);
        yield return Tap(Key.Z);
        var view=player.GetComponent("InvasionTacticalCamera");
        yield return Until(()=>Field<Camera>(view,"chase") && Field<Camera>(view,"chase").enabled,30f);
        var chase = Field<Camera>(view,"chase");
        yield return new WaitForSecondsRealtime(.6f);
        yield return CaptureScene(chase,"LobbyThirdPerson");
        Set(view,"orbitYaw",175f);
        yield return new WaitForSecondsRealtime(.35f);
        yield return CaptureScene(chase,"LobbyFace");
        Require(!Object.FindObjectsByType<SkinnedMeshRenderer>().Any(r=>r.transform.IsChildOf(Field<GameObject>(view,"avatar").transform) && r.sharedMaterials.Any(m=>m && !m.shader.isSupported)),"Chase avatar shaders supported");
        Set(view,"orbitYaw",0f);
        yield return new WaitForSecondsRealtime(.3f);
        var avatar = Field<GameObject>(view,"avatar");
        foreach (var renderer in avatar.GetComponentsInChildren<SkinnedMeshRenderer>())
            foreach (var material in renderer.sharedMaterials)
                if (material) File.AppendAllText(Report, $"Avatar {renderer.name} {material.name} {material.shader.name} {material.shader.isSupported}\n");
        var start=player.transform.position;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.LeftShift,Key.C));
        yield return new WaitForSecondsRealtime(.25f);
        Record(player.IsCrouching && Vector3.Distance(start,player.transform.position)>.8f,"Sprint into a low slide");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return new WaitForSecondsRealtime(.8f);
        Record(!player.IsCrouching,"Slide recovery");
        start=player.transform.position;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D,Key.C));
        yield return new WaitForSecondsRealtime(.27f);
        Record(Vector3.Distance(start,player.transform.position)>.65f && !player.IsCrouching,"Lateral dodge in gameplay");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return new WaitForSecondsRealtime(.6f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
        for(int i=0;i<10 && !IsPhase(mission,MoonMission.Phase.Market);i++)
        {
            yield return new WaitForSecondsRealtime(1f);
            File.AppendAllText(Report,$"Walk {i} {player.transform.position-lobby} {player.transform.forward} input {player.GetComponent<PlayerInputHandler>().GetMoveInput()} cycling {Field<bool>(mission,"cyclingGate")}\n");
        }
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        Require(IsPhase(mission,MoonMission.Phase.Market),"Walk through market entrance");
        Record(Field<object>(mission,"sceneShot").ToString()=="Market","Naomi introduction starts");
        yield return Tap(Key.Enter);
        yield return Until(()=>chase.enabled,15f);
        yield return Tap(Key.Z);
        yield return null;
        Require(weapons.WeaponCamera.enabled && weapons.GetActiveWeapon().WeaponRoot.activeInHierarchy,"FPS weapon visible after TPS and market film");
        Call(mission,"Enter",MoonMission.Phase.Survey);
        yield return new WaitForSecondsRealtime(.8f);
        var max=Field<Transform>(mission,"max");
        foreach (var actor in new[]{Field<Transform>(mission,"kai"),max})
            Require(actor.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r=>r.name=="Player EVA suit" && r.enabled),"Exterior pressure gear "+actor.name);
        yield return Tap(Key.Z);
        yield return Until(()=>chase.enabled,15f);
        yield return new WaitForSecondsRealtime(.6f);
        yield return CaptureScene(chase,"KeplerThirdPerson");
        var pack=GameObject.Find("Planetary descent jetpack");
        Require(pack && pack.GetComponentsInChildren<Renderer>().Length>0,"Single jetpack mounted on the EVA rig");
        Require(!Field<GameObject>(view,"avatar").GetComponentsInChildren<SkinnedMeshRenderer>().Any(r=>r.name=="EVA equipment" && r.enabled),"No duplicate life support pack");
        Call(mission,"Enter",MoonMission.Phase.Landing);
        yield return null;
        Require(!chase.enabled && !weapons.WeaponCamera.enabled && !weapons.WeaponParentSocket.gameObject.activeInHierarchy,"TPS to flight hides weapon and chase camera");
        yield return CaptureScene(player.PlayerCamera,"LandingFromTPS");
        Call(mission,"Enter",MoonMission.Phase.Surface);
        yield return Until(()=>chase.enabled,15f);
        yield return Tap(Key.Z);
        yield return null;
        Require(weapons.WeaponCamera.enabled && weapons.GetActiveWeapon().WeaponRoot.activeInHierarchy,"FPS weapon restored after TPS flight");
    }

    static IEnumerator CheckMissionSquad(FreeRoamSession session)
    {
        var type = typeof(FreeRoamSession).Assembly.GetType("FarAwayHome.Gameplay.MarsInvasion");
        var previous = session.GetComponent(type);
        if (previous) Object.Destroy(previous);
        yield return null;
        Call(session,"StartHomecoming",FreeRoamSession.MissionChapter.StreetBattle);
        var director = session.GetComponent(type);
        var player = session.Player;
        var view = player.GetComponent("InvasionTacticalCamera");
        var input = player.GetComponent<PlayerInputHandler>();
        Cursor.lockState = CursorLockMode.Locked;
        yield return Until(()=>Field<Transform>(director,"cityAssaultRoot") && player.IsGrounded && input.CanProcessInput() && !input.ActivityCapturesInput,30f);
        Require(Field<Transform>(director,"cityAssaultRoot") && !input.ActivityCapturesInput,"Mission 1 street battle ready");
        var may = Field<Transform>(director,"may");
        var ally = may.GetComponent<MainHubFemaleSoldierCompanion>();
        File.AppendAllText(Report,"Mission Maxime "+may.name+" AI "+ally.enabled+" distance "+Vector3.Distance(may.position,player.transform.position)+"\n");
        yield return Tap(Key.Z);
        yield return Until(()=>Field<Camera>(view,"chase") && Field<Camera>(view,"chase").enabled,35f);
        var camera = Field<Camera>(view,"chase");
        Require(camera && camera.enabled,"Mission 1 camera active");
        yield return CaptureScene(camera,"MissionSquadStart");
        yield return Tap(Key.X);
        yield return new WaitForSecondsRealtime(.55f);
        Record(Field<GameObject>(view,"partnerModel"),"Mission 1 Maxime switch");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.LeftShift));
        for(int i=0;i<6;i++)
        {
            yield return new WaitForSecondsRealtime(.65f);
            yield return new WaitForEndOfFrame();
            var body=Field<GameObject>(view,"avatar");
            var rig=body.GetComponentInChildren<Animator>();
            var head=rig && rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.Head) : null;
            var point=head ? camera.WorldToViewportPoint(head.position) : Vector3.zero;
            Record(camera.enabled && point.z>.5f && point.z<5f && point.x>0f && point.x<1f && point.y>0f && point.y<1f,
                "Mission character in frame "+i);
            File.AppendAllText(Report,$"Frame {i} {body.name} scale {body.transform.lossyScale} head {point} distance {Vector3.Distance(camera.transform.position,player.transform.position):F2} FOV {camera.fieldOfView:F1} active {camera.enabled} visible {body.GetComponentsInChildren<Renderer>().Count(r=>r.enabled && !r.forceRenderingOff)}\n");
            yield return null;
            yield return CaptureScene(camera,"MissionSquad"+i);
        }
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
        if(Field<GameObject>(view,"partnerModel")) yield return JetButton(GamepadButton.North);
        yield return new WaitForSecondsRealtime(.6f);
        Record(!Field<GameObject>(view,"partnerModel") && camera.enabled,"Xbox Y returns to Maximus in Mission 1");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.LeftShift));
        for (int i=0; i<5; i++)
        {
            yield return new WaitForSecondsRealtime(.5f);
            yield return new WaitForEndOfFrame();
            var pilot=Field<GameObject>(view,"avatar").GetComponentInChildren<Animator>();
            var pilotHead=camera.WorldToViewportPoint(pilot.GetBoneTransform(HumanBodyBones.Head).position);
            File.AppendAllText(Report,$"Maximus sprint {i} {pilotHead} root {pilot.transform.position} player {player.transform.position}\n");
            Record(pilotHead.z>.5f && pilotHead.z<5f && pilotHead.y>0f && pilotHead.y<1f,"Maximus sprint frame "+i);
        }
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
        yield return CaptureScene(camera,"MissionSquadSprint");
        var center = Field<Vector3>(director,"raidCenter");
        typeof(FreeRoamSession).GetMethod("TravelOnMars",Instance,null,new[]{typeof(Vector3),typeof(Quaternion)},null)
            .Invoke(session,new object[]{center,Quaternion.identity});
        yield return Until(()=>Field<Transform>(director,"squadArrivalRoot"),45f);
        Require(Field<Transform>(director,"squadArrivalRoot"),"Rescue takes over camera");
        yield return Tap(Key.Enter);
        yield return new WaitForSecondsRealtime(1.3f);
        if (Field<Transform>(director,"squadArrivalRoot")) yield return Tap(Key.Enter);
        yield return Until(()=>camera.enabled,10f);
        Record(camera.enabled && Field<GameObject>(view,"avatar").activeInHierarchy,"Third person after rescue");
        yield return CaptureScene(camera,"MissionSquadReturn");
    }

    static IEnumerator CheckSquad(FreeRoamSession session)
    {
        var player = session.Player;
        var view = player.GetComponent("InvasionTacticalCamera");
        var input = player.GetComponent<PlayerInputHandler>();
        Cursor.lockState = CursorLockMode.Locked;
        yield return Until(()=>player.IsGrounded && input.CanProcessInput() && !input.ActivityCapturesInput,12f);
        Require(player.IsGrounded && input.CanProcessInput() && !input.ActivityCapturesInput,"On-foot input ready");
        yield return Tap(Key.Z);
        yield return Until(()=>Field<Camera>(view,"chase") && Field<Camera>(view,"chase").enabled,35f);
        var camera = Field<Camera>(view,"chase");
        Require(camera && camera.enabled,"Third-person chase camera");
        var heading = player.transform.forward;
        InputSystem.QueueStateEvent(pad,new GamepadState{rightStick=Vector2.right});
        yield return new WaitForSecondsRealtime(.6f);
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        Record(Mathf.Abs(Field<float>(view,"orbitYaw"))>10f && Vector3.Angle(heading,player.transform.forward)<2f,"Orbit without turning the body");
        yield return CaptureScene(camera,"SquadOrbit");
        Set(view,"orbitYaw",0f);
        yield return null;
        yield return CaptureScene(camera,"SquadMaximus");
        var foot = player.transform.position;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.SetPositionAndRotation(foot + player.transform.forward * 1.15f + Vector3.up * .55f,player.transform.rotation);
        wall.transform.localScale = new Vector3(5,1.1f,.2f);
        Physics.SyncTransforms();
        yield return Tap(Key.Space);
        Record(Field<Collider>(view,"cover") && player.IsCrouching,"Low cover crouch");
        yield return CaptureScene(camera,"SquadCover");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D));
        yield return new WaitForSecondsRealtime(.42f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
        Record(Field<Collider>(view,"cover") && Vector3.Distance(foot,player.transform.position)>.35f,"Slide along cover");
        InputSystem.QueueStateEvent(pad,new GamepadState{leftTrigger=1f});
        yield return new WaitForSecondsRealtime(.35f);
        Record(!player.IsCrouching,"Peek over low cover");
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        yield return Tap(Key.Space);
        Record(!Field<Collider>(view,"cover"),"Release cover");
        Object.Destroy(wall);
        yield return null;
        var weapons = player.GetComponent<PlayerWeaponsManager>();
        var slot = Enumerable.Range(0,4).FirstOrDefault(i=>i!=weapons.ActiveWeaponIndex && weapons.GetWeaponAtSlotIndex(i));
        if (slot != weapons.ActiveWeaponIndex && weapons.GetWeaponAtSlotIndex(slot))
        {
            yield return JetButton(new[]{GamepadButton.DpadLeft,GamepadButton.DpadRight,GamepadButton.DpadDown,GamepadButton.DpadUp}[slot]);
            yield return Until(()=>weapons.ActiveWeaponIndex==slot,3f);
            Record(weapons.ActiveWeaponIndex==slot,"D-pad direct weapon selection");
        }
        var ally = Object.FindObjectsByType<MainHubFemaleSoldierCompanion>().FirstOrDefault(a=>MaximeVoice.IsMaxime(a));
        Require(ally,"Maxime available");
        Call(ally,"ArriveWithPlayer",player.transform.position+player.transform.right*2f,player.transform.rotation);
        yield return null;
        yield return Tap(Key.X);
        yield return new WaitForSecondsRealtime(.45f);
        Require(Field<GameObject>(view,"partnerModel"),"Control Maxime");
        yield return CaptureScene(camera,"SquadMaxime");
        var pack = player.GetComponent<Jetpack>();
        Require(pack,"Jetpack installed");
        pack.TryUnlock();
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.South));
        yield return Until(()=>pack.IsThrusting,2f);
        yield return new WaitForSecondsRealtime(.35f);
        Record(pack.IsThrusting && Field<GameObject>(pack,"m_DropModel") && Field<GameObject>(pack,"m_DropModel").activeSelf &&
            Field<float>(view,"flightPose")>.5f,"Maxime thrust and airborne pose");
        yield return CaptureScene(camera,"SquadMaximeFlight");
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return Until(()=>player.IsGrounded,8f);
        yield return JetButton(GamepadButton.North);
        yield return new WaitForSecondsRealtime(.4f);
        Require(!Field<GameObject>(view,"partnerModel") && !PhotoMode.CapturesInput,"Return to Maximus");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Space));
        yield return Until(()=>pack.IsThrusting,2f);
        yield return new WaitForSecondsRealtime(.35f);
        Record(pack.IsThrusting && Field<GameObject>(pack,"m_DropModel") && Field<GameObject>(pack,"m_DropModel").activeSelf &&
            Field<float>(view,"flightPose")>.5f,"Maximus thrust and airborne pose");
        var nozzles = Field<GameObject>(pack,"m_DropModel").GetComponentsInChildren<MeshRenderer>()
            .Where(r=>r.name=="Soft ion exhaust").ToArray();
        Record(nozzles.Length==2 && nozzles.All(r=>r.enabled && r.sharedMaterial.GetFloat("_Power")>0f),
            "Both nozzles emit plasma under thrust");
        InputSystem.QueueStateEvent(pad,new GamepadState{rightStick=Vector2.right});
        yield return new WaitForSecondsRealtime(.4f);
        yield return CaptureScene(camera,"SquadFlight");
        InputSystem.QueueStateEvent(pad,new GamepadState());
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return Until(()=>player.IsGrounded,8f);
        yield return new WaitForSecondsRealtime(.4f);
        Record(nozzles.All(r=>!r.gameObject.activeInHierarchy),"Exhaust off after landing");
        yield return JetButton(GamepadButton.LeftShoulder);
        yield return null;
        Require(!camera.enabled && player.PlayerCamera.cullingMask!=0,"First person restored");
    }

    static IEnumerator Run()
    {
        if (!MenuReplay) InstallInput();
        CheckLegacySnapshot();
        var fx = typeof(MoonMission).Assembly.GetType("FarAwayHome.Gameplay.LatticeCarbineFx");
        fx.GetMethod("MakeMaterials",Static).Invoke(null,null);
        var original=(Transform)fx.GetMethod("Quad",Static).Invoke(null,new object[]{"QA flare",null,0,null});
        var clone=Object.Instantiate(original);
        Object.Destroy(original.gameObject);
        yield return null;
        fx.GetMethod("Tint",Static).Invoke(null,new object[]{clone,Color.white});
        Require(clone.GetComponent<MeshFilter>().sharedMesh && clone.GetComponent<Renderer>().HasPropertyBlock(),"Cloned flare remains tintable after original destruction");
        Object.Destroy(clone.gameObject);
        var session = Object.FindAnyObjectByType<FreeRoamSession>();
        yield return Until(()=>session && session.Player && Field<bool>(session,"ready"),30f);
        Require(session && session.Player && Field<bool>(session,"ready"),"Main_Scene full campaign session initialized");
        if (SessionState.GetBool("LobbyPreview",false))
        {
            SessionState.SetBool("LobbyPreview",false);
            yield return CheckLobby(session);
            yield break;
        }
        if (SessionState.GetBool("MissionSquadPreview",false))
        {
            SessionState.SetBool("MissionSquadPreview",false);
            yield return CheckMissionSquad(session);
            yield break;
        }
        if (SessionState.GetBool("SquadPreview",false))
        {
            SessionState.SetBool("SquadPreview",false);
            yield return CheckSquad(session);
            yield break;
        }
        if(SessionState.GetBool("MarketFilmPreview",false))
        {
            SessionState.SetBool("MarketFilmPreview",false);
            var market=session.gameObject.AddComponent<MoonMission>();
            typeof(FreeRoamSession).GetProperty("MoonMission",Instance).SetValue(session,market);
            Call(market,"Begin",session,null,new MoonMission.Checkpoint {phase=MoonMission.Phase.Market},false);
            yield return new WaitForSecondsRealtime(1f);
            for(int i=0;i<4;i++)
            {
                var actor=Field<Transform[]>(market,"filmCrew")[i];
                var rig=actor?actor.GetComponentInChildren<Animator>():null;
                File.AppendAllText(Report,$"Cast {i} {actor} {rig} human={rig && rig.isHuman} grip={Field<Transform[]>(market,"filmGuns")[i]}\n");
            }
            File.AppendAllText(Report,$"Market {Field<object>(market,"sceneShot")} guards={Field<IList>(market,"filmGuards").Count} time={Field<float>(market,"sceneTime")} waiting={Field<float>(market,"filmWait")}\n");
            foreach(float at in new[]{2.2f,4.2f,6.2f,10.5f,14.7f,19f,23f,27f})
            {
                yield return Until(()=>Field<float>(market,"sceneTime")>=at || !MoonMission.CinematicActive,26f);
                Require(MoonMission.CinematicActive,"Market shot "+at);
                ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Market"+at+".png");
                yield return null;
            }
            yield return Until(()=>!MoonMission.CinematicActive,6f);
            Require(Field<int>(market,"filmCue")==18 && Field<float>(market,"sceneTime")>=30f,"Full squad fire sequence");
            Require(session.Player.enabled && session.Player.GetComponent<PlayerWeaponsManager>().enabled,"FPS controls restored");
            Require(Field<IList>(market,"squad").Count==2 && Field<IList>(market,"hostiles").Count==3,"Live squad and guards preserved");
            Call(market,"Enter",MoonMission.Phase.Market);
            yield return null;
            InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.South));
            yield return null;
            InputSystem.QueueStateEvent(pad,new GamepadState());
            yield return null;
            Require(!MoonMission.CinematicActive && session.Player.enabled,"Controller skip restores control");
            yield break;
        }
        if (SessionState.GetBool(Running + ".mech", false))
        {
            if (SessionState.GetBool(Running + ".rescue", false))
                yield return CheckRescue(session);
            else if (SessionState.GetBool(Running + ".helix", false))
                yield return CheckHelix(session);
            else if (SessionState.GetBool(Running + ".jets", false))
                yield return CheckJets(session);
            else if (SessionState.GetBool(Running + ".ending", false))
                yield return CheckReturn(session);
            else if (SessionState.GetBool(Running + ".callNaomi", false))
                yield return CheckCallNaomi(session);
            else if (SessionState.GetBool(Running + ".naomi", false))
                yield return CheckNaomi(session);
            else yield return CheckMech(session);
            yield break;
        }
        if (SessionState.GetBool(Running + ".sandboard", false))
        {
            yield return CheckSandboard(session);
            yield break;
        }
        if (Environment.GetCommandLineArgs().Contains("-fahFlightOnly"))
        {
            Require(!Mission(session),"Isolated flight entry");
            var flight=session.gameObject.AddComponent<MoonMission>();
            typeof(FreeRoamSession).GetProperty("MoonMission",Instance).SetValue(session,flight);
            Call(flight,"Begin",session,null,new MoonMission.Checkpoint {phase=MoonMission.Phase.Patrol});
            for(int branch=0;branch<2;branch++)
            {
                if(branch==1) Call(flight,"Enter",MoonMission.Phase.Patrol);
                yield return PressChoice(flight,branch);
                yield return CheckDefenseRoute(session,flight,branch);
            }
            yield return Flight(session,flight,MoonMission.Phase.Landing);
            Require(IsPhase(flight,MoonMission.Phase.Surface),"Defense exit reaches surface");
            yield break;
        }
        if (MenuReplay)
        {
            session.Player.GetComponent<Health>().OnDamaged += (amount,source) =>
                File.AppendAllText(Report,$"DAMAGE {amount:F2} source {(source ? source.name : "environment")} phase {Mission(session)?.name} at {session.Player.transform.position} velocity {session.Player.CharacterVelocity}\n{Environment.StackTrace}\n");
        }
        else
        {
            Require(!Mission(session),"Existing saved free-roam data does not silently start Mission 3");
            var playerHealth=session.Player.GetComponent<Health>();
            playerHealth.Invincible=true;
            yield return CheckWeapon(session,"Before Mission 2 handoff");

            // Use the supported rescued-carrier checkpoint, then run the actual debrief and landing.
            session.StartCoroutine((IEnumerator)Call(session,"LoadOrbitalPrison",2,0));
            yield return Until(()=>Prison(session) && Field<bool>(Prison(session),"extractionComplete"),80f);
            var prison = Prison(session);
            Require(prison && Field<bool>(prison,"extractionComplete"),"Mission 2 rescued-carrier checkpoint restores");
            var talk = Interactions(session.Player.GetComponent<PlayerInputHandler>()).LastOrDefault(x=>x.Label=="Talk to Kai" && Field<Transform>(x,"Anchor"));
            Require(talk != null,"Kai's carrier briefing is registered");
            Field<Action>(talk,"Use")();
            yield return Until(()=>Field<bool>(prison,"carrierBriefed"),65f);
            Require(Field<bool>(prison,"carrierBriefed"),"Actual Kai dialogue finishes and unlocks Mars landing");
            Call(session,"ReturnFromPrisonCarrier");
            yield return Until(()=>!Prison(session)&&FreeRoamSession.MissionTwoComplete&&!Field<bool>(session,"loadingPrison"),50f);
            Require(!Prison(session) && FreeRoamSession.MissionTwoComplete,"Actual Voss landing completes Mission 2 and unloads carrier");
            yield return CheckWeapon(session,"After Mission 2 landing");

        }

        for(int route=0;route<(MenuReplay ? 1 : 2);route++)
        {
            if (!MenuReplay) Call(session,"LaunchMissionThreeFromProgress");
            yield return Until(()=>Mission(session),12f);
            var mission=Mission(session);
            Require(mission&&IsPhase(mission,MoonMission.Phase.Briefing),"Mission 3 Progress entry route "+route);
            if (Field<bool>(mission,"incomingVoss"))
            {
                Require(Field<IList>(mission,"vossSurfaces").Count>0,"Incoming call projects Dr. Voss");
                yield return new WaitForSecondsRealtime(.5f);
                ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Voss-call.png");
                if (MenuReplay)
                {
                    yield return PressChoice(mission,1);
                    Require(!Mission(session),"Declining the call restores free roam");
                    Require(Interact(session,"Talk to Dr. Voss"),"In-person briefing after declining");
                    mission = Mission(session);
                    Require(mission && Field<IList>(mission,"vossSurfaces").Count==0,"In-person Voss retains regular materials");
                    yield return PressChoice(mission,1);
                    Call(session,"LaunchMissionThreeFromProgress");
                    mission = Mission(session);
                    Require(mission && Field<bool>(mission,"incomingVoss"),"Progress can request a new call");
                }
                yield return PressChoice(mission,0);
            }
            if (!MenuReplay && route == 0)
            {
                yield return PressChoice(mission,1);
                yield return null;
                Require(!Mission(session), "Declining the lunar lead restores free roam");
                Require(Interact(session,"Talk to Dr. Voss"), "Voss offers the lunar lead again naturally");
                mission=Mission(session);
                Require(mission&&IsPhase(mission,MoonMission.Phase.Briefing),"Natural Voss re-entry opens briefing");
            }
            yield return CheckLipSync(mission,"Dr. Voss");
            Require(Field<IList>(mission,"vossSurfaces").Count>0 || !MenuReplay,"Answered call keeps Voss projected");
            ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Voss-briefing.png");
            yield return PressChoice(mission,0);
            Require(IsPhase(mission,MoonMission.Phase.Departure),"Briefing accepted");
            Require(Field<IList>(mission,"vossSurfaces").Count==0,"Voss materials restored after briefing");
            Snapshot(session,mission);
            var apron=Field<Transform>(mission,"objective");
            if (!MenuReplay && route==0)
            {
                string path=Path.GetFullPath("Temp/FAH-Moon-recovery-test.json");
                File.WriteAllText(path,JsonUtility.ToJson(Call(session,"Capture")));
                object[] data={File.ReadAllText(path),null};
                File.Delete(path);
                Require((bool)typeof(FreeRoamSession).GetMethod("TryDecode",Static).Invoke(null,data),"Decode isolated departure save");
                var resume=Field<MoonMission.Checkpoint>(data[1],"moon");
                Object.Destroy(mission);
                yield return null;
                Call(session,"StartMoonMission",resume);
                mission=Mission(session);
                Require(IsPhase(mission,MoonMission.Phase.Departure),"Recreate mission at saved departure");
            }
            else if (!MenuReplay)
            {
                var vitals=session.Player.GetComponent<Health>();
                vitals.Invincible=false;
                vitals.TakeDamage(100000,null);
                Require(session.Player.IsDead,"Lethal damage at launch");
                yield return Until(()=>!session.Player.IsDead,10f);
                Require(!session.Player.IsDead && IsPhase(mission,MoonMission.Phase.Departure),"Death restores departure checkpoint");
                vitals.Invincible=true;
            }
            else Call(session,"MoveMoonPlayer",apron.position-new Vector3(0,.85f,5.6f),Quaternion.identity);
            yield return null;
            var controls=session.Player.GetComponent<PlayerInputHandler>();
            yield return Until(()=>controls.OwnsContextInteraction(mission),4f);
            var marker=Field<Transform>(mission,"objective");
            if (MenuReplay)
            {
                var jetpack=session.Player.GetComponent<Jetpack>();
                bool clear=jetpack && jetpack.JetpackVfx.Length>0;
                if(jetpack) foreach(var trail in jetpack.JetpackVfx)
                    clear &= trail && trail.particleCount==0 && trail.emission.rateOverDistanceMultiplier==0;
                Record(clear,"No distance or idle jetpack trails at departure");
                var dummy=new GameObject("QA impact").AddComponent<Health>();
                dummy.CurrentHealth=0;
                Call(session.Player,"CombatHit",dummy,5f,session.Player.gameObject);
                Call(session.Player,"CombatHit",dummy,5f,session.Player.gameObject);
                Record(Field<int>(session.Player,"chain")==2 && Field<int>(session.Player,"style")>=225,"Style chain multiplies consecutive eliminations");
                Call(session.Player,"Hurt",1f,dummy.gameObject);
                Record(Field<int>(session.Player,"chain")==0,"Damage breaks the chain");
                Object.Destroy(dummy.gameObject);
            }
            File.AppendAllText(Report,$"Boarding player={session.Player.transform.position} marker={marker.position} owns={controls.OwnsContextInteraction(mission)} input={controls.CanProcessInput()} captured={controls.ActivityCapturesInput} pad={controls.BindingName(UnifiedControl.Interact,true)}\n");
            if (route==1 || MenuReplay)
            {
                pad.MakeCurrent();
                var button=GamepadButton.West;
                InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(button));
                yield return null;
                InputSystem.QueueStateEvent(pad,new GamepadState());
                yield return Until(()=>IsPhase(mission,MoonMission.Phase.Patrol),1f);
                File.AppendAllText(Report,$"{button} pressed={pad[button].isPressed} action={controls.Held(UnifiedControl.Interact)} phase={State(mission).phase}\n");
                InputSystem.QueueStateEvent(pad,new GamepadState());
                yield return null;
            }
            if (route==1 || MenuReplay) Record(IsPhase(mission,MoonMission.Phase.Patrol),"Xbox X tap boards at departure");
            if (IsPhase(mission,MoonMission.Phase.Departure)) yield return Tap(Key.E);
            Require(IsPhase(mission,MoonMission.Phase.Patrol),"Board Maximus's fighter from the apron");
            yield return null;
            Require(IsPhase(mission,MoonMission.Phase.Patrol),"Patrol hail reached");
            Require(Field<Transform>(mission,"patrolLead"),"Customs fighter present for hail");
            yield return PressChoice(mission,route);
            Require(State(mission).highAlert==(route==1),"Patrol branch choice persists");
            yield return CheckDefenseRoute(session,mission,route);
            yield return Flight(session,mission,MoonMission.Phase.Landing);
            yield return Until(()=>!MoonMission.CinematicActive,48f);
            yield return CheckWeapon(session,"After lunar touchdown");
            Require(IsPhase(mission,MoonMission.Phase.Surface),"Lunar landing reaches the surface");
            Snapshot(session,mission);
            Require(State(mission).spaceportCleared,"Spaceport checkpoint after touchdown");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
            yield return Until(()=>IsPhase(mission,MoonMission.Phase.Market),10f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
            yield return Until(()=>IsPhase(mission,MoonMission.Phase.Market),5f);
            yield return Ground(session,mission,MoonMission.Phase.Market,"Enter Naomi's workshop");
            yield return CheckNaomiPresentation(mission);
            Require(Interact(session,"Talk to Naomi",Field<Transform>(mission,"objective")),"Naomi interaction");
            var workshop = Field<Transform>(mission,"district");
            yield return CheckLipSync(mission,"Naomi");
            yield return PressChoice(mission,0);
            yield return CheckNaomiPresentation(mission);
            Require(Field<Transform>(mission,"district") == workshop,"Weapon offer stays at the same counter");
            Require(Interact(session,"Accept Hellraizer",Field<Transform>(mission,"objective")),"Gift interaction");
            yield return PressChoice(mission,0);
            Require(IsPhase(mission,MoonMission.Phase.Training)&&State(mission).giftReceived,"Hellraizer gift granted");
            Snapshot(session,mission);
            yield return CheckWeapon(session,"Hellraizer training");
            Require(Interact(session,"Finish training",Field<Transform>(mission,"objective")),"Training optional exit");
            yield return null;
            yield return CheckNaomiPresentation(mission);
            Require(Interact(session,"Locate the signed ledger",Field<Transform>(mission,"objective")),"Ledger terminal");
            yield return PressChoice(mission,0);
            Require(State(mission).inviteNaomi && !State(mission).ledgerReceived,"Naomi invited before the signed record is recovered");
            yield return Ground(session,mission,MoonMission.Phase.Guards,null);
            yield return Ground(session,mission,MoonMission.Phase.Bots,null);
            yield return Until(()=>!Field<bool>(mission,"breachPending"),30f);
            Require(!Field<bool>(mission,"breachPending"),"Mech breach animation completes");
            yield return Ground(session,mission,MoonMission.Phase.Mech,"Rescue Naomi and exit to Kepler");
            foreach (var phase in new[] { MoonMission.Phase.Survey, MoonMission.Phase.Uplink, MoonMission.Phase.Power })
            {
                Require(IsPhase(mission,phase),"Lunar raid leg "+phase);
                var siteMarker=Field<Transform>(mission,"objective");
                Call(session,"MoveMoonPlayer",siteMarker.position-Vector3.forward*3,Quaternion.identity);
                yield return Until(()=>Field<bool>(mission,"defendersDeployed"),8f);
                yield return Ground(session,mission,phase,siteMarker.name);
            }
            Require(IsPhase(mission,MoonMission.Phase.Evacuation) && State(mission).ledgerReceived &&
                State(mission).giftReceived,"Kepler record secured and Faraday jammer disabled");
            Snapshot(session,mission);
            Require(Interact(session,"Board the formation and launch",Field<Transform>(mission,"objective")),"Return launch interaction");
            yield return null;
            yield return Flight(session,mission,MoonMission.Phase.Escape);
            yield return Flight(session,mission,MoonMission.Phase.MarsLanding);
            Require(IsPhase(mission,MoonMission.Phase.Debrief),"Enter debrief after Mars landing");
            Snapshot(session,mission);
            yield return Until(()=>Field<bool>(mission,"incomingVoss"),5f);
            Require(Field<bool>(mission,"incomingVoss"),"Incoming debrief call after landing");
            yield return PressChoice(mission,1);
            Require(IsPhase(mission,MoonMission.Phase.Debrief) && !Field<bool>(mission,"modal"),"Declining preserves the debrief objective");
            Require(Interact(session,"Deliver Naomi's ledger to Voss",Field<Transform>(mission,"objective")),"Voss debrief interaction");
            Require(Field<IList>(mission,"vossSurfaces").Count==0,"In-person debrief uses regular materials");
            yield return new WaitForSecondsRealtime(.45f);
            ScreenCapture.CaptureScreenshot("Logs/Mission3QA/Voss-debrief.png");
            yield return PressChoice(mission,0);
            yield return null;
            Require(!Mission(session)&&FreeRoamSession.MissionThreeComplete,"Route "+route+" completes and restores free roam");
            Require(Interact(session,"Talk to Dr. Voss"),"Post-mission Voss conversation available");
            yield return null;
            Require(!Mission(session) && FreeRoamSession.MissionThreeComplete,"Voss acknowledges completion without restarting");
            yield return CheckWeapon(session,"After Mission 3 route "+route);
        }
    }
}

#endif
