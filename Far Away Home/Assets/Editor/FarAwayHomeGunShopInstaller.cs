using FarAwayHome.Gameplay;
using Unity.FPS.AI;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
    public static class FarAwayHomeGunShopInstaller
    {
        const string ScenePath = "Assets/Main_Scene.unity";
        const string CharacterPath = "Assets/civilian_girl/Prefabs/civilian_girl.prefab";

        [MenuItem("Tools/Far Away Home/Install NPC Gun Shop + Credits")]
        public static void Install()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("Gun Shop", "Open Assets/Main_Scene.unity and run this command again.", "OK");
                return;
            }

            PlayerWeaponsManager player = Object.FindAnyObjectByType<PlayerWeaponsManager>();
            if (!player) { Debug.LogError("Gun Shop: No FPS player found."); return; }
            if (!player.GetComponent<GunShopWallet>()) Undo.AddComponent<GunShopWallet>(player.gameObject);

            GameObject npc = GameObject.Find("MainHub_GunShop_Nova");
            if (!npc)
            {
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath);
                if (!source) { Debug.LogError("Gun Shop: Missing " + CharacterPath); return; }
                npc = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                Undo.RegisterCreatedObjectUndo(npc, "Create Gun Shop NPC");
                npc.name = "MainHub_GunShop_Nova";
                npc.transform.SetPositionAndRotation(
                    player.transform.position + player.transform.forward * 3.5f + player.transform.right * 2f,
                    Quaternion.LookRotation(-player.transform.forward, Vector3.up));
            }

            GunShopNpc shop = npc.GetComponent<GunShopNpc>();
            if (!shop) shop = Undo.AddComponent<GunShopNpc>(npc);
            if (shop.Stock.Count == 0)
            {
                Add(shop, "Blaster", "Assets/FPS/Prefabs/Weapons/Weapon_Blaster 1.prefab", 100);
                Add(shop, "Shotgun", "Assets/FPS/Prefabs/Weapons/Weapon_Shotgun.prefab", 200);
                Add(shop, "Launcher", "Assets/FPS/Prefabs/Weapons/Weapon_Launcher.prefab", 325);
                Add(shop, "Fireworks Rocket", "Assets/FPS/Prefabs/Weapons/Weapon_FireworksRocket.prefab", 450);
                Add(shop, "Overdrive Blaster", "Assets/FPS/Prefabs/Weapons/Weapon_OverdriveBlaster.prefab", 600);
                Add(shop, "Alien Blaster", "Assets/FPS/Prefabs/Weapons/Weapon_AlienBlaster.prefab", 800);
            }
            EditorUtility.SetDirty(shop);

            // Existing scene enemies receive a reward; the horde's runtime spawns
            // are handled by the shared MainHubEnemyVariant component.
            foreach (EnemyController enemy in Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            {
                if (enemy.gameObject.scene != scene) continue;
                if (!enemy.GetComponent<GunShopEnemyReward>())
                    Undo.AddComponent<GunShopEnemyReward>(enemy.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Gun Shop Installed",
                "Nova is near the player. Press E beside her to buy weapons. Earn credits by killing bots. You can move Nova and adjust her stock/prices in the Inspector.", "OK");
        }

        static void Add(GunShopNpc shop, string name, string path, int price)
        {
            WeaponController weapon = AssetDatabase.LoadAssetAtPath<WeaponController>(path);
            if (!weapon) { Debug.LogWarning("Gun Shop skipped missing weapon: " + path); return; }
            shop.Stock.Add(new GunShopNpc.StockItem { DisplayName = name, WeaponPrefab = weapon, Price = price });
        }
    }
}
