using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class RebuiltCompanionInstaller
    {
        const string Root="Assets/ThirdParty/CommunityCharacters/RebuiltCompanions";
        static bool ReplacementBodiesEnabled => false; // Owner rejected head/body transplants on 2026-11-22.
        [Serializable] class HeadInfo{public string slug,name,sourceMaterials;public float headHeight,eyeHeight;public float[] skinTone;}
        static string Safe(string name)=>string.Concat(name.Select(c=>char.IsLetterOrDigit(c)?c:'_'));
        static void SaveMesh(Mesh mesh,string path)
        {
            mesh.name=Path.GetFileNameWithoutExtension(path);
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old){EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);}
            else AssetDatabase.CreateAsset(mesh,path);
        }
        public static string PrepareBody()
        {
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/BodyRigV3.prefab"))return "Shared textured body already prepared.";
            Directory.CreateDirectory(Root+"/BodyMeshes");
            var source=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options").Characters.First(c=>c.Label=="Rosey").Model;
            var importers=source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(s=>AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(s.sharedMesh)) as ModelImporter).Where(i=>i!=null).Distinct().ToArray();
            var readable=importers.Select(i=>i.isReadable).ToArray();foreach(var importer in importers){importer.isReadable=true;importer.SaveAndReimport();}
            GameObject actor=null;
            try
            {
                actor=UnityEngine.Object.Instantiate(source);actor.name="Shared textured animation-ready companion body";
                var animator=actor.GetComponent<Animator>();var head=animator.GetBoneTransform(HumanBodyBones.Head);var neck=animator.GetBoneTransform(HumanBodyBones.Neck);int removed=0;
                animator.runtimeAnimatorController=UnityEngine.Object.FindObjectsByType<HomeCompanionComputer>().SelectMany(c=>c.Models??Array.Empty<HomeCompanionComputer.ModelPreset>()).Select(p=>p.Controller).First(c=>c);
                foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh);mesh.name="Shared companion body without source head";
                    var weights=mesh.boneWeights;var frozen=new Mesh();skin.BakeMesh(frozen);var positions=frozen.vertices;var headBones=skin.bones.Select(b=>b&&(b==head||b.IsChildOf(head))).ToArray();int kept=0;
                    float Weight(int v){var w=weights[v];return (headBones[w.boneIndex0]?w.weight0:0)+(headBones[w.boneIndex1]?w.weight1:0)+(headBones[w.boneIndex2]?w.weight2:0)+(headBones[w.boneIndex3]?w.weight3:0);}
                    for(int i=0;i<mesh.subMeshCount;i++)
                    {
                        var triangles=mesh.GetTriangles(i);var keep=new List<int>();
                        for(int t=0;t<triangles.Length;t+=3)
                        {float y=((skin.transform.rotation*positions[triangles[t]]+skin.transform.position).y+(skin.transform.rotation*positions[triangles[t+1]]+skin.transform.position).y+(skin.transform.rotation*positions[triangles[t+2]]+skin.transform.position).y)/3;
                         if((Weight(triangles[t])+Weight(triangles[t+1])+Weight(triangles[t+2]))/3>.45f||y>neck.position.y+.025f){removed++;continue;}keep.Add(triangles[t]);keep.Add(triangles[t+1]);keep.Add(triangles[t+2]);kept++;}
                        mesh.SetTriangles(keep,i);
                    }
                    UnityEngine.Object.DestroyImmediate(frozen);
                    if(kept==0){UnityEngine.Object.DestroyImmediate(mesh);UnityEngine.Object.DestroyImmediate(skin);continue;}
                    string output=Root+"/BodyMeshes/"+Safe(skin.name)+".asset";SaveMesh(mesh,output);skin.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(output);
                }
                if(removed<100)throw new Exception("Base head could not be isolated by skin weights.");
                PrefabUtility.SaveAsPrefabAsset(actor,Root+"/BodyRigV3.prefab");AssetDatabase.SaveAssets();return "Shared textured body prepared; "+removed+" source-head triangles removed; original skeleton and wardrobe retained.";
            }
            finally{if(actor)UnityEngine.Object.DestroyImmediate(actor);for(int i=0;i<importers.Length;i++){importers[i].isReadable=readable[i];importers[i].SaveAndReimport();}}
        }
        public static string Build(string slug)
        {
            if(!ReplacementBodiesEnabled)throw new InvalidOperationException("Head/body replacement disabled by owner. Rig the intact original character mesh.");
            PrepareBody();string folder=Root+"/"+slug;Directory.CreateDirectory(folder+"/Meshes");Directory.CreateDirectory(folder+"/Materials");
            var info=JsonUtility.FromJson<HeadInfo>(File.ReadAllText(folder+"/IdentityHead.json"));
            string path=folder+"/IdentityHead.fbx";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);importer.importAnimation=false;importer.importLights=false;importer.importCameras=false;importer.isReadable=true;importer.meshCompression=ModelImporterMeshCompression.Off;importer.SaveAndReimport();
            var actor=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/BodyRigV3.prefab"));
            try
            {
                actor.name=info.name;var animator=actor.GetComponent<Animator>();
                var head=animator.GetBoneTransform(HumanBodyBones.Head);var neck=animator.GetBoneTransform(HumanBodyBones.Neck);var jaw=animator.GetBoneTransform(HumanBodyBones.Jaw);
                if(!jaw)jaw=actor.GetComponentsInChildren<Transform>().FirstOrDefault(t=>new[]{"lowerjaw","jaw","cc_base_jawroot"}.Contains(t.name.ToLowerInvariant()));
                if(!jaw)jaw=head;
                var headModel=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path),actor.transform);headModel.name="Original identity head";
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(info.sourceMaterials);var materials=source.GetComponentsInChildren<Renderer>(true);
                foreach(var renderer in headModel.GetComponentsInChildren<MeshRenderer>())
                {
                    var match=materials.FirstOrDefault(m=>m.name==renderer.name);
                    if(!match&&materials.Length==1)match=materials[0];
                    if(!match)throw new Exception("Original head materials missing for "+renderer.name);
                    renderer.sharedMaterials=match.sharedMaterials.Select((sourceMaterial,index)=>
                    {
                        string materialPath=folder+"/Materials/Head_"+Safe(renderer.name)+"_"+index+".mat";
                        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                        if(!material){material=new Material(sourceMaterial);AssetDatabase.CreateAsset(material,materialPath);}
                        else{material.shader=sourceMaterial.shader;material.CopyPropertiesFromMaterial(sourceMaterial);}
                        // These scan heads are closed surfaces, not hair cards. The source alpha conversion cuts holes in faces.
                        material.SetFloat("_AlphaClip",0);material.DisableKeyword("_ALPHATEST_ON");material.SetFloat("_Cull",0);
                        material.SetFloat("_Surface",0);material.SetFloat("_ZWrite",1);material.renderQueue=2000;
                        EditorUtility.SetDirty(material);return material;
                    }).ToArray();
                }
                Bounds bounds=new Bounds();bool first=true;
                foreach(var renderer in headModel.GetComponentsInChildren<Renderer>()){if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);}
                var eye=animator.GetBoneTransform(HumanBodyBones.LeftEye);
                float targetEye=(eye?eye.position.y:head.position.y+.065f)-neck.position.y-.012f;
                float scale=.28f/Mathf.Max(.02f,bounds.size.y);
                headModel.transform.localScale*=scale;
                headModel.transform.position=neck.position+Vector3.up*.012f-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale;
                bounds=new Bounds();first=true;
                foreach(var renderer in headModel.GetComponentsInChildren<Renderer>()){if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);}
                var filters=headModel.GetComponentsInChildren<MeshFilter>();int vertices=0;
                foreach(var filter in filters)
                {
                    var renderer=filter.GetComponent<MeshRenderer>();if(!renderer)continue;
                    var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);mesh.name=info.name+" identity skin";var positions=mesh.vertices;var weights=new BoneWeight[positions.Length];
                    for(int i=0;i<positions.Length;i++)
                    {
                        var world=filter.transform.TransformPoint(positions[i]);float t=Mathf.InverseLerp(bounds.min.y,bounds.max.y,world.y);
                        float neckWeight=.5f*Mathf.Clamp01(1-t/.08f);
                        float front=Mathf.InverseLerp(bounds.center.z,bounds.max.z,world.z);
                        // A scanned face has no separated mouth topology; bending it with the donor jaw folds the lips and cheeks.
                        float jawWeight=0;
                        weights[i]=new BoneWeight{boneIndex0=0,weight0=1-neckWeight-jawWeight,boneIndex1=1,weight1=neckWeight,boneIndex2=2,weight2=jawWeight};
                    }
                    mesh.boneWeights=weights;mesh.bindposes=new[]{head.worldToLocalMatrix*filter.transform.localToWorldMatrix,neck.worldToLocalMatrix*filter.transform.localToWorldMatrix,jaw.worldToLocalMatrix*filter.transform.localToWorldMatrix};
                    string meshPath=folder+"/Meshes/"+Safe(filter.name)+".asset";SaveMesh(mesh,meshPath);
                    var originalMaterials=renderer.sharedMaterials;
                    UnityEngine.Object.DestroyImmediate(renderer);
                    var skin=filter.gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);skin.sharedMaterials=originalMaterials;skin.bones=new[]{head,neck,jaw};skin.rootBone=head;skin.localBounds=skin.sharedMesh.bounds;
                    vertices+=positions.Length;UnityEngine.Object.DestroyImmediate(filter);
                }
                // Blend the base body's skin tone toward the original neck; keep per-character material assets.
                Color tone=info.skinTone!=null&&info.skinTone.Length>=3?new Color(info.skinTone[0],info.skinTone[1],info.skinTone[2]):new Color(.66f,.43f,.33f);
                if(slug=="legacy-cloudia")tone=new Color(.44f,.28f,.19f);
                foreach(var body in actor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s.name=="Rosey Body"))
                {
                    body.sharedMaterials=body.sharedMaterials.Select((m,i)=>
                    {string materialPath=folder+"/Materials/Body_"+i+".mat";var copy=AssetDatabase.LoadAssetAtPath<Material>(materialPath);if(!copy){copy=new Material(m);AssetDatabase.CreateAsset(copy,materialPath);}else{copy.shader=m.shader;copy.CopyPropertiesFromMaterial(m);}copy.SetColor("_BaseColor",new Color(Mathf.Clamp(tone.r/.66f,.2f,1.7f),Mathf.Clamp(tone.g/.43f,.2f,1.7f),Mathf.Clamp(tone.b/.33f,.2f,1.7f)));EditorUtility.SetDirty(copy);return copy;}).ToArray();
                }
                // A slim colony ID collar covers the join between independently authored neck surfaces.
                var collar=GameObject.CreatePrimitive(PrimitiveType.Cylinder);collar.name="Colony identity collar";UnityEngine.Object.DestroyImmediate(collar.GetComponent<Collider>());
                collar.transform.SetParent(neck,false);collar.transform.position=neck.position+Vector3.up*.02f;collar.transform.rotation=Quaternion.identity;
                var parentScale=neck.lossyScale;collar.transform.localScale=new Vector3(.105f/parentScale.x,.012f/parentScale.y,.105f/parentScale.z);
                string collarPath=Root+"/Collar.mat";var collarMat=AssetDatabase.LoadAssetAtPath<Material>(collarPath);if(!collarMat){collarMat=new Material(Shader.Find("Universal Render Pipeline/Lit"));collarMat.color=new Color(.07f,.10f,.12f);collarMat.SetFloat("_Metallic",.7f);AssetDatabase.CreateAsset(collarMat,collarPath);}collar.GetComponent<Renderer>().sharedMaterial=collarMat;
                animator.applyRootMotion=false;PrefabUtility.SaveAsPrefabAsset(actor,folder+"/Rebuilt.prefab");AssetDatabase.SaveAssets();return info.name+": animation-ready body, original identity head ("+vertices+" vertices), head/neck/jaw weights; candidate only.";
            }
            finally{UnityEngine.Object.DestroyImmediate(actor);importer.isReadable=false;importer.SaveAndReimport();}
        }
        public static void Promote(string slug)
        {
            if(!ReplacementBodiesEnabled)throw new InvalidOperationException("Head/body replacement disabled by owner. Existing character identities must remain intact.");
            string folder=Root+"/"+slug;
            if(!File.Exists(folder+"/ApprovedForGameplay.txt"))throw new Exception("Rebuilt body requires visual review before promotion.");
            var info=JsonUtility.FromJson<HeadInfo>(File.ReadAllText(folder+"/IdentityHead.json"));
            var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
            var entries=new List<HomeCompanionImports.Character>(options.Characters);
            string resource="CommunityCharacters/"+slug+"_Original",originalResource="CommunityCharacters/"+slug+"_PosedOriginal";
            var entry=entries.First(c=>c!=null&&(c.ResourceName==resource||c.Label==info.name));
            if(!entries.Any(c=>c!=null&&c.ResourceName==originalResource))
            {
                string posedPath="Assets/ThirdParty/CommunityCharacters/"+slug+"/PoseIdle.prefab";
                var old=AssetDatabase.LoadAssetAtPath<GameObject>(posedPath);if(!old)throw new Exception("Original posed rig is missing; catalog preserved.");
                var posed=UnityEngine.Object.Instantiate(old);
                try{PrefabUtility.SaveAsPrefabAsset(posed,"Assets/ThirdParty/CommunityCharacters/Resources/"+originalResource+".prefab");}
                finally{UnityEngine.Object.DestroyImmediate(posed);}
                entries.Add(new HomeCompanionImports.Character{Label=info.name+" · original pose (dev)",ResourceName=originalResource,DevelopmentOnly=true,Stationary=true,Seated=entry.Seated,DialogueProfile=entry.DialogueProfile});
            }
            var actor=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Rebuilt.prefab"));
            try{PrefabUtility.SaveAsPrefabAsset(actor,"Assets/ThirdParty/CommunityCharacters/Resources/"+resource+".prefab");}
            finally{UnityEngine.Object.DestroyImmediate(actor);}
            var wardrobe=entries.First(c=>c!=null&&c.Label=="Rosey");
            entry.Model=null;entry.ResourceName=resource;entry.Stationary=false;entry.Seated=false;entry.PreviewOnly=false;
            entry.Top=wardrobe.Top;entry.Bottom=wardrobe.Bottom;entry.Tops=wardrobe.Tops;entry.Bottoms=wardrobe.Bottoms;
            entry.Label=info.name+" · rebuilt / animated"+(entry.DevelopmentOnly?" (dev)":"");
            options.Characters=entries.ToArray();EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();
        }
    }
}
