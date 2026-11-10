#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Opt-in, repeat-safe art replacement for the original Mars oasis.
/// Keeps existing terrain, lake position, fish scripts, missions and platforms.
/// </summary>
public static class FarAwayHomeMarsEnvironmentPolishV2
{
    const string OasisName = "FAH Mars Oasis and Vegetation";
    const string TerrainName = "FAH Mars Planetary Surroundings";
    const string Folder = "Assets/FarAwayHomeGenerated";
    const string PolishName = "FAH Oasis V2 - Naturalistic Details";

    [MenuItem("Tools/Far Away Home/World/Polish Mars Oasis V2")]
    static void Polish()
    {
        GameObject oasis = GameObject.Find(OasisName);
        GameObject mars = GameObject.Find(TerrainName);
        MeshCollider terrain = mars != null ? mars.GetComponentInChildren<MeshCollider>() : null;
        if (oasis == null || terrain == null || terrain.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("Mars Oasis V2", "First generate the Mars terrain and original oasis. This tool polishes the existing oasis in place.", "OK");
            return;
        }
        if (oasis.transform.Find(PolishName) != null)
        {
            Selection.activeGameObject = oasis;
            EditorUtility.DisplayDialog("Mars Oasis V2", "V2 polish is already installed. Delete the V2 child and re-enable original groups if you want to regenerate.", "OK");
            return;
        }
        Transform originalPlants = oasis.transform.Find("Trees and vegetation");
        Transform originalRocks = oasis.transform.Find("Rocks and boulders");
        if (originalPlants != null) { Undo.RecordObject(originalPlants.gameObject,"Hide original vegetation"); originalPlants.gameObject.SetActive(false); }
        if (originalRocks != null) { Undo.RecordObject(originalRocks.gameObject,"Hide original boulders"); originalRocks.gameObject.SetActive(false); }

        Material basalt = Material("FAH V2 Dark Basalt",new Color(.22f,.17f,.16f));
        Material stone = Material("FAH V2 Rust Stone",new Color(.42f,.25f,.19f));
        Material bark = Material("FAH V2 Bark",new Color(.24f,.20f,.17f));
        Material foliage = Material("FAH V2 Muted Green",new Color(.22f,.33f,.22f));
        Material dry = Material("FAH V2 Dry Foliage",new Color(.39f,.37f,.24f));
        Material reed = Material("FAH V2 Reeds",new Color(.36f,.39f,.25f));
        Material water = Material("FAH V2 Lake Water",new Color(.07f,.30f,.34f));

        // Retain original fish and mesh. Replace only its water material, not geometry.
        Transform lake = oasis.transform.Find("Oasis lake and fish");
        if (lake != null)
        {
            Transform surface = lake.Find("Shallow water surface (decorative)");
            if (surface != null)
            {
                MeshRenderer renderer = surface.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    Undo.RecordObject(renderer,"Change lake water appearance");
                    renderer.sharedMaterial = water;
                }
            }
        }

        GameObject root = new GameObject(PolishName);
        Undo.RegisterCreatedObjectUndo(root,"Create Mars Oasis V2");
        root.transform.SetParent(oasis.transform,false);
        Transform shoreline = Group(root.transform,"Irregular shoreline");
        Transform forest = Group(root.transform,"Sparse tree groves");
        Transform shrubs = Group(root.transform,"Shrubs and reeds");
        Transform stones = Group(root.transform,"Natural rocks");

        System.Random rng = new System.Random(240811);
        Vector3 center = oasis.transform.position;
        // Terrain-relative placement. No gigantic flattened mushroom canopy meshes.
        for (int i=0; i<45; i++)
        {
            float a = (i + RandomRange(rng,-.22f,.22f)) * Mathf.PI * 2f / 45f;
            float r = RandomRange(rng,12.8f,16.3f);
            Vector3 p;
            if (!GroundPoint(terrain,center.x + Mathf.Cos(a)*r,center.z + Mathf.Sin(a)*r,out p)) continue;
            p = shoreline.InverseTransformPoint(p);
            Rock(shoreline,"Shore stone",p,RandomRange(rng,.45f,1.5f),i%4==0?basalt:stone,rng);
        }

        // Vegetation appears in distinct patches rather than an even ring.
        for (int grove=0; grove<8; grove++)
        {
            float angle = grove * Mathf.PI*2f/8f + RandomRange(rng,-.3f,.3f);
            float radius = RandomRange(rng,26f,100f);
            Vector2 patch = new Vector2(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius);
            int count = grove%3==0 ? 5 : 3;
            for (int i=0;i<count;i++)
            {
                float x = center.x + patch.x + RandomRange(rng,-11f,11f);
                float z = center.z + patch.y + RandomRange(rng,-11f,11f);
                Vector3 ground;
                if (!GroundPoint(terrain,x,z,out ground)) continue;
                if (Vector2.Distance(new Vector2(x,z),new Vector2(center.x,center.z)) < 18f) continue;
                Tree(forest,forest.InverseTransformPoint(ground),RandomRange(rng,3.6f,6.8f),bark,
                    grove%3==0?dry:foliage,rng);
            }
        }
        for (int i=0;i<95;i++)
        {
            float a=RandomRange(rng,0f,Mathf.PI*2f);
            float r=RandomRange(rng,18f,125f);
            // Bias to a few natural vegetation patches.
            if (i%3==0) a=Mathf.Round(a/(Mathf.PI/4f))*(Mathf.PI/4f)+RandomRange(rng,-.16f,.16f);
            Vector3 p;
            if (!GroundPoint(terrain,center.x+Mathf.Cos(a)*r,center.z+Mathf.Sin(a)*r,out p)) continue;
            float chance=RandomRange(rng,0f,1f);
            if (chance < .5f) Rock(stones,"Basalt outcrop",stones.InverseTransformPoint(p),
                RandomRange(rng,.55f,2.4f),chance<.22f?basalt:stone,rng);
            else if (chance < .85f) Bush(shrubs,shrubs.InverseTransformPoint(p),
                RandomRange(rng,.5f,1.35f),chance<.65f?foliage:dry,rng);
            else Reeds(shrubs,shrubs.InverseTransformPoint(p),reed,rng);
        }

        EditorSceneManager.MarkSceneDirty(oasis.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars Oasis V2",
            "V2 installed: natural-size trees, clustered shrubs, varied rocks and shoreline stones. " +
            "Original trees and rocks were hidden, not deleted. Lake water was recolored. " +
            "The lake remains a surface disk (not excavated); inspect for terrain intersection and save.", "OK");
    }

    static bool GroundPoint(MeshCollider terrain,float x,float z,out Vector3 point)
    {
        float start=terrain.bounds.max.y+20f;
        RaycastHit hit;
        if (terrain.Raycast(new Ray(new Vector3(x,start,z),Vector3.down),
            out hit,start-terrain.bounds.min.y+40f))
        { point=hit.point; return true; }
        point=Vector3.zero; return false;
    }
    static float RandomRange(System.Random r,float a,float b)
    { return a+(float)r.NextDouble()*(b-a); }
    static Transform Group(Transform parent,string name)
    {
        GameObject go=new GameObject(name);
        go.transform.SetParent(parent,false);
        return go.transform;
    }
    static GameObject Shape(Transform parent,string name,PrimitiveType type,Material mat,
        Vector3 position,Vector3 scale)
    {
        GameObject go=GameObject.CreatePrimitive(type);
        go.name=name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition=position;
        go.transform.localScale=scale;
        go.GetComponent<Renderer>().sharedMaterial=mat;
        // Decorative vegetation should not block AI navigation.
        if (type!=PrimitiveType.Cube)
        {
            Collider c=go.GetComponent<Collider>();
            if(c!=null) UnityEngine.Object.DestroyImmediate(c);
        }
        return go;
    }
    static void Rock(Transform parent,string name,Vector3 position,float size,Material mat,System.Random rng)
    {
        GameObject rock=Shape(parent,name,PrimitiveType.Sphere,mat,position+Vector3.up*size*.27f,
            new Vector3(size*RandomRange(rng,.85f,1.8f),size*.65f,size*RandomRange(rng,.7f,1.35f)));
        rock.transform.localRotation=Quaternion.Euler(RandomRange(rng,-12f,12f),
            RandomRange(rng,0f,360f),RandomRange(rng,-10f,10f));
    }
    static void Tree(Transform parent,Vector3 position,float height,Material trunk,Material leaves,System.Random rng)
    {
        Transform tree=Group(parent,"Hardy Mars tree");
        tree.localPosition=position;
        float trunkHeight=height*.72f;
        Shape(tree,"Trunk",PrimitiveType.Cylinder,trunk,
            Vector3.up*trunkHeight*.5f,new Vector3(.13f,trunkHeight*.5f,.13f));
        // Small, narrow, vertically layered canopy: no broad horizontal mushroom caps.
        for(int i=0;i<3;i++)
        {
            float h=height*(.53f+i*.16f);
            float width=(3-i)*.35f+RandomRange(rng,.0f,.25f);
            Shape(tree,"Foliage cluster",PrimitiveType.Sphere,leaves,
                new Vector3(RandomRange(rng,-.16f,.16f),h,RandomRange(rng,-.16f,.16f)),
                new Vector3(width, height*.17f,width));
        }
    }
    static void Bush(Transform parent,Vector3 position,float size,Material mat,System.Random rng)
    {
        Transform bush=Group(parent,"Low desert shrub");
        bush.localPosition=position;
        for(int i=0;i<3;i++)
        {
            Vector3 offset=new Vector3(RandomRange(rng,-.4f,.4f),size*.35f,RandomRange(rng,-.4f,.4f));
            Shape(bush,"Shrub foliage",PrimitiveType.Sphere,mat,offset,
                new Vector3(size*.6f,size*.55f,size*.6f));
        }
    }
    static void Reeds(Transform parent,Vector3 position,Material mat,System.Random rng)
    {
        Transform reeds=Group(parent,"Dry grass tuft");
        reeds.localPosition=position;
        for(int i=0;i<5;i++)
        {
            float height=RandomRange(rng,.4f,1.2f);
            GameObject stem=Shape(reeds,"Grass blade",PrimitiveType.Cube,mat,
                new Vector3(RandomRange(rng,-.15f,.15f),height*.5f,RandomRange(rng,-.15f,.15f)),
                new Vector3(.045f,height,.045f));
            stem.transform.localRotation=Quaternion.Euler(RandomRange(rng,-18f,18f),0f,RandomRange(rng,-18f,18f));
        }
    }
    static Material Material(string name,Color color)
    {
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        string path=Folder+"/"+name+".mat";
        Material mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat!=null) return mat;
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if(shader==null) shader=Shader.Find("Standard");
        mat=new Material(shader) { name=name };
        mat.color=color;
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
}
#endif
