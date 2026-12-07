using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        const string EarthScenePath = "Assets/Earth.unity";
        AsyncOperation earthSceneLoad;
        CameraClearFlags landingOrbitClear;

        IEnumerator<object> BuildEarthSurface()
        {
            while (earthSceneLoad != null) yield return null;

            var landingRoot = lunarRoot;
            var load = SceneManager.LoadSceneAsync(EarthScenePath, LoadSceneMode.Additive);
            if (load == null)
                throw new System.InvalidOperationException("Earth is missing from Unity's build scene list.");

            earthSceneLoad = load;
            load.completed += _ =>
            {
                if (earthSceneLoad == load) earthSceneLoad = null;
                if (landingRoot && lunarRoot == landingRoot) return;
                var abandoned = SceneManager.GetSceneByPath(EarthScenePath);
                if (abandoned.IsValid() && abandoned.isLoaded) UnloadEarthSource(abandoned);
            };
            while (!load.isDone) yield return null;

            var source = SceneManager.GetSceneByPath(EarthScenePath);
            var roots = source.GetRootGameObjects();
            var district = System.Array.Find(roots, root => root.name == "Earth Landing District");
            var deck = district ? district.transform.Find("Jet Landing Deck/Collision") : null;
            if (!deck || !deck.TryGetComponent(out earthLandingDeck))
            {
                UnloadEarthSource(source);
                throw new System.InvalidOperationException("Earth landing deck is missing its box collider.");
            }

            var offset = LunarTouchdown - deck.position;
            offset.y = LunarSite.y - (deck.position.y + earthLandingDeck.center.y + earthLandingDeck.size.y * .5f);
            foreach (var root in roots)
            {
                if (root.GetComponent<Camera>() || root.GetComponent<Light>()) continue;
                SceneManager.MoveGameObjectToScene(root, lunarScene);
                root.transform.SetParent(landingRoot.transform, true);
                root.transform.position += offset;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    renderer.gameObject.layer = OrbitalLayer;
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                    light.cullingMask = 1 << OrbitalLayer;
            }

            UnloadEarthSource(source);
            LunarLight("Earth sunlight", new Vector3(43f, -37f, 0f), new Color(1f, .97f, .88f), 1.8f);
            LunarLight("Earth sky fill", new Vector3(28f, 143f, 0f), new Color(.55f, .68f, .91f), .55f);
        }

        void UnloadEarthSource(Scene source)
        {
            var unload = SceneManager.UnloadSceneAsync(source);
            earthSceneLoad = unload;
            if (unload != null) unload.completed += _ =>
            {
                if (earthSceneLoad == unload) earthSceneLoad = null;
            };
        }

        static void ApplyEarthSky(Camera view)
        {
            if (!view) return;
            view.backgroundColor = new Color(.37f, .58f, .80f);
            view.clearFlags = CameraClearFlags.SolidColor;
        }
    }
}
