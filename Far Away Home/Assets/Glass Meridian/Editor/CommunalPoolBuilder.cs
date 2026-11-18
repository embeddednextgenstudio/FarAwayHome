using System.Collections.Generic;
using System.Linq;
using FarAwayHome.Gameplay;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class CommunalPoolBuilder
{
    const string Folder="Assets/Glass Meridian/World Integration";
    [MenuItem("Tools/Far Away Home/World/Build Meridian Communal Pool")]
    static void Build()
    {
        if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!="Assets/Main_Scene.unity")return;
        var city=GameObject.Find("Glass Meridian World Sector");
        if(!city||city.transform.Find("Meridian Communal Baths"))return;
        var building=city.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="Ferrite Customs");
        if(building){Undo.RecordObject(building.gameObject,"Make communal pool parcel");building.gameObject.SetActive(false);}
        Material Load(string name)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Glass Meridian/"+name+".mat");
        var stone=Load("Ceramic pavement");var steel=Load("Blue steel");var white=Load("Ivory marking");
        var tile=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Pool ceramic.mat");
        if(!tile)
        {
            tile=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            tile.SetColor("_BaseColor",new Color(.50f,.72f,.74f));tile.SetFloat("_Smoothness",.62f);
            tile.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Glass Meridian/Textures/Paving_BaseColor.png"));
            tile.SetTextureScale("_BaseMap",Vector2.one*10);
            AssetDatabase.CreateAsset(tile,Folder+"/Pool ceramic.mat");
        }
        var water=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Communal pool water.mat");
        if(!water)
        {
            water=new Material(Shader.Find("Far Away Home/Communal Pool Water"));
            AssetDatabase.CreateAsset(water,Folder+"/Communal pool water.mat");
        }
        var root=new GameObject("Meridian Communal Baths").transform;
        root.SetParent(city.transform,false);root.localPosition=new Vector3(-216,.16f,-216);
        Undo.RegisterCreatedObjectUndo(root.gameObject,"Build communal swimming pool");
        var pool=root.gameObject.AddComponent<CommunalPool>();
        Box("Pool court",new Vector3(0,-.04f,0),new Vector3(56,.20f,56),stone);
        Box("Basin floor",new Vector3(0,.06f,0),new Vector3(40,.12f,22),tile);
        foreach(int side in new[]{-1,1})
        {
            Box("Side of basin",new Vector3(side*20.2f,1.55f,0),new Vector3(.40f,3.1f,22.8f),tile);
            Box("End of basin",new Vector3(0,1.55f,side*11.2f),new Vector3(40.8f,3.1f,.40f),tile);
            Box("Side deck",new Vector3(side*23.5f,2.95f,0),new Vector3(6.2f,.30f,42),stone);
            Box("End deck",new Vector3(0,2.95f,side*16.1f),new Vector3(40.8f,.30f,9.6f),stone);
        }
        for(int i=0;i<12;i++)
        {
            float height=(i+1)*.25f;
            Box("South access stair",new Vector3(0,height*.5f,-28.2f+i*.60f),new Vector3(3.4f,height,.61f),stone);
        }
        // Wide steps inside the basin provide a walkable exit from the water.
        for(int i=0;i<11;i++)
        {
            float height=2.83f-i*.25f;
            Box("Underwater exit step",new Vector3(-19.70f+i*.43f,height*.5f,0),new Vector3(.44f,height,3.2f),tile);
        }
        for(int i=0;i<3;i++)
        {
            Box("Rest bench",new Vector3(23.5f,3.53f,-11+i*11),new Vector3(1, .85f,3.2f),steel);
            Box("Shade canopy",new Vector3(23.5f,6.3f,-11+i*11),new Vector3(4.3f,.17f,4.6f),steel);
            Box("Canopy post",new Vector3(25.4f,4.70f,-11+i*11),new Vector3(.14f,3.2f,.14f),steel);
        }
        for(int line=-2;line<=2;line++)
            Box("Lane stripe",new Vector3(line*6,.127f,0),new Vector3(.14f,.014f,19),steel,false);
        foreach(int side in new[]{-1,1})
            for(int i=-4;i<=4;i++)
                Box("Coping marker",new Vector3(i*4.1f,3.11f,side*11.52f),new Vector3(.42f,.02f,.35f),white,false);
        var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
        const int nx=40,nz=22;
        for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++)
        {
            int a=vertices.Count;vertices.Add(new Vector3(-20+x,pool.Surface,-11+z));uv.Add(new Vector2(x/8f,z/8f));
            if(x<nx&&z<nz)triangles.AddRange(new[]{a,a+nx+1,a+1,a+1,a+nx+1,a+nx+2});
        }
        var mesh=new Mesh{name="Communal pool wave surface"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Folder+"/Communal pool wave surface.asset"));
        var surface=new GameObject("Water surface");surface.transform.SetParent(root,false);
        surface.AddComponent<MeshFilter>().sharedMesh=mesh;surface.AddComponent<MeshRenderer>().sharedMaterial=water;
        var panel=Box("Pool companion invitation",new Vector3(3.7f,1.2f,-25),new Vector3(.85f,1.05f,.3f),steel);
        pool.InvitationPanel=panel.transform;
        var exit=new GameObject("Swimmer exit").transform;exit.SetParent(root,false);exit.localPosition=new Vector3(0,.16f,-24.5f);pool.ExitPoint=exit;
        Label("MERIDIAN COMMUNAL BATHS",new Vector3(0,3.9f,-24.4f),2.2f);
        Label("ENTER BY SOUTH STAIRS  /  WATER EXIT AT WEST STEPS",new Vector3(0,3.5f,-24.4f),.95f);
        var residents=city.GetComponentsInChildren<MeridianStreetWalker>();
        for(int i=0;i<6&&residents.Length>0;i++)
        {
            var source=residents[i%residents.Length].GetComponentInChildren<Animator>();
            var go=new GameObject("Community swimmer "+(i+1));go.transform.SetParent(root,false);
            go.transform.localPosition=new Vector3(0,pool.Surface-.31f,0);
            var model=Object.Instantiate(source.gameObject,go.transform,false);
            foreach(var c in model.GetComponentsInChildren<MonoBehaviour>(true))Object.DestroyImmediate(c);
            foreach(var c in model.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
            foreach(var skin in model.GetComponentsInChildren<Renderer>())skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            model.GetComponent<Animator>().fireEvents=false;
            var swimmer=go.AddComponent<PoolActorSwimmer>();swimmer.Pool=pool;swimmer.Phase=i*Mathf.PI*2/6;
        }
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        GameObject Box(string n,Vector3 at,Vector3 size,Material m,bool solid=true)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;go.transform.SetParent(root,false);
            go.transform.localPosition=at;go.transform.localScale=size;go.GetComponent<MeshRenderer>().sharedMaterial=m;
            if(!solid)Object.DestroyImmediate(go.GetComponent<Collider>());go.isStatic=true;return go;
        }
        void Label(string text,Vector3 at,float size)
        {
            var go=new GameObject(text);go.transform.SetParent(root,false);go.transform.localPosition=at;
            var label=go.AddComponent<TextMeshPro>();label.text=text;label.fontSize=size;
            label.alignment=TextAlignmentOptions.Center;label.color=new Color(.72f,.96f,1);
            label.textWrappingMode=TextWrappingModes.NoWrap;
        }
    }
}
