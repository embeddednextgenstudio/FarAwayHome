using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class WorldAdditionInstaller
    {
        const string Root="Assets/ThirdParty/WorldAdditions";
        [Serializable]class Pack{public string name;public Surface[] materials;}
        [Serializable]class Surface{public string name,@base,normal,alpha,emission;public float metallic,opacity=1,emissionStrength;public float[] emissionColor;public bool alphaFromBase;}
        static string Safe(string value)=>string.Concat(value.Select(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-'?c:'_'));
        static float Size(string slug)=>slug switch{
            "2018-polaris-slingshot-grand-touring-le"=>4.2f,"free-cyberpunk-hovercar"=>4.8f,"phoenix-bird"=>2f,
            "disco-ball"=>.9f,"animated-dance-floor-neon-lights"=>7f,"disco-flux"=>6f,"monitoring-station"=>2.3f,
            "lets-go-to-the-beach-beach-themed-diorama"=>14f,"neon-bedroom"=>8f,"cyberpunk-apartment"=>10f,
            "peak-cliff-mountain-rock"=>18f,"sand-at-sunset-beach"=>12f,"planet-mars-nasa-mars-landing-2021"=>20f,
            "scifi-ish-bed"=>2.3f,"cyberpunk-noodle-kiosk-environment-prop"=>3f,"scifi-display-earth"=>1.7f,
            "simple-sci-fi-wall-panel"=>.35f,"modern-night-building-game-ready"=>18f,_=>1.8f};
        static void Locker(GameObject root,GameObject model)
        {
            string path=Root+"/LockerFrame.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.color=new Color(.10f,.14f,.18f);material.SetFloat("_Metallic",.65f);material.SetFloat("_Smoothness",.35f);AssetDatabase.CreateAsset(material,path);}
            GameObject Box(string name,Vector3 position,Vector3 size,Transform parent=null)
            {var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent?parent:root.transform,false);obj.transform.localPosition=position;obj.transform.localScale=size;obj.GetComponent<Renderer>().sharedMaterial=material;return obj;}
            Box("Locker base",new Vector3(0,.06f,0),new Vector3(1.1f,.12f,.7f));Box("Locker top",new Vector3(0,1.02f,0),new Vector3(1.1f,.08f,.7f));
            Box("Locker left",new Vector3(-.52f,.54f,0),new Vector3(.07f,1,.7f));Box("Locker right",new Vector3(.52f,.54f,0),new Vector3(.07f,1,.7f));Box("Locker back",new Vector3(0,.54f,-.32f),new Vector3(1.1f,1,.06f));
            var pivot=new GameObject("Opening locker door").transform;pivot.SetParent(root.transform,false);pivot.localPosition=new Vector3(-.5f,.54f,.34f);
            Box("Locker door",new Vector3(.5f,0,0),new Vector3(1,.91f,.055f),pivot);
            var mount=new GameObject("Access panel mount").transform;mount.SetParent(pivot,false);mount.localPosition=new Vector3(.72f,.07f,.05f);model.transform.SetParent(mount,false);
            var use=new GameObject("Panel interaction").transform;use.SetParent(root.transform,false);use.localPosition=new Vector3(0,.75f,.5f);
            var supplies=Box("Medical and credit supplies",new Vector3(0,.22f,0),new Vector3(.32f,.18f,.24f));
            var panel=root.AddComponent<WorldHackPanel>();panel.UsePoint=use;panel.DoorPivot=pivot;panel.LootVisual=supplies;
            var obstacle=root.AddComponent<UnityEngine.AI.NavMeshObstacle>();obstacle.shape=UnityEngine.AI.NavMeshObstacleShape.Box;obstacle.center=new Vector3(0,.55f,0);obstacle.size=new Vector3(1.1f,1.1f,.7f);obstacle.carving=true;
        }
        public static string Build(string slug)
        {
            string folder=Root+"/"+slug,path=folder+"/Environment.fbx";
            bool collada=!File.Exists(path)&&File.Exists(folder+"/Environment.dae");if(collada)path=folder+"/Environment.dae";
            if(!File.Exists(path))return slug+": conversion pending";
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);importer.importCameras=false;importer.importLights=false;importer.importAnimation=true;importer.isReadable=false;
            importer.optimizeGameObjects=false;importer.SaveAndReimport();var clips=importer.defaultClipAnimations;
            foreach(var c in clips){c.loopTime=true;c.lockRootPositionXZ=true;c.lockRootRotation=true;}
            importer.clipAnimations=clips;importer.SaveAndReimport();
            if(!collada)CommunityEnvironmentInstaller.BuildCharacterPack(folder,"Environment");
            else
            {
                var native=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!native)throw new Exception("Native Collada import is unavailable.");
                Directory.CreateDirectory(folder+"/Materials");var materialPath=folder+"/Materials/Robot.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,materialPath);}
                mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/Textures/lambert1_albedo.jpeg"));mat.SetFloat("_Metallic",.65f);mat.SetFloat("_Smoothness",.4f);
                var emission=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/Textures/lambert1_emissive.jpeg");if(emission){mat.EnableKeyword("_EMISSION");mat.SetTexture("_EmissionMap",emission);mat.SetColor("_EmissionColor",Color.white*2);}
                var robot=UnityEngine.Object.Instantiate(native);try{foreach(var renderer in robot.GetComponentsInChildren<Renderer>())renderer.sharedMaterials=Enumerable.Repeat(mat,renderer.sharedMaterials.Length).ToArray();PrefabUtility.SaveAsPrefabAsset(robot,folder+"/Environment.prefab");}finally{UnityEngine.Object.DestroyImmediate(robot);}
            }
            var pack=JsonUtility.FromJson<Pack>(File.ReadAllText(folder+"/Environment.json"));
            foreach(var surface in pack.materials)
            {
                var mat=AssetDatabase.LoadAssetAtPath<Material>(folder+"/Materials/"+Safe(surface.name)+".mat");if(!mat)continue;
                mat.SetFloat("_Metallic",Mathf.Clamp01(surface.metallic));
                // This source uses a baked night facade, not a whole-wall emissive surface.
                if(slug=="modern-night-building-game-ready")
                {
                    mat.DisableKeyword("_EMISSION");mat.SetTexture("_EmissionMap",null);mat.SetColor("_EmissionColor",Color.black);
                    mat.SetFloat("_Smoothness",.25f);
                    if(surface.name=="Condenser Unit")mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/Textures/condenser_unit_atlas.png"));
                    EditorUtility.SetDirty(mat);continue;
                }
                var emission=!string.IsNullOrEmpty(surface.emission)?AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/"+surface.emission):null;
                var color=surface.emissionColor!=null&&surface.emissionColor.Length>=3?new Color(surface.emissionColor[0],surface.emissionColor[1],surface.emissionColor[2]):Color.black;
                if(emission||color.maxColorComponent>.01f&&surface.emissionStrength>0)
                {mat.EnableKeyword("_EMISSION");mat.SetTexture("_EmissionMap",emission);mat.SetColor("_EmissionColor",(emission?Color.white:color)*Mathf.Clamp(surface.emissionStrength,.5f,3f));}
                if(surface.alphaFromBase){mat.SetFloat("_AlphaClip",1);mat.SetFloat("_Cutoff",.4f);mat.EnableKeyword("_ALPHATEST_ON");mat.renderQueue=(int)RenderQueue.AlphaTest;}
                if(surface.opacity<.95f)
                {var tint=mat.GetColor("_BaseColor");tint.a=Mathf.Clamp01(surface.opacity);mat.SetColor("_BaseColor",tint);mat.SetFloat("_Surface",1);mat.SetFloat("_ZWrite",0);mat.SetFloat("_SrcBlend",5);mat.SetFloat("_DstBlend",10);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.DisableKeyword("_ALPHATEST_ON");mat.renderQueue=(int)RenderQueue.Transparent;}
                EditorUtility.SetDirty(mat);
            }
            var root=new GameObject(slug);var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Environment.prefab"),root.transform);
            try
            {
                var renderers=model.GetComponentsInChildren<Renderer>();if(renderers.Length==0)throw new Exception("No renderable geometry");
                Bounds bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                bool character=slug.Contains("soldier")||slug.Contains("robot");float dimension=character?bounds.size.y:Mathf.Max(bounds.size.x,bounds.size.z);
                float scale=Size(slug)/Mathf.Max(.001f,dimension);model.transform.localScale*=scale;model.transform.position-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale;
                foreach(var light in root.GetComponentsInChildren<Light>(true))UnityEngine.Object.DestroyImmediate(light);
                foreach(var camera in root.GetComponentsInChildren<Camera>(true))UnityEngine.Object.DestroyImmediate(camera);
                foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))UnityEngine.Object.DestroyImmediate(listener);
                bool furniture=slug=="neon-bedroom"||slug=="cyberpunk-apartment";
                bool solid=!character&&slug!="phoenix-bird"&&slug!="disco-ball"&&slug!="disco-flux";
                bool vehicle=slug=="2018-polaris-slingshot-grand-touring-le"||slug=="free-cyberpunk-hovercar";
                if(vehicle){var shape=root.AddComponent<BoxCollider>();var world=model.GetComponentsInChildren<Renderer>()[0].bounds;foreach(var renderer in model.GetComponentsInChildren<Renderer>())world.Encapsulate(renderer.bounds);shape.center=root.transform.InverseTransformPoint(world.center);shape.size=world.size;}
                if(vehicle){var shape=root.GetComponent<BoxCollider>();var obstacle=root.AddComponent<UnityEngine.AI.NavMeshObstacle>();obstacle.shape=UnityEngine.AI.NavMeshObstacleShape.Box;obstacle.center=shape.center;obstacle.size=shape.size;obstacle.carving=true;obstacle.carveOnlyStationary=true;}
                if(solid&&!vehicle)foreach(var filter in root.GetComponentsInChildren<MeshFilter>())
                {if(!filter.sharedMesh||filter.sharedMesh.vertexCount>150000)continue;var collider=filter.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=filter.sharedMesh;}
                var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview"));
                if(clip||slug=="phoenix-bird"||slug=="disco-ball")
                {var animation=root.AddComponent<WorldAdditionAnimation>();animation.Clip=clip;if(slug=="phoenix-bird")animation.OrbitRadius=12;if(slug=="disco-ball"&&!clip)animation.SpinDegrees=20;}
                if(slug=="simple-sci-fi-wall-panel")Locker(root,model);
                string resource=Root+"/Resources/WorldAdditions";Directory.CreateDirectory(resource);
                PrefabUtility.SaveAsPrefabAsset(root,resource+"/"+slug+".prefab");
                if(furniture)
                {
                    int kept=0;foreach(var filter in root.GetComponentsInChildren<MeshFilter>())
                    {var renderer=filter.GetComponent<Renderer>();if(!renderer)continue;var size=renderer.bounds.size;
                     if(size.x>4.2f||size.z>4.2f||size.y>3f){foreach(var collider in filter.GetComponents<Collider>())UnityEngine.Object.DestroyImmediate(collider);UnityEngine.Object.DestroyImmediate(renderer);UnityEngine.Object.DestroyImmediate(filter);}else kept++;}
                    if(kept>0)PrefabUtility.SaveAsPrefabAsset(root,resource+"/"+slug+"-furnishings.prefab");
                }
                var catalog=AssetDatabase.LoadAssetAtPath<WorldAdditionCatalog>(resource+"/Catalog.asset");if(!catalog){catalog=ScriptableObject.CreateInstance<WorldAdditionCatalog>();AssetDatabase.CreateAsset(catalog,resource+"/Catalog.asset");}
                var entries=new List<WorldAdditionCatalog.Item>(catalog.Items??Array.Empty<WorldAdditionCatalog.Item>());entries.RemoveAll(e=>e.Slug==slug);
                entries.Add(new WorldAdditionCatalog.Item{Slug=slug,Resource="WorldAdditions/"+slug,FurnishingsResource=AssetDatabase.LoadAssetAtPath<GameObject>(resource+"/"+slug+"-furnishings.prefab")?"WorldAdditions/"+slug+"-furnishings":null});catalog.Items=entries.ToArray();EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
                if(slug=="scifi-ish-bed")HomeFurnitureFinish.FinishBed();
                if(slug=="scifi-display-earth")HomeFurnitureFinish.FinishDisplay();
                return slug+": prepared "+renderers.Length+" renderers; footprint "+Size(slug)+"m; no imported cameras/lights.";
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
