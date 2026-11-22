using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class LegacyCompanionPoseInstaller
    {
        public static string Stage(string name)
        {
            string folder="Assets/ThirdParty/CommunityCharacters/legacy-"+name.ToLowerInvariant();
            string path=folder+"/PoseIdle.fbx";
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType=ModelImporterAnimationType.Generic;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation=true;importer.importCameras=false;importer.importLights=false;importer.optimizeGameObjects=false;
            importer.animationCompression=ModelImporterAnimationCompression.Off;importer.isReadable=false;importer.SaveAndReimport();
            var clips=importer.defaultClipAnimations;foreach(var entry in clips)entry.loopTime=true;importer.clipAnimations=clips;importer.SaveAndReimport();
            var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview")).OrderByDescending(c=>AnimationUtility.GetCurveBindings(c).Length).First();
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FarAwayHomeGenerated/Companion Imports/"+name+".prefab");
            var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try
            {
                var originals=source.GetComponentsInChildren<Renderer>(true);
                foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var original=originals.FirstOrDefault(r=>r.name==skin.name);
                    if(!original&&originals.Length==1)original=originals[0];
                    if(!original)throw new Exception("Source material match missing: "+skin.name);
                    skin.sharedMaterials=original.sharedMaterials;
                    if(skin.bones.Length!=skin.sharedMesh.bindposeCount||skin.bones.Any(b=>!b))throw new Exception("Invalid skin bindings");
                }
                var animator=model.GetComponent<Animator>();animator.runtimeAnimatorController=null;animator.applyRootMotion=false;
                var marker=model.AddComponent<PoseAwareResident>();marker.IdleAnimation=clip;marker.CharacterName=name;
                model.name=name;PrefabUtility.SaveAsPrefabAsset(model,folder+"/PoseIdle.prefab");
                return name+": staged weighted skeleton, "+clip.length.ToString("F2")+"s idle; original materials retained.";
            }
            finally{UnityEngine.Object.DestroyImmediate(model);}
        }
        public static void Promote(string name)
        {
            string slug="legacy-"+name.ToLowerInvariant(),folder="Assets/ThirdParty/CommunityCharacters/"+slug;
            if(!File.Exists("Library/CharacterAssetReview/LegacyPoseRigs/"+name+"-approved.txt"))throw new Exception("Visual and idle review required before promotion");
            var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
            var entry=options.Characters.First(c=>c!=null&&(c.Label==name||c.ResourceName=="CommunityCharacters/"+slug+"_Original"));
            var prefab=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/PoseIdle.prefab"));
            try{PrefabUtility.SaveAsPrefabAsset(prefab,"Assets/ThirdParty/CommunityCharacters/Resources/CommunityCharacters/"+slug+"_Original.prefab");}
            finally{UnityEngine.Object.DestroyImmediate(prefab);}
            entry.Model=null;entry.ResourceName="CommunityCharacters/"+slug+"_Original";entry.Stationary=true;entry.Seated=false;entry.PreviewOnly=false;
            entry.Label=name+" · posed idle"+(entry.DevelopmentOnly?" (dev)":"");EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();
        }
    }
}
