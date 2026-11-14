#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Creates visibly rendered translucent nightclub beams without post-processing dependencies.</summary>
public sealed class FAHClubVisibleBeamsInstaller : EditorWindow
{
    const string ClubName="FAH_NeonDisco_Building";
    const string GroupName="FAH_Visible_Disco_Beams";
    const string AssetFolder="Assets/FAHClubVisibleBeams";
    int beams=12;
    float opacity=.19f;
    float width=1.15f;
    float speed=.75f;
    bool includeFloorGlows=true;

    [MenuItem("Tools/Far Away Home/Disco/Add Visible Moving Light Beams")]
    static void Open()=>GetWindow<FAHClubVisibleBeamsInstaller>("Visible Club Beams");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Adds actual transparent cone meshes that sweep through the club air. " +
            "Unlike ordinary Unity spotlights, these beams are visible without volumetric fog. " +
            "Removable, and does not change dancers or the existing lightshow. " +
            "Strobing is not used.",MessageType.Info);
        beams=EditorGUILayout.IntSlider("Moving beams",beams,4,16);
        opacity=EditorGUILayout.Slider("Beam visibility",opacity,.06f,.38f);
        width=EditorGUILayout.Slider("Beam width",width,.5f,2.4f);
        speed=EditorGUILayout.Slider("Sweep speed",speed,.2f,2f);
        includeFloorGlows=EditorGUILayout.Toggle("Bright floor glows",includeFloorGlows);
        if(GUILayout.Button("Create / Replace Visible Beams")) Build();
        if(GUILayout.Button("Remove Visible Beams")) Remove();
    }

    static Transform Club()
    {
        foreach(var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if(go.name==ClubName) return go.transform;
        return null;
    }

    static void Clear(Transform club)
    {
        if(!club) return;
        var existing=club.Find(GroupName);
        if(existing) Undo.DestroyObjectImmediate(existing.gameObject);
    }

    void Remove()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var club=Club();
        if(!club) return;
        Clear(club);
        EditorSceneManager.MarkSceneDirty(club.gameObject.scene);
    }

    static Mesh MakeCone(float length,float radius,int segments)
    {
        // Cone extends along local +Z. Both interior and exterior are visible.
        var vertices=new Vector3[segments+2];
        var colors=new Color[vertices.Length];
        var triangles=new int[segments*3];
        vertices[0]=Vector3.zero;
        colors[0]=new Color(1,1,1,.45f);
        for(int i=0;i<segments;i++)
        {
            float a=i*Mathf.PI*2f/segments;
            vertices[i+1]=new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,length);
            colors[i+1]=new Color(1,1,1,.015f);
        }
        vertices[segments+1]=new Vector3(0,0,length);
        colors[segments+1]=new Color(1,1,1,.015f);
        for(int i=0;i<segments;i++)
        {
            int n=i*3;
            triangles[n]=0;
            triangles[n+1]=i+1;
            triangles[n+2]=(i+1)%segments+1;
        }
        var mesh=new Mesh { name="FAH Disco Beam Cone" };
        mesh.vertices=vertices;
        mesh.colors=colors;
        mesh.triangles=triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Material CreateMaterial(Color color,float alpha,int index)
    {
        string path=AssetFolder+"/Beam_"+index+".mat";
        var old=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(old) AssetDatabase.DeleteAsset(path);
        var shader=Shader.Find("Universal Render Pipeline/Unlit");
        if(!shader) shader=Shader.Find("Sprites/Default");
        if(!shader) return null;
        var mat=new Material(shader);
        mat.name="Disco Beam "+index;
        var c=new Color(color.r,color.g,color.b,alpha);
        if(mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",c);
        if(mat.HasProperty("_Color")) mat.SetColor("_Color",c);
        mat.SetFloat("_Surface",1f);
        mat.SetFloat("_Blend",0f);
        mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend",(float)BlendMode.One);
        mat.SetFloat("_ZWrite",0f);
        mat.SetFloat("_Cull",0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType","Transparent");
        mat.renderQueue=(int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Edit Mode only","Stop Play Mode first.","OK"); return; }
        var club=Club();
        if(!club)
        { EditorUtility.DisplayDialog("Club missing","Open the scene with FAH_NeonDisco_Building.","OK"); return; }
        var roof=club.Find("Roof");
        var floor=club.Find("Solid Walkable Floor");
        if(!roof || !floor)
        { EditorUtility.DisplayDialog("Geometry missing","Club Roof and Solid Walkable Floor are required.","OK"); return; }
        if(!EditorUtility.DisplayDialog("Create visible light beams?",
            "This adds "+beams+" transparent moving beams and optional floor glows. " +
            "Only the previous visible-beam group will be replaced.","Create","Cancel")) return;
        if(!AssetDatabase.IsValidFolder(AssetFolder))
            AssetDatabase.CreateFolder("Assets","FAHClubVisibleBeams");
        Clear(club);
        var group=new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(group,"Create visible disco beams");
        group.transform.SetParent(club,false);
        float height=Mathf.Max(3f,roof.localPosition.y-.8f);
        float radiusX=Mathf.Min(6.5f,floor.localScale.x*.28f);
        float radiusZ=Mathf.Min(5.5f,floor.localScale.z*.27f);
        Color[] palette={
            new Color(.05f,.8f,1f),new Color(1f,.07f,.58f),
            new Color(.58f,.18f,1f),new Color(.05f,1f,.6f),
            new Color(1f,.65f,.1f),new Color(.25f,.4f,1f)
        };
        var mesh=MakeCone(height+.8f,width,24);
        string meshPath=AssetFolder+"/DiscoBeamCone.asset";
        var oldMesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if(oldMesh) AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(mesh,meshPath);
        for(int i=0;i<beams;i++)
        {
            float a=i*Mathf.PI*2f/beams;
            var pivot=new GameObject("Visible Moving Beam "+(i+1));
            Undo.RegisterCreatedObjectUndo(pivot,"Create moving beam");
            pivot.transform.SetParent(group.transform,false);
            pivot.transform.localPosition=new Vector3(Mathf.Cos(a)*radiusX,height,Mathf.Sin(a)*radiusZ);
            var visual=new GameObject("Transparent Cone");
            Undo.RegisterCreatedObjectUndo(visual,"Create beam visual");
            visual.transform.SetParent(pivot.transform,false);
            var filter=Undo.AddComponent<MeshFilter>(visual);
            filter.sharedMesh=mesh;
            var renderer=Undo.AddComponent<MeshRenderer>(visual);
            renderer.sharedMaterial=CreateMaterial(palette[i%palette.Length],opacity,i);
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            var mover=Undo.AddComponent<FAHClubVisibleBeamMotion>(pivot);
            mover.ClubRoot=club;
            mover.Speed=speed*(.7f+(i%5)*.15f);
            mover.Phase=i*.81f;
            mover.Radius=2.5f+(i%4)*.8f;
            var aim=club.TransformPoint(Vector3.zero)-pivot.transform.position;
            pivot.transform.rotation=Quaternion.LookRotation(aim);
            if(includeFloorGlows)
            {
                var glow=new GameObject("Floor Glow "+(i+1));
                Undo.RegisterCreatedObjectUndo(glow,"Create disco floor glow");
                glow.transform.SetParent(group.transform,false);
                glow.transform.localPosition=new Vector3(Mathf.Cos(a)*radiusX*.7f,.35f,Mathf.Sin(a)*radiusZ*.7f);
                var light=Undo.AddComponent<Light>(glow);
                light.type=LightType.Point;
                light.color=palette[i%palette.Length];
                light.intensity=1.7f;
                light.range=4.8f;
                light.shadows=LightShadows.None;
            }
        }
        Selection.activeGameObject=group;
        EditorSceneManager.MarkSceneDirty(club.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[FAH Disco] Visible moving beams created. Test in Play Mode; tune beam opacity and check performance. Save scene.",group);
    }
}
#endif
