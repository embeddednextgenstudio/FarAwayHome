#if UNITY_EDITOR
using System.Linq;
using UnityEngine;
using UnityEngine.Video;
using UnityEditor;

namespace FarAwayHome.Gameplay
{
    [InitializeOnLoad]
    public sealed class HomeTVPlaylistEditor : AssetPostprocessor
    {
        const string PrefabPath = "Assets/FPS/Scripts/Gameplay/Resources/HomeCinemaSong.prefab";
        static bool pending;
        static HomeTVPlaylistEditor()
        {
            EditorApplication.delayCall += Schedule;
            EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.EnteredEditMode && pending) Refresh(); };
        }
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] previous)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(previous).Any(p => p.StartsWith("Assets/TV/"))) Schedule();
        }
        static void Schedule()
        {
            pending = true;
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling) Refresh(); };
        }
        [MenuItem("Tools/Far Away Home/Refresh Home TV Playlist")]
        public static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)) { pending = true; return; }
            var clips = AssetDatabase.FindAssets("t:VideoClip", new[] { "Assets/TV" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<VideoClip>).Where(c => c).ToArray();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var tv = root.GetComponent<HomeCinemaSong>();
                bool same = tv.Clips != null && tv.Clips.SequenceEqual(clips);
                if (!same)
                {
                    tv.Clips = clips;
                    PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                }
                pending = false;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
#endif
