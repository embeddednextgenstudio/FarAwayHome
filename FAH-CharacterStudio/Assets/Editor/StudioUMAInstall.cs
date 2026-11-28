using System.IO;
using UnityEditor;
using UnityEngine;
public static class StudioUMAInstall
{
    [MenuItem("Studio/Install UMA from game")]
    public static void Install()
    {
        string source=Path.GetFullPath("../Far Away Home/Assets/UMA");
        if(!Directory.Exists(source)) { EditorUtility.DisplayDialog("UMA","Game UMA folder not found: "+source,"OK"); return; }
        if(!EditorUtility.DisplayDialog("Install UMA","Copy the game's UMA assets into this independent project? Existing UMA files will be overwritten.","Install","Cancel")) return;
        AssetDatabase.StartAssetEditing();
        try {
            foreach(string file in Directory.GetFiles(source,"*",SearchOption.AllDirectories)) {
                string dest=Path.Combine("Assets/UMA",file.Substring(source.Length+1));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)); File.Copy(file,dest,true);
            }
            Directory.CreateDirectory("Assets/Resources");
            string prefab="Assets/UMA/Core/Defaults/UMADynamicCharacterAvatar.prefab";
            if(!File.Exists(prefab)) throw new System.Exception("UMA avatar prefab missing");
            File.Copy(prefab,"Assets/Resources/StudioAvatar.prefab",true);
        } finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
        Debug.Log("UMA copied. Configure Project Settings > UMA and check the Global Library and render pipeline before building.");
    }
}
