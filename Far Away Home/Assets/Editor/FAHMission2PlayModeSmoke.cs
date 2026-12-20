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
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Explicit, editor-only integration smoke test for the prison preview scene.
public static class FAHMission2PlayModeSmoke
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static string output;
    static int passes, failures;

    [MenuItem("Tools/Far Away Home/QA/Mission 2 Play Mode Smoke")]
    public static void Run()
    {
        var mission = UnityEngine.Object.FindAnyObjectByType<OrbitalPrisonWalkthrough>();
        if (!EditorApplication.isPlaying || !mission || Flag(mission,"kaiFreed")) { Debug.LogError("Mission 2 QA requires a fresh prison preview in Play Mode."); return; }
        output = Path.GetFullPath("Logs/Mission2QA");
        Directory.CreateDirectory(output);
        passes = failures = 0;
        File.WriteAllText(Path.Combine(output,"results.txt"), "Mission 2 Play Mode integration smoke test\n");
        mission.StartCoroutine(Test(mission));
    }

    [MenuItem("Tools/Far Away Home/QA/Mission 2 No-Kill Hacking Route")]
    public static void RunHackingRoute()
    {
        var mission=UnityEngine.Object.FindAnyObjectByType<OrbitalPrisonWalkthrough>();
        if(!EditorApplication.isPlaying||!mission||Flag(mission,"kaiFreed")) { Debug.LogError("Start a fresh prison preview in Play Mode.");return; }
        output=Path.GetFullPath("Logs/Mission2HackingQA");Directory.CreateDirectory(output);
        passes=failures=0;File.WriteAllText(Path.Combine(output,"results.txt"),"Mission 2 no-kill hacking route\n");
        mission.StartCoroutine(HackingRoute(mission));
    }

    [MenuItem("Tools/Far Away Home/QA/Mission 2 Peaceful Persuasion Route")]
    public static void RunPersuasionRoute()
    {
        var mission=UnityEngine.Object.FindAnyObjectByType<OrbitalPrisonWalkthrough>();
        if(!EditorApplication.isPlaying||!mission||Flag(mission,"kaiFreed")) { Debug.LogError("Start a fresh prison preview in Play Mode.");return; }
        output=Path.GetFullPath("Logs/Mission2PersuasionQA");Directory.CreateDirectory(output);
        passes=failures=0;File.WriteAllText(Path.Combine(output,"results.txt"),"Mission 2 peaceful persuasion route\n");
        mission.StartCoroutine(PersuasionRoute(mission));
    }

    [MenuItem("Tools/Far Away Home/QA/Mission 2 Combat Route")]
    public static void RunCombatRoute()
    {
        var mission=UnityEngine.Object.FindAnyObjectByType<OrbitalPrisonWalkthrough>();
        if(!EditorApplication.isPlaying||!mission||Flag(mission,"kaiFreed")) { Debug.LogError("Start a fresh prison preview in Play Mode.");return; }
        output=Path.GetFullPath("Logs/Mission2CombatQA");Directory.CreateDirectory(output);
        passes=failures=0;File.WriteAllText(Path.Combine(output,"results.txt"),"Mission 2 combat route\n");
        mission.StartCoroutine(CombatRoute(mission));
    }

    static object Get(object obj, string name) => obj.GetType().GetField(name, Fields).GetValue(obj);
    static T Get<T>(object obj, string name) => (T)Get(obj,name);
    static object Invoke(object obj,string name,params object[] args) => obj.GetType().GetMethod(name,Fields).Invoke(obj,args);
    static bool Flag(object obj,string name) => Get<bool>(obj,name);
    static void Check(bool success,string detail)
    {
        if(success) passes++; else failures++;
        var line=(success?"PASS ":"FAIL ")+detail;
        Debug.Log(line);
        File.AppendAllText(Path.Combine(output,"results.txt"),line+"\n");
    }
    static void Capture(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(output,name+".png"));
    static IEnumerator WaitFor(Func<bool> condition,float timeout)
    {
        float until=Time.realtimeSinceStartup+timeout;
        while(!condition()&&Time.realtimeSinceStartup<until)yield return null;
    }
    static IEnumerable<PlayerInputHandler.ContextInteraction> Interactions(PlayerInputHandler input) =>
        (IEnumerable<PlayerInputHandler.ContextInteraction>)Get(input,"interactions");
    static PlayerInputHandler.ContextInteraction Find(PlayerInputHandler input,string text) =>
        Interactions(input).FirstOrDefault(x=>x.Label.StartsWith(text,StringComparison.Ordinal));
    static bool Use(PlayerInputHandler.ContextInteraction entry)
    {
        if(entry==null||Get<Func<bool>>(entry,"Available")?.Invoke()==false)return false;
        Get<Action>(entry,"Use")();return true;
    }
    static void MovePlayer(PlayerCharacterController player,Vector3 position)
    {
        var controller=player.GetComponent<CharacterController>();
        controller.enabled=false;player.transform.position=position;controller.enabled=true;
        Physics.SyncTransforms();
    }

    static IEnumerator HackingRoute(OrbitalPrisonWalkthrough mission)
    {
        var player=Get<PlayerCharacterController>(mission,"player");var input=Get<PlayerInputHandler>(mission,"input");
        player.GetComponent<Health>().Invincible=true;
        var maximus=Get<GameObject>(mission,"prisonMaximus");
        if(!Flag(mission,"scanning"))mission.StartCoroutine("PlayPrisonArrival");
        yield return WaitFor(()=>maximus&&maximus.transform.parent&&maximus.transform.parent.name=="Maximus's interceptor interior",18f);
        if(maximus&&maximus.transform.parent&&maximus.transform.parent.name=="Maximus's interceptor interior")
        {
            yield return new WaitForSecondsRealtime(.35f);
            Capture("maximus-cockpit-lighting");
            Check(maximus.GetComponentsInChildren<SkinnedMeshRenderer>().Any(x=>x.enabled),"Maximus cockpit model visible after lighting adjustment");
        }
        var boarding=GameObject.Find("Maxime · boarding sequence");
        if(boarding)
        {
            var start=boarding.transform.position;
            yield return WaitFor(()=>!boarding||Vector3.Distance(boarding.transform.position,start)>.25f,12f);
            if(boarding)
            {
                var motion=boarding.GetComponents<MonoBehaviour>().FirstOrDefault(x=>x.GetType().Name=="PenalColonyActor");
                var volume=motion?(float)motion.GetType().GetProperty("FootstepVolume",Fields).GetValue(motion):1f;
                Check(Vector3.Distance(boarding.transform.position,start)>.25f&&volume<=.2f,"Maxime walks in arrival shot with reduced footstep volume");
                Capture("maxime-walking");
            }
        }
        yield return WaitFor(()=>!Flag(mission,"scanning"),50f);
        Check(Use(Find(input,"Access prison security network")),"Access security terminal with all guards alive");
        foreach(int option in new[]{2,3,4,5,6,7})Invoke(mission,"SelectTerminalOption",option);
        Check(!mission.MainPower.activeSelf,"Terminal can cut main power");
        var scan=Find(input,"Scan guard eye at K-07");
        var gate=Get<Transform>(mission,"kaiGate");
        Check(Flag(mission,"biometricOverride")&&!Flag(mission,"eyeRecovered"),"Decrypt biometric override without recovering eye");
        Use(scan);Check(gate.gameObject.activeSelf&&!Flag(mission,"kaiFreed"),"Network credentials cannot substitute for K-07 biometric sample");
        Use(scan);yield return new WaitForSecondsRealtime(.8f);
        Check(gate.gameObject.activeSelf&&!Flag(mission,"kaiFreed")&&!Flag(mission,"scanning"),"Repeated tablet use cannot bypass the eye scan");
        var entryToPersuade=Find(input,"Persuade the K-07 guard");
        var anchor=Get<Transform>(entryToPersuade,"Anchor");
        MovePlayer(player,anchor.position-anchor.up*1.35f+anchor.forward*1.8f);
        Cursor.lockState=CursorLockMode.Locked;
        var keyboard=InputSystem.AddDevice<Keyboard>();
        Check(Use(entryToPersuade),"K-07 negotiation starts after network access");
        for(int round=0;round<3;round++)
        {
            yield return WaitFor(()=>Get(mission,"negotiationChoice")!=null,26f);
            if(Get(mission,"negotiationChoice")==null){Check(false,"K-07 negotiation round "+(round+1));break;}
            yield return new WaitForSecondsRealtime(.25f);
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Flag(mission,"negotiationAppealFirst")?Key.Digit1:Key.Digit2));
            yield return new WaitForSecondsRealtime(.15f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return WaitFor(()=>Get(mission,"negotiationChoice")==null,4f);
        }
        InputSystem.RemoveDevice(keyboard);
        yield return WaitFor(()=>Get(mission,"negotiatingGuard")==null,40f);
        Check(!gate.gameObject.activeSelf&&Flag(mission,"kaiFreed")&&Flag(mission,"extractionReady"),"Guard cooperation frees Kai peacefully");
        foreach(var entry in Interactions(input).Where(x=>x.Label.StartsWith("Unlock cell ",StringComparison.Ordinal)).ToArray()) {Use(entry);Use(entry);}
        yield return new WaitForSecondsRealtime(1.0f);
        var captive=Get<IDictionary>(mission,"captiveGates");
        Check(captive.Values.Cast<Transform>().All(g=>!g.gameObject.activeSelf),"Hacking route opens all occupied cells");
        var security=Get<IList>(mission,"prisonSecurity");
        Check(security.Cast<object>().Where(x=>Get(x,"Kind").ToString()=="Guard").All(x=>!Flag(x,"Destroyed")),"No guards killed");
        Capture("no-kill-release");
        int expected=Get<IList>(mission,"detainees").Count+1+security.Cast<object>().Count(x=>Flag(x,"Defected"));
        var evacuees=Get<IList>(mission,"evacuees");
        float speedBefore=Time.timeScale;Time.timeScale=4f;
        yield return WaitFor(()=>evacuees.Count==expected,32f);
        Check(evacuees.Count==expected,"All no-kill route survivors reach dock ("+evacuees.Count+"/"+expected+")");
        if(evacuees.Count==expected)
        {
            MovePlayer(player,mission.transform.position);
            yield return WaitFor(()=>Flag(mission,"extractionComplete"),60f);
            Check(Flag(mission,"extractionComplete"),"No-kill route completes carrier transfer");
        }
        Time.timeScale=speedBefore;
        var summary=$"COMPLETE {passes} passed, {failures} failed";
        File.AppendAllText(Path.Combine(output,"results.txt"),summary+"\n");Debug.Log(summary);
    }

    static IEnumerator PersuasionRoute(OrbitalPrisonWalkthrough mission)
    {
        var player=Get<PlayerCharacterController>(mission,"player");var input=Get<PlayerInputHandler>(mission,"input");
        player.GetComponent<Health>().Invincible=true;
        if(!Flag(mission,"scanning"))mission.StartCoroutine("PlayPrisonArrival");
        var boarding=GameObject.Find("Maxime · boarding sequence");
        if(boarding)
        {
            var start=boarding.transform.position;
            yield return WaitFor(()=>!boarding||Vector3.Distance(boarding.transform.position,start)>.65f,26f);
            if(boarding)
            {
                var target=boarding.transform.position+Vector3.up*1.1f;
                var viewport=player.PlayerCamera.WorldToViewportPoint(target);
                var sight=target-player.PlayerCamera.transform.position;
                Check(viewport.z>0&&viewport.x>.1f&&viewport.x<.9f&&viewport.y>.1f&&viewport.y<.9f&&
                    !Physics.Raycast(player.PlayerCamera.transform.position,sight.normalized,sight.magnitude-.25f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),
                    "Walking camera keeps Maxime centered and unobstructed");
                Capture("maxime-tracking-camera");
                yield return new WaitForSecondsRealtime(.8f);
                Capture("maxime-tracking-camera-later");
            }
        }
        mission.GetType().GetField("skipArrival",Fields).SetValue(mission,true);
        yield return WaitFor(()=>!Flag(mission,"scanning"),15f);
        var security=Get<IList>(mission,"prisonSecurity");
        var keyboard=InputSystem.AddDevice<Keyboard>();
        foreach(var section in new[]{"Intake","Detention","Observation","Isolation"})
        {
            var guard=security.Cast<object>().First(x=>Get(x,"Kind").ToString()=="Guard"&&Get(x,"Section").ToString()==section);
            var label=section=="Isolation"?"Persuade the K-07 guard":"Persuade the "+section.ToLowerInvariant()+" guard";
            var entry=Find(input,label);var anchor=Get<Transform>(entry,"Anchor");
            MovePlayer(player,anchor.position-anchor.up*1.35f+anchor.forward*1.8f);
            Cursor.lockState=CursorLockMode.Locked;
            Check(Use(entry),section+" negotiation starts");
            for(int round=0;round<3;round++)
            {
                yield return WaitFor(()=>Get(mission,"negotiationChoice")!=null,26f);
                if(Get(mission,"negotiationChoice")==null){Check(false,section+" negotiation round "+(round+1));break;}
                yield return new WaitForSecondsRealtime(.25f);
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Flag(mission,"negotiationAppealFirst")?Key.Digit1:Key.Digit2));
                yield return new WaitForSecondsRealtime(.15f);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return WaitFor(()=>Get(mission,"negotiationChoice")==null,4f);
            }
            yield return WaitFor(()=>Get(mission,"negotiatingGuard")==null,40f);
            Check(Flag(guard,"Defected"),section+" guard agrees to join Maximus");
        }
        InputSystem.RemoveDevice(keyboard);
        yield return new WaitForSecondsRealtime(.6f);
        Check(Flag(mission,"kaiFreed")&&Flag(mission,"extractionReady")&&!Flag(mission,"biometricOverride")&&!Flag(mission,"eyeRecovered"),"Persuasion releases Kai without combat or hacking");
        Check(security.Cast<object>().Where(x=>Get(x,"Kind").ToString()=="Guard").All(x=>Flag(x,"Defected")&&!Flag(x,"Destroyed")),"All four guards recruited alive");
        var captive=Get<IDictionary>(mission,"captiveGates");
        Check(captive.Values.Cast<Transform>().All(g=>!g.gameObject.activeSelf),"Guards open all occupied cells");
        int expected=Get<IList>(mission,"detainees").Count+5;var evacuees=Get<IList>(mission,"evacuees");
        float speedBefore=Time.timeScale;Time.timeScale=4f;
        yield return WaitFor(()=>evacuees.Count==expected,35f);
        Check(evacuees.Count==expected,"All detainees and guards reach dock ("+evacuees.Count+"/"+expected+")");
        if(evacuees.Count==expected)
        {
            MovePlayer(player,mission.transform.position);
            yield return WaitFor(()=>Flag(mission,"extractionComplete"),65f);
            Check(Flag(mission,"extractionComplete"),"Peaceful route completes carrier transfer");
        }
        Time.timeScale=speedBefore;
        var summary=$"COMPLETE {passes} passed, {failures} failed";
        File.AppendAllText(Path.Combine(output,"results.txt"),summary+"\n");Debug.Log(summary);
    }

    static IEnumerator CombatRoute(OrbitalPrisonWalkthrough mission)
    {
        var player=Get<PlayerCharacterController>(mission,"player");var input=Get<PlayerInputHandler>(mission,"input");
        player.GetComponent<Health>().Invincible=true;
        mission.GetType().GetField("skipArrival",Fields).SetValue(mission,true);
        yield return WaitFor(()=>!Flag(mission,"scanning"),15f);
        var security=Get<IList>(mission,"prisonSecurity");
        var guards=security.Cast<object>().Where(x=>Get(x,"Kind").ToString()=="Guard").ToArray();
        foreach(var guard in guards)
        {
            var body=Get<Transform>(guard,"Body");var section=Get(guard,"Section").ToString();
            MovePlayer(player,body.position+body.forward*2.7f);
            body.GetComponent<Health>().TakeDamage(10000f,player.gameObject);
            yield return new WaitForSecondsRealtime(2.5f);
            var support=body.GetComponents<MonoBehaviour>().FirstOrDefault(x=>x.GetType().Name=="PrisonCorpseContact");
            Check(Flag(guard,"Destroyed")&&support,section+" guard dies and uses corpse support");
            if(support)
            {
                var sample=new Mesh();float low=float.PositiveInfinity;
                foreach(var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if(!skin.enabled||!skin.sharedMesh)continue;skin.BakeMesh(sample,false);
                    foreach(var vertex in sample.vertices)low=Mathf.Min(low,skin.transform.TransformPoint(vertex).y);
                }
                UnityEngine.Object.Destroy(sample);
                Check(!float.IsInfinity(low)&&Mathf.Abs(low-Get<Vector3>(support,"floor").y)<.12f,section+" guard body remains in floor contact");
            }
            Check(Use(Find(input,section=="Isolation"?"Recover isolation key and guard eye":"Take "+section+" key")),section+" credentials recoverable from combat");
        }
        var cells=Get<IDictionary>(mission,"cellSecurity");
        foreach(var state in cells.Values)
        {
            var emitter=Get<Transform>(state,"Emitter");var relay=emitter.GetComponentInChildren<Health>();
            if(relay)relay.TakeDamage(1000f,player.gameObject);
        }
        Check(cells.Values.Cast<object>().All(x=>Flag(x,"Disabled")),"All containment relays can be destroyed with damage events");
        foreach(var entry in Interactions(input).Where(x=>x.Label.StartsWith("Unlock cell ",StringComparison.Ordinal)).ToArray()) {Use(entry);Use(entry);}
        var scan=Find(input,"Scan guard eye at K-07");Use(scan);Use(scan);
        yield return new WaitForSecondsRealtime(1.3f);
        var maximus=Get<GameObject>(mission,"prisonMaximus");var eye=GameObject.Find("Guard eye · scan shot");
        var rig=maximus.GetComponentInChildren<Animator>(true);var hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
        Check(eye&&hand&&Vector3.Distance(eye.transform.position,hand.position)<.09f&&(!mission.ReviewLight||!mission.ReviewLight.enabled),"Biometric scan held in hand with cinematic lighting");
        Capture("biometric-lighting-final");
        yield return WaitFor(()=>!Flag(mission,"scanning"),65f);
        Check(Flag(mission,"kaiFreed")&&Flag(mission,"eyeRecovered")&&!Flag(mission,"biometricOverride"),"Combat route frees Kai with recovered eye and without hacking network");
        var captive=Get<IDictionary>(mission,"captiveGates");
        Check(captive.Values.Cast<Transform>().All(g=>!g.gameObject.activeSelf),"Combat credentials unlock all occupied cells");
        int expected=Get<IList>(mission,"detainees").Count+1;var evacuees=Get<IList>(mission,"evacuees");
        float speedBefore=Time.timeScale;Time.timeScale=4f;
        yield return WaitFor(()=>evacuees.Count==expected,32f);
        Check(evacuees.Count==expected,"All combat route survivors reach dock ("+evacuees.Count+"/"+expected+")");
        if(evacuees.Count==expected)
        {
            MovePlayer(player,mission.transform.position);
            yield return WaitFor(()=>Flag(mission,"extractionComplete"),65f);
            Check(Flag(mission,"extractionComplete"),"Combat route completes carrier transfer");
        }
        Time.timeScale=speedBefore;
        var summary=$"COMPLETE {passes} passed, {failures} failed";
        File.AppendAllText(Path.Combine(output,"results.txt"),summary+"\n");Debug.Log(summary);
    }
    static IEnumerator Test(OrbitalPrisonWalkthrough mission)
    {
        yield return null;
        var player=Get<PlayerCharacterController>(mission,"player");
        var input=Get<PlayerInputHandler>(mission,"input");
        if(!player||!input){Check(false,"Player and interaction handler spawned");yield break;}
        player.GetComponent<Health>().Invincible=true;
        Check(GameObject.FindObjectsByType<Transform>().Count(x=>x.name=="GameHUD"||x.name=="GameHUD(Clone)")==1,"Single initialized gameplay HUD");
        Check(Resources.LoadAll<AudioClip>("OrbitalPrisonVoiceEleven").Count(x=>x.length>0)==21,"21 imported voice clips");
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/FPS/Resources/ShadowsEarthOrbital.shader");
        Check(shader&&!ShaderUtil.ShaderHasError(shader),"Earth shader imports without errors");
        var guidance=Get<IList>(mission,"guidance");
        var security=Get<IList>(mission,"prisonSecurity");
        var cells=Get<IDictionary>(mission,"cellSecurity");
        Check(guidance.Count>20&&cells.Count>0&&security.Count>=9,"Deck lights, cell emitters and security units spawned");

        // Replay the real cinematic if it has already finished, and sample the moving set.
        if(!Flag(mission,"scanning"))mission.StartCoroutine("PlayPrisonArrival");
        yield return new WaitForSecondsRealtime(1.2f);
        var traffic=UnityEngine.Object.FindObjectsByType<MonoBehaviour>().Where(x=>x.GetType().Name=="PrisonOrbitalTraffic").ToArray();
        var positions=traffic.Select(x=>x.transform.position).ToArray();
        Capture("01-formation");
        yield return new WaitForSecondsRealtime(1.1f);
        Check(traffic.Length>=10&&traffic.Where((x,i)=>x&&Vector3.Distance(x.transform.position,positions[i])>.01f).Any(),"Orbital traffic moves in Play Mode");
        yield return new WaitForSecondsRealtime(2.2f);Capture("02-formation-side");
        var maximus=Get<GameObject>(mission,"prisonMaximus");
        yield return WaitFor(()=>maximus&&maximus.transform.parent&&maximus.transform.parent.name=="Maximus's interceptor interior",14f);
        var pilotRig=maximus?maximus.GetComponentInChildren<Animator>(true):null;
        Check(maximus&&maximus.transform.parent.name=="Maximus's interceptor interior"&&pilotRig&&pilotRig.avatar&&pilotRig.isHuman&&maximus.GetComponentsInChildren<SkinnedMeshRenderer>().Any(x=>x.enabled),"Maximus is visibly generated and mounted for the cockpit shot");
        if(maximus&&maximus.transform.parent.name=="Maximus's interceptor interior")
        {
            yield return new WaitForSecondsRealtime(.25f);Capture("03-maximus-cockpit");
            var voice=Get<AudioSource>(mission,"prisonVoice");Check(voice.isPlaying&&voice.clip,"Maximus cockpit dialogue is playing");
        }
        yield return new WaitForSecondsRealtime(7f);Capture("05-maxime-arrival");
        yield return WaitFor(()=>!Flag(mission,"scanning"),75f);
        Check(!Flag(mission,"scanning")&&player.enabled,"Arrival cinematic restores gameplay controls");

        var strip=(Renderer)guidance[0];var block=new MaterialPropertyBlock();
        strip.GetPropertyBlock(block);var normal=block.GetColor("_EmissionColor");
        yield return new WaitForSecondsRealtime(.8f);
        strip.GetPropertyBlock(block);Check((block.GetColor("_EmissionColor")-normal).maxColorComponent>.001f||block.GetColor("_EmissionColor")!=normal,"Deck lighting animates over time");
        Invoke(mission,"RaisePrisonAlarm","QA alarm test");
        yield return new WaitForSecondsRealtime(.2f);
        strip.GetPropertyBlock(block);var red=block.GetColor("_EmissionColor");
        Check(red.r>red.g&&red.r>red.b,"Emergency guidance turns red");

        var terminal=Find(input,"Access prison security network");
        Check(Use(terminal)&&Flag(mission,"terminalOpen"),"Registered security terminal opens");
        yield return null;
        var camera=Get<Camera>(mission,"surveillanceView");
        Check(camera&&camera.enabled&&camera.targetTexture&&camera.targetTexture.IsCreated(),"Live surveillance render texture");
        Capture("06-security-terminal");
        yield return new WaitForSecondsRealtime(.5f);
        var old=camera.transform.position;
        Invoke(mission,"SelectTerminalOption",1);
        Check(Vector3.Distance(camera.transform.position,old)>.5f,"Switch surveillance feed");
        Invoke(mission,"SelectTerminalOption",2);Invoke(mission,"SelectTerminalOption",3);
        Check(Flag(mission,"camerasOffline")&&Flag(mission,"turretsOffline")&&!camera.enabled,"Camera and turret shutdown");
        Invoke(mission,"SelectTerminalOption",7);
        yield return null;
        Check(!Flag(mission,"terminalOpen")&&player.enabled,"Terminal disconnect restores movement");

        // Exercise the guard negotiation through its registered action and real keyboard choices.
        var intake=Find(input,"Persuade the intake guard");
        var anchor=Get<Transform>(intake,"Anchor");
        MovePlayer(player,anchor.position-anchor.up*1.35f+anchor.forward*1.8f);
        Cursor.lockState=CursorLockMode.Locked;
        Check(Use(intake),"Intake guard dialogue starts");
        var keyboard=InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();
        yield return new WaitForSecondsRealtime(.5f);
        for(int i=0;i<3;i++)
        {
            yield return WaitFor(()=>Get(mission,"negotiationChoice")!=null,25f);
            if(Get(mission,"negotiationChoice")==null){Check(false,"Negotiation round "+(i+1)+"; dialogue="+Get(mission,"overheadDialogue")+"; player="+player.transform.position+"; guard="+anchor.position);break;}
            if(i==0)Capture("07-guard-dialogue");
            yield return new WaitForSecondsRealtime(.3f);
            var answer=Flag(mission,"negotiationAppealFirst")?Key.Digit1:Key.Digit2;
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(answer));
            yield return new WaitForSecondsRealtime(.15f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return WaitFor(()=>Get(mission,"negotiationChoice")==null,4f);
            File.AppendAllText(Path.Combine(output,"results.txt"),"Negotiation answer: "+Get(mission,"overheadDialogue")+"; key="+answer+"; player="+player.transform.position+"; guard="+anchor.position+"\n");
        }
        yield return WaitFor(()=>Get(mission,"negotiatingGuard")==null,40f);
        InputSystem.RemoveDevice(keyboard);
        var intakeGuard=security.Cast<object>().First(x=>Get(x,"Kind").ToString()=="Guard"&&Get(x,"Section").ToString()=="Intake");
        Check(Flag(intakeGuard,"Defected"),"Three successful negotiation responses recruit intake guard");

        // Exercise shooting a laser relay before unlocking a cell, and killing the K-07 guard.
        var isolationGuard=security.Cast<object>().First(x=>Get(x,"Kind").ToString()=="Guard"&&Get(x,"Section").ToString()=="Isolation");
        var body=Get<Transform>(isolationGuard,"Body");
        MovePlayer(player,body.position+body.forward*3f);
        body.GetComponent<Health>().TakeDamage(10000f,player.gameObject);
        yield return new WaitForSecondsRealtime(3f);
        Check(Flag(isolationGuard,"Destroyed")&&body.GetComponents<MonoBehaviour>().Any(x=>x.GetType().Name=="PrisonCorpseContact"),"K-07 guard death and floor support activated");
        Capture("08-guard-death");
        var key=Find(input,"Recover isolation key and guard eye");
        Check(Use(key)&&Flag(mission,"eyeRecovered"),"Recover guard eye and isolation credentials");
        var kaiGate=Get<Transform>(mission,"kaiGate");
        var state=cells[kaiGate];var relay=Get<Transform>(state,"Emitter").GetComponentInChildren<Health>();
        var scan=Find(input,"Scan guard eye at K-07");
        Use(scan);Check(!Flag(state,"Hacked")&&kaiGate.gameObject.activeSelf,"Active laser prevents tablet hack");
        Physics.SyncTransforms();
        Check(Physics.Raycast(relay.transform.position-Vector3.forward*1.2f,Vector3.forward,out var relayHit,1.3f)&&relayHit.collider.GetComponent<Health>()==relay,"Laser relay has clear weapon ray from hallway");
        relay.TakeDamage(1000f,player.gameObject);
        yield return null;
        Check(Flag(state,"Disabled"),"Shot destroys containment relay");
        Use(scan);Check(Flag(state,"Hacked")&&kaiGate.gameObject.activeSelf,"First tablet use hacks, gate remains closed");
        Use(scan);yield return new WaitForSecondsRealtime(1.3f);
        Check(Flag(mission,"scanning"),"Second tablet use starts biometric cinematic");
        var eye=GameObject.Find("Guard eye · scan shot");
        var scanRig=maximus?maximus.GetComponentInChildren<Animator>(true):null;
        var rightHand=scanRig&&scanRig.avatar&&scanRig.isHuman?scanRig.GetBoneTransform(HumanBodyBones.RightHand):null;
        Check(eye&&rightHand&&Vector3.Distance(eye.transform.position,rightHand.position)<.09f,"Biometric prop stays in Maximus's hand");
        Capture("09-biometric-scan");
        yield return WaitFor(()=>!Flag(mission,"scanning"),70f);
        Check(Flag(mission,"kaiFreed")&&Flag(mission,"extractionReady")&&!kaiGate.gameObject.activeSelf,"Biometric route frees Kai and begins evacuation");

        // Unlock the remaining occupied cells through the network route as well.
        Use(terminal);Invoke(mission,"SelectTerminalOption",4);Invoke(mission,"SelectTerminalOption",5);Invoke(mission,"SelectTerminalOption",7);
        Check(Flag(mission,"biometricOverride")&&cells.Values.Cast<object>().All(x=>Flag(x,"Disabled")),"Network grants credentials and disables all fields");
        foreach(var entry in Interactions(input).Where(x=>x.Label.StartsWith("Unlock cell ",StringComparison.Ordinal)).ToArray())
        {Use(entry);Use(entry);}
        yield return new WaitForSecondsRealtime(2f);
        var captive=Get<IDictionary>(mission,"captiveGates");
        Check(captive.Values.Cast<Transform>().All(g=>!g.gameObject.activeSelf),"Remaining occupied cells all open");
        strip.GetPropertyBlock(block);var cyan=block.GetColor("_EmissionColor");Check(cyan.b>cyan.g&&cyan.g>cyan.r,"Evacuation guidance turns cyan");
        Capture("10-evacuation");
        int expected=Get<IList>(mission,"detainees").Count+1+security.Cast<object>().Count(x=>Flag(x,"Defected"));
        var evacuees=Get<IList>(mission,"evacuees");
        float speedBefore=Time.timeScale;
        Time.timeScale=4f;
        yield return WaitFor(()=>evacuees.Count==expected,32f);
        Time.timeScale=speedBefore;
        Check(evacuees.Count==expected,"All rescued actors actually reach the dock ("+evacuees.Count+"/"+expected+")");
        if(evacuees.Count==expected)
        {
            MovePlayer(player,mission.transform.position);
            yield return WaitFor(()=>Flag(mission,"extractionShot"),5f);
            Check(Flag(mission,"extractionShot"),"Returning to dock starts departure sequence");
            Time.timeScale=4f;
            yield return WaitFor(()=>GameObject.Find("Carrier departure set")||Flag(mission,"extractionComplete"),35f);
            if(GameObject.Find("Carrier departure set")){yield return new WaitForSecondsRealtime(1.0f);Capture("11-departure");}
            yield return WaitFor(()=>Flag(mission,"extractionComplete"),60f);
            Time.timeScale=speedBefore;
            Check(Flag(mission,"extractionComplete"),"Departure transfers survivors and player to rescue carrier");
        }
        var summary=$"COMPLETE {passes} passed, {failures} failed";
        File.AppendAllText(Path.Combine(output,"results.txt"),summary+"\n");Debug.Log(summary);
    }
}
#endif
