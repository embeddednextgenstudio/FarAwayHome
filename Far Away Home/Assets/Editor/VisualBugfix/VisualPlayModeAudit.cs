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
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Editor.VisualBugfix
{
    public static class VisualPlayModeAudit
    {
        const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        const string Output="Logs/VisualBugfixPlay";
        static object Get(object obj,string name)=>obj.GetType().GetField(name,Fields).GetValue(obj);
        static T Get<T>(object obj,string name)=>(T)Get(obj,name);
        static object Call(object obj,string name,params object[] args)=>obj.GetType().GetMethod(name,Fields).Invoke(obj,args);
        static void Set(object obj,string name,object value)=>obj.GetType().GetField(name,Fields).SetValue(obj,value);
        static void Log(string file,string message){Directory.CreateDirectory(Output);File.AppendAllText(Path.Combine(Output,file),message+"\n");Debug.Log(message);}
        static IEnumerator Wait(Func<bool> ready,float seconds){float until=Time.realtimeSinceStartup+seconds;while(!ready()&&Time.realtimeSinceStartup<until)yield return null;}
        static IEnumerator Capture(string name){yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(Output,name+".png"));yield return new WaitForSecondsRealtime(.35f);}
        static void Position(PlayerCharacterController player,Vector3 position,Vector3 target)
        {
            var motor=player.GetComponent<CharacterController>();bool was=motor.enabled;motor.enabled=false;
            var look=target-position;player.transform.SetPositionAndRotation(position,Quaternion.LookRotation(Vector3.ProjectOnPlane(look,Vector3.up).normalized));
            player.CharacterVelocity=Vector3.zero;motor.enabled=was;Physics.SyncTransforms();
            Vector3 direction=target-player.PlayerCamera.transform.position;
            float pitch=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
            Set(player,"m_CameraVerticalAngle",pitch);player.PlayerCamera.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }
        static void Map(bool open)
        {
            var terminal=UnityEngine.Object.FindAnyObjectByType<FieldTerminal>();if(!terminal)return;
            var page=terminal.GetType().GetNestedType("Page",BindingFlags.NonPublic);
            Call(terminal,"SetPage",Enum.Parse(page,open?"Map":"Closed"));
        }
        static int InvalidMaterials(IEnumerable<Renderer> renderers)=>renderers.SelectMany(r=>r.sharedMaterials).Count(m=>!m||!m.shader||!m.shader.isSupported||m.shader.name=="Hidden/InternalErrorShader");

        [MenuItem("Tools/FAH Fix/Play Mode/Glass Meridian visual check")]
        public static void City()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
            var player=UnityEngine.Object.FindAnyObjectByType<PlayerCharacterController>();
            if(!player)throw new InvalidOperationException("Player not ready.");
            player.StartCoroutine(CityRoutine(player,true));
        }
        [MenuItem("Tools/FAH Fix/Play Mode/Glass Meridian road retest")]
        public static void RoadRetest()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
            var player=UnityEngine.Object.FindAnyObjectByType<PlayerCharacterController>();
            if(!player)throw new InvalidOperationException("Player not ready.");
            player.StartCoroutine(CityRoutine(player,false));
        }
        static IEnumerator CityRoutine(PlayerCharacterController player,bool full)
        {
            string file=full?"city.txt":"city-final.txt", suffix=full?"":"-final";Directory.CreateDirectory(Output);File.WriteAllText(Path.Combine(Output,file),"Glass Meridian runtime visual audit\n");
            var sector=GameObject.Find("Glass Meridian World Sector");
            if(!sector){Log(file,"FAIL city sector not found");yield break;}
            var roads=sector.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled&&r.sharedMaterial&&r.bounds.size.y<4&&r.bounds.size.x>5&&r.bounds.size.z>5&&r.sharedMaterial.name.Contains("Asphalt",StringComparison.OrdinalIgnoreCase)).ToArray();
            Log(file,$"Sector position {sector.transform.position}; road candidates {roads.Length}; invalid material slots {InvalidMaterials(sector.GetComponentsInChildren<Renderer>())}");
            if(roads.Length==0){Log(file,"FAIL no city road candidates");yield break;}
            var road=roads.OrderBy(r=>Vector3.Distance(r.bounds.center,sector.transform.position)).First();
            Vector3 point=road.bounds.center;point.y=road.bounds.max.y+.12f;
            Vector3 forward=road.bounds.size.x>road.bounds.size.z?Vector3.right:Vector3.forward;
            Position(player,point,point+forward*24+Vector3.up*5f);
            var health=player.GetComponent<Health>();if(health)health.Invincible=true;
            var weather=UnityEngine.Object.FindAnyObjectByType<MarsDayNightWeather>();
            var precipitation=UnityEngine.Object.FindAnyObjectByType<FAHRegionalPrecipitation>();
            yield return Wait(()=>weather&&precipitation,15f);
            if(!weather)weather=UnityEngine.Object.FindAnyObjectByType<MarsDayNightWeather>();
            if(!precipitation)precipitation=UnityEngine.Object.FindAnyObjectByType<FAHRegionalPrecipitation>();
            int prior=PlayerPrefs.GetInt(FAHRegionalPrecipitation.WeatherPreferenceKey,0);bool had=PlayerPrefs.HasKey(FAHRegionalPrecipitation.WeatherPreferenceKey);
            PlayerPrefs.SetInt(FAHRegionalPrecipitation.WeatherPreferenceKey,0);
            if(weather){weather.AdvanceTime=false;weather.TimeOfDay=12;weather.ForceStormForTesting=false;weather.EnableSandstorms=false;}
            if(precipitation){precipitation.AutomaticWeather=false;precipitation.Mode=FAHRegionalPrecipitation.WeatherMode.Clear;}
            yield return new WaitForSecondsRealtime(9f);yield return Capture("city-day"+suffix);
            var block=new MaterialPropertyBlock();road.GetPropertyBlock(block,0);float dry=block.GetFloat("_Smoothness");
            Log(file,$"Day road {road.name} {road.bounds.center} shader {road.sharedMaterial.shader.name} dry {dry}; camera FOV {player.PlayerCamera.fieldOfView} roll {player.PlayerCamera.transform.eulerAngles.z}");
            if(weather)weather.TimeOfDay=22;
            if(precipitation){precipitation.Mode=FAHRegionalPrecipitation.WeatherMode.Rain;precipitation.WeatherIntensity=.95f;}
            yield return new WaitForSecondsRealtime(12f);road.GetPropertyBlock(block,0);
            Log(file,$"Night rain road smoothness {block.GetFloat("_Smoothness")}; precipitation {precipitation?.Mode}; wetness {precipitation?.SurfaceWetness}; depth {player.PlayerCamera.GetUniversalAdditionalCameraData().requiresDepthTexture}; local haze {GameObject.Find("Low altitude district haze")!=null}; reflection probes {UnityEngine.Object.FindObjectsByType<ReflectionProbe>().Count(p=>p.name.Contains("Glass Meridian"))}");
            yield return Capture("city-rain-night"+suffix);
            Map(true);yield return Capture("city-map"+suffix);Map(false);
            if(!full)
            {
                if(had)PlayerPrefs.SetInt(FAHRegionalPrecipitation.WeatherPreferenceKey,prior);else PlayerPrefs.DeleteKey(FAHRegionalPrecipitation.WeatherPreferenceKey);
                Log(file,"COMPLETE city road retest");yield break;
            }
            if(weather)weather.TimeOfDay=12;if(precipitation)precipitation.Mode=FAHRegionalPrecipitation.WeatherMode.Snow;
            yield return new WaitForSecondsRealtime(9f);yield return Capture("city-snow");
            if(precipitation)precipitation.Mode=FAHRegionalPrecipitation.WeatherMode.Clear;
            yield return new WaitForSecondsRealtime(9f);
            var ally=UnityEngine.Object.FindObjectsByType<CompanionBedSleep>().FirstOrDefault(MaximeVoice.IsMaxime);
            if(ally)
            {
                int worn=(int)ally.GetType().GetProperty("WornStoreFit",Fields).GetValue(ally);
                Log(file,$"Maxime runtime outfit {worn} at {ally.transform.position}");
                bool wornJacket=(bool)Call(ally,"ApplyPurchasedOutfit",7);
                yield return new WaitForSecondsRealtime(1.5f);
                var top=ally.HomeTop;var material=top?top.sharedMaterial:null;
                Log(file,$"Jacket application {wornJacket}; top {top?.name}; material {material?.name}; normal strength {(material&&material.HasProperty("_BumpScale")?material.GetFloat("_BumpScale"):-1)}; detail map {(material&&material.HasProperty("_DetailNormalMap")&&material.GetTexture("_DetailNormalMap"))}");
                Vector3 where=ally.transform.position+ally.transform.forward*2.7f;
                Position(player,where+Vector3.up*.03f,ally.transform.position+Vector3.up*1.25f);
                yield return new WaitForSecondsRealtime(.2f);yield return Capture("city-maxime-jacket");
                Call(ally,"ApplyPurchasedOutfit",worn);
            }
            else Log(file,"Maxime not present in this runtime start");
            if(had)PlayerPrefs.SetInt(FAHRegionalPrecipitation.WeatherPreferenceKey,prior);else PlayerPrefs.DeleteKey(FAHRegionalPrecipitation.WeatherPreferenceKey);
            Log(file,"COMPLETE city");
        }

        [MenuItem("Tools/FAH Fix/Play Mode/Orbital prison visual check")]
        public static void Prison()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
            var mission=UnityEngine.Object.FindAnyObjectByType<OrbitalPrisonWalkthrough>();
            if(!mission)throw new InvalidOperationException("Mission 2 is not loaded.");
            mission.StartCoroutine(PrisonRoutine(mission));
        }
        static IEnumerator PrisonRoutine(OrbitalPrisonWalkthrough mission)
        {
            const string file="prison.txt";Directory.CreateDirectory(Output);File.WriteAllText(Path.Combine(Output,file),"Prison runtime visual audit\n");
            Set(mission,"skipArrival",true);
            yield return Wait(()=>!Get<bool>(mission,"scanning"),45);
            var player=Get<PlayerCharacterController>(mission,"player");if(!player){Log(file,"FAIL no prison player");yield break;}
            player.GetComponent<Health>().Invincible=true;
            var origin=Get<Vector3>(mission,"missionOrigin");
            Position(player,origin+new Vector3(0,.05f,17),origin+new Vector3(0,2,31));
            yield return new WaitForSecondsRealtime(1f);yield return Capture("prison-gallery");
            Call(mission,"RaisePrisonAlarm","QA visual alert.");
            yield return new WaitForSecondsRealtime(1f);yield return Capture("prison-alarm");
            Log(file,$"Review light {mission.ReviewLight.color} intensity {mission.ReviewLight.intensity} range {mission.ReviewLight.range}; grime overlays {UnityEngine.Object.FindObjectsByType<Renderer>().Count(r=>r.name=="Grime and macro variation")}; haze {GameObject.Find("Low prison deck haze")!=null}");
            Map(true);yield return Capture("prison-map");Map(false);
            var gate=Get<Transform>(mission,"kaiGate");
            Call(mission,"BeginKaiScan");
            Log(file,$"No-eye tablet blocked {gate.gameObject.activeSelf&&!Get<bool>(mission,"kaiFreed")}");
            var guards=(IList)Get(mission,"prisonSecurity");
            var isolation=guards.Cast<object>().First(x=>Get(x,"Kind").ToString()=="Guard"&&Get(x,"Section").ToString()=="Isolation");
            var body=Get<Transform>(isolation,"Body");Position(player,body.position+body.forward*3,body.position+Vector3.up*1.4f);
            body.GetComponent<Health>().TakeDamage(10000f,player.gameObject);yield return new WaitForSecondsRealtime(2f);
            var input=Get<PlayerInputHandler>(mission,"input");var interactions=(IEnumerable<PlayerInputHandler.ContextInteraction>)Get(input,"interactions");
            var key=interactions.FirstOrDefault(x=>x.Label.StartsWith("Recover isolation key and guard eye"));
            if(key!=null)Get<Action>(key,"Use")();
            var states=(IDictionary)Get(mission,"cellSecurity");var state=states[gate];
            var reader=Get<Transform>(mission,"kaiReader");
            Position(player,reader.position-Vector3.forward*3-Vector3.up*1.35f,reader.position);
            Map(true);yield return Capture("prison-map-k07");Map(false);
            Call(mission,"DisableCellLaser",state);
            Call(mission,"BeginKaiScan");Call(mission,"BeginKaiScan");
            yield return new WaitForSecondsRealtime(2f);yield return Capture("prison-eye-scan");
            Log(file,$"Eye recovered {Get<bool>(mission,"eyeRecovered")}; scanning cinematic {Get<bool>(mission,"scanning")}");
            yield return Wait(()=>!Get<bool>(mission,"scanning"),75f);
            Log(file,$"Kai freed {Get<bool>(mission,"kaiFreed")}; extraction ready {Get<bool>(mission,"extractionReady")}");
            Position(player,origin+new Vector3(0,.05f,-22),origin+new Vector3(0,2,-32));
            yield return new WaitForSecondsRealtime(1.0f);yield return Capture("prison-rescue-dock");
            var dock=Get<Transform>(mission,"rescueDock");
            Log(file,$"Dock instantiated {dock!=null}; unsupported dock slots {(dock?InvalidMaterials(dock.GetComponentsInChildren<Renderer>()):-1)}; pressure glass shader {Resources.Load<Shader>("FAHPrisonPressureGlass").name}");
            Log(file,"COMPLETE prison");
        }
    }
}
