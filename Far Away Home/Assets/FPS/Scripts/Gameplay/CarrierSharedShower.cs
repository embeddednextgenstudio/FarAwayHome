using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierSharedShower : MonoBehaviour
    {
        static readonly Vector3 OriginalTray = new(3.46f, .033203125f, 4.2703133f);
        static readonly Vector3 OriginalHead = new(3.46f, 2.3583984f, 5.1609383f);
        Material glass;

        internal static void Install(Transform ship)
        {
            var room = ship.Find("Hygiene");
            if (!room || room.GetComponentInChildren<CarrierSharedShower>()) return;
            var oldTray = room.Find("Shower tray");
            var flooring = room.Find("Room flooring");
            var valve = room.Find("Shower valve housing");
            if (!oldTray || !flooring || !valve) return;
            var deck = flooring.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var trim = valve.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            if (!deck || !trim) return;

            var cabin = new GameObject("Shared walk-in shower").AddComponent<CarrierSharedShower>();
            cabin.transform.SetParent(room, false);
            cabin.Build(deck, trim);
            var position = oldTray.localPosition;
            var rotation = oldTray.localRotation;
            var head = room.Find("Shower head");
            if ((position - OriginalTray).sqrMagnitude < .000001f &&
                Quaternion.Angle(rotation, Quaternion.identity) < .01f && head)
            {
                // Older layouts were edited by moving the visible head in the scene.
                position += Vector3.ProjectOnPlane(head.localPosition - OriginalHead, Vector3.up);
            }

            // The authored tray is the placement anchor. Its tiny prefab mesh is replaced
            // by the walk-in pan and screen, preserving the saved room-space pose.
            cabin.transform.SetLocalPositionAndRotation(position - rotation * OriginalTray, rotation);
            oldTray.gameObject.SetActive(false);
        }

        void Build(Material deck, Material trim)
        {
            // The existing privacy partition, hull and aft wall enclose three sides.
            // Keep the left side of the front open for a 1.12 m walk-in entrance.
            Slab("Low shower pan", new Vector3(3.55f, .033f, 4.38f), new Vector3(2.30f, .028f, 2.46f), deck);
            Slab("Drain grate", new Vector3(3.88f, .051f, 4.82f), new Vector3(.35f, .008f, .22f), trim, false);

            glass = HomeCompanionShower.TransparentMaterial(trim.shader, "Shared shower glass");
            glass.SetColor("_BaseColor", new Color(.57f, .79f, .84f, .24f));
            glass.SetFloat("_Smoothness", .84f);

            const float front = 3.16f;
            Slab("Full-height glass screen", new Vector3(4.12f, 1.16f, front), new Vector3(1.16f, 2.20f, .035f), glass)
                .shadowCastingMode = ShadowCastingMode.Off;
            Slab("Glass screen leading post", new Vector3(3.52f, 1.17f, front), new Vector3(.055f, 2.29f, .06f), trim);
            Slab("Glass screen upper rail", new Vector3(4.12f, 2.28f, front), new Vector3(1.20f, .047f, .06f), trim);
            Slab("Glass screen lower rail", new Vector3(4.12f, .06f, front), new Vector3(1.20f, .035f, .06f), trim);
        }

        MeshRenderer Slab(string label, Vector3 position, Vector3 size, Material material, bool solid = true)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = label;
            piece.transform.SetParent(transform, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = size;
            piece.GetComponent<BoxCollider>().enabled = solid;
            var renderer = piece.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        void OnDestroy()
        {
            if (!glass) return;
            if (Application.isPlaying) Destroy(glass);
            else DestroyImmediate(glass);
        }
    }
}
