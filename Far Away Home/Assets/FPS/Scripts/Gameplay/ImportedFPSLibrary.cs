using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.FPS.Game;

namespace FarAwayHome.Gameplay
{
    // Presentation only. Inventory IDs, damage, ammo and save data remain owned by WeaponController.
    public sealed class ImportedFPSLibrary : MonoBehaviour
    {
        public GameObject Model;
        public AnimationClip Idle, Fire, Reload, Draw, Holster;
        float nextScan;
        bool credits;
        Vector2 creditsScroll;
        public void ShowCredits() => credits=true;
        // Imported animation packages may contain their authoring camera.
        // Preserve its animated transform, but never let a weapon render a game view.
        internal static void RemoveAuthoringCameras(GameObject model)
        {
            foreach(var camera in model.GetComponentsInChildren<Camera>(true))
            {
                camera.enabled=false;
                if(camera.CompareTag("MainCamera"))camera.tag="Untagged";
                foreach(var behaviour in camera.GetComponents<Behaviour>())
                    if(behaviour && behaviour.GetType().Name=="UniversalAdditionalCameraData")Destroy(behaviour);
                Destroy(camera);
            }
            foreach(var listener in model.GetComponentsInChildren<AudioListener>(true))
            {
                listener.enabled=false;
                Destroy(listener);
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
            Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }
        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.name.Contains("Main") || FindFirstObjectByType<ImportedFPSLibrary>()) return;
            var prefab = Resources.Load<GameObject>("ImportedFPSLibrary");
            if (prefab) Instantiate(prefab).name = "Imported FPS weapon presentation";
        }
        void Update()
        {
            if (Time.unscaledTime < nextScan || !Model) return;
            nextScan = Time.unscaledTime + 1.5f;
            foreach (var weapon in FindObjectsByType<WeaponController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!weapon.isActiveAndEnabled || !weapon.Owner || !weapon.WeaponRoot || weapon.GetComponent<ImportedFPSWeapon>()) continue;
                if (weapon.UsesCleanPresentation && !weapon.Owner.GetComponent<Unity.FPS.Gameplay.PlayerWeaponsManager>()) continue;
                // Character weapons only: leave turrets, vehicles and pickups intact.
                if (!weapon.Owner.GetComponentInChildren<Animator>() &&
                    !weapon.Owner.GetComponent<Unity.FPS.Gameplay.PlayerWeaponsManager>()) continue;
                var view = weapon.gameObject.AddComponent<ImportedFPSWeapon>();
                view.Initialize(this, weapon);
            }
            foreach(var guard in FindObjectsByType<MainHubGuard>(FindObjectsSortMode.None))
            {
                if(guard.GetComponent<ImportedFPSWorldGun>())continue;
                var body=guard.GetComponentInChildren<Animator>();
                if(body && body.isHuman)
                    guard.gameObject.AddComponent<ImportedFPSWorldGun>().Initialize(this,guard.gameObject,body,null,guard);
            }
        }
        void OnGUI()
        {
            if (Time.timeScale > .01f) { credits = false; return; }
            if(PhotoMode.CapturesInput)return;
            var old = GUI.matrix;
            float scale = Mathf.Clamp(Screen.height / 900f, .65f, 2f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float w = Screen.width / scale, h = Screen.height / scale;
            if (GUI.Button(new Rect(20, h-60, 190, 40), "Asset credits")) credits = !credits;
            if (credits)
            {
                var area = new Rect((w-740)/2, (h-440)/2, 740, 440);
                GUI.Box(area, "FAR AWAY HOME · ASSET CREDITS");
                var style = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
                GUILayout.BeginArea(new Rect(area.x+24,area.y+50,692,320));
                creditsScroll=GUILayout.BeginScrollView(creditsScroll);
                GUILayout.Label(
                    "\"fps arms\" (https://skfb.ly/6R6yX) by DJMaesen is licensed under Creative Commons Attribution (http://creativecommons.org/licenses/by/4.0/).\n\n"+
                    "\"M4 - FPS Weapon Animations Pack (v.1)\" (https://skfb.ly/pNQJN) by BarcodeGames is licensed under Creative Commons Attribution (http://creativecommons.org/licenses/by/4.0/).\n\n"+
                    "Adaptations: Unity URP materials, camera alignment and animation integration.\n\n"+
                    "Music clips: Claudia by anabology\nhttps://claudia.gallery/use/\n\n"+
                    (Resources.Load<TextAsset>("CommunityEnvironmentCredits")?.text??"") + "\n\n" + (Resources.Load<TextAsset>("CommunityCharacterCredits")?.text??"") + "\n\n" + (Resources.Load<TextAsset>("WorldAdditionCredits")?.text??"") + "\n\n" + (Resources.Load<TextAsset>("WorldAdditions/InvasionCarrier/Attribution")?.text??""), style);
                GUILayout.EndScrollView();GUILayout.EndArea();
                if (GUI.Button(new Rect(area.x+285,area.y+385,170,35), "Close")) credits=false;
            }
            GUI.matrix = old;
        }
    }
}
