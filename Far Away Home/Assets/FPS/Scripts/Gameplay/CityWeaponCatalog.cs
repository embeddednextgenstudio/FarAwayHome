using System;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class CityWeaponCatalog : ScriptableObject
    {
        [Serializable] struct LegacyWeapon
        {
            public string Id;
            public WeaponController Prefab;
            public int ReplacementIndex;
        }

        [SerializeField] FreeRoamSession.WeaponEntry[] weapons;
        [SerializeField] LegacyWeapon[] legacyWeapons;
        static CityWeaponCatalog current;
        internal static CityWeaponCatalog Current => current ? current : current = Resources.Load<CityWeaponCatalog>("CityWeaponCatalog");
        internal WeaponController StartingSidearm => weapons[0].Prefab;
        internal WeaponController MissionCarbine => weapons[1].Prefab;
        internal WeaponController StreetRocketLauncher => Array.Find(weapons,
            entry => entry.Id == "77cb789e43fe4f08907959fbcf6add0e").Prefab;
        public System.Collections.Generic.IReadOnlyList<FreeRoamSession.WeaponEntry> Weapons => weapons;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ConfigureEnemyLoadouts() => Unity.FPS.AI.EnemyController.ReplaceAuthoredWeapon = ReplaceEnemyWeapon;

        static WeaponController ReplaceEnemyWeapon(WeaponController original)
        {
            var catalog = Current;
            if (!catalog || original.UsesCleanPresentation) return original;
            var prefab = catalog.Resolve(original);
            if (!prefab) return original;

            var replacement = Instantiate(prefab, original.transform.parent);
            replacement.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
            replacement.Owner = original.Owner;
            replacement.SourcePrefab = prefab.gameObject;
            FAHArmoryPresentation.ApplyAudio(replacement);
            FAHArmoryPresentation.PrepareCleanWeapon(replacement);
            replacement.ShowWeapon(true);
            if (original.WeaponRoot && original.WeaponRoot.transform.IsChildOf(original.transform))
                original.ShowWeapon(false);
            original.enabled = false;
            return replacement;
        }

        internal bool IsRetired(string id) => Array.Exists(legacyWeapons, entry => entry.Id == id);

        internal WeaponController Resolve(WeaponController prefab)
        {
            if (!prefab || prefab.UsesCleanPresentation) return prefab;
            foreach (var legacy in legacyWeapons)
                if (legacy.Prefab == prefab)
                    return weapons[legacy.ReplacementIndex].Prefab;
            foreach (var legacy in legacyWeapons)
                if (legacy.Prefab && legacy.Prefab.WeaponName == prefab.WeaponName)
                    return weapons[legacy.ReplacementIndex].Prefab;
            return weapons[1].Prefab;
        }
    }
}
