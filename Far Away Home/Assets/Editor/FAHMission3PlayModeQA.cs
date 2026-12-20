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
    const string Running = "FAH.Mission3.QA.Running";
    const string SaveGuard = "FAH.CompanionRepair.Verification";
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly string[] Prefs = {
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
    public static void RunBatch()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Start this QA from Edit Mode."); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(Report));
        if (File.Exists(Report)) File.Copy(Report, Path.Combine(Path.GetDirectoryName(Report), "results-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"));
        File.WriteAllText(Report, "Mission 3 Play Mode integration QA\n");
        SessionState.SetBool(Running, true);
        SessionState.SetBool(Running + ".batch", Application.isBatchMode);
        SessionState.SetBool(Running + ".previousSaveGuard", SessionState.GetBool(SaveGuard, false));
        SessionState.SetBool(SaveGuard, true);
        foreach (var key in Prefs)
        {
            SessionState.SetBool(Running + "." + key + ".present", PlayerPrefs.HasKey(key));
            SessionState.SetInt(Running + "." + key, PlayerPrefs.GetInt(key));
        }
        if (SceneManager.GetActiveScene().path != "Assets/Main_Scene.unity")
            EditorSceneManager.OpenScene("Assets/Main_Scene.unity", OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    static void StateChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Running, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            passes = failures = 0;
            quitting = false;
            EditorApplication.update += StartWhenSessionExists;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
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
            if (batch) EditorApplication.delayCall += () => EditorApplication.Exit(result);
        }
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
            saved.ledgerReceived == State(mission).ledgerReceived, "Valid checkpoint roundtrip: " + State(mission).phase);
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
        Require(!Field<bool>(mission,"modal") || option == 0 && State(mission).phase == MoonMission.Phase.Patrol,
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
        yield return Until(()=>actor && actor.GetComponent<CompanionAudioLipSync>() && actor.GetComponent<CompanionAudioLipSync>().HasMouthRig,3f);
        var lip = actor ? actor.GetComponent<CompanionAudioLipSync>() : null;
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
        Snapshot(session,mission);
        var before = Field<Vector3>(mission,"flightPosition");
        yield return new WaitForSecondsRealtime(.2f);
        Require((Field<Vector3>(mission,"flightPosition")-before).sqrMagnitude > .01f,"Flight integrates movement " + phase);
        var enemies = Field<IList>(mission,"interceptors");
        float timeout = Time.realtimeSinceStartup+30f;
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Space));
        while (mission && IsPhase(mission,phase) && enemies.Count > 0 && Time.realtimeSinceStartup < timeout)
        {
            var craft = Field<Transform>(enemies[0],"craft");
            if (craft) Aim(mission,craft.position);
            yield return null;
        }
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        Require(enemies.Count == 0,"Scripted aiming and actual keyboard lasers disable all interceptors in "+phase);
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
        Require(Interact(session,terminal,Field<Transform>(mission,"objective")),"Registered objective interaction "+terminal);
        yield return null;
    }

    static IEnumerator WalkLandingPad(FreeRoamSession session, MoonMission mission)
    {
        var player = session.Player;
        var start = player.transform.position;
        Cursor.lockState = CursorLockMode.Locked;
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.LeftShift));
        yield return Until(()=>player.transform.position.z-start.z>30f,15f);
        Record(player.transform.position.z-start.z>30f,"Keyboard navigation crosses the landed craft apron");
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.Space));
        yield return null;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
        yield return Until(()=>player.transform.position.z-start.z>65f,20f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return new WaitForSecondsRealtime(.2f);
        Require(player.transform.position.z-start.z>65f,"Player crosses the pad edge and can continue on lunar terrain");
        Require(IsPhase(mission,MoonMission.Phase.Surface),"Surface navigation preserves the mission state");
    }

    static IEnumerator Run()
    {
        keyboard=InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
        mouse=InputSystem.AddDevice<Mouse>(); mouse.MakeCurrent();
        pad=InputSystem.AddDevice<Gamepad>();
        previousDevices = InputSystem.actions.devices;
        InputSystem.actions.devices = new UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputDevice>(new InputDevice[] { keyboard, mouse, pad });
        CheckLegacySnapshot();
        var session = Object.FindAnyObjectByType<FreeRoamSession>();
        yield return Until(()=>session && session.Player && Field<bool>(session,"ready"),30f);
        Require(session && session.Player && Field<bool>(session,"ready"),"Main_Scene full campaign session initialized");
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

        for(int route=0;route<2;route++)
        {
            Call(session,"LaunchMissionThreeFromProgress");
            yield return Until(()=>Mission(session),12f);
            var mission=Mission(session);
            Require(mission&&IsPhase(mission,MoonMission.Phase.Briefing),"Mission 3 Progress entry route "+route);
            if (route == 0)
            {
                yield return PressChoice(mission,1);
                yield return null;
                Require(!Mission(session), "Declining the lunar lead restores free roam");
                Require(Interact(session,"Talk to Dr. Voss"), "Voss offers the lunar lead again naturally");
                mission=Mission(session);
                Require(mission&&IsPhase(mission,MoonMission.Phase.Briefing),"Natural Voss re-entry opens briefing");
            }
            yield return CheckLipSync(mission,"Dr. Voss");
            yield return PressChoice(mission,0);
            Require(IsPhase(mission,MoonMission.Phase.Departure),"Briefing accepted");
            Snapshot(session,mission);
            Require(Interact(session,"Board the fighter and launch",Field<Transform>(mission,"objective")),"Actual Voss departure interaction");
            yield return null;
            Require(IsPhase(mission,MoonMission.Phase.Patrol),"Patrol hail reached");
            yield return PressChoice(mission,route);
            Require(State(mission).highAlert==(route==1),"Patrol branch choice persists");
            if(route==1) yield return Flight(session,mission,MoonMission.Phase.PatrolFight);
            yield return Flight(session,mission,MoonMission.Phase.Landing);
            yield return CheckWeapon(session,"After lunar touchdown");
            Require(IsPhase(mission,MoonMission.Phase.Surface),"Lunar landing reaches the surface");
            Snapshot(session,mission);
            Require(session.Player.RequiresSpacesuit,"Surface requires EVA equipment");
            yield return CheckWardrobe(Field<Transform>(mission,"kai"),"Kai");
            yield return CheckWardrobe(Field<Transform>(mission,"max"),"Maxime");
            yield return WalkLandingPad(session,mission);
            Require(Interact(session,"Cycle the pressure gate",Field<Transform>(mission,"objective")),"Pressure gate interaction");
            yield return null;
            yield return Ground(session,mission,MoonMission.Phase.Market,"Enter Naomi's workshop");
            yield return CheckNaomiPresentation(mission);
            Require(Interact(session,"Talk to Naomi",Field<Transform>(mission,"objective")),"Naomi interaction");
            yield return CheckLipSync(mission,"Naomi");
            yield return PressChoice(mission,0);
            yield return CheckNaomiPresentation(mission);
            Require(Interact(session,"Accept Hellraizer",Field<Transform>(mission,"objective")),"Gift interaction");
            yield return PressChoice(mission,0);
            Require(IsPhase(mission,MoonMission.Phase.Training)&&State(mission).giftReceived,"Hellraizer gift granted");
            Snapshot(session,mission);
            yield return CheckWeapon(session,"Hellraizer training");
            Require(Interact(session,"Finish training",Field<Transform>(mission,"objective")),"Training optional exit");
            yield return null;
            yield return CheckNaomiPresentation(mission);
            Require(Interact(session,"Review Naomi's ledger",Field<Transform>(mission,"objective")),"Ledger terminal");
            yield return PressChoice(mission,0);
            Require(State(mission).ledgerReceived,"Evidence captured");
            yield return Ground(session,mission,MoonMission.Phase.Guards,"Open freight gate");
            yield return Ground(session,mission,MoonMission.Phase.Bots,"Reach the cargo lift");
            yield return Ground(session,mission,MoonMission.Phase.Mech,"Restore landing pad power");
            Require(IsPhase(mission,MoonMission.Phase.Launch),"Freight corridor resolved");
            Snapshot(session,mission);
            Require(Interact(session,"Board the formation and launch",Field<Transform>(mission,"objective")),"Return launch interaction");
            yield return null;
            yield return Flight(session,mission,MoonMission.Phase.Escape);
            yield return Flight(session,mission,MoonMission.Phase.MarsLanding);
            Require(IsPhase(mission,MoonMission.Phase.Debrief),"Enter debrief after Mars landing");
            Snapshot(session,mission);
            Require(Interact(session,"Deliver Naomi's ledger to Voss",Field<Transform>(mission,"objective")),"Voss debrief interaction");
            yield return PressChoice(mission,0);
            yield return null;
            Require(!Mission(session)&&FreeRoamSession.MissionThreeComplete,"Route "+route+" completes and restores free roam");
            yield return CheckWeapon(session,"After Mission 3 route "+route);
        }
    }
}

#endif
