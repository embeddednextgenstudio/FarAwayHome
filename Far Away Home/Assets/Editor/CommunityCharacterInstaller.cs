using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class CommunityCharacterInstaller
    {
        const string Root="Assets/ThirdParty/CommunityCharacters";
        [Serializable] class Entry
        {
            public string name,label,variant,error;
            public bool development,seated,stationary;
            public int triangles;
        }
        [Serializable] class Entries {public Entry[] entries;}
        [MenuItem("Tools/Far Away Home/Companions/Install supplied community characters")]
        public static void Install()=>InstallSource(null);
        [MenuItem("Tools/Far Away Home/Companions/Install Hana Li private playtest")]
        public static void InstallHanaLi()=>InstallSource("chun-li-sexyy");
        public static void InstallSource(string source)
        {
            string json=File.ReadAllText("Library/CharacterAssetReview/prepared.json");
            var entries=JsonUtility.FromJson<Entries>("{\"entries\":"+json+"}").entries;
            string resourceRoot=Root+"/Resources/CommunityCharacters";
            Directory.CreateDirectory(resourceRoot);
            var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
            if(!options)throw new Exception("Existing companion options asset missing.");
            var list=new List<HomeCompanionImports.Character>(options.Characters??Array.Empty<HomeCompanionImports.Character>());
            foreach(var entry in entries)
            {
                if(source!=null&&entry.name!=source)continue;
                // Unverified generated garments and the malformed Maxime source remain staged.
                if(entry.variant=="Resort"||entry.name=="realistic-nude-female")continue;
                if(!string.IsNullOrEmpty(entry.error)){Debug.LogWarning("Character source needs repair: "+entry.name);continue;}
                string folder=Root+"/"+entry.name;
                string resource="CommunityCharacters/"+entry.name+"_"+entry.variant;
                string readyPath=resourceRoot+"/"+entry.name+"_"+entry.variant+".prefab";
                if(!AssetDatabase.LoadAssetAtPath<GameObject>(readyPath))
                {
                CommunityEnvironmentInstaller.BuildCharacterPack(folder,entry.variant);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/"+entry.variant+".prefab");
                if(!prefab)continue;
                var actor=UnityEngine.Object.Instantiate(prefab);
                try
                {
                    actor.name=entry.label;
                    foreach(var camera in actor.GetComponentsInChildren<Camera>(true))UnityEngine.Object.DestroyImmediate(camera.gameObject);
                    if(entry.name!="assault-drone-concept")
                    {
                        if(!actor.GetComponent<Animator>())actor.AddComponent<Animator>();
                        var pose=actor.AddComponent<PoseAwareResident>();pose.Seated=entry.seated;pose.CharacterName=entry.label;
                    }
                    PrefabUtility.SaveAsPrefabAsset(actor,resourceRoot+"/"+entry.name+"_"+entry.variant+".prefab");
                }
                finally{UnityEngine.Object.DestroyImmediate(actor);}
                }
                if(entry.name=="assault-drone-concept")continue;
                string label=entry.label+(entry.name=="girl"?" · distipulo":"")+(entry.variant=="Resort"?" · resort outfit":entry.development?" · original (dev)":"");
                var existing=list.FirstOrDefault(x=>x!=null&&x.ResourceName==resource);
                if(existing==null){existing=new HomeCompanionImports.Character();list.Add(existing);}
                existing.Label=label;existing.ResourceName=resource;existing.Model=null;
                // Reinstalling assets must not weaken an explicit dev-only restriction.
                existing.DevelopmentOnly=existing.DevelopmentOnly||entry.development;
                var ready=AssetDatabase.LoadAssetAtPath<GameObject>(readyPath);
                var body=ready?ready.GetComponent<Animator>():null;
                bool humanoid=body&&body.avatar&&body.avatar.isValid&&body.avatar.isHuman;
                var poseMarker=ready?ready.GetComponent<PoseAwareResident>():null;
                bool idle=poseMarker&&poseMarker.IdleAnimation;
                existing.PreviewOnly=false;existing.Stationary=!humanoid;existing.Seated=!humanoid&&entry.seated;
                if(humanoid||idle)existing.Label=entry.label+(entry.name=="girl"?" · distipulo":"")+(humanoid?" · animated":" · posed idle")+(existing.DevelopmentOnly?" (dev)":"");
                options.Characters=list.ToArray();EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();
                GC.Collect();
            }
            options.Characters=list.ToArray();EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();
            Debug.Log("Community character options installed; old indices retained, new resources load on selection. Total options: "+list.Count);
        }
    }
}
