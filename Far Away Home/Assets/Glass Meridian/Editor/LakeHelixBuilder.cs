using UnityEngine;
using UnityEngine.AI;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using System.Collections.Generic;
using FarAwayHome.Gameplay;
using TMPro;
internal static class LakeHelixBuilder {
const string Folder="Assets/Glass Meridian/World Integration/";
[MenuItem("Tools/Far Away Home/World/Build Lake Helix Racing")]
static void Build(){
if(EditorApplication.isPlaying||UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!="Assets/Main_Scene.unity"||GameObject.Find("Lake Helix Recreation"))return;
var root=new GameObject("Lake Helix Recreation");Undo.RegisterCreatedObjectUndo(root,"Create Lake Helix");root.transform.position=new Vector3(1450,-5.84f,0);
var lake=root.AddComponent<LakeWaves>();var race=root.AddComponent<LakeRaceCourse>();race.Lake=lake;
var swim=root.AddComponent<CommunalPool>();swim.Surface=0;swim.MinimumY=-5;swim.WaterSize=new Vector2(210,150);swim.Waves=lake;swim.ViewDistance=250;
var regolith=Resources.FindObjectsOfTypeAll<Transform>().First(t=>t.name=="East Meridional Plateau");var mf=regolith.GetComponent<MeshFilter>();
var original=mf.sharedMesh;var terrain=Object.Instantiate(original);terrain.name="Plateau with Lake Helix shore";
var tv=terrain.vertices;
for(int i=0;i<tv.Length;i++){var p=regolith.TransformPoint(tv[i]);float rr=new Vector2((p.x-1450)/105,p.z/75).magnitude;if(p.x>1318&&rr<1.65f){float w=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.4f,1.65f,rr));p.y=Mathf.Min(p.y,Mathf.Lerp(p.y,-13,w));tv[i]=regolith.InverseTransformPoint(p);}}
terrain.vertices=tv;terrain.RecalculateNormals();terrain.RecalculateBounds();AssetDatabase.CreateAsset(terrain,AssetDatabase.GenerateUniqueAssetPath(Folder+"Plateau Lake Helix shore.asset"));Undo.RecordObject(mf,"Shape lake shore");mf.sharedMesh=terrain;var mc=regolith.GetComponent<MeshCollider>();Undo.RecordObject(mc,"Update lake shore collision");mc.sharedMesh=terrain;
Material Mat(string name,Color color,float metal=0){string p=Folder+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);if(m)return m;m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.name=name;m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",.65f);AssetDatabase.CreateAsset(m,p);return m;}
var graphite=Mat("Jet ski rubber",new Color(.045f,.055f,.065f));var steel=Mat("Lake dock steel",new Color(.18f,.24f,.27f),.65f);
var neon=AssetDatabase.LoadAssetAtPath<Material>(Folder+"ION VEIL neon.mat");
GameObject Box(string name,Vector3 at,Vector3 size,Material mat,Transform parent=null,bool solid=true){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent?parent:root.transform,false);g.transform.localPosition=at;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;if(!solid)Object.DestroyImmediate(g.GetComponent<Collider>());return g;}
void Label(string text,Vector3 at,float size,Transform parent=null){var go=new GameObject(text);go.transform.SetParent(parent?parent:root.transform,false);go.transform.localPosition=at;var label=go.AddComponent<TextMeshPro>();label.text=text;label.fontSize=size;label.alignment=TextAlignmentOptions.Center;label.textWrappingMode=TextWrappingModes.NoWrap;label.color=new Color(.6f,.95f,1);}
var bed=new UnityEngine.Mesh{name="Lake Helix regolith basin"};var v=new List<Vector3>();var uv=new List<Vector2>();var tr=new List<int>();
const int nx=105,nz=84;
for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++){int a=v.Count;float px=-150+x*3, pz=-126+z*3;float rad=new Vector2(px/105,pz/75).magnitude;float y=Mathf.Lerp(-4.2f,.36f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,rad)));if(rad>1)y+=Mathf.Sin(px*.07f)*Mathf.Sin(pz*.05f)*.13f;v.Add(new Vector3(px,y,pz));uv.Add(new Vector2(px/12,pz/12));if(x<nx&&z<nz)tr.AddRange(new[]{a,a+nx+1,a+1,a+1,a+nx+1,a+nx+2});}
bed.SetVertices(v);bed.SetUVs(0,uv);bed.SetTriangles(tr,0);bed.RecalculateNormals();bed.RecalculateBounds();AssetDatabase.CreateAsset(bed,Folder+"Lake Helix basin.asset");
var land=new GameObject("Martian lake shore and basin");land.transform.SetParent(root.transform,false);land.AddComponent<MeshFilter>().sharedMesh=bed;land.AddComponent<MeshRenderer>().sharedMaterial=regolith.GetComponent<Renderer>().sharedMaterial;land.AddComponent<MeshCollider>().sharedMesh=bed;
var waterMesh=new UnityEngine.Mesh{name="Lake Helix wave grid"};v.Clear();uv.Clear();tr.Clear();const int wx=140,wz=100;
for(int z=0;z<=wz;z++)for(int x=0;x<=wx;x++){v.Add(new Vector3(-105+x*1.5f,0,-75+z*1.5f));uv.Add(new Vector2(x*.1f,z*.1f));}
for(int z=0;z<wz;z++)for(int x=0;x<wx;x++){int a=z*(wx+1)+x;int[] corners={a,a+1,a+wx+1,a+wx+2};if(corners.All(c=>new Vector2(v[c].x/105,v[c].z/75).sqrMagnitude<1))tr.AddRange(new[]{a,a+wx+1,a+1,a+1,a+wx+1,a+wx+2});}
waterMesh.SetVertices(v);waterMesh.SetUVs(0,uv);waterMesh.SetTriangles(tr,0);waterMesh.RecalculateNormals();waterMesh.RecalculateBounds();var bounds=waterMesh.bounds;bounds.Expand(new Vector3(0,2,0));waterMesh.bounds=bounds;AssetDatabase.CreateAsset(waterMesh,Folder+"Lake Helix wave grid.asset");
var water=new Material(Shader.Find("Far Away Home/Lake Waves"));AssetDatabase.CreateAsset(water,Folder+"Lake Helix water.mat");water.SetVector("_Lake",new Vector4(1450,0,105,75));lake.Water=water;
var surface=new GameObject("Wind-driven lake waves");surface.transform.SetParent(root.transform,false);surface.AddComponent<MeshFilter>().sharedMesh=waterMesh;var wr=surface.AddComponent<MeshRenderer>();wr.sharedMaterial=water;wr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
Box("Connected lake boardwalk",new Vector3(-109,.33f,0),new Vector3(42,.54f,6),steel);
Box("Boardwalk approach step",new Vector3(-132,.10f,0),new Vector3(4,.2f,6),steel);
Box("Boardwalk middle step",new Vector3(-131,.20f,0),new Vector3(2,.40f,6),steel);
Box("Dock waiting platform",new Vector3(-123,.32f,-5),new Vector3(10,.56f,8),steel);
for(int i=0;i<5;i++)Box("Pier mooring bollard",new Vector3(-124+i*8,.85f,-2.7f),new Vector3(.24f,.5f,.24f),neon);
var dock=new GameObject("Lake dock return").transform;dock.SetParent(root.transform,false);dock.localPosition=new Vector3(-123,.65f,-4);race.Dock=dock;swim.ExitPoint=dock;
var swimPanel=Box("Lake swim invitation",new Vector3(-122,1.05f,-6),new Vector3(.7f,1,.25f),steel);swim.InvitationPanel=swimPanel.transform;Label("E / X · INVITE COMPANIONS TO SWIM",new Vector3(-122,2,-6.2f),.65f);
Label("LAKE HELIX\nJET SKI RACING / SWIMMING",new Vector3(-123,3.4f,-8.6f),1.7f);
Label("E / A · RIDE     R / X · RACE\n3 LAPS · NUMBERED BUOY GATES",new Vector3(-95,2.3f,-3.1f),1);
race.Gates=new Transform[8];
for(int i=0;i<8;i++){float t=i*Mathf.PI*2/8;var pos=new Vector3(Mathf.Cos(t)*70,0,Mathf.Sin(t)*45);var gate=new GameObject("Race gate "+(i+1)).transform;gate.SetParent(root.transform,false);gate.localPosition=pos;race.Gates[i]=gate;var normal=new Vector3(Mathf.Cos(t),0,Mathf.Sin(t));for(int side=-1;side<=1;side+=2){var go=GameObject.CreatePrimitive(PrimitiveType.Capsule);go.name="Gate buoy";go.transform.SetParent(root.transform,false);go.transform.localPosition=pos+normal*side*8+Vector3.up*.65f;go.transform.localScale=new Vector3(.8f,1,.8f);go.GetComponent<Renderer>().sharedMaterial=side<0?neon:Mat("Race buoy orange",new Color(1,.22f,.04f));}Label((i+1).ToString("00"),pos+Vector3.up*3,2);}
var bike=Object.FindAnyObjectByType<FAHHoverbike>();var walkers=Object.FindObjectsByType<MeridianStreetWalker>(FindObjectsInactive.Include);
var hull=new UnityEngine.Mesh{name="Jet ski fiberglass hull"};v.Clear();tr.Clear();float[] zz={-1.5f,-1.2f,-.7f,0,.6f,1.2f,1.55f},ww={.15f,.5f,.64f,.66f,.55f,.3f,.02f};
for(int j=0;j<zz.Length;j++)for(int s=0;s<16;s++){float a=s*Mathf.PI*2/16;v.Add(new Vector3(Mathf.Cos(a)*ww[j],Mathf.Sin(a)*.26f+Mathf.Max(0,zz[j])*.08f,zz[j]));if(j<zz.Length-1){int c=j*16+s,n=j*16+(s+1)%16;tr.AddRange(new[]{c,n,c+16,n,n+16,c+16});}}
hull.SetVertices(v);hull.SetTriangles(tr,0);hull.RecalculateNormals();hull.RecalculateBounds();AssetDatabase.CreateAsset(hull,Folder+"Helix jet ski hull.asset");
var engine=AudioClip.Create("Jet ski impeller prototype",16000,1,16000,false);float[] samples=new float[16000];var random=new System.Random(28);for(int i=0;i<samples.Length;i++){float t=i/16000f;samples[i]=(Mathf.Sin(t*2*Mathf.PI*85)*.22f+Mathf.Sin(t*2*Mathf.PI*170)*.10f+(float)(random.NextDouble()-.5)*.10f);}engine.SetData(samples,0);AssetDatabase.CreateAsset(engine,Folder+"Jet ski impeller loop.asset");
race.Racers=new LakeJetSki[4];lake.Craft=race.Racers;
for(int i=0;i<4;i++){
var go=new GameObject(i==0?"Player Helix jet ski":"Companion race jet ski "+i);go.transform.SetParent(root.transform,false);go.transform.localPosition=new Vector3(-88,0,4.5f+i*6);go.transform.localRotation=Quaternion.Euler(0,90,0);go.AddComponent<Rigidbody>();var collision=go.AddComponent<BoxCollider>();collision.center=new Vector3(0,.06f,0);collision.size=new Vector3(1.3f,.5f,3.1f);
var ski=go.AddComponent<LakeJetSki>();ski.Lake=lake;ski.Course=race;ski.AIRacer=i>0;ski.TopSpeed=18.5f-i*.35f;ski.EnterDistance=5.2f;ski.MountedPlayerAvatar=bike.MountedPlayerAvatar;
var frame=new GameObject("Hull and rider").transform;frame.SetParent(go.transform,false);ski.LeaningFrame=frame;
var color=i==0?new Color(.06f,.5f,.62f):Color.HSVToRGB(i*.21f,.7f,.8f);
var body=new GameObject("Sculpted fiberglass hull");body.transform.SetParent(frame,false);body.AddComponent<MeshFilter>().sharedMesh=hull;body.AddComponent<MeshRenderer>().sharedMaterial=Mat("Jet ski paint "+i,color,.35f);
var cowl=new GameObject("Upper cowl");cowl.transform.SetParent(frame,false);cowl.transform.localPosition=new Vector3(0,.22f,.2f);cowl.transform.localScale=new Vector3(.83f,.8f,.7f);cowl.AddComponent<MeshFilter>().sharedMesh=hull;cowl.AddComponent<MeshRenderer>().sharedMaterial=graphite;
Box("Rider saddle",new Vector3(0,.48f,-.45f),new Vector3(.52f,.2f,1.3f),graphite,frame);
Box("Handlebar column",new Vector3(0,.64f,.49f),new Vector3(.12f,.5f,.16f),steel,frame);
Box("Handlebars",new Vector3(0,.92f,.49f),new Vector3(.76f,.07f,.07f),graphite,frame);
Box("Port footwell",new Vector3(-.48f,.09f,-.25f),new Vector3(.25f,.06f,1.5f),graphite,frame);
Box("Starboard footwell",new Vector3(.48f,.09f,-.25f),new Vector3(.25f,.06f,1.5f),graphite,frame);
var seat=new GameObject("Rider hips").transform;seat.SetParent(frame,false);seat.localPosition=new Vector3(0,.65f,.02f);var pose=bike.DriverSeat;pose.Seat=seat;ski.DriverSeat=pose;
if(i>0&&walkers.Length>0){var source=walkers[i%walkers.Length].GetComponentInChildren<Animator>(true);var model=Object.Instantiate(source.gameObject);foreach(var c in model.GetComponentsInChildren<MonoBehaviour>(true))Object.DestroyImmediate(c);foreach(var c in model.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);model.SetActive(true);model.GetComponent<Animator>().fireEvents=false;ski.FallbackRider=PrefabUtility.SaveAsPrefabAsset(model,Folder+"Lake NPC rider "+i+".prefab");Object.DestroyImmediate(model);}
var cam=new GameObject("Jet ski orbit camera");cam.transform.SetParent(go.transform,false);var camera=cam.AddComponent<Camera>();camera.fieldOfView=65;camera.farClipPlane=750;var orbit=cam.AddComponent<MarsRoverOrbitCamera>();orbit.Target=go.transform;orbit.Distance=7;orbit.Height=1.6f;orbit.FollowVehicleHeading=true;cam.AddComponent<AudioListener>();ski.ChaseCamera=camera;
var sound=go.AddComponent<AudioSource>();sound.clip=engine;sound.loop=true;sound.playOnAwake=true;sound.volume=0;sound.spatialBlend=1;sound.minDistance=3;sound.maxDistance=55;sound.dopplerLevel=.5f;ski.Engine=sound;
var sprayGo=new GameObject("Stern spray");sprayGo.transform.SetParent(go.transform,false);sprayGo.transform.localPosition=new Vector3(0,.05f,-1.3f);sprayGo.transform.localRotation=Quaternion.Euler(-12,180,0);var ps=sprayGo.AddComponent<ParticleSystem>();var main=ps.main;main.startLifetime=.65f;main.startSpeed=4;main.startSize=.055f;main.startColor=new Color(.8f,.95f,1,.5f);main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=90;main.gravityModifier=.35f;var em=ps.emission;em.rateOverTime=0;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=18;shape.radius=.1f;ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");ski.Spray=ps;
race.Racers[i]=ski;
}
var boundary=Object.FindAnyObjectByType<MarsDangerBoundary>();if(boundary){Undo.RecordObject(boundary,"Extend lake perimeter");boundary.WorldMaxXZ=new Vector2(1615,boundary.WorldMaxXZ.y);var east=boundary.GetComponentsInChildren<BoxCollider>().First(c=>c.name=="East invisible wall");Undo.RecordObject(east.transform,"Open lake access");east.transform.position=new Vector3(1417,east.transform.position.y,410);east.transform.localScale=Vector3.one;east.size=new Vector3(8,584.6f,570);
void Wall(string n,Vector3 p,Vector3 size){var g=new GameObject(n);g.transform.SetParent(boundary.transform,true);g.transform.position=p;var c=g.AddComponent<BoxCollider>();c.size=size;}
Wall("East wall south of lake",new Vector3(1417,103.81f,-412),new Vector3(8,584.6f,574));
Wall("Lake outer east boundary",new Vector3(1615,103.81f,0),new Vector3(8,584.6f,250));
Wall("Lake north boundary",new Vector3(1516,103.81f,125),new Vector3(206,584.6f,8));
Wall("Lake south boundary",new Vector3(1516,103.81f,-125),new Vector3(206,584.6f,8));
}
var sources=new List<NavMeshBuildSource>();foreach(var c in root.GetComponentsInChildren<BoxCollider>()){if(c.GetComponentInParent<LakeJetSki>())continue;sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=c.transform.localToWorldMatrix*Matrix4x4.Translate(c.center),size=c.size});}
sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=bed,transform=root.transform.localToWorldMatrix});
var settings=NavMesh.GetSettingsByID(0);settings.overrideVoxelSize=true;settings.voxelSize=.15f;var nav=NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(root.transform.TransformPoint(new Vector3(-125,1,0)),new Vector3(60,10,60)),Vector3.zero,Quaternion.identity);if(nav){AssetDatabase.CreateAsset(nav,Folder+"Lake dock navigation.asset");race.DockNavigation=nav;}
Label("LAKE HELIX  →",new Vector3(-143,3.5f,-5),2);
AssetDatabase.SaveAssets();EditorSceneManager.SaveOpenScenes();Debug.Log("Lake Helix built: 210 x 150 m water, 4 jet skis, 8 gates, connected dock.");
}
}