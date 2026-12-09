using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public static class CarrierSuiteLayout
    {
        public const string ResourceName = "CarrierPrivateSuiteLayout";

        [Serializable]
        public sealed class Prop
        {
            public string key;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;
        }

        [Serializable]
        public sealed class Layout
        {
            public List<Prop> props = new();
        }

        public static Transform BuildEditorPreview(Transform ship) =>
            CarrierPrivateSuite.Install(ship, null, applySaved: false, hideHull: false)?.transform;

        public static Layout ReadSaved()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            return asset ? JsonUtility.FromJson<Layout>(asset.text) : new Layout();
        }

        internal static void ApplySaved(Transform suite) => Apply(suite, ReadSaved());

        public static void Apply(Transform suite, Layout layout)
        {
            if (layout?.props == null || layout.props.Count == 0) return;
            var targets = new Dictionary<string, Transform>();
            Visit(suite, "", (key, prop) => targets[key] = prop);
            foreach (var item in layout.props)
            {
                if (item?.key == null || !targets.TryGetValue(item.key, out var prop)) continue;
                prop.SetLocalPositionAndRotation(item.position, item.rotation);
                prop.localScale = item.scale;
            }
        }

        public static Layout Capture(Transform suite)
        {
            var result = new Layout();
            Visit(suite, "", (key, prop) => result.props.Add(new Prop
            {
                key = key, position = prop.localPosition, rotation = prop.localRotation, scale = prop.localScale
            }));
            return result;
        }

        static void Visit(Transform parent, string prefix, Action<string, Transform> action)
        {
            var counts = new Dictionary<string, int>();
            foreach (Transform child in parent)
            {
                if (child.name.StartsWith("Biometric sliding door", StringComparison.Ordinal) ||
                    child.name.StartsWith("Retinal scanner", StringComparison.Ordinal)) continue;
                counts.TryGetValue(child.name, out int index);
                counts[child.name] = index + 1;
                string key = prefix + "/" + child.name + "#" + index;
                action(key, child);
                Visit(child, key, action);
            }
        }
    }
}
