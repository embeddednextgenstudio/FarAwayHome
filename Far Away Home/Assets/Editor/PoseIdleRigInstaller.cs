using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class PoseIdleRigInstaller
    {
        [Serializable] class Metadata{public string label;public bool seated;}
        public static string Install(string slug)
        {
            string folder="Assets/ThirdParty/CommunityCharacters/"+slug;
            string staged="Library/CharacterAssetReview/PoseIdleExports/"+slug;
            foreach(string extension in new[]{"fbx","json"})
                if(File.Exists(staged+"/PoseIdle."+extension))File.Copy(staged+"/PoseIdle."+extension,folder+"/PoseIdle."+extension,true);
            string path=folder+"/PoseIdle.fbx";
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType=ModelImporterAnimationType.Generic;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation=true;importer.importBlendShapes=true;importer.importCameras=false;importer.importLights=false;
            importer.optimizeGameObjects=false;importer.isReadable=false;importer.SaveAndReimport();
            importer.animationCompression=ModelImporterAnimationCompression.Off;
            var clips=importer.defaultClipAnimations;
            foreach(var entry in clips)entry.loopTime=true;
            importer.clipAnimations=clips;importer.SaveAndReimport();
            var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview")).OrderByDescending(c=>AnimationUtility.GetCurveBindings(c).Count(b=>b.type==typeof(Transform))).FirstOrDefault();
            if(!clip||clip.length<1)throw new Exception(slug+": idle animation missing; existing prefab preserved.");
            CommunityEnvironmentInstaller.BuildCharacterPack(folder,"PoseIdle");
            var metadata=JsonUtility.FromJson<Metadata>(File.ReadAllText(folder+"/PoseIdle.json"));
            var actor=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/PoseIdle.prefab"));
            try
            {
                var animator=actor.GetComponent<Animator>();if(!animator)animator=actor.AddComponent<Animator>();
                animator.runtimeAnimatorController=null;animator.applyRootMotion=false;
                var pose=actor.GetComponent<PoseAwareResident>();if(!pose)pose=actor.AddComponent<PoseAwareResident>();
                pose.IdleAnimation=clip;pose.Seated=metadata.seated;pose.CharacterName=metadata.label;
                actor.name=metadata.label;
                string resource="CommunityCharacters/"+slug+"_Original";
                var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
                var entry=options.Characters.FirstOrDefault(c=>c!=null&&c.ResourceName==resource);
                if(entry==null)throw new Exception("Catalog entry missing: "+slug);
                PrefabUtility.SaveAsPrefabAsset(actor,"Assets/ThirdParty/CommunityCharacters/Resources/"+resource+".prefab");
                entry.Stationary=true;entry.Seated=metadata.seated;entry.PreviewOnly=false;
                entry.Label=metadata.label+(slug=="girl"?" · distipulo":"")+" · posed idle"+(entry.DevelopmentOnly?" (dev)":"");
                EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();
                return metadata.label+": weighted pose skeleton and "+clip.length.ToString("F2")+"s looping idle; locomotion remains disabled.";
            }
            finally{UnityEngine.Object.DestroyImmediate(actor);}
        }
    }
}
