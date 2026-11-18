using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
    public sealed partial class HyperRealisticMaterialManager : EditorWindow
    {
        const string MenuRoot = "Tools/Far Away Home/Graphics/";
        const string Lit = "Universal Render Pipeline/Lit";
        const string EditorRecordKey = "FAH.MaterialPilot.Restore.";

        sealed class Target
        {
            public readonly string label, path, original;
            public readonly SurfaceFinish finish;
            public readonly Vector3 view, focus;
            public Target(string label,string path,string original,SurfaceFinish finish,Vector3 view,Vector3 focus)
            {
                this.label=label; this.path=path; this.original=original; this.finish=finish; this.view=view; this.focus=focus;
            }
        }

        static readonly Target[] Pilot = {
            new Target("01 Exterior wall","FAH_ReadyMade_PlayerHome/Level 1/Front Wall With Entrance/Right Solid Wall","Titanium Wall",
                SurfaceFinish.TitaniumArmor,new Vector3(-.33f,.18f,-2.41f),new Vector3(0,0,-.12f)),
            new Target("02 Elevated road","FAH_SciFi_VisualUpgrade/Engineered Road Surface - Level 2 - Elevated Road","FAH_Engineered_Asphalt",
                SurfaceFinish.CompositeRoad,new Vector3(2.1f,2.2f,-3.5f),new Vector3(0,.02f,6f)),
            new Target("03 Interior floor","FAH_ReadyMade_PlayerHome/Level 1/Walkable Floor","Graphite Floor",
                SurfaceFinish.AntiSlipFloor,new Vector3(0,1.16f,.91f),new Vector3(2.30f,.16f,1.22f)),
            new Target("04 Sliding door","FAH_ReadyMade_PlayerHome/Level 1/Automatic Sci-Fi Door/Left Moving Panel/Left Armor","Sliding Door Armor",
                SurfaceFinish.BrushedDoor,new Vector3(-.69f,.16f,-2.4f),Vector3.zero),
            new Target("05 Vehicle hood","FAH PHOENIX GT - Playable/PHOENIX GT - Imported Visual/Sport Body/Hood","Phoenix GT",
                SurfaceFinish.AutomotiveFinish,new Vector3(-1.4f,2.3f,-3.3f),new Vector3(0,.20f,0)),
            new Target("06 Companion shirt","MainHub_FemaleSoldier_Companion/shirt_t","body",
                SurfaceFinish.WovenTextile,new Vector3(.35f,.10f,.82f),Vector3.zero),
            new Target("07 Nightclub wall","FAH_NeonDisco_Building/Left Wall","DarkWall",
                SurfaceFinish.ClubGraphite,new Vector3(3.6f,0,1.6f),new Vector3(.2f,.15f,3.6f))
        };

        [Serializable] sealed class Restore
        {
            public string renderer, previous, variant;
            public int slot;
        }
        [Serializable] sealed class RestoreSet { public List<Restore> entries = new List<Restore>(); }

        Renderer selected;
        SurfaceFinish finish;
        int slot;
        Vector2 scroll;
        string status = "";
        bool wholeSelection;

        [MenuItem(MenuRoot + "Hyper-Realistic Material Manager")]
        static void Open() => GetWindow<HyperRealisticMaterialManager>("Material Manager");

        [MenuItem(MenuRoot + "Apply Seven-Surface Material Pilot")]
        public static void ApplyPilot() => RunPilot(false);

        [MenuItem(MenuRoot + "Capture and Apply Seven-Surface Material Pilot")]
        public static void CapturePilot() => RunPilot(true);

        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Scoped material variants",EditorStyles.boldLabel);
            if (GUILayout.Button("Count project materials, textures and prefabs"))
                status=$"{AssetDatabase.FindAssets("t:Material",new[]{"Assets"}).Length} material-index assets, " +
                    $"{AssetDatabase.FindAssets("t:Texture",new[]{"Assets"}).Length} texture-index assets, " +
                    $"{AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"}).Length} prefabs.";
            var assetPath=AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!string.IsNullOrEmpty(assetPath) && (assetPath.EndsWith(".unity") || assetPath.EndsWith(".prefab")) &&
                GUILayout.Button("Inspect selected scene or prefab dependencies"))
                status=string.Join("\n",AssetDatabase.GetDependencies(assetPath,true).Where(p=>p.EndsWith(".mat")).Take(65));

            selected=(Renderer)EditorGUILayout.ObjectField("Example renderer",selected,typeof(Renderer),true);
            if (GUILayout.Button("Use selected object's renderer") && Selection.activeGameObject)
                selected=Selection.activeGameObject.GetComponentInChildren<Renderer>(true);
            finish=(SurfaceFinish)EditorGUILayout.EnumPopup("Confirmed surface finish",finish);
            if (selected!=null)
            {
                var materials=selected.sharedMaterials;
                if(materials.Length!=0)
                {
                    slot=EditorGUILayout.Popup("Material slot",Mathf.Clamp(slot,0,materials.Length-1),
                        materials.Select((m,i)=>$"{i}: {(m?m.name:"Missing")}").ToArray());
                    var original=materials[slot];
                    EditorGUILayout.LabelField("Source shader",original && original.shader ? original.shader.name : "Missing");
                    if(original)
                    {
                        EditorGUILayout.LabelField("Recommendation",Eligible(selected,original,finish)
                            ? "Compatible with the chosen finish. Review the surface role and preview."
                            : "Preserve the source shading for this slot.");
                        var key=LoadRecords().entries.LastOrDefault(e=>e.renderer==Id(selected)&&e.slot==slot);
                        var previous=key==null?original:Resolve<Material>(key.previous);
                        var generated=key==null?null:Resolve<Material>(key.variant);
                        using(new EditorGUILayout.HorizontalScope())
                        {
                            Preview("Original",previous);
                            Preview("Applied variant",generated);
                        }
                    }

                    wholeSelection=EditorGUILayout.ToggleLeft("Apply to matching source slots under selected scene objects",wholeSelection);
                    using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || !Eligible(selected,original,finish)))
                        if(GUILayout.Button("Create and apply scoped variant")) Report(ApplySelected);
                }
            }

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Apply seven-surface pilot")) Report(ApplyPilot);
                if (GUILayout.Button("Restore recorded original slots")) Report(RestoreOriginals);
            }
            if(!string.IsNullOrEmpty(status))EditorGUILayout.HelpBox(status,MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        static void Preview(string label,Material material)
        {
            using(new EditorGUILayout.VerticalScope(GUILayout.Width(123f)))
            {
                EditorGUILayout.LabelField(label);
                Texture preview=material?AssetPreview.GetAssetPreview(material):null;
                GUILayout.Box(preview?new GUIContent(preview):new GUIContent(material?material.name:"Awaiting variant"),
                    GUILayout.Width(120f),GUILayout.Height(94f));
            }
        }

        void Report(Action action)
        {
            try { action(); status=SessionState.GetString(EditorRecordKey+"Report","Done"); }
            catch(Exception e) { status=e.Message; }
        }

        void ApplySelected()
        {
            var original=selected.sharedMaterials[slot];
            if(!Eligible(selected,original,finish))return;
            var candidates=new List<(Renderer renderer,int index)>();
            if(wholeSelection)
            {
                foreach(var renderer in Selection.gameObjects.SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)).Distinct())
                {
                    if(!Eligible(renderer,original,finish))continue;
                    var slots=renderer.sharedMaterials;
                    for(int i=0;i<slots.Length;i++)if(slots[i]==original)candidates.Add((renderer,i));
                }
            }
            else candidates.Add((selected,slot));
            if(candidates.Count==0)throw new InvalidOperationException("Select scene objects with the confirmed source material.");
            var changes=candidates.Select(c=>(c.renderer,c.index,original,
                CreateVariant(c.renderer,finish,original,DominantFace(c.renderer)))).ToArray();
            RegisterAssignments(changes);
        }

        static void RunPilot(bool capture)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path!="Assets/Main_Scene.unity")
                throw new InvalidOperationException("Open Main_Scene in Edit Mode.");
            var targets=Pilot.Select(t=>(target:t,renderer:FindRenderer(t.path))).ToArray();
            var assignments=new List<(Renderer renderer,int slot,Material original,Material variant)>();
            foreach(var pair in targets)
            {
                if(!pair.renderer || pair.renderer.sharedMaterials.Length!=1)
                    throw new InvalidOperationException("Review the pilot renderer: "+pair.target.path);
                var old=pair.renderer.sharedMaterial;
                if(!Eligible(pair.renderer,old,pair.target.finish) || old.name!=pair.target.original)
                    throw new InvalidOperationException("Expected '"+pair.target.original+"' on "+pair.target.path+
                        ". Restore the prior pilot before regenerating.");
                Vector3 face=DominantFace(pair.renderer);
                assignments.Add((pair.renderer,0,old,CreateVariant(pair.renderer,pair.target.finish,old,face,true)));
            }

            if(capture)CaptureStage(targets,"Before");
            RegisterAssignments(assignments);
            if(capture)
            {
                CaptureStage(targets,"After");
                var textures=assignments.SelectMany(a=>a.variant.GetTexturePropertyNames()
                    .Select(k=>a.variant.GetTexture(k))).Where(t=>t && AssetDatabase.GetAssetPath(t).StartsWith(CinematicSurfaceMaps.Root+"/Maps/")).Distinct().ToArray();
                File.WriteAllLines("Temp/FAH-Material-Pilot-Memory.txt",textures.Select(t=>
                    $"{t.name}\t{t.width}x{t.height}\t{t.graphicsFormat}\t{t.mipmapCount}\t{Profiler.GetRuntimeMemorySizeLong(t)}")
                    .Concat(new[] {$"total_bytes\t{textures.Sum(t=>Profiler.GetRuntimeMemorySizeLong(t))}"}));
                File.WriteAllLines("Temp/FAH-Material-Pilot-Assignments.txt",assignments.Select(a=>
                    $"{a.renderer.name}\t{a.original.name}\t{a.variant.name}\t{a.variant.GetTextureScale("_BaseMap")}"));
            }
        }

        static bool Eligible(Renderer renderer,Material material,SurfaceFinish chosen)
        {
            if(!renderer || EditorUtility.IsPersistent(renderer) || !material || !material.shader || material.shader.name!=Lit ||
                material.GetFloat("_Surface")>.5f || material.IsKeywordEnabled("_ALPHATEST_ON") ||
                !EditorUtility.IsPersistent(material) || AssetDatabase.GetAssetPath(material).StartsWith(CinematicSurfaceMaps.Root+"/Variants/",StringComparison.Ordinal))return false;
            if(renderer is SkinnedMeshRenderer)return chosen==SurfaceFinish.WovenTextile && material.GetTexture("_BaseMap");
            return chosen!=SurfaceFinish.WovenTextile;
        }

        static Renderer FindRenderer(string path)
        {
            var parts=path.Split('/');
            var root=SceneManager.GetActiveScene().GetRootGameObjects().SingleOrDefault(o=>o.name==parts[0]);
            return root?root.transform.Find(string.Join("/",parts.Skip(1)))?.GetComponent<Renderer>():null;
        }

        static Material CreateVariant(Renderer renderer,SurfaceFinish chosen,Material original,Vector3 face,bool reusePilotAsset=false)
        {
            string folder=CinematicSurfaceMaps.Root+"/Variants";
            var scale = CinematicSurfaceMaps.UsesSourceMaps(chosen) ? Vector2.one : MeshTiling(renderer,face,CinematicSurfaceMaps.RepeatMetres(chosen));
            var variant=CinematicSurfaceMaps.Make(chosen,original,scale);
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(CinematicSurfaceMaps.Root,"Variants");
            var path=folder+"/"+chosen+".mat";
            if(reusePilotAsset)
            {
                var owned=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(owned)
                {
                    variant.name=Path.GetFileNameWithoutExtension(path);
                    EditorUtility.CopySerialized(variant,owned);
                    DestroyImmediate(variant);
                    variant=owned;
                }
                else AssetDatabase.CreateAsset(variant,AssetDatabase.GenerateUniqueAssetPath(path));
            }
            else AssetDatabase.CreateAsset(variant,AssetDatabase.GenerateUniqueAssetPath(path));
            path=AssetDatabase.GetAssetPath(variant);
            variant.name=Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(variant);
            AssetDatabase.SaveAssetIfDirty(variant);
            return variant;
        }

        static Vector3 DominantFace(Renderer renderer)
        {
            var size=renderer.bounds.size;
            return size.y<=size.x&&size.y<=size.z?Vector3.up:size.x<=size.z?Vector3.right:Vector3.forward;
        }

        static Vector2 MeshTiling(Renderer renderer,Vector3 face,Vector2 tile)
        {
            var filter=renderer.GetComponent<MeshFilter>();
            var mesh=filter?filter.sharedMesh:null;
            if(!mesh || !mesh.isReadable)throw new InvalidOperationException("Review UVs on "+renderer.name+" before applying a metered finish.");
            var points=mesh.vertices;
            var uv=mesh.uv;
            if(points.Length!=uv.Length)throw new InvalidOperationException("UV0 is missing on "+renderer.name+".");
            var indices=mesh.triangles;
            Vector2 result=Vector2.zero;
            float best=0f;
            for(int i=0;i+2<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                var p=renderer.transform.TransformVector(points[b]-points[a]);
                var q=renderer.transform.TransformVector(points[c]-points[a]);
                var n=Vector3.Cross(p,q);
                float weight=n.magnitude*Mathf.Abs(Vector3.Dot(n.normalized,face));
                if(weight<=best || Mathf.Abs(Vector3.Dot(n.normalized,face))<.85f)continue;
                var u=uv[b]-uv[a];var v=uv[c]-uv[a];
                float determinant=u.x*v.y-u.y*v.x;
                if(Mathf.Abs(determinant)<.0001f)continue;
                float metresU=((p*v.y-q*u.y)/determinant).magnitude;
                float metresV=((q*u.x-p*v.x)/determinant).magnitude;
                result=new Vector2(metresU/tile.x,metresV/tile.y);
                best=weight;
            }
            if(best<=0 || result.x>128f || result.y>128f)
                throw new InvalidOperationException("No reliable metered face UV on "+renderer.name+".");
            return result;
        }

        static string Id(UnityEngine.Object o)=>GlobalObjectId.GetGlobalObjectIdSlow(o).ToString();
        static T Resolve<T>(string id) where T:UnityEngine.Object =>
            GlobalObjectId.TryParse(id,out var value)?GlobalObjectId.GlobalObjectIdentifierToObjectSlow(value) as T:null;

        static string RecordKey => EditorRecordKey+Application.dataPath;
        static RestoreSet LoadRecords()
        {
            var data=EditorPrefs.GetString(RecordKey,"");
            return string.IsNullOrEmpty(data)?new RestoreSet():JsonUtility.FromJson<RestoreSet>(data);
        }

        static void RegisterAssignments(IEnumerable<(Renderer renderer,int slot,Material original,Material variant)> assignments)
        {
            var records=LoadRecords();
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply scoped material variants");
            var report=new List<string>();
            foreach(var change in assignments)
            {
                string id=Id(change.renderer);
                records.entries.RemoveAll(e=>e.renderer==id && e.slot==change.slot);
                records.entries.Add(new Restore{renderer=id,slot=change.slot,previous=Id(change.original),variant=Id(change.variant)});
                SetSlot(change.renderer,change.slot,change.variant);
                report.Add($"{change.renderer.name} [{change.slot}]: {change.original.name} → {change.variant.name}");
            }
            Undo.CollapseUndoOperations(group);
            EditorPrefs.SetString(RecordKey,JsonUtility.ToJson(records));
            SessionState.SetString(EditorRecordKey+"Report",string.Join("\n",report));
        }

        static void SetSlot(Renderer renderer,int index,Material value)
        {
            Undo.RecordObject(renderer,"Change renderer material slot");
            var slots=renderer.sharedMaterials;
            slots[index]=value;
            renderer.sharedMaterials=slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
        }

        [MenuItem(MenuRoot + "Restore Recorded Material Slots")]
        public static void RestoreOriginals()
        {
            var records=LoadRecords();
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Restore original material slots");
            int restored=0;
            records.entries.RemoveAll(record=>
            {
                var renderer=Resolve<Renderer>(record.renderer);
                var previous=Resolve<Material>(record.previous);
                if(!renderer || !previous || renderer.sharedMaterials.Length<=record.slot)return false;
                if(Id(renderer.sharedMaterials[record.slot])!=record.variant)return false;
                SetSlot(renderer,record.slot,previous);
                restored++;
                return true;
            });
            Undo.CollapseUndoOperations(group);
            EditorPrefs.SetString(RecordKey,JsonUtility.ToJson(records));
            SessionState.SetString(EditorRecordKey+"Report",$"Restored {restored} recorded slots.");
        }

        static void CaptureStage((Target target,Renderer renderer)[] targets,string stage)
        {
            var cameraObject=new GameObject("Temporary material comparison camera"){hideFlags=HideFlags.HideAndDontSave};
            var lightObject=new GameObject("Temporary neutral comparison light"){hideFlags=HideFlags.HideAndDontSave};
            var camera=cameraObject.AddComponent<Camera>();
            var key=lightObject.AddComponent<Light>();
            var target=RenderTexture.GetTemporary(800,450,24,RenderTextureFormat.DefaultHDR);
            var frame=new Texture2D(800,450,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            try
            {
                camera.enabled=false;
                camera.allowHDR=true;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
                camera.nearClipPlane=.045f;
                camera.farClipPlane=165f;
                camera.fieldOfView=56f;
                camera.targetTexture=target;
                key.type=LightType.Spot;
                key.color=new Color(.92f,.96f,1f);
                key.spotAngle=96f;
                key.innerSpotAngle=75f;
                key.shadows=LightShadows.None;
                foreach(var pair in targets)
                {
                    Vector3 focus=pair.renderer.bounds.center+pair.target.focus;
                    Vector3 offset=pair.target.view;
                    if(pair.target.finish==SurfaceFinish.WovenTextile)
                        offset=pair.renderer.transform.root.forward*.73f+pair.renderer.transform.root.right*.3f+Vector3.up*.16f;
                    camera.transform.position=focus+offset;
                    camera.transform.LookAt(focus);
                    bool door=pair.target.finish==SurfaceFinish.BrushedDoor;
                    bool exterior=pair.target.finish==SurfaceFinish.TitaniumArmor;
                    key.transform.position=camera.transform.position+camera.transform.right*(door?1.65f:.92f)+Vector3.up*.46f;
                    key.transform.LookAt(focus);
                    key.range=Mathf.Max(7f,offset.magnitude*2.7f);
                    key.intensity=Mathf.Clamp(offset.sqrMagnitude*(door ? .30f : exterior ? .85f : 2.35f),2.5f,95f);
                    camera.Render();
                    RenderTexture.active=target;
                    frame.ReadPixels(new Rect(0,0,800,450),0,0);
                    frame.Apply();
                    File.WriteAllBytes("Temp/FAH-Material-"+stage+"-"+pair.target.label.Substring(0,2)+".jpg",frame.EncodeToJPG(92));
                    if(pair.target.finish==SurfaceFinish.CompositeRoad)
                        CaptureTiming(camera,target,frame,stage);
                }
            }
            finally
            {
                camera.targetTexture=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                DestroyImmediate(frame);
                DestroyImmediate(cameraObject);
                DestroyImmediate(lightObject);
            }
        }

        static void CaptureTiming(Camera camera,RenderTexture target,Texture2D frame,string stage)
        {
            var times=new double[24];
            for(int i=-5;i<times.Length;i++)
            {
                var watch=System.Diagnostics.Stopwatch.StartNew();
                camera.Render();
                RenderTexture.active=target;
                frame.ReadPixels(new Rect(0,0,800,450),0,0);
                if(i>=0)times[i]=watch.Elapsed.TotalMilliseconds;
            }
            Array.Sort(times);
            File.WriteAllText("Temp/FAH-Material-Timing-"+stage+".txt",
                $"800x450, 24 frames, render and synchronous readback. Mean {times.Average():F2} ms, median {times[times.Length/2]:F2} ms, p95 {times[22]:F2} ms.");
        }
    }
}
