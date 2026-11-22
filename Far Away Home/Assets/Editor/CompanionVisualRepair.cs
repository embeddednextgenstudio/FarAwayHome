using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class CompanionVisualRepair
    {
        const string Root="Assets/ThirdParty/CompanionRepairs";
        public static string FixNaomi()
        {
            var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");var entry=options.Characters.First(c=>c!=null&&c.Label=="Naomi");
            string path=AssetDatabase.GetAssetPath(entry.Model);var prefab=PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach(var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.name=="Naomi Afro"))
                {
                    var mesh=new UnityEngine.Mesh();skin.BakeMesh(mesh,false);mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(Mathf.Max(.003f,bounds.size.magnitude*.3f));skin.localBounds=bounds;skin.updateWhenOffscreen=true;UnityEngine.Object.DestroyImmediate(mesh);
                    foreach(var material in skin.sharedMaterials.Concat(entry.HairColors??Array.Empty<Material>()).Where(m=>m).Distinct()){material.SetFloat("_Cull",0);material.doubleSidedGI=true;EditorUtility.SetDirty(material);}
                }
                PrefabUtility.SaveAsPrefabAsset(prefab,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
            AssetDatabase.SaveAssets();return "Naomi afro: expanded baked culling bounds, offscreen skin updates, two-sided hair materials.";
        }
        public static string FixEyes(string resource)
        {
            string path=AssetDatabase.GetAssetPath(Resources.Load<GameObject>(resource));var prefab=PrefabUtility.LoadPrefabContents(path);int count=0;
            try
            {
                foreach(var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    foreach(var material in skin.sharedMaterials.Where(m=>m&&m.name.IndexOf("Cornea",StringComparison.OrdinalIgnoreCase)>=0))
                    {
                        var tint=material.GetColor("_BaseColor");tint.a=0;material.SetColor("_BaseColor",tint);
                        material.SetFloat("_SpecularHighlights",0);material.SetFloat("_EnvironmentReflections",0);material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");EditorUtility.SetDirty(material);
                    }
                    // Untextured occlusion/tear overlays are opaque plates, not eyeballs.
                    if(skin.name.IndexOf("EyeOcclusion",StringComparison.OrdinalIgnoreCase)>=0||skin.name.IndexOf("TearLine",StringComparison.OrdinalIgnoreCase)>=0)
                    {skin.enabled=false;count++;}
                }
                PrefabUtility.SaveAsPrefabAsset(prefab,path);AssetDatabase.SaveAssets();
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
            return resource+": disabled "+count+" invalid eye overlays; original eye mesh and iris textures retained.";
        }
        public static string FixArmReference(string path)
        {
            Directory.CreateDirectory(Root+"/Avatars");var prefab=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var animator=prefab.GetComponent<Animator>();if(!animator||!animator.avatar||!animator.avatar.isHuman)throw new Exception("No valid original humanoid: "+path);
                var description=animator.avatar.humanDescription;var transforms=prefab.GetComponentsInChildren<Transform>(true);
                Transform Bone(HumanBodyBones bone){string name=description.human.First(h=>h.humanName==HumanTrait.BoneName[(int)bone]).boneName;return transforms.First(t=>t.name==name);}
                var hips=Bone(HumanBodyBones.Hips);
                foreach(var side in new[]{new[]{HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand},new[]{HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand}})
                {
                    var upper=Bone(side[0]);var lower=Bone(side[1]);var hand=Bone(side[2]);var outward=prefab.transform.right*Mathf.Sign(prefab.transform.InverseTransformPoint(upper.position).x-prefab.transform.InverseTransformPoint(hips.position).x);
                    upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,outward)*upper.rotation;
                    lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,outward)*lower.rotation;
                }
                description.skeleton=transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray();
                var avatar=AvatarBuilder.BuildHumanAvatar(prefab,description);if(!avatar.isHuman||!avatar.isValid){UnityEngine.Object.DestroyImmediate(avatar);throw new Exception("Repaired avatar invalid");}
                string output=Root+"/Avatars/"+Path.GetFileNameWithoutExtension(path)+".asset";var existing=AssetDatabase.LoadAssetAtPath<Avatar>(output);
                if(existing){EditorUtility.CopySerialized(avatar,existing);UnityEngine.Object.DestroyImmediate(avatar);avatar=existing;}else AssetDatabase.CreateAsset(avatar,output);
                animator.avatar=avatar;PrefabUtility.SaveAsPrefabAsset(prefab,path);AssetDatabase.SaveAssets();return path+": original mesh retained; humanoid arm reference pose repaired.";
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
        }
    }
}
