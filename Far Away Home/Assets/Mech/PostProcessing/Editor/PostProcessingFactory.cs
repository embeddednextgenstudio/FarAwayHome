using UnityEngine;
using UnityEngine.PostProcessing;
using System.IO;

namespace UnityEditor.PostProcessing
{
    public class PostProcessingFactory
    {
        [MenuItem("Assets/Create/Post-Processing Profile", priority = 201)]
        static void MenuCreatePostProcessingProfile()
        {
            // Unity 6: avoid obsolete EndNameEditAction/instance-ID callback.
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Legacy Post-Processing Profile",
                "New Post-Processing Profile", "asset",
                "Choose a location for the legacy post-processing profile.");
            if (string.IsNullOrEmpty(path)) return;
            PostProcessingProfile profile = CreatePostProcessingProfileAtPath(path);
            ProjectWindowUtil.ShowCreatedAsset(profile);
        }

        internal static PostProcessingProfile CreatePostProcessingProfileAtPath(string path)
        {
            var profile = ScriptableObject.CreateInstance<PostProcessingProfile>();
            profile.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }
    }
}
