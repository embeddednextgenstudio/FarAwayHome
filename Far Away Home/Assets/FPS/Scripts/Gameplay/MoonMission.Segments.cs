using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        // Keep the campaign, player and checkpoint on Mars. Only transient geometry moves.
        Scene segment;
        static int sequence;
        internal static readonly bool SplitSegments =
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fahSplitMissions") >= 0;

        void BeginSegment(string label)
        {
            district = new GameObject(label).transform;
            district.SetParent(transform, false);
            if (!Application.isPlaying || !SplitSegments) return;
            district.SetParent(null, true);
            segment = SceneManager.CreateScene(label + " #" + ++sequence);
            SceneManager.MoveGameObjectToScene(district.gameObject, segment);
        }

        void ReleaseSegment()
        {
            if (district) district.gameObject.SetActive(false);
            if (segment.IsValid() && segment.isLoaded && gameObject.scene.isLoaded &&
                SceneManager.sceneCount > 1 && SceneManager.UnloadSceneAsync(segment) != null)
            {
                segment = default;
                return;
            }
            segment = default;
            if (district) Destroy(district.gameObject);
        }
    }
}
