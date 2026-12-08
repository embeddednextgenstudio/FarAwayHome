using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarAwayHome.LivingWorld;
using FarAwayHome.Gameplay.Social;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay.Social
{
    [DefaultExecutionOrder(-40)]
    public sealed partial class SocialWorld : MonoBehaviour
    {
        public GameObject MaleModel;
        public CityLocomotionProfile Locomotion;
        public AudioClip EliasGreeting;
        public string SaveKey="FarAwayHome.SocialResidents.v1";
        public float HoursPerRealSecond=.02f;
        public bool EnableAutonomousSocial=true;
        public PlayerCharacterController Player {get;private set;}
        public SocialLedger Ledger {get;private set;}
        public readonly List<SocialResidentActor> Residents=new();
        public readonly Dictionary<string,SocialIdentity> People=new(StringComparer.Ordinal);
        public readonly Dictionary<string,Transform> Venues=new(StringComparer.Ordinal);
        public readonly List<string> SetupWarnings=new();
        public static SocialWorld Instance {get;private set;}
        public static bool CapturesInput=>Instance&&Instance.panelOpen;
        public bool SaveReadOnly {get;private set;}
        float nextSave,nextDiscover,nextTick,nextSocial,nextFamily;
        string loadedPath;
        bool built;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;
            Loaded(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        }
        internal static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if(scene.name!="Main_Scene"|| FreeRoamSession.ShadowsLaunchRequested || FindAnyObjectByType<SocialWorld>())return;
            var prefab=Resources.Load<GameObject>("SocialResidents");
            if(prefab)Instantiate(prefab).name="Glass Meridian · named residents";
        }
        void Awake(){Instance=this;Load();}
        IEnumerator Start()
        {
            while(!Player){Player=FindAnyObjectByType<PlayerCharacterController>();yield return null;}
            yield return new WaitForSeconds(1);
            if(!MaleModel||!Locomotion){SetupWarnings.Add("Resident model or locomotion profile missing.");yield break;}
            // Keep the directory and existing contacts usable while UMA residents load.
            DiscoverPeople();built=true;
            yield return BuildNeighborhood();
            DiscoverPeople();
        }
        public void Load()
        {
            loadedPath=SavePath(SaveKey);SaveReadOnly=false;
            try
            {
                var state = File.Exists(loadedPath)
                    ? JsonUtility.FromJson<SocialState>(File.ReadAllText(loadedPath))
                    : new SocialState { starterBabyPending = true };
                Ledger = new SocialLedger(state);
            }
            catch(Exception e)
            {
                SaveReadOnly=true;Ledger=new SocialLedger();
                Debug.LogWarning("Social save preserved without overwrite: "+e.GetType().Name);
            }
        }
        public static string SavePath(string key)=>Path.Combine(Application.persistentDataPath,key+".json");
        public bool Save()
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("FAH.CompanionRepair.Verification",false) &&
                SaveKey == "FarAwayHome.SocialResidents.v1") return false;
#endif
            if(SaveReadOnly||Ledger==null)return false;
            string destination=SavePath(SaveKey),temporary=destination+".tmp";
            try
            {
                File.WriteAllText(temporary,JsonUtility.ToJson(Ledger.State));
                if(File.Exists(destination))File.Replace(temporary,destination,destination+".bak");
                else File.Move(temporary,destination);
                return true;
            }
            catch(IOException e){Debug.LogWarning("Social save could not be committed: "+e.GetType().Name);return false;}
            catch(UnauthorizedAccessException){Debug.LogWarning("Social save folder is not writable.");return false;}
        }
        public void UseVerificationSave(string key){SaveKey=key;Load();}
        void Update()
        {
            if(Ledger==null||!built)return;
            if(Time.timeScale>0&&!PhotoMode.IsActive)Ledger.State.hours+=Time.deltaTime*HoursPerRealSecond;
            if(Time.unscaledTime>=nextSave){nextSave=Time.unscaledTime+12;Save();}
            if(Time.time>=nextDiscover){nextDiscover=Time.time+5;DiscoverPeople();}
            if(Time.time>=nextTick){nextTick=Time.time+.5f;TickSchedules();}
            if(Time.time>=nextSocial){nextSocial=Time.time+9;if(EnableAutonomousSocial)TickSocial();}
            if (Time.time >= nextFamily) { nextFamily = Time.time + 2f; TickFamily(); }
            TickFamilyActivity();
            if (!MarsInvasion.CapturesInput && !HomeFoodStation.CapturesInput) TickInterface();
        }
        public static string FemaleId(string name)=>"woman:"+(name??"resident").Trim().ToLowerInvariant();
        void DiscoverPeople()
        {
            foreach(var resident in Residents)if(resident)Register(resident.GetComponent<SocialIdentity>());
            foreach(var recruit in FindObjectsByType<MeridianRecruitable>(FindObjectsInactive.Include))
            {
                if(!recruit.Female||string.IsNullOrWhiteSpace(recruit.ResidentId))continue;
                var id=recruit.GetComponent<SocialIdentity>();if(!id)id=recruit.gameObject.AddComponent<SocialIdentity>();
                if(string.IsNullOrEmpty(id.Id))id.Id=FemaleId(recruit.ResidentId);id.DisplayName=recruit.ResidentId;id.Female=true;Register(id);
            }
            foreach(var ally in FindObjectsByType<CompanionBedSleep>(FindObjectsInactive.Include))
            {
                if(string.IsNullOrWhiteSpace(ally.CompanionName))continue;
                var id=ally.GetComponent<SocialIdentity>();if(!id)id=ally.gameObject.AddComponent<SocialIdentity>();
                if(string.IsNullOrEmpty(id.Id))id.Id=FemaleId(ally.SocialPersistentId);id.DisplayName=ally.CompanionName;id.Female=true;Register(id);
            }
        }
        void Register(SocialIdentity identity)
        {
            if(!identity||string.IsNullOrEmpty(identity.Id))return;
            if(!People.TryGetValue(identity.Id,out var old)||!old||!old.gameObject.activeInHierarchy||identity.gameObject.activeInHierarchy)People[identity.Id]=identity;
        }
        public string NameFor(string id)=>id=="player"?"Maximus":People.TryGetValue(id,out var person)&&person?person.DisplayName:SocialResidents.Find(id)?.Name??id;
        public bool HasBoundary(string subject)
        {
            var relation=Ledger.State.relationships.FirstOrDefault(x=>x.subject==subject&&x.actor=="player");
            return relation!=null&&(relation.trust<0||Ledger.State.hours<relation.boundaryUntil);
        }
        public Transform PersonTransform(string id)=>id=="player"?Player?Player.transform:null:People.TryGetValue(id,out var person)&&person?person.transform:null;
        public void ObserveDamage(SocialIdentity victim,GameObject source)
        {
            if (!victim) return;
            victim.ReactToDamage();
            if(!source||!source.GetComponentInParent<PlayerCharacterController>())return;
            Ledger.Record(victim.Id,"player",SocialAct.Aggression,"you attacked "+victim.DisplayName);
            foreach(var witness in People.Values.Where(p=>p&&p.Female&&p.Available&&(p.transform.position-victim.transform.position).sqrMagnitude<144))
                Ledger.Record(witness.Id,"player",SocialAct.Aggression,"I saw you attack "+victim.DisplayName);
            Subtitle(victim.DisplayName+": Stay away from me.",5);Save();
        }
        void OnApplicationPause(bool paused){if(paused)Save();}
        void OnApplicationQuit()=>Save();
        void OnDestroy(){ClosePanel();if(residentSignBacking)Destroy(residentSignBacking);if(Instance==this)Instance=null;}
    }
}
