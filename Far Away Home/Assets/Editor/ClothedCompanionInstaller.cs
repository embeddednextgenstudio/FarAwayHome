using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor {
public static class ClothedCompanionInstaller {
 const string Root="Assets/ThirdParty/CompanionRepairs/ClothedVariants";
 public static string Build(string resource) {
  var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
  var source=options.Characters.First(c=>c!=null&&c.ResourceName==resource);
  var prefab=Resources.Load<GameObject>(resource);if(!prefab)throw new Exception("Source prefab missing");
  string slug=resource.Split('/').Last();Directory.CreateDirectory(Root+"/Resources/CommunityCharacters");
  string target="CommunityCharacters/"+slug+"_Clothed";
  var actor=UnityEngine.Object.Instantiate(prefab);
  try {
   var renderers=actor.GetComponentsInChildren<Renderer>(true).Where(s=>s.enabled).ToArray();
   Bounds bounds=renderers[0].bounds;foreach(var s in renderers)bounds.Encapsulate(s.bounds);
   var animator=actor.GetComponent<Animator>();
   float collar=bounds.min.y+bounds.size.y*.82f;
   if(animator&&animator.isHuman&&animator.GetBoneTransform(HumanBodyBones.Neck))collar=animator.GetBoneTransform(HumanBodyBones.Neck).position.y-.025f;
   string matPath=Root+"/ColonySuit.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
   if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.SetColor("_BaseColor",new Color(.035f,.065f,.09f));material.SetFloat("_Metallic",.18f);material.SetFloat("_Smoothness",.25f);AssetDatabase.CreateAsset(material,matPath);}
   var fabric=AssetDatabase.FindAssets("Fabric t:Texture2D",new[]{"Assets/ThirdParty/CompanionRepairs/OriginalMaterials"}).Select(g=>AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();
   if(fabric){material.SetTexture("_BaseMap",fabric);material.SetTextureScale("_BaseMap",new Vector2(8,8));EditorUtility.SetDirty(material);}
   int changed=0,index=0;
   foreach(var renderer in renderers) {
    var skin=renderer as SkinnedMeshRenderer;var filter=renderer.GetComponent<MeshFilter>();var mesh=skin?skin.sharedMesh:filter?filter.sharedMesh:null;if(!mesh)continue;
    var vertices=mesh.vertices;var cloth=new List<int>();var remaining=new List<int[]>();
    for(int sub=0;sub<mesh.subMeshCount;sub++){
     var keep=new List<int>();var triangles=mesh.GetTriangles(sub);
     for(int t=0;t<triangles.Length;t+=3){
      float highest=Mathf.Max(renderer.transform.TransformPoint(vertices[triangles[t]]).y,Mathf.Max(renderer.transform.TransformPoint(vertices[triangles[t+1]]).y,renderer.transform.TransformPoint(vertices[triangles[t+2]]).y));
      var destination=highest<collar?cloth:keep;destination.Add(triangles[t]);destination.Add(triangles[t+1]);destination.Add(triangles[t+2]);
     }remaining.Add(keep.ToArray());
    }
    if(cloth.Count==0)continue;
    var copy=UnityEngine.Object.Instantiate(mesh);copy.name=slug+" clothed surface";copy.subMeshCount=remaining.Count+1;
    // Smooth small anatomical surface details into fabric while keeping native skin weights.
    var adjacency=new Dictionary<int,HashSet<int>>();var counts=new Dictionary<(int,int),int>();
    for(int t=0;t<cloth.Count;t+=3)for(int e=0;e<3;e++){
     int a=cloth[t+e],b=cloth[t+(e+1)%3];if(!adjacency.ContainsKey(a))adjacency[a]=new HashSet<int>();adjacency[a].Add(b);
     if(!adjacency.ContainsKey(b))adjacency[b]=new HashSet<int>();adjacency[b].Add(a);
     var key=(Mathf.Min(a,b),Mathf.Max(a,b));counts[key]=counts.TryGetValue(key,out int count)?count+1:1;
    }
    var boundary=new HashSet<int>();foreach(var edge in counts)if(edge.Value==1){boundary.Add(edge.Key.Item1);boundary.Add(edge.Key.Item2);}
    var smooth=(Vector3[])vertices.Clone();for(int pass=0;pass<8;pass++){var next=(Vector3[])smooth.Clone();foreach(var pair in adjacency){if(boundary.Contains(pair.Key))continue;Vector3 average=Vector3.zero;foreach(int v in pair.Value)average+=smooth[v];next[pair.Key]=Vector3.Lerp(smooth[pair.Key],average/pair.Value.Count,.45f);}smooth=next;}
    copy.vertices=smooth;copy.RecalculateNormals();copy.RecalculateBounds();
    for(int i=0;i<remaining.Count;i++)copy.SetTriangles(remaining[i],i);copy.SetTriangles(cloth,remaining.Count);
    string meshPath=Root+"/"+slug+"_"+(index++)+".asset";copy.name=Path.GetFileNameWithoutExtension(meshPath);var old=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(meshPath);
    if(old){EditorUtility.CopySerialized(copy,old);UnityEngine.Object.DestroyImmediate(copy);copy=old;}else AssetDatabase.CreateAsset(copy,meshPath);
    if(skin)skin.sharedMesh=copy;else filter.sharedMesh=copy;
    renderer.sharedMaterials=renderer.sharedMaterials.Concat(new[]{material}).ToArray();changed+=cloth.Count/3;
   }
   if(changed==0)throw new Exception("No clothing coverage generated");
   PrefabUtility.SaveAsPrefabAsset(actor,Root+"/Resources/"+target+".prefab");
   var list=options.Characters.ToList();var entry=list.FirstOrDefault(c=>c!=null&&c.ResourceName==target);
   if(entry==null){entry=new HomeCompanionImports.Character();list.Add(entry);}
   entry.Label=source.Label.Split('·')[0].Trim()+" · colony suit";entry.ResourceName=target;entry.Model=null;
   entry.DevelopmentOnly=false;entry.PreviewOnly=false;entry.Stationary=source.Stationary;entry.Seated=source.Seated;
   if(!source.DialogueProfile){
    string profilePath=Root+"/"+slug+"_Dialogue.asset";var profile=AssetDatabase.LoadAssetAtPath<CompanionDialogueProfile>(profilePath);
    if(!profile){profile=ScriptableObject.CreateInstance<CompanionDialogueProfile>();
     profile.Topics=new[]{new CompanionDialogue.DialogueTopic{Title="Check in",OpeningLine="It's good to see a familiar face.",Choices=new[]{new CompanionDialogue.DialogueChoice{PlayerLine="How are you settling in?",CompanionReply="Taking it one day at a time. Having somewhere to rest helps."}}},new CompanionDialogue.DialogueTopic{Title="Around the city",OpeningLine="There's always something happening here.",Choices=new[]{new CompanionDialogue.DialogueChoice{PlayerLine="Any plans for later?",CompanionReply="A quiet evening sounds good. Send me a message when you're back."}}}};
     AssetDatabase.CreateAsset(profile,profilePath);}
    source.DialogueProfile=profile;
   }
   entry.DialogueProfile=source.DialogueProfile;
   options.Characters=list.ToArray();EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();
   return entry.Label+": opaque suit coverage on "+changed+" triangles; original head, geometry, weights and source dev entry preserved.";
  }finally{UnityEngine.Object.DestroyImmediate(actor);}
 }
}}
