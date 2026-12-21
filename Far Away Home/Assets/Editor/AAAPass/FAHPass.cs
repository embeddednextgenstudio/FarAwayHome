using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;

namespace FarAwayHome.EditorTools
{
    public static class FAHPass
    {
        const string Menu="Tools/FAH AAA/";
        const string Config="Assets/FPS/Resources/FAHQuality.asset";
        public const string Slice="Assets/FAHStreetSlice.unity";

        [MenuItem(Menu+"Apply All")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            Configure();
            Pipelines();
            Build();
            Validate();
        }
        [MenuItem(Menu+"Rendering/Create or inspect quality and cast")]
        public static void Configure()
        {
            var cfg=AssetDatabase.LoadAssetAtPath<FAHQuality>(Config);
            if(!cfg)
            {
                cfg=ScriptableObject.CreateInstance<FAHQuality>();
                cfg.tree=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mini Nature Pack/Models/Tree 9.prefab");

                cfg.lit=Shader.Find("Universal Render Pipeline/Lit");
                AssetDatabase.CreateAsset(cfg,Config);
                AssetDatabase.SaveAssetIfDirty(cfg);
            }
            if(!cfg.paving)
            {
                cfg.paving=AssetDatabase.LoadAssetAtPath<Material>("Assets/Glass Meridian/Surface Materials/Paving.mat");
                if(!cfg.asphalt || cfg.asphalt.name=="Carbon Asphalt")
                    cfg.asphalt=AssetDatabase.LoadAssetAtPath<Material>("Assets/Glass Meridian/Surface Materials/Asphalt.mat");
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssetIfDirty(cfg);
            }
            EditorGUIUtility.PingObject(cfg);
        }

        [MenuItem(Menu+"Rendering/Build tier pipelines")]
        public static void Pipelines()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var cfg=AssetDatabase.LoadAssetAtPath<FAHQuality>(Config);
            if(!cfg) { Configure(); cfg=AssetDatabase.LoadAssetAtPath<FAHQuality>(Config); }
            var basis=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Rendering/Default_PipelineAsset.asset");
            if(!basis||!cfg)return;
            UniversalRenderPipelineAsset Make(string key,bool high)
            {
                var path="Assets/Rendering/FAH "+key;
                var pipe=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path+".asset");
                if(pipe)return pipe;
                var target=path+" Renderer.asset";
                if(!File.Exists(target) && !AssetDatabase.CopyAsset("Assets/Rendering/Default_PipelineAsset_ForwardRenderer.asset",target))return null;
                var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(target);
                if(!renderer)return null;
                renderer.renderingMode=high?RenderingMode.ForwardPlus:RenderingMode.Forward;
                foreach(var f in renderer.rendererFeatures)
                    if(f && f.GetType().Name=="ScreenSpaceAmbientOcclusion")
                    {
                        f.SetActive(high); EditorUtility.SetDirty(f);
                    }
                EditorUtility.SetDirty(renderer);
                AssetDatabase.SaveAssetIfDirty(renderer);
                pipe=Object.Instantiate(basis);
                var fields=new SerializedObject(pipe);
                var list=fields.FindProperty("m_RendererDataList");
                if(list==null || list.arraySize==0) { Object.DestroyImmediate(pipe); return null; }
                list.GetArrayElementAtIndex(0).objectReferenceValue=renderer;
                fields.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(pipe,path+".asset");
                return pipe;
            }
            cfg.economyPipeline=Make("Economy",false);
            cfg.clusteredPipeline=Make("Clustered",true);
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssetIfDirty(cfg);
        }

        [MenuItem(Menu+"Slice/Create comparison scene")]
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(Slice))return;
            var prior=SceneManager.GetActiveScene();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var controller=new GameObject("Meridian • street comparison").AddComponent<FAHStreetSlice>();
                var eye=new GameObject("Street camera").AddComponent<Camera>();
                eye.tag="MainCamera";eye.transform.SetPositionAndRotation(new Vector3(0,1.58f,-7),Quaternion.Euler(4,0,0));
                eye.fieldOfView=55;eye.clearFlags=CameraClearFlags.SolidColor;
                eye.backgroundColor=new Color(.32f,.14f,.11f);eye.allowHDR=true;
                var sun=new GameObject("Sunset").AddComponent<Light>();
                sun.type=LightType.Directional;sun.shadows=LightShadows.Soft;sun.color=new Color(1,.73f,.56f);
                sun.intensity=1.5f;sun.transform.rotation=Quaternion.Euler(49,12,0);
                controller.view=eye;controller.sun=sun;
                RenderSettings.ambientMode=AmbientMode.Flat;
                RenderSettings.ambientLight=new Color(.42f,.47f,.58f);
                RenderSettings.fog=true;RenderSettings.fogColor=eye.backgroundColor;
                RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.023f;
                var probe=new GameObject("Transit reflection").AddComponent<ReflectionProbe>();
                probe.transform.position=Vector3.up*2;probe.size=new Vector3(14,9,38);probe.resolution=128;
                probe.mode=ReflectionProbeMode.Realtime;probe.refreshMode=ReflectionProbeRefreshMode.OnAwake;
                if(!EditorSceneManager.SaveScene(scene,Slice))throw new System.IO.IOException("Could not save comparison");
            }
            finally
            {
                SceneManager.SetActiveScene(prior);
                EditorSceneManager.CloseScene(scene,true);
            }
        }

        [MenuItem(Menu+"Slice/Play comparison")]
        public static void Play()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!File.Exists(Slice))Build();
            SessionState.SetString("FAH.AAA.SlicePrior",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool("FAH.AAA.Slice",true);
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Slice);
            EditorApplication.isPlaying=true;
        }
        [MenuItem(Menu+"Missions/Replay Mission 03 with profiling")]
        public static void Replay()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool("FAH.AAA.Profile",false))return;
            SessionState.SetInt("FAH.AAA.ProfileIndex",-1);
            SessionState.SetBool("FAH.AAA.Profile",true);
            FAHMission3PlayModeQA.RunMenuReplay();
        }

        [InitializeOnLoadMethod]
        static void WatchReplay()
        {
            EditorApplication.playModeStateChanged+=state=>{
                if(state==PlayModeStateChange.EnteredEditMode && SessionState.GetBool("FAH.AAA.Slice",false))
                {
                    var prior=SessionState.GetString("FAH.AAA.SlicePrior","");
                    EditorSceneManager.playModeStartScene=prior==""?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
                    SessionState.SetBool("FAH.AAA.Slice",false);
                }
                if(state==PlayModeStateChange.EnteredEditMode && SessionState.GetInt("FAH.AAA.ProfileIndex",0)==-1)
                    SessionState.SetBool("FAH.AAA.Profile",false);
            };
        }

        [MenuItem(Menu+"HUD/Check safe zones")]
        public static void Layout()
        {
            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(2560,1440),new Vector2Int(3440,1440)})
            {
                var obj=ReadableGameText.Objective(size.x,size.y);
                for(int i=-1;i<=5;i++)
                for(int j=-1;j<=5;j++)
                {
                    var r=ReadableGameText.Marker(size.x*i/4f,size.y*j/4f,180,40,size.x,size.y);
                    if(obj.Overlaps(r)||r.xMin<0||r.xMax>size.x||r.yMax>size.y*.68f||r.yMin<0)
                        throw new System.InvalidOperationException("HUD overlap "+size);
                }
            }
        }
        [MenuItem(Menu+"Rendering/Scatter wear on selected surfaces")]
        static void Scatter()
        {
            var shader=Resources.Load<Shader>("FAHSurfaceWear");
            if(!shader)return;
            int k=0;
            foreach(var r in Selection.GetFiltered<MeshRenderer>(SelectionMode.Editable|SelectionMode.ExcludePrefab))
            {
                var bounds=r.bounds;
                if(!r.gameObject.scene.IsValid() || Mathf.Min(bounds.size.x,bounds.size.z)<1.5f)continue;
                var collider=r.GetComponent<Collider>();
                if(!collider || collider.isTrigger)continue;
                for(int j=0;j<3;j++)
                {
                    var ray=new Ray(bounds.center+new Vector3((j-1)*bounds.size.x*.25f,bounds.extents.y+1,(1-j)*bounds.size.z*.23f),Vector3.down);
                    if(!collider.Raycast(ray,out var hit,bounds.size.y+2) || hit.normal.y<.85f)continue;
                    string path="Assets/Rendering/FAH wear "+(k%4)+".mat";
                    var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                    if(!mat)
                    {
                        mat=new Material(shader);mat.SetFloat("_Kind",k%4);AssetDatabase.CreateAsset(mat,path);
                    }
                    var mark=GameObject.CreatePrimitive(PrimitiveType.Quad);
                    SceneManager.MoveGameObjectToScene(mark,r.gameObject.scene);
                    mark.name="Surface wear "+k++;
                    mark.GetComponent<Collider>().enabled=false;
                    mark.GetComponent<MeshRenderer>().sharedMaterial=mat;
                    mark.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
                    mark.transform.SetPositionAndRotation(hit.point+hit.normal*.007f,Quaternion.FromToRotation(Vector3.back,hit.normal));
                    Undo.RegisterCreatedObjectUndo(mark,"Scatter surface wear");
                }
            }
        }
        [MenuItem(Menu+"Saves/Verify isolated snapshot round trip")]
        public static void Saves()
        {
            FreeRoamSession.CheckSaveCompatibility();
            Debug.Log("FAH AAA scratch snapshots and backup checks passed");
        }
        [MenuItem(Menu+"Story/Check cast and speaker labels")]
        public static void Cast()
        {
            var cfg=FAHQuality.Current;
            if(string.IsNullOrWhiteSpace(cfg.player) || string.IsNullOrWhiteSpace(cfg.companion) ||
               FAHQuality.Display("MAXIMUS")==FAHQuality.Display("MAXIME") ||
               FAHQuality.Civilian("Imani 3")!="Imani" || FAHQuality.Civilian("")!="Resident")
                throw new System.InvalidOperationException("Cast labels or instance suffixes are inconsistent");
        }
        [MenuItem(Menu+"Validate")]
        public static void Validate()
        {
            Layout();
            Cast();
            Saves();
            var issues=new List<string>();
            var cfg=AssetDatabase.LoadAssetAtPath<FAHQuality>(Config);
            if(!cfg || !cfg.lit || !cfg.tree || !cfg.asphalt)issues.Add("Missing tier references");
            if(cfg && (string.IsNullOrWhiteSpace(cfg.player)||string.IsNullOrWhiteSpace(cfg.companion)||
                string.Equals(cfg.player.Trim(),cfg.companion.Trim(),System.StringComparison.OrdinalIgnoreCase)))issues.Add("Invalid cast labels");
            foreach(string path in new[]{"LunarRegolith","LunarVapor","ShadowsEarthOrbital","LunarApproach","FAHDepthSign","FAHSurfaceWear","FAHBrushed"})
            {
                var shader=Resources.Load<Shader>(path);
                if(!shader || ShaderUtil.ShaderHasError(shader))issues.Add("Missing shader or compile failure "+path);
            }
            var materials=new HashSet<Material>();
            var missing=new HashSet<string>();
            var scratch=new List<Material>();
            foreach(var renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                renderer.GetSharedMaterials(scratch);
                if(renderer is ParticleSystemRenderer particle && scratch.Count>1 &&
                    !particle.GetComponent<ParticleSystem>().trails.enabled) scratch.RemoveAt(1);
                foreach(var m in scratch)
                {
                    if(!m) { missing.Add(renderer.name); continue; }
                    if(materials.Add(m) && (!m.shader || m.shader.name=="Hidden/InternalErrorShader" || !m.shader.isSupported))
                        issues.Add("Unsupported or missing shader at "+renderer.name+" / "+m.name);
                }
            }
            foreach(string label in missing.OrderBy(x=>x)) issues.Add("Empty edit-mode material slot (check runtime binding): "+label);
            foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
                if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0)issues.Add("Missing script "+t.name);
            foreach(string path in Directory.EnumerateFiles("Assets/FPS/Scripts/Gameplay","*.cs"))
            {
                var seen=new HashSet<string>();
                foreach(Match m in Regex.Matches(File.ReadAllText(path),@"(?:DrawSubtitle|DrawCompactSubtitle|ShowModal)\(\s*""([^""]*)"""))
                    if(string.IsNullOrWhiteSpace(m.Groups[1].Value) || !seen.Add(m.Groups[1].Value))
                        issues.Add("Empty or repeated caption in "+Path.GetFileName(path));
            }
            var records=File.Exists("Logs/FAH-frames.txt")?File.ReadAllLines("Logs/FAH-frames.txt"):System.Array.Empty<string>();
            foreach(var zone in new[]{"Mars","Earth","Prison","Moon","Space","Slice"})
            {
                var row=records.LastOrDefault(x=>x.StartsWith(zone+" "));
                if(row==null){issues.Add("Unmeasured "+zone);continue;}
                var value=Regex.Match(row,@"p95=([\d.,]+)ms").Groups[1].Value.Replace(',','.');
                if(!double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double ms)||ms>16.67)
                    issues.Add("Frame budget "+row);
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/FAH-validation.txt",issues.Count==0?new[]{"Checks passed"}:issues.ToArray());
            Debug.Log($"FAH AAA: {issues.Count} findings. See Logs/FAH-validation.txt");
        }
    }
}
