using UnityEditor;
using UnityEngine;
using System.Linq;
internal static class CarInteractionClipInstaller
{
    [MenuItem("Tools/Far Away Home/World/Install Car Animations")]
    static void Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
        if(!AssetDatabase.IsValidFolder("Assets/Resources/CarInteraction"))AssetDatabase.CreateFolder("Assets/Resources","CarInteraction");
        foreach(var name in new[]{"Entering Car","Exiting Car","Hit By Car"})
        {
            var path="Assets/Character Car Animations/"+name+".fbx";
            var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")&&c.humanMotion).OrderByDescending(c=>c.length).FirstOrDefault();
            if(!clip){Debug.LogError("No humanoid animation found: "+path);continue;}
            var dest="Assets/Resources/CarInteraction/"+name+".anim";
            var copy=Object.Instantiate(clip);copy.name=name;
            var settings=AnimationUtility.GetAnimationClipSettings(copy);settings.loopTime=false;AnimationUtility.SetAnimationClipSettings(copy,settings);
            var existing=AssetDatabase.LoadAssetAtPath<AnimationClip>(dest);
            if(existing){EditorUtility.CopySerialized(copy,existing);Object.DestroyImmediate(copy);EditorUtility.SetDirty(existing);}
            else AssetDatabase.CreateAsset(copy,dest);
            Debug.Log("Installed car animation: "+name);
        }
        AssetDatabase.SaveAssets();
    }
}
