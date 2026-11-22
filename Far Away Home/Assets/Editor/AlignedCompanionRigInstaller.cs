using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class AlignedCompanionRigInstaller
    {
        public static string Stage(string slug)
        {
            string folder="Assets/ThirdParty/CommunityCharacters/"+slug;
            string staged="Library/CharacterAssetReview/HumanoidCandidates/"+slug;
            foreach(string ext in new[]{"fbx","json"})File.Copy(staged+"/Humanoid."+ext,folder+"/Humanoid."+ext,true);
            string path=folder+"/Humanoid.fbx";
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            importer.importCameras=false;importer.importLights=false;importer.importAnimation=false;
            importer.optimizeGameObjects=false;importer.isReadable=false;
            importer.animationType=ModelImporterAnimationType.Generic;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance=UnityEngine.Object.Instantiate(model);
            HumanDescription description;
            try
            {
                var transforms=instance.GetComponentsInChildren<Transform>();
                var names=transforms.Select(t=>t.name).ToHashSet();
                var human=Enum.GetValues(typeof(HumanBodyBones)).Cast<HumanBodyBones>()
                    .Where(b=>b!=HumanBodyBones.LastBone&&names.Contains(b.ToString()))
                    .Select(b=>new HumanBone{boneName=b.ToString(),humanName=HumanTrait.BoneName[(int)b],limit=new HumanLimit{useDefaultValues=true}}).ToArray();
                description=new HumanDescription{human=human,skeleton=transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),armStretch=.05f,legStretch=.05f,upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f};
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
            importer.animationType=ModelImporterAnimationType.Human;importer.humanDescription=description;importer.SaveAndReimport();
            model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var body=model.GetComponent<Animator>();
            if(!body||!body.avatar||!body.avatar.isValid||!body.avatar.isHuman)throw new Exception("Candidate humanoid avatar invalid; gameplay prefab untouched.");
            CommunityEnvironmentInstaller.BuildCharacterPack(folder,"Humanoid");
            return "Candidate staged with valid humanoid avatar. Gameplay prefab unchanged.";
        }
        public static void Promote(string slug)
        {
            if(!File.Exists("Library/CharacterAssetReview/HumanoidCandidates/"+slug+"/ApprovedForGameplay.txt"))
                throw new Exception("Candidate has not passed visual deformation review; existing gameplay prefab preserved.");
            string folder="Assets/ThirdParty/CommunityCharacters/"+slug;
            var actor=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Humanoid.prefab"));
            try
            {
                var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
                string resource="CommunityCharacters/"+slug+"_Original";
                var entry=options.Characters.First(c=>c!=null&&c.ResourceName==resource);
                var controller=UnityEngine.Object.FindObjectsByType<HomeCompanionComputer>().SelectMany(c=>c.Models??Array.Empty<HomeCompanionComputer.ModelPreset>()).Select(p=>p.Controller).First(c=>c);
                var animator=actor.GetComponent<Animator>();
                if(!animator||!animator.avatar||!animator.avatar.isValid||!animator.isHuman)throw new Exception("Cannot promote invalid avatar");
                foreach(var marker in actor.GetComponentsInChildren<PoseAwareResident>(true))UnityEngine.Object.DestroyImmediate(marker);
                actor.name=entry.Label.Split('·')[0].Trim();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
                string target="Assets/ThirdParty/CommunityCharacters/Resources/"+resource+".prefab";
                string backup="Library/CharacterAssetReview/HumanoidCandidates/"+slug+"/PreviousGameplay.prefab";
                if(!File.Exists(backup))File.Copy(target,backup);
                PrefabUtility.SaveAsPrefabAsset(actor,target);
                entry.Stationary=false;entry.Seated=false;entry.PreviewOnly=false;
                entry.Label=actor.name+" · animated"+(entry.DevelopmentOnly?" (dev)":"");
                EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();
            }
            finally{UnityEngine.Object.DestroyImmediate(actor);}
        }
    }
}
