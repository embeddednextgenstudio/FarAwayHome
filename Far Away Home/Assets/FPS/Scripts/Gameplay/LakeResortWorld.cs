using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;
namespace FarAwayHome.Gameplay {
public sealed partial class LakeResortWorld:MonoBehaviour {
 public GameObject[] Fish;public GameObject Dolphin,PlayerAvatar,FemalePatron;public AnimationClip[] FishSwim;public AnimationClip DolphinSwim;public Material WallMaterial,FloorMaterial;
 LakeWaves lake;readonly List<Object> owned=new();readonly List<NavMeshDataInstance> navigation=new();readonly List<NavMeshLinkInstance> links=new();Material sand,stone,metal,wood,fabric,cyan;Transform building;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Register(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
 static void Loaded(Scene scene,LoadSceneMode mode){if(scene.name!="Main_Scene"||FindAnyObjectByType<LakeResortWorld>())return;var prefab=Resources.Load<LakeResortWorld>("LakeHelixResort");if(prefab)Instantiate(prefab);}
 void Start(){lake=FindAnyObjectByType<LakeWaves>();if(!lake){Destroy(gameObject);return;}transform.SetParent(lake.transform,false);name="Lake Helix · Beach Resort & Sports Center";Build();StartCoroutine(DressResortTower());RegisterLocations();Point("Dolphin overlook",new Vector3(-130,.65f,-18)).gameObject.AddComponent<HelixDolphinStory>();var shore=transform.Find("Sloping sand beach");if(shore){HelixShoreAnimals.Install(transform,lake,shore.GetComponent<MeshCollider>()); AddBeachVisitors(shore.GetComponent<MeshCollider>()); AddBeachCampfire(shore.GetComponent<MeshCollider>());}}
 void RegisterLocations(){var phone=FindAnyObjectByType<FieldTerminal>();if(!phone)return;var entries=new List<FieldTerminal.Location>(phone.Locations??System.Array.Empty<FieldTerminal.Location>());entries.Add(new FieldTerminal.Location{Name="Helix Beach Resort",Point=Point("Beach arrival",new Vector3(-130,.65f,-18))});entries.Add(new FieldTerminal.Location{Name="Helix Sports Center",Point=Point("Sports arrival",new Vector3(-114,.7f,-47.5f))});if(skateparkArrival)entries.Add(new FieldTerminal.Location{Name="Helix Skatepark",Point=skateparkArrival});entries.Add(new FieldTerminal.Location{Name="Jet ski · Lake Helix dock",Point=Point("Jet ski arrival",new Vector3(-123,.65f,-4))});Transform nightclub=null;foreach(var candidate in FindObjectsByType<Transform>()){string n=candidate.name.ToLowerInvariant();if((n=="red shift"||n=="ion veil")&&!n.Contains("laser")&&!n.Contains("beacon")&&!n.Contains("crowd")){nightclub=candidate;break;}}if(nightclub)entries.Add(new FieldTerminal.Location{Name="Glass Meridian Nightclub",Point=nightclub});phone.Locations=entries.ToArray();}
 Material Mat(string n,Color c,float smooth=.3f,float metallic=0){var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=n};m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",smooth);m.SetFloat("_Metallic",metallic);owned.Add(m);return m;}
 GameObject Box(string n,Vector3 p,Vector3 size,Material m,Transform parent=null,bool solid=true){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(parent?parent:transform,false);g.transform.localPosition=p;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=m;if(!solid)Destroy(g.GetComponent<Collider>());return g;}
 Transform Point(string n,Vector3 p,Transform parent=null){var t=new GameObject(n).transform;t.SetParent(parent?parent:transform,false);t.localPosition=p;return t;}
 void Label(string text,Vector3 p,float size,Transform parent=null){var t=Point(text,p,parent);var tmp=t.gameObject.AddComponent<TextMeshPro>();tmp.text=text;tmp.fontSize=size;tmp.alignment=TextAlignmentOptions.Center;tmp.color=new Color(.62f,.95f,.95f);tmp.textWrappingMode=TextWrappingModes.NoWrap;tmp.rectTransform.sizeDelta=new Vector2(20,3);}
 void Build(){sand=Mat("Helix warm mineral sand",new Color(.73f,.57f,.37f),.12f);stone=Mat("Helix mineral composite",new Color(.22f,.25f,.26f));metal=Mat("Helix brushed alloy",new Color(.13f,.18f,.2f),.6f,.6f);wood=Mat("Helix boardwalk",new Color(.25f,.15f,.09f));fabric=Mat("Helix turquoise upholstery",new Color(.04f,.32f,.35f));cyan=Mat("Helix illuminated wayfinding",new Color(.2f,.8f,.8f));cyan.EnableKeyword("_EMISSION");cyan.SetColor("_EmissionColor",new Color(.15f,.6f,.7f));
 if(WallMaterial){stone=new Material(WallMaterial);owned.Add(stone);}if(FloorMaterial){metal=new Material(FloorMaterial);owned.Add(metal);}SandTexture();Beach();Promenade();Gym();BuildSkatepark();Wildlife();BakeNavigation();}

 // Exterior-only dressing, fitted to the nearest authored tower core at the resort.
 System.Collections.IEnumerator DressResortTower()
 {
     var dressed=new HashSet<Transform>();
     var active=new List<Transform>();
     var accents=new List<Material>();
     var lamps=new List<Light>();
     float nextScan=0;
     while(true){
         if(Time.unscaledTime>=nextScan){
             nextScan=Time.unscaledTime+8f;
             dressed.RemoveWhere(t=>!t);
             active.RemoveAll(t=>!t);
             lamps.RemoveAll(l=>!l);
             accents.RemoveAll(m=>!m);
             foreach(var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)){
                 if(!t || t.name!="Tower core"||!t.GetComponent<Renderer>()||!dressed.Add(t))continue;
                 var root=DressCityTower(t,accents);
                 if(root){
                     active.Add(root);
                     lamps.AddRange(root.GetComponentsInChildren<Light>());
                 }
                 yield return null;
             }
         }
         var player=FindAnyObjectByType<Unity.FPS.Gameplay.PlayerCharacterController>();
         var camera=Camera.main;
         if(player||camera){
             Vector3 eye=player?player.transform.position:camera.transform.position;
             foreach(var lamp in lamps)if(lamp)lamp.enabled=(lamp.transform.position-eye).sqrMagnitude<45f*45f;
         }
         for(int i=0;i<accents.Count;i++){
             if(!accents[i])continue;
             float phase=Mathf.Repeat(Time.unscaledTime+i*2.731f,7f+(i%5));
             float glow=phase<.12f||phase>.24f&&phase<.36f?.08f:1f;
             if(towerDamage.TryGetValue(accents[i],out float until)&&Time.time<until)glow=Time.time<until-8f?0f:Mathf.PingPong(Time.time*5f,1f);
             accents[i].SetColor("_EmissionColor",new Color(3f,.55f,.08f)*glow);
         }
         yield return new WaitForSecondsRealtime(.1f);
     }
 }
 Transform DressCityTower(Transform core,List<Material> accents)
 {
     var bounds=core.GetComponent<Renderer>().bounds;
     var root=Point("City tower industrial exterior",Vector3.zero);
     root.SetPositionAndRotation(bounds.center,Quaternion.identity);
     root.localScale=new Vector3(1f/transform.lossyScale.x,1f/transform.lossyScale.y,1f/transform.lossyScale.z);
     float x=bounds.extents.x,z=bounds.extents.z,h=bounds.extents.y;
     if(x<1||z<1||h<2){Destroy(root.gameObject);return null;}
     var pipe=Mat("Helix weathered titanium",new Color(.23f,.27f,.29f),.65f,.85f);
     var flange=Mat("Helix dark pipe joints",new Color(.075f,.09f,.1f),.42f,.7f);
     var brass=Mat("Helix oxidized copper",new Color(.38f,.19f,.09f),.55f,.7f);
     var neon=Mat("Helix cyan neon",new Color(.04f,.65f,.9f));
     neon.EnableKeyword("_EMISSION");neon.SetColor("_EmissionColor",new Color(.04f,1.8f,3.2f));
     var amber=Mat("Helix amber neon",new Color(1f,.35f,.08f));
     amber.EnableKeyword("_EMISSION");amber.SetColor("_EmissionColor",new Color(3f,.55f,.08f));
     accents.Add(amber);
     towerSites.Add(new TowerSite{Root=root,Bounds=bounds,Amber=amber,Cyan=neon});
     int variant=Mathf.Abs(Mathf.RoundToInt(bounds.center.x*3+bounds.center.z*7))%3;
     float scale=Mathf.Clamp(Mathf.Min(x,z)/6f,1f,2.4f);
     for(int side=-1;side<=1;side+=2){
         float face=side*(x+.85f*scale);
         for(int i=0;i<(variant==1?2:3);i++){
             float pz=(i-(variant==1?.5f:1f))*Mathf.Min(z*.6f,2.4f*scale),radius=(i==1?.48f:.31f)*scale;
             Vector3 a=new Vector3(face,-h+1.6f,pz),b=new Vector3(face,h-1.2f,pz);
             TowerPipe(root,a,b,radius,i==1?brass:pipe);
             int rings=Mathf.Clamp(Mathf.CeilToInt(h/2f),5,18);
             for(int j=0;j<rings;j++){
                 float y=Mathf.Lerp(a.y,b.y,j/(float)(rings-1));
                 TowerPipe(root,new Vector3(face,y-.16f,pz),new Vector3(face,y+.16f,pz),radius*1.35f,flange);
                 Box("Heavy pipe mounting bracket",new Vector3(side*(x+.4f*scale),y,pz),new Vector3(1.2f*scale,.28f,.8f*scale),flange,root,false);
             }
             Vector3 end=b+Vector3.right*side*1.25f*scale;
             TowerPipe(root,b,end,radius,pipe);
             TowerPipe(root,end,end+Vector3.up*1.1f,radius,pipe);
             TowerPipe(root,end+Vector3.up*.9f,end+Vector3.up*1.2f,radius*1.35f,flange);
             if(i==1)TowerSteam(root,end+Vector3.up*1.23f);
         }
         // Lower mechanical service banks: visible from the promenade, above pedestrian height.
         float serviceY=-h+Mathf.Min(4.5f,h*.65f);
         for(int j=0;j<2;j++){
             float pz=(j==0?-1:1)*z*.48f;
             Vector3 at=new Vector3(side*(x+.65f),serviceY,pz);
             Box("Ventilation unit alloy casing",at,new Vector3(1.3f,2.4f,2.5f*scale),pipe,root,false);
             Box("Recessed exhaust grille",at+Vector3.right*side*.68f,new Vector3(.1f,1.8f,2.1f*scale),flange,root,false);
             for(int k=0;k<8;k++)
                 Box("Vent louvre",at+new Vector3(side*.78f,-.78f+k*.22f,0),new Vector3(.22f,.085f,2.05f*scale),pipe,root,false);
             Vector3 outlet=at+new Vector3(side*1.1f,1.25f,0);
             TowerPipe(root,at+Vector3.up*.8f,outlet,.36f*scale,brass);
             TowerPipe(root,outlet,outlet+Vector3.up*.85f,.36f*scale,pipe);
             TowerSteam(root,outlet+Vector3.up*.9f);
             Box("Vent status light",at+new Vector3(side*.81f,1.05f,0),new Vector3(.12f,.15f,1.6f*scale),amber,root,false);
         }
         for(int j=0;j<(variant==2?3:4);j++){
             float y=Mathf.Lerp(-h+1.3f,h-1.3f,j/(variant==2?2f:3f));
             Box("Neon structural housing",new Vector3(0,y,side*(z+.22f)),new Vector3(x*1.8f,.55f,.5f),flange,root,false);
             Box("Wide cyan facade strip",new Vector3(0,y,side*(z+.51f)),new Vector3(x*1.76f,.19f,.13f),neon,root,false);
         }
         for(int edge=-1;edge<=1;edge+=2){
             Box("Vertical facade light housing",new Vector3(edge*(x-.42f),0,side*(z+.2f)),new Vector3(.48f,h*1.85f,.45f),flange,root,false);
             Box("Amber vertical service neon",new Vector3(edge*(x-.42f),0,side*(z+.47f)),new Vector3(.18f,h*1.82f,.12f),amber,root,false);
         }
         var light=Point("Service bank cyan illumination",new Vector3(side*(x+1.5f),serviceY,0),root).gameObject.AddComponent<Light>();
         light.type=LightType.Point;light.color=new Color(.12f,.72f,1f);light.range=9f;light.intensity=2.2f;light.shadows=LightShadows.None;
     }
     // Merge static geometry by material to avoid hundreds of draw calls per tower.
     var groups=new Dictionary<Material,List<CombineInstance>>();
     var originals=new List<GameObject>();
     foreach(var filter in root.GetComponentsInChildren<MeshFilter>()){
         var renderer=filter.GetComponent<MeshRenderer>();
         if(!renderer||!filter.sharedMesh||!renderer.sharedMaterial)continue;
         if(!groups.TryGetValue(renderer.sharedMaterial,out var batch)){
             batch=new List<CombineInstance>();groups.Add(renderer.sharedMaterial,batch);
         }
         batch.Add(new CombineInstance{mesh=filter.sharedMesh,transform=root.worldToLocalMatrix*filter.transform.localToWorldMatrix});
         originals.Add(filter.gameObject);
     }
     foreach(var group in groups){
         var mesh=new Mesh{name="Batched city tower details",indexFormat=IndexFormat.UInt32};
         mesh.CombineMeshes(group.Value.ToArray(),true,true);owned.Add(mesh);
         var batch=Point("Batched "+group.Key.name,Vector3.zero,root).gameObject;
         batch.AddComponent<MeshFilter>().sharedMesh=mesh;
         batch.AddComponent<MeshRenderer>().sharedMaterial=group.Key;
     }
     foreach(var original in originals){original.SetActive(false);Destroy(original);}
     return root;
 }
 sealed class TowerSite {
     public Transform Root; public Bounds Bounds; public Material Amber,Cyan; public float Until;
 }
 readonly List<TowerSite> towerSites=new();
 readonly Dictionary<Material,float> towerDamage=new();
 internal static void ReactToCombatImpact(Vector3 at){
     var resort=FindAnyObjectByType<LakeResortWorld>();
     if(resort)resort.DamageNearbyTowers(at);
 }
 void DamageNearbyTowers(Vector3 at){
     int affected=0;
     foreach(var site in towerSites){
         if(!site.Root||Time.time<site.Until)continue;
         Vector3 hit=site.Bounds.ClosestPoint(at);
         if((hit-at).sqrMagnitude>35f*35f)continue;
         site.Until=Time.time+24f;
         towerDamage[site.Amber]=site.Until;
         StartCoroutine(TowerDamageEffect(site,hit));
         if(++affected>=3)break;
     }
 }
 System.Collections.IEnumerator TowerDamageEffect(TowerSite site,Vector3 hit){
     var cyanGlow=new Color(.04f,1.8f,3.2f);
     site.Cyan.SetColor("_EmissionColor",Color.black);
     var root=Point("Temporary battle damage",Vector3.zero,site.Root);
     var vents=site.Root.GetComponentsInChildren<ParticleSystem>();
     Vector3 at=hit;float best=float.PositiveInfinity;
     foreach(var vent in vents){
         float distance=(vent.transform.position-hit).sqrMagnitude;
         if(distance<best){best=distance;at=vent.transform.position;}
     }
     root.position=at;
     TowerSteam(root,Vector3.zero);
     var steam=root.GetComponentInChildren<ParticleSystem>();
     if(steam){var emission=steam.emission;emission.rateOverTime=22f;var main=steam.main;main.startSpeed=new ParticleSystem.MinMaxCurve(2f,4f);}
     TowerDamageParticles(root,true);
     TowerDamageParticles(root,false);
     var light=Point("Electrical fault glow",Vector3.zero,root).gameObject.AddComponent<Light>();
     light.type=LightType.Point;light.color=new Color(1f,.32f,.06f);light.range=5f;light.shadows=LightShadows.None;
     while(root&&Time.time<site.Until){
         float remaining=site.Until-Time.time;
         light.intensity=Random.Range(.2f,2f);
         if(remaining<8f)site.Cyan.SetColor("_EmissionColor",cyanGlow*(Random.value>.4f?1f:.05f));
         yield return new WaitForSeconds(.16f);
     }
     if(site.Cyan)site.Cyan.SetColor("_EmissionColor",cyanGlow);
     if(root)Destroy(root.gameObject);
 }
 void TowerDamageParticles(Transform root,bool sparks){
     var t=Point(sparks?"Electrical sparks":"Facade fire",Vector3.zero,root);
     var ps=t.gameObject.AddComponent<ParticleSystem>();
     ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
     var main=ps.main;main.loop=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
     main.maxParticles=48;main.startLifetime=sparks?new ParticleSystem.MinMaxCurve(.15f,.55f):new ParticleSystem.MinMaxCurve(.4f,1.2f);
     main.startSpeed=sparks?new ParticleSystem.MinMaxCurve(3f,7f):new ParticleSystem.MinMaxCurve(.6f,1.6f);
     main.startSize=sparks?.09f:.65f;main.startColor=sparks?new Color(1f,.8f,.3f,1f):new Color(1f,.32f,.04f,.85f);
     main.gravityModifier=sparks?.8f:0f;
     var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=sparks?65f:18f;shape.radius=.18f;shape.rotation=new Vector3(-90,0,0);
     var emission=ps.emission;emission.rateOverTime=sparks?15f:9f;
     var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
     gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.8f,.3f,.06f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});fade.color=gradient;
     var source=root.GetComponentInChildren<ParticleSystemRenderer>();
     var renderer=ps.GetComponent<ParticleSystemRenderer>();
     if(source&&source.sharedMaterial)renderer.sharedMaterial=source.sharedMaterial;
     renderer.shadowCastingMode=ShadowCastingMode.Off;ps.Play();
 }
 void TowerPipe(Transform root,Vector3 a,Vector3 b,float radius,Material material){
     var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);g.name="Helix exterior service pipe";
     g.transform.SetParent(root,false);g.transform.localPosition=(a+b)*.5f;
     g.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
     g.transform.localScale=new Vector3(radius*2,(b-a).magnitude*.5f,radius*2);
     g.GetComponent<Renderer>().sharedMaterial=material;Destroy(g.GetComponent<Collider>());
 }
 void TowerSteam(Transform root,Vector3 at){
     var t=Point("Pressure exhaust steam",at,root);var ps=t.gameObject.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
     var main=ps.main;main.loop=true;main.startLifetime=new ParticleSystem.MinMaxCurve(2.5f,4f);main.startSpeed=new ParticleSystem.MinMaxCurve(.65f,1.4f);main.startSize=new ParticleSystem.MinMaxCurve(.55f,1.05f);main.startColor=new Color(.8f,.85f,.88f,.48f);main.maxParticles=48;main.cullingMode=ParticleSystemCullingMode.Automatic;main.prewarm=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
     var emission=ps.emission;emission.rateOverTime=8f;
     var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=16f;shape.radius=.15f;shape.rotation=new Vector3(-90,0,0);
     var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,.5f,1,3.8f));
     var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.15f),new GradientAlphaKey(0,1)});fade.color=gradient;
     var noise=ps.noise;noise.enabled=true;noise.strength=.32f;noise.frequency=.5f;
     var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");if(!shader){Destroy(t.gameObject);return;}
     var mat=new Material(shader){name="Helix soft steam"};owned.Add(mat);
     var tex=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};owned.Add(tex);
     for(int y=0;y<64;y++)for(int x=0;x<64;x++){float d=new Vector2((x-31.5f)/31.5f,(y-31.5f)/31.5f).magnitude;float a=Mathf.Pow(Mathf.Clamp01(1-d),1.6f)*Mathf.Lerp(.55f,1f,Mathf.PerlinNoise(x*.12f,y*.12f));tex.SetPixel(x,y,new Color(1,1,1,a));}tex.Apply();
     mat.SetTexture("_BaseMap",tex);mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",0);mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);mat.SetFloat("_ZWrite",0);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.renderQueue=3000;
     var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.renderMode=ParticleSystemRenderMode.Billboard;ps.Play(true);
 }
 void SandTexture(){const int n=256;var t=new Texture2D(n,n,TextureFormat.RGB24,true){name="Helix sand grains and wind ripples",wrapMode=TextureWrapMode.Repeat,anisoLevel=4};var pixels=new Color[n*n];var rng=new System.Random(414);for(int y=0;y<n;y++)for(int x=0;x<n;x++){float ripple=Mathf.Sin((y+Mathf.Sin(x*.049f)*3)*.32f)*.035f;float noise=Mathf.PerlinNoise(x*.03125f,y*.03125f)*.12f+(float)rng.NextDouble()*.07f;pixels[y*n+x]=new Color(.79f+ripple+noise,.70f+ripple+noise,.54f+ripple+noise);}t.SetPixels(pixels);t.Apply(true,true);owned.Add(t);sand.SetTexture("_BaseMap",t);}
 void Beach(){int nx=52,nz=36;var v=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++){float px=-143+x*1.4f,pz=-59+z*1.4f;float r=new Vector2(px/lake.Radius.x,pz/lake.Radius.y).magnitude;float h=Mathf.Lerp(-4.2f,.36f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,r)));if(r>1)h+=Mathf.Sin(px*.07f)*Mathf.Sin(pz*.05f)*.13f;v.Add(new Vector3(px,h+.045f,pz));uv.Add(new Vector2(px/3,pz/3));if(x<nx&&z<nz){int a=z*(nx+1)+x;tris.AddRange(new[]{a,a+nx+1,a+1,a+1,a+nx+1,a+nx+2});}}
 var mesh=new Mesh{name="Helix sloping sand beach"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();owned.Add(mesh);var g=Point("Sloping sand beach",Vector3.zero).gameObject;g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=sand;g.AddComponent<MeshCollider>().sharedMesh=mesh;
 // Broad, shallow ramp into existing swimmable water; no water-blocking collider.
 for(int i=0;i<4;i++){float z=-18-i*7;Box("Lounge sun deck",new Vector3(-119,.52f,z),new Vector3(11,.22f,5.6f),wood);for(int side=0;side<2;side++){var p=new Vector3(-121+side*4,.78f,z);Box("Recliner cushion",p,new Vector3(1.4f,.22f,2.3f),fabric);var back=Box("Recliner back",p+new Vector3(0,.4f,.9f),new Vector3(1.4f,.85f,.2f),fabric);back.transform.localRotation=Quaternion.Euler(-18,0,0);}Box("Shade canopy",new Vector3(-119,3.1f,z),new Vector3(11,.14f,5.6f),fabric);for(int s=-1;s<=1;s+=2)Box("Canopy column",new Vector3(-119+s*5,1.8f,z+2.4f),new Vector3(.13f,2.6f,.13f),metal);
 Station("Relax by the lake",new Vector3(-121,1.1f,z),LakeResortExercise.Use.Relax,new Vector3(4,0,0));}
 Label("HELIX SHORES · BEACH RESORT",new Vector3(-127,3.9f,-12),1.4f);Label("SWIMMING BEACH  →",new Vector3(-113,1.8f,-44),.85f);
 var pool=lake.GetComponent<CommunalPool>();if(pool){var panel=Box("Resort swim invitations",new Vector3(-111,1,-44),new Vector3(.8f,1,.35f),metal);var localPool=panel.AddComponent<ResortSwimPanel>();localPool.Pool=pool;Label("E / X · SWIM TOGETHER",new Vector3(-111,2,-44.2f),.65f);}}
 void Promenade(){Box("Dock to resort promenade",new Vector3(-130,.51f,-34),new Vector3(4,.22f,68),wood);for(int i=0;i<17;i++)Box("Boardwalk joint",new Vector3(-130,.625f,-i*4),new Vector3(4,.012f,.035f),metal,null,false);Box("Sports entrance path",new Vector3(-122,.51f,-49.5f),new Vector3(16,.22f,4),wood);Label("← DOCK    BEACH →    SPORTS ↓",new Vector3(-130,2.4f,-9),.75f);}
 void Station(string n,Vector3 p,LakeResortExercise.Use kind,Vector3 partner,Transform parent=null){var t=Point(n,p,parent);var a=t.gameObject.AddComponent<LakeResortExercise>();a.Activity=kind;a.Label=n;a.Avatar=PlayerAvatar;if(partner.sqrMagnitude>.1f)a.Partner=Point("Ally activity position",partner,t);a.ViewPoint=Point("Activity camera",new Vector3(2,2.3f,4),t);}
 void Gym(){building=Point("HELIX SPORTS · open-air fitness pavilion",new Vector3(-114,.63f,-61));Box("Sports foundation",new Vector3(0,-.25f,0),new Vector3(29,.5f,23),stone,building);Box("Rubber training floor",new Vector3(0,.015f,0),new Vector3(27,.03f,21),metal,building);Box("Roof",new Vector3(0,4.7f,0),new Vector3(29,.3f,23),stone,building);Box("Back wall",new Vector3(0,2.3f,-11),new Vector3(29,4.6f,.3f),stone,building);Box("West wall",new Vector3(-14.3f,2.3f,0),new Vector3(.3f,4.6f,23),stone,building);Box("East wall",new Vector3(14.3f,2.3f,0),new Vector3(.3f,4.6f,23),stone,building);
 // Front remains open: no invisible door or raised threshold to trap followers.
 Label("HELIX SPORTS / WELLNESS",new Vector3(0,4,11.2f),1.2f,building);Label("TRAIN · RECOVER · REPEAT",new Vector3(0,3.3f,11.2f),.6f,building);
 for(int i=0;i<3;i++){float x=-9+i*5;Box("Exercise mat",new Vector3(x,.06f,3),new Vector3(2,.08f,3),fabric,building);Station("Strength circuit",new Vector3(x,.1f,3),LakeResortExercise.Use.Workout,new Vector3(2.2f,0,0),building);for(int s=-1;s<=1;s+=2){Box("Dumbbell grip",new Vector3(x+s*.7f,.22f,4),new Vector3(.48f,.09f,.09f),metal,building);for(int e=-1;e<=1;e+=2)Box("Dumbbell weight",new Vector3(x+s*.7f+e*.23f,.22f,4),new Vector3(.09f,.26f,.26f),stone,building);}}
 for(int i=0;i<2;i++){float x=-9+i*6;Box("Treadmill belt",new Vector3(x,.2f,-3),new Vector3(1.4f,.3f,3),metal,building);Box("Treadmill console",new Vector3(x,1.3f,-4),new Vector3(1.35f,.2f,.4f),fabric,building);Box("Bench seat",new Vector3(x,.5f,-7),new Vector3(3,.2f,.9f),fabric,building);Station("Recovery bench",new Vector3(x,.98f,-7),LakeResortExercise.Use.Relax,new Vector3(1.4f,0,0),building);}
 // Rear washrooms have a 1.2m corridor and individual 1.1m door openings.
 Box("Washroom partition",new Vector3(6,1.6f,-4),new Vector3(.2f,3.2f,14),stone,building);Label("BATHROOMS / SHOWERS",new Vector3(10,3,1),.65f,building);
 for(int i=0;i<2;i++){float z=-3-i*4;Box("Privacy partition",new Vector3(10,1.5f,z-1.5f),new Vector3(8,3,.15f),stone,building);Box("Toilet base",new Vector3(12,.35f,z),new Vector3(.65f,.7f,.8f),stone,building);Box("Toilet seat",new Vector3(12,.72f,z+.12f),new Vector3(.7f,.1f,.8f),fabric,building);Box("Wash basin",new Vector3(8,1,z),new Vector3(.9f,.2f,.6f),stone,building);Station("Wash and refresh",new Vector3(8,.08f,z+.9f),LakeResortExercise.Use.Wash,Vector3.zero,building);Box("Shower head",new Vector3(13,2.5f,z-1),new Vector3(.4f,.1f,.4f),metal,building);}
 var mirror=Box("Fitness reflection mirror",new Vector3(-5,2,-10.78f),new Vector3(14,2.8f,.04f),metal,building);mirror.AddComponent<ResortMirror>();
 for(int i=0;i<2;i++){var light=Point("Fitness ceiling light",new Vector3(-8+i*11,3.8f,0),building).gameObject.AddComponent<Light>();light.type=LightType.Point;light.range=12;light.intensity=2.5f;light.color=new Color(.7f,.88f,1);light.shadows=LightShadows.None;Box("Ceiling light diffuser",new Vector3(-8+i*11,4.4f,0),new Vector3(4,.08f,.4f),cyan,building,false);}
 var population = FindAnyObjectByType<MarsUmaPopulation>();
 AddGymPatron(ResortHumanMotion.PopulationModel(population, false, 0) ?? PlayerAvatar,
     new Vector3(-9,.36f,-2.8f), 1, false, true);
 AddGymPatron(ResortHumanMotion.PopulationModel(population, true, 1) ?? ResortHumanMotion.ClothedModel("Adventurer 1"),
     new Vector3(-3,.36f,-2.8f), 2, true, true);

 AddStrengthPatron("Situps", -8f, 3, false, floorExercise: true);
 AddStrengthPatron("Clean And Jerk", -2f, 4, true, floorExercise: false);
 AddStrengthPatron("Snatch", 4f, 5, false, floorExercise: false);

 void AddStrengthPatron(string activity, float x, int index, bool female, bool floorExercise)
 {
     var clip = ActivityClipPlayback.Load("NpcSports/" + activity);
     if (!clip) return;
     var model = ResortHumanMotion.PopulationModel(population, female, index) ??
         (female ? ResortHumanMotion.ClothedModel("Adventurer 1") : PlayerAvatar);
     Vector3 position = new Vector3(x, .12f, 7.6f);
     Box("Training mat", position - Vector3.up * .06f, new Vector3(2f, .08f, 2.8f), fabric, building);
     AddGymPatron(model, position, index, female, false, clip, floorExercise);
 }
 }
 void AddGymPatron(GameObject prefab, Vector3 at, int index, bool female, bool cardio,
     AnimationClip clip = null, bool floorExercise = false)
 {
     if (!prefab) return;
     var npc = Point("Fitness patron " + (index + 1), at, building);
     if (cardio) npc.localRotation = Quaternion.Euler(0f, 180f, 0f);
     npc.gameObject.SetActive(false);
     var visual = Instantiate(prefab, npc, false);
     ResortHumanMotion.PrepareVisual(visual);
     var motion = npc.gameObject.AddComponent<ResortHumanMotion>();
     motion.Phase = index * 1.7f;
     motion.Cardio = cardio;
     motion.HandWeights = !cardio && !floorExercise;
     motion.ActivityClip = clip;
     motion.FloorExercise = floorExercise;
     motion.NormalizeHeight = true;
     motion.EquipmentMaterial = stone;
     ResortHumanMotion.EnablePatronDialogue(npc.gameObject, index, female);
     var hours = npc.gameObject.AddComponent<ResortPatronHours>();
     hours.SetHours(7f + index, 20f + index, npc.position);
     npc.gameObject.SetActive(true);
 }
 void AddBeachCampfire(MeshCollider beach)
 {
     if(!beach)return;
     // Choose dry sand away from the boardwalk, loungers and sports entrance.
     Vector3 center=Vector3.zero;bool found=false;
     foreach(var candidate in new[]{new Vector3(-138,0,-25),new Vector3(-138,0,-39),new Vector3(-138,0,-15)}){
         Vector3 world=transform.TransformPoint(candidate);
         if(!beach.Raycast(new Ray(world+Vector3.up*6f,Vector3.down),out var hit,12f)||hit.point.y<lake.HeightAt(hit.point)+.15f)continue;
         center=transform.InverseTransformPoint(hit.point);found=true;break;
     }
     if(!found)return;
     var root=Point("Helix beach campfire gathering",center);
     var rock=Mat("Campfire basalt stones",new Color(.23f,.18f,.15f),.15f);
     var charred=Mat("Charred firewood",new Color(.12f,.065f,.035f),.12f);
     var ember=Mat("Glowing coal bed",new Color(.45f,.12f,.025f));ember.EnableKeyword("_EMISSION");ember.SetColor("_EmissionColor",new Color(2.5f,.35f,.025f));
     for(int i=0;i<14;i++){
         float a=i*Mathf.PI*2f/14f;
         var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);g.name="Basalt fire ring";g.transform.SetParent(root,false);
         g.transform.localPosition=new Vector3(Mathf.Cos(a)*.82f,.12f,Mathf.Sin(a)*.82f);
         g.transform.localScale=new Vector3(.43f,.27f,.38f);g.GetComponent<Renderer>().sharedMaterial=rock;Destroy(g.GetComponent<Collider>());
     }
     for(int i=0;i<5;i++){
         float a=i*1.2566f;Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
         TowerPipe(root,-d*.55f+Vector3.up*.13f,d*.55f+Vector3.up*.27f,.095f,charred);
     }
     Box("Glowing coals",new Vector3(0,.08f,0),new Vector3(.85f,.12f,.85f),ember,root,false);
     if (!FAHFluidFire.TryAttach(root, root.position + Vector3.up * .15f, 2.8f, 3.5f, .8f))
     {
         TowerSteam(root,new Vector3(0,.4f,0));
         var smoke=root.GetComponentInChildren<ParticleSystem>();
         if(smoke){var main=smoke.main;main.startColor=new Color(.32f,.28f,.25f,.28f);main.startSize=new ParticleSystem.MinMaxCurve(.25f,.5f);var emission=smoke.emission;emission.rateOverTime=4f;}
         CampfireParticles(root,false);
     }
     CampfireParticles(root,true);
     AddCampfireAudio(root);
     var light=Point("Warm campfire light",new Vector3(0,.85f,0),root).gameObject.AddComponent<Light>();
     light.type=LightType.Point;light.color=new Color(1f,.39f,.12f);light.range=8f;light.intensity=3f;light.shadows=LightShadows.None;
     StartCoroutine(FlickerCampfire(light));
     var seats=new List<Transform>();var avatars=new List<GameObject>();
     var population=FindAnyObjectByType<MarsUmaPopulation>();
     for(int i=0;i<5;i++){
         float a=(i+.5f)*Mathf.PI*2f/5f;Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
         Vector3 p=d*2.15f;Vector3 world=root.TransformPoint(p);
         if(!beach.Raycast(new Ray(world+Vector3.up*4f,Vector3.down),out var hit,8f)||hit.point.y<lake.HeightAt(hit.point)+.12f)continue;
         p=root.InverseTransformPoint(hit.point);
         Vector3 tangent=new Vector3(-d.z,0,d.x);
         TowerPipe(root,p+Vector3.up*.24f-tangent*.58f,p+Vector3.up*.24f+tangent*.58f,.24f,wood);
         for(int end=-1;end<=1;end+=2)
             TowerPipe(root,p+Vector3.up*.24f+tangent*end*.58f,p+Vector3.up*.24f+tangent*end*.59f,.19f,charred);
         if(i==4){
             var spot=Point("Relax at the campfire",center+ p+Vector3.up*.55f);
             spot.localRotation=Quaternion.LookRotation(-d);
             var activity=spot.gameObject.AddComponent<LakeResortExercise>();
             activity.Activity=LakeResortExercise.Use.Relax;activity.Label="Relax at the campfire";activity.Avatar=PlayerAvatar;activity.UsePatronSeat=true;
             activity.ViewPoint=Point("Campfire relaxation camera",new Vector3(2.8f,1.65f,3.8f),spot);
             continue;
         }
         var model=ResortHumanMotion.PopulationModel(population,i%2==1,i+5);
         if(!model)continue;
         var seat=Point("Campfire guest seat",p+Vector3.up*.55f,root);seat.localRotation=Quaternion.LookRotation(-d);
         seats.Add(seat);avatars.Add(model);
     }
     if(avatars.Count>0){var patrons=root.gameObject.AddComponent<VenuePatrons>();patrons.Avatars=avatars.ToArray();patrons.Seats=seats.ToArray();patrons.CampfireConversation=true;}
 }
 void CampfireParticles(Transform root,bool sparks)
 {
     var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");if(!shader)return;
     var tex=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};owned.Add(tex);
     for(int y=0;y<64;y++)for(int x=0;x<64;x++){
         float v=y/63f,u=(x-31.5f)/31.5f;
         float width=Mathf.Lerp(.88f,.08f,v);
         float alpha=Mathf.Clamp01(1f-Mathf.Abs(u+.12f*Mathf.Sin(v*9f))/width)*Mathf.Sin(v*Mathf.PI);
         tex.SetPixel(x,y,new Color(1f,1f,1f,alpha));
     }
     tex.Apply();var mat=new Material(shader){name="Campfire additive flame",renderQueue=3000};owned.Add(mat);
     mat.SetTexture("_BaseMap",tex);mat.SetFloat("_Surface",1);mat.SetFloat("_ZWrite",0);
     mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.One);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
     var ps=Point(sparks?"Flying embers":"Tall animated flames",Vector3.up*.24f,root).gameObject.AddComponent<ParticleSystem>();
     ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
     var main=ps.main;main.loop=true;main.prewarm=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
     main.maxParticles=96;main.startLifetime=sparks?new ParticleSystem.MinMaxCurve(1f,2f):new ParticleSystem.MinMaxCurve(.65f,1.2f);
     main.startSpeed=sparks?new ParticleSystem.MinMaxCurve(1f,2.4f):new ParticleSystem.MinMaxCurve(.65f,1.3f);
     main.startSize=sparks?new ParticleSystem.MinMaxCurve(.035f,.07f):new ParticleSystem.MinMaxCurve(.65f,1.15f);
     main.startColor=new Color(1f,.8f,.3f,1f);main.gravityModifier=sparks?-.04f:0f;
     var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.32f;shape.angle=12f;shape.rotation=new Vector3(-90,0,0);
     var emission=ps.emission;emission.rateOverTime=sparks?12f:65f;
     var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
     gradient.SetKeys(new[]{new GradientColorKey(new Color(1f,1f,.6f),0),new GradientColorKey(new Color(1f,.32f,.04f),.55f),new GradientColorKey(new Color(.65f,.06f,.01f),1)},new[]{new GradientAlphaKey(.8f,0),new GradientAlphaKey(1f,.2f),new GradientAlphaKey(0,1)});fade.color=gradient;
     var noise=ps.noise;noise.enabled=true;noise.strength=.18f;noise.frequency=1.3f;
     var pr=ps.GetComponent<ParticleSystemRenderer>();pr.sharedMaterial=mat;pr.renderMode=ParticleSystemRenderMode.Billboard;pr.shadowCastingMode=ShadowCastingMode.Off;ps.Play(true);
 }
 void AddCampfireAudio(Transform root)
 {
     const int rate=22050;var samples=new float[rate*8];var rng=new System.Random(812);
     float low=0,pop=0;
     for(int i=0;i<samples.Length;i++){
         float white=(float)(rng.NextDouble()*2-1);low=low*.96f+white*.04f;
         if(rng.NextDouble()<.0018)pop=.2f+(float)rng.NextDouble()*.65f;
         samples[i]=(low*.28f+white*pop*.32f)*Mathf.Clamp01(Mathf.Min(i,samples.Length-1-i)/220f);
         pop*=.975f;
     }
     var clip=AudioClip.Create("Procedural fire crackle",samples.Length,1,rate,false);clip.SetData(samples,0);owned.Add(clip);
     var audio=root.gameObject.AddComponent<AudioSource>();audio.clip=clip;audio.loop=true;audio.spatialBlend=1;audio.minDistance=2;audio.maxDistance=16;audio.volume=.45f;audio.Play();
 }
 System.Collections.IEnumerator FlickerCampfire(Light light)
 {
     while(light){light.intensity=2.1f+Mathf.PerlinNoise(Time.time*5f,17f)*2.3f;yield return new WaitForSeconds(.08f);}
 }
 void AddBeachVisitors(MeshCollider beach)
 {
     var pool = lake.GetComponent<CommunalPool>();
     if (!beach || !pool) return;
     string[] labels = { "Chica", "Lili" };
     for (int i = 0; i < labels.Length; i++)
     {
         var prefab = ResortHumanMotion.ClothedModel(labels[i]);
         if (!prefab && labels[i] == "Lili") prefab = ResortHumanMotion.ClothedModel("Bikini visitor · animated");
         if (!prefab) continue;
         var host = Point(prefab.name == "Lili" ? "Lili" : "Beach visitor " + (i + 1), new Vector3(-126f, .45f, -13f - i * 25f));
         var visitor = host.gameObject.AddComponent<ResortBeachVisitor>();
         visitor.Setup(prefab, pool, beach, i);
     }
     // Adopt authored scene instances independently, without duplicating models.
     AdoptBeachVisitor("Diana", pool, beach, 2);
     AdoptBeachVisitor("Lolian", pool, beach, 3);
     AdoptBeachVisitor("Frank", pool, beach, 4);
 }
 void AdoptBeachVisitor(string characterName, CommunalPool pool, MeshCollider beach, int slot)
 {
     var character = GameObject.Find(characterName);
     if (!character || character.GetComponentInParent<ResortBeachVisitor>()) return;
     var animator = character.GetComponentInChildren<Animator>(true);
     var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
     if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman ||
         !locomotion || !locomotion.Idle || !locomotion.Walk)
     {
         Debug.LogWarning(characterName + ": a valid Humanoid Animator and CityLocomotion clips are required.");
         return;
     }
     var position = character.transform.position;
     // Keep the authored shore position when dry; otherwise use the resort's dry promenade.
     var ray = new Ray(new Vector3(position.x, pool.transform.position.y + 4f, position.z), Vector3.down);
     if (!beach.Raycast(ray, out var sandHit, 9f) || !pool.Waves ||
         sandHit.point.y < pool.Waves.HeightAt(position) + .08f)
         position = transform.TransformPoint(new Vector3(-126f, .45f, -48f + (slot - 2) * 4f));
     var anchor = Point(characterName + " beach NPC", transform.InverseTransformPoint(position));
     anchor.rotation = character.transform.rotation;
     var controller = anchor.gameObject.AddComponent<ResortBeachVisitor>();
     controller.Setup(character, pool, beach, slot, true);
 }
 void Wildlife(){for(int i=0;i<18;i++){bool dolphin=i>=16;var prefab=dolphin?Dolphin:Fish!=null&&Fish.Length>0?Fish[i%Fish.Length]:null;if(!prefab)continue;var root=Point(dolphin?"Lake dolphin":"Lake schooling fish",Vector3.zero);var model=Instantiate(prefab,root);var bounds=new Bounds();bool first=true;foreach(var r in model.GetComponentsInChildren<Renderer>()){if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);r.shadowCastingMode=ShadowCastingMode.Off;}float length=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);float scale=(dolphin?2.5f:.38f)/Mathf.Max(.01f,length);model.transform.localScale=Vector3.one*scale;model.transform.localPosition=-root.InverseTransformPoint(bounds.center)*scale;foreach(var c in model.GetComponentsInChildren<Collider>())c.enabled=false;var w=root.gameObject.AddComponent<LakeResortWildlife>();w.Lake=lake;w.Dolphin=dolphin;w.Phase=i*2.399f;w.SwimClip=dolphin?DolphinSwim:FishSwim!=null&&FishSwim.Length>0?FishSwim[i%FishSwim.Length]:null;}}
 void BakeNavigation(){var sources=new List<NavMeshBuildSource>();foreach(var c in GetComponentsInChildren<BoxCollider>())if(c.enabled)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=c.transform.localToWorldMatrix*Matrix4x4.Translate(c.center),size=c.size});foreach(var c in GetComponentsInChildren<MeshCollider>())sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,transform=c.transform.localToWorldMatrix,sourceObject=c.sharedMesh});var settings=NavMesh.GetSettingsByIndex(0);settings.overrideVoxelSize=true;settings.voxelSize=.15f;var data=NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(transform.TransformPoint(new Vector3(-116,2,-62)),new Vector3(70,15,146)),Vector3.zero,Quaternion.identity);if(data){owned.Add(data);navigation.Add(NavMesh.AddNavMeshData(data));links.Add(NavMesh.AddLink(new NavMeshLinkData{startPosition=transform.TransformPoint(new Vector3(-123,.72f,-4)),endPosition=transform.TransformPoint(new Vector3(-123,.54f,-10)),width=2,bidirectional=true,agentTypeID=settings.agentTypeID,costModifier=-1,area=0}));}}
 void OnDestroy(){foreach(var link in links)NavMesh.RemoveLink(link);foreach(var n in navigation)if(n.valid)n.Remove();foreach(var o in owned)if(o)Destroy(o);}
}
public sealed class ResortSwimPanel:MonoBehaviour {
 public CommunalPool Pool;float next;Unity.FPS.Gameplay.PlayerCharacterController player;bool near,invited;
 void Update(){if(Time.time>=next){next=Time.time+.5f;player=FindAnyObjectByType<Unity.FPS.Gameplay.PlayerCharacterController>();}if(!player||!Pool)return;near=player.enabled&&(player.transform.position-transform.position).sqrMagnitude<8;if(near&&!PhotoMode.CapturesInput&&player.GetComponent<Unity.FPS.Gameplay.PlayerInputHandler>().CanProcessInput()&&(UnityEngine.InputSystem.Keyboard.current?.eKey.wasPressedThisFrame==true||UnityEngine.InputSystem.Gamepad.current?.buttonWest.wasPressedThisFrame==true)){if(invited){Pool.ReturnCompanions();invited=false;}else invited=Pool.InviteCompanions()>0;}}
 void OnGUI(){if(near&&!PhotoMode.CapturesInput)GUI.Box(new Rect((Screen.width-440)*.5f,Screen.height*.74f,440,36),"E / X · Invite nearby allies to swim (dock panel returns them)");}
}

internal sealed class ResortPatronHours : MonoBehaviour
{
    MarsDayNightWeather clock;
    Vector3 anchor;
    float open, close, next;
    bool? visible;
    Transform visual;
    internal void SetHours(float from, float to, Vector3 at)
    {
        open = from;
        close = to;
        anchor = at;
        visual = transform.GetChild(0);
        clock = FindAnyObjectByType<MarsDayNightWeather>();
    }
    void Update()
    {
        if (Time.unscaledTime < next || !visual) return;
        next = Time.unscaledTime + .6f;
        float hour = clock ? clock.TimeOfDay : 12f;
        var camera = Camera.main;
        bool show = hour >= open && hour < close && camera &&
            (camera.transform.position - anchor).sqrMagnitude < 90f * 90f;
        if (visible == show) return;
        visible = show;
        visual.gameObject.SetActive(show);
        if (TryGetComponent<ResortHumanMotion>(out var motion)) motion.enabled = show;
        if (TryGetComponent<MarsUmaCivilian>(out var dialogue)) dialogue.enabled = show;
    }
}

internal sealed class ResortBeachVisitor : MonoBehaviour
{
    GameObject model, visual;
    CommunalPool pool;
    MeshCollider beach;
    MarsDayNightWeather clock;
    PoolActorSwimmer swimmer;
    PenalColonyActor stride;
    MarsUmaCivilian speech;
    Animator body;
    Vector3 land, promenade, entry;
    float next, until;
    int phase, index;
    bool visible, adoptSceneModel, evacuating;

    internal void Setup(GameObject prefab, CommunalPool venue, MeshCollider sand, int slot, bool adopt = false)
    {
        model = prefab;
        adoptSceneModel = adopt;
        pool = venue;
        beach = sand;
        index = slot;
        clock = FindAnyObjectByType<MarsDayNightWeather>();
        if (adoptSceneModel)
        {
            if (!SandAt(transform.position, out promenade)) promenade = transform.position;
            CreateVisual();
            Spawn();
            Debug.Log(model.name + ": beach NPC initialized; swimming route " + (swimmer ? "ready" : "unavailable"));
        }
    }

    void Update()
    {
        if (Time.unscaledTime >= next)
        {
            next = Time.unscaledTime + .6f;
            var camera = Camera.main;
            float hour = clock ? clock.TimeOfDay : 12f;
            visible = adoptSceneModel || (camera && pool && hour >= 9f + index && hour < 18.5f &&
                (camera.transform.position - transform.position).sqrMagnitude < 85f * 85f);
            if (visible && !visual) Spawn();
            if (visual && visual.activeSelf != visible) visual.SetActive(visible);
            if (swimmer && !visible && phase == 2)
            {
                swimmer.FinishAmbientSwim();
                if (stride) stride.enabled = true;
                transform.SetPositionAndRotation(promenade, Quaternion.identity);
                phase = 0;
            }
            if (speech) speech.enabled = visible && phase != 2;
        }

        if (!visible || !visual) return;
        if (!body || !stride)
        {
            body = visual.GetComponentInChildren<Animator>();
            var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            if (!body || !body.isHuman || !body.avatar || !body.avatar.isValid || !locomotion || !locomotion.Idle || !locomotion.Walk) return;
            body.applyRootMotion = false;
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            ResortHumanMotion.FitStandingRig(body, visual.transform);
            stride = gameObject.AddComponent<PenalColonyActor>();
            stride.Bind(body, locomotion.Idle, locomotion.Walk, null, groundFeet: true);
        }

        if (adoptSceneModel && phase != 2)
        {
            if (CivilianEvacuation.Tick(transform, null, out var escapeSpeed))
            {
                evacuating = true;
                stride.SetLocomotion(escapeSpeed);
                return;
            }
            if (evacuating)
            {
                evacuating = false;
                phase = 3;
                // Evacuation may leave the beach mesh; return to a known safe anchor.
                if (!SandAt(transform.position, out _)) transform.position = promenade;
            }
        }

        if (adoptSceneModel && !swimmer)
        {
            // Dry-land patrol if no safe swimming route exists.
            if (Time.time >= until)
            {
                until = Time.time + 8f;
                land = promenade;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var offset = Random.insideUnitCircle * 5f;
                    if (SandAt(promenade + new Vector3(offset.x, 0, offset.y), out var foot) &&
                        pool.Waves && foot.y > pool.Waves.HeightAt(foot) + .08f)
                    { land = foot; break; }
                }
            }
            var delta = Vector3.ProjectOnPlane(land - transform.position, Vector3.up);
            if (delta.sqrMagnitude > .05f && SandAt(transform.position + Vector3.ClampMagnitude(delta, 1.15f * Time.deltaTime), out var step))
            {
                transform.SetPositionAndRotation(step, Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(delta), 240f * Time.deltaTime));
                stride.SetLocomotion(1.15f);
            }
            else stride.Hold();
            return;
        }

        if (phase == 2)
        {
            if (Time.time < until)
            {
                if (until - Time.time <= 2.2f) swimmer.ApproachEdge(entry, until - Time.time);
                return;
            }
            swimmer.FinishAmbientSwim();
            stride.enabled = true;
            transform.SetPositionAndRotation(entry, Quaternion.identity);
            phase = 3;
        }
        if (phase == 0)
        {
            if (Time.time < until) return;
            phase = 1;
        }
        Vector3 target = phase == 1 ? land : promenade;
        Vector3 heading = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        if (heading.sqrMagnitude > .05f)
        {
            Vector3 step = transform.position + Vector3.ClampMagnitude(heading, 1.15f * Time.deltaTime);
            if (SandAt(step, out var ground))
            {
                transform.SetPositionAndRotation(ground, Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(heading), 240f * Time.deltaTime));
                stride.SetLocomotion(1.15f);
            }
            else
            {
                stride.Hold();
                phase = 0;
                until = Time.time + 5f;
            }
            return;
        }
        stride.Hold();
        if (phase == 1)
        {
            stride.enabled = false;
            speech.enabled = false;
            swimmer.enabled = true;
            phase = 2;
            until = Time.time + 42f;
        }
        else
        {
            phase = 0;
            until = Time.time + 12f + index * 6f;
        }
    }

    void Spawn()
    {
        if (!beach || !pool || !pool.Waves || !SandAt(transform.position, out promenade)) return;
        land = pool.Waves.ClampToWater(promenade, .974f);
        if (!SandAt(land, out land)) return;
        entry = land;
        // The outer lake ellipse includes the shallow sand ramp. Find a route
        // whose entire swimming footprint has clearance above the beach.
        Vector3 swimCenter = default;
        bool foundWater = false;
        for (float limit = .86f; limit >= .55f; limit -= .04f)
        {
            var candidate = pool.Waves.ClampToWater(land, limit);
            bool clear = true;
            for (int sample = 0; sample < 16; sample++)
            {
                float angle = sample * Mathf.PI * 2f / 16f;
                var point = candidate + pool.transform.TransformDirection(
                    new Vector3(Mathf.Cos(angle) * 2.8f, 0f, Mathf.Sin(angle) * 2.1f));
                if ((pool.Waves.ClampToWater(point, .90f) - point).sqrMagnitude > .001f ||
                    (SandAt(point, out var bottom) && pool.Waves.HeightAt(point) - bottom.y < 1.4f))
                {
                    clear = false;
                    break;
                }
            }
            if (!clear) continue;
            swimCenter = candidate;
            foundWater = true;
            break;
        }
        if (!foundWater) return;
        var center = pool.transform.InverseTransformPoint(swimCenter);
        if (!visual) CreateVisual();
        swimmer = gameObject.AddComponent<PoolActorSwimmer>();
        swimmer.enabled = false;
        swimmer.Pool = pool;
        swimmer.ShorelineRoute = true;
        swimmer.ShoreCenter = new Vector2(center.x, center.z);
        swimmer.Phase = Mathf.PI;
        until = Time.time + 3f + index * 5f;
    }

    void CreateVisual()
    {
        if (adoptSceneModel)
        {
            visual = model;
            CaptureImportedHands(visual.GetComponentInChildren<Animator>(true));
            visual.transform.SetParent(transform, true);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
        }
        else visual = Instantiate(model, transform, false);
        ResortHumanMotion.PrepareVisual(visual);
        var capsule = gameObject.AddComponent<CapsuleCollider>();
        capsule.isTrigger = true;
        capsule.height = 1.75f;
        capsule.radius = .26f;
        capsule.center = Vector3.up * .88f;
        transform.position = promenade;
        ResortHumanMotion.EnablePatronDialogue(gameObject, index, true, adoptSceneModel ? model.name : model.name == "Lili" ? "Lili" : null);
        speech = GetComponent<MarsUmaCivilian>();
    }

    // Preserve the imported neutral finger rotations after humanoid retargeting.
    readonly List<Transform> relaxedFingers = new();
    readonly List<Quaternion> relaxedFingerRotations = new();

    void CaptureImportedHands(Animator animator)
    {
        if (!adoptSceneModel || !animator || !animator.isHuman) return;
        for (int i = (int)HumanBodyBones.LeftThumbProximal; i <= (int)HumanBodyBones.RightLittleDistal; i++)
        {
            var finger = animator.GetBoneTransform((HumanBodyBones)i);
            if (!finger) continue;
            relaxedFingers.Add(finger);
            relaxedFingerRotations.Add(finger.localRotation);
        }
    }

    void LateUpdate()
    {
        if (!adoptSceneModel) return;
        for (int i = 0; i < relaxedFingers.Count; i++)
            if (relaxedFingers[i]) relaxedFingers[i].localRotation = relaxedFingerRotations[i];
    }

    bool SandAt(Vector3 point, out Vector3 foot)
    {
        var ray = new Ray(new Vector3(point.x, pool.transform.position.y + 4f, point.z), Vector3.down);
        if (beach.Raycast(ray, out var hit, 9f))
        {
            foot = hit.point + Vector3.up * .022f;
            return true;
        }
        foot = default;
        return false;
    }
}

public sealed class ResortMirror:MonoBehaviour {
 Camera reflection;RenderTexture target;Material material;Renderer surface;float next;
 void Start(){surface=GetComponent<Renderer>();material=new Material(Shader.Find("Far Away Home/Planar Mirror") ??
     Shader.Find("Universal Render Pipeline/Unlit"));target=new RenderTexture(512,256,16){name="Shared fitness mirror"};target.Create();var old=RenderTexture.active;RenderTexture.active=target;GL.Clear(true,true,new Color(.08f,.11f,.13f));RenderTexture.active=old;material.SetTexture("_BaseMap",target);surface.sharedMaterial=material;reflection=new GameObject("Nearby fitness reflection").AddComponent<Camera>();reflection.enabled=false;reflection.targetTexture=target;reflection.allowHDR=false;reflection.allowMSAA=false;var data=reflection.GetUniversalAdditionalCameraData();data.renderPostProcessing=false;data.renderShadows=false;data.requiresColorTexture=false;data.requiresDepthTexture=false;}
 void LateUpdate(){if(Time.unscaledTime<next||!Camera.main)return;next=Time.unscaledTime+.2f;Refresh(Camera.main);}
 public void Refresh(Camera source){if(!source||!reflection)return;if((source.transform.position-transform.position).sqrMagnitude>25*25)return;Vector3 normal=transform.forward;Vector3 pos=transform.position;
 if(Vector3.Dot(source.transform.position-pos,normal)<0f)normal=-normal;
 Vector3 Reflect(Vector3 v)=>v-2*Vector3.Dot(v,normal)*normal;reflection.transform.SetPositionAndRotation(pos+Reflect(source.transform.position-pos),Quaternion.LookRotation(Reflect(source.transform.forward),Reflect(source.transform.up)));reflection.fieldOfView=source.fieldOfView;reflection.aspect=source.aspect;reflection.nearClipPlane=.1f;reflection.farClipPlane=70;reflection.cullingMask=source.cullingMask;Vector3 cp=reflection.worldToCameraMatrix.MultiplyPoint(pos+normal*.035f);Vector3 cn=reflection.worldToCameraMatrix.MultiplyVector(normal);reflection.ResetProjectionMatrix();reflection.projectionMatrix=reflection.CalculateObliqueMatrix(new Vector4(cn.x,cn.y,cn.z,-Vector3.Dot(cp,cn)));surface.enabled=false;try{RenderPipeline.SubmitRenderRequest(reflection,new UniversalRenderPipeline.SingleCameraRequest{destination=target});}finally{surface.enabled=true;}}
 void OnDestroy(){if(reflection)Destroy(reflection.gameObject);if(target){target.Release();Destroy(target);}if(material)Destroy(material);}
}
}
