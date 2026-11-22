using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class NativeCompanionRigInstaller
    {
        static Dictionary<HumanBodyBones,string> Mapping(HashSet<string> names)
        {
            var map=new Dictionary<HumanBodyBones,string>{
                {HumanBodyBones.Hips,"CC_Base_Hip"},{HumanBodyBones.Spine,"CC_Base_Waist"},{HumanBodyBones.Chest,"CC_Base_Spine01"},{HumanBodyBones.UpperChest,"CC_Base_Spine02"},
                {HumanBodyBones.Neck,"CC_Base_NeckTwist01"},{HumanBodyBones.Head,"CC_Base_Head"},{HumanBodyBones.Jaw,"CC_Base_JawRoot"},{HumanBodyBones.LeftEye,"CC_Base_L_Eye"},{HumanBodyBones.RightEye,"CC_Base_R_Eye"}};
            foreach(string side in new[]{"Left","Right"})
            {
                string prefix="CC_Base_"+(side=="Left"?"L_":"R_");
                foreach(var pair in new[]{("Shoulder","Clavicle"),("UpperArm","Upperarm"),("LowerArm","Forearm"),("Hand","Hand"),("UpperLeg","Thigh"),("LowerLeg","Calf"),("Foot","Foot"),("Toes","ToeBase")})
                    map[(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+pair.Item1)]=prefix+pair.Item2;
                foreach(string finger in new[]{"Thumb","Index","Middle","Ring","Little"})
                    for(int i=0;i<3;i++)map[(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+finger+new[]{"Proximal","Intermediate","Distal"}[i])]=prefix+(finger=="Middle"?"Mid":finger=="Little"?"Pinky":finger)+(i+1);
            }
            if(!names.Contains("CC_Base_Hip")&&names.Contains("hip"))
            {
                map=new Dictionary<HumanBodyBones,string>{{HumanBodyBones.Hips,"hip"},{HumanBodyBones.Spine,"abdomenLower"},{HumanBodyBones.Chest,"chestLower"},{HumanBodyBones.UpperChest,"chestUpper"},{HumanBodyBones.Neck,"neckLower"},{HumanBodyBones.Head,"head"},{HumanBodyBones.Jaw,"lowerJaw"},{HumanBodyBones.LeftEye,"lEye"},{HumanBodyBones.RightEye,"rEye"}};
                foreach(string side in new[]{"Left","Right"})
                {
                    string prefix=side=="Left"?"l":"r";
                    foreach(var pair in new[]{("Shoulder","Collar"),("UpperArm","ShldrBend"),("LowerArm","ForearmBend"),("Hand","Hand"),("UpperLeg","ThighBend"),("LowerLeg","Shin"),("Foot","Foot"),("Toes","Toe")})
                        map[(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+pair.Item1)]=prefix+pair.Item2;
                    foreach(string finger in new[]{"Thumb","Index","Middle","Ring","Little"})
                        for(int i=0;i<3;i++)map[(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+finger+new[]{"Proximal","Intermediate","Distal"}[i])]=prefix+(finger=="Middle"?"Mid":finger=="Little"?"Pinky":finger)+(i+1);
                }
            }
            return map;
        }
        public static string Install(string slug,bool register=true,bool enforceTPose=false)
        {
            string folder="Assets/ThirdParty/CommunityCharacters/"+slug,path=folder+"/Native.fbx";
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            importer.importCameras=false;importer.importLights=false;importer.importAnimation=true;
            importer.animationType=ModelImporterAnimationType.Generic;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects=false;importer.isReadable=false;importer.importBlendShapes=true;
            importer.SaveAndReimport();
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance=UnityEngine.Object.Instantiate(model);instance.name=model.name;
            HumanDescription description;
            try
            {
                var transforms=instance.GetComponentsInChildren<Transform>();var names=new HashSet<string>(transforms.Select(t=>t.name));
                if(enforceTPose)
                {
                    var mapping=Mapping(names);
                    Transform Bone(HumanBodyBones bone)=>transforms.FirstOrDefault(t=>mapping.TryGetValue(bone,out var name)&&t.name==name);
                    var hips=Bone(HumanBodyBones.Hips);
                    foreach(var side in new[]{new[]{HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand},new[]{HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand}})
                    {
                        var upper=Bone(side[0]);var lower=Bone(side[1]);var hand=Bone(side[2]);if(!upper||!lower||!hand||!hips)continue;
                        var outward=Vector3.right*Mathf.Sign(upper.position.x-hips.position.x);
                        upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,outward)*upper.rotation;
                        lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,outward)*lower.rotation;
                    }
                }
                description=new HumanDescription{human=Mapping(names).Where(p=>names.Contains(p.Value)).Select(p=>new HumanBone{boneName=p.Value,humanName=HumanTrait.BoneName[(int)p.Key],limit=new HumanLimit{useDefaultValues=true}}).ToArray(),
                    skeleton=transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),armStretch=.05f,legStretch=.05f,upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,feetSpacing=0,hasTranslationDoF=false};
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
            importer.animationType=ModelImporterAnimationType.Human;importer.humanDescription=description;
            var clips=importer.defaultClipAnimations;
            foreach(var clip in clips){clip.loopTime=true;clip.lockRootRotation=true;clip.lockRootPositionXZ=true;clip.lockRootHeightY=true;}
            importer.clipAnimations=clips;importer.SaveAndReimport();
            model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var animator=model.GetComponent<Animator>();
            if(!animator||!animator.avatar||!animator.avatar.isValid||!animator.avatar.isHuman)
                throw new Exception(slug+": humanoid validation failed. Existing gameplay prefab preserved.");
            CommunityEnvironmentInstaller.BuildCharacterPack(folder,"Native");
            if(!register)return slug+": native humanoid candidate prepared; gameplay catalog unchanged.";
            instance=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Native.prefab"));
            try
            {
                var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
                string resource="CommunityCharacters/"+slug+"_Original";
                var entry=options.Characters.FirstOrDefault(c=>c!=null&&c.ResourceName==resource);
                if(entry==null)
                {
                    entry=new HomeCompanionImports.Character{ResourceName=resource,Label=slug=="realistic-nude-female"?"Maxime":slug,DevelopmentOnly=true};
                    options.Characters=options.Characters.Concat(new[]{entry}).ToArray();
                }
                foreach(var marker in instance.GetComponentsInChildren<PoseAwareResident>(true))UnityEngine.Object.DestroyImmediate(marker);
                instance.name=entry.Label.Split('·')[0].Trim();
                var controller=UnityEngine.Object.FindObjectsByType<HomeCompanionComputer>().SelectMany(c=>c.Models??Array.Empty<HomeCompanionComputer.ModelPreset>()).Select(p=>p.Controller).FirstOrDefault(c=>c);
                var body=instance.GetComponent<Animator>();body.runtimeAnimatorController=controller;body.applyRootMotion=false;
                string target="Assets/ThirdParty/CommunityCharacters/Resources/"+resource+".prefab";
                PrefabUtility.SaveAsPrefabAsset(instance,target);
                entry.Stationary=false;entry.Seated=false;entry.PreviewOnly=false;
                entry.Label=instance.name+" · animated"+(entry.DevelopmentOnly?" (dev)":"");
                EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();
                return instance.name+": valid humanoid, "+body.GetComponentsInChildren<Transform>().Length+" transforms, "+AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Count(c=>!c.name.StartsWith("__preview"))+" source clips; existing catalog slot retained.";
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
        }
    }
}
