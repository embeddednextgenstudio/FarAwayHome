using UnityEngine;
using UnityEditor;
using System.Linq;
using System.IO;
internal static class FreeOrbitStationInstaller
{
    [MenuItem("Tools/Far Away Home/Space/Install Orbital Station")]
    static void Install()
    {
        const string folder="Assets/Space station";
        if(!AssetDatabase.IsValidFolder(folder)){Debug.LogError("Missing "+folder);return;}
        var selected=Selection.activeObject as GameObject;
        var path=selected?AssetDatabase.GetAssetPath(selected):"";
        if(!path.StartsWith(folder+"/",System.StringComparison.OrdinalIgnoreCase))
        {
            path=AssetDatabase.FindAssets("t:GameObject",new[]{folder}).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p=>new[]{".glb",".gltf",".fbx",".obj",".prefab"}.Contains(Path.GetExtension(p).ToLowerInvariant()))
                .OrderByDescending(p=>Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains("station")).FirstOrDefault();
        }
        var model=string.IsNullOrEmpty(path)?null:AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(!model){Debug.LogError("No imported station model found. Extract any ZIP and select the imported model.");return;}
        var root=new GameObject("Mars Orbital Station");
        try{
            var visual=Object.Instantiate(model,root.transform,false);
            var renderers=visual.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0){Debug.LogError("Station has no renderers.");return;}
            var bounds=renderers[0].bounds;
            foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            float size=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            if(size<.0001f){Debug.LogError("Invalid station bounds.");return;}
            float scale=120f/size;
            visual.transform.localScale*=scale;
            visual.transform.localPosition-=bounds.center*scale;
            foreach(var collider in visual.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
            if(!AssetDatabase.IsValidFolder("Assets/Resources/WorldAdditions"))AssetDatabase.CreateFolder("Assets/Resources","WorldAdditions");
            PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/WorldAdditions/free-orbit-station.prefab");
            AssetDatabase.SaveAssets();
            Debug.Log("Orbital station installed from "+path);
        }finally{Object.DestroyImmediate(root);}
    }
}
