using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay.Social
{
    internal sealed partial class FamilyUnitInterior
    {
        const int BassinetsPerRow = 10;
        const float FloorWidth = 23f;
        const float FloorLength = 29f;
        const float MattressTop = .55f;
        bool IsNursery { get; set; }
        internal bool NurseryDistrict { get; private set; }

        internal static FamilyUnitInterior NurseryFor(PlayerCharacterController visitor)
        {
            return Current && Current.IsNursery && Current.player == visitor && visitor &&
                (visitor.transform.position - Current.transform.position).sqrMagnitude < 40f * 40f ? Current : null;
        }

        internal static void OpenNursery(PlayerCharacterController visitor, bool meridian)
        {
            if (Current || !visitor || visitor.IsDead) return;
            var room = new GameObject("Family nursery").AddComponent<FamilyUnitInterior>();
            room.player = visitor;
            room.exterior = visitor.transform.position;
            room.outsideRotation = visitor.transform.rotation;
            room.openedAt = Time.unscaledTime;
            room.IsNursery = true;
            room.NurseryDistrict = meridian;
            room.BuildNursery();
            Current = room;
            room.Teleport(room.exit.position + Vector3.forward * 2.3f, Quaternion.identity);
        }

        internal void LeaveNursery()
        {
            if (!IsNursery || !player) return;
            Teleport(exterior, outsideRotation);
            Destroy(gameObject);
        }

        void BuildNursery()
        {
            // Keep the room under the home so city streaming uses the same district.
            transform.position = new Vector3(exterior.x, Mathf.Min(-140f, exterior.y - 45f), exterior.z);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            surfaces = new Material(shader) { color = new Color(.29f, .41f, .45f) };
            furniture = new Material(shader) { color = new Color(.58f, .40f, .25f) };
            accent = new Material(shader) { color = new Color(.80f, .84f, .76f) };
            float halfWidth = FloorWidth * .5f;
            float halfLength = FloorLength * .5f;
            Box("Nursery floor", new Vector3(0, -.15f, 0), new Vector3(FloorWidth, .3f, FloorLength), surfaces);
            Box("Ceiling", new Vector3(0, 3.72f, 0), new Vector3(FloorWidth, .15f, FloorLength), accent);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Side wall", new Vector3(side * halfWidth, 1.85f, 0), new Vector3(.18f, 3.7f, FloorLength), surfaces);
                Box("End wall", new Vector3(0, 1.85f, side * halfLength), new Vector3(FloorWidth, 3.7f, .18f), surfaces);
                for (int row = 0; row < 4; row++)
                {
                    var lamp = new GameObject("Soft nursery light").AddComponent<Light>();
                    lamp.transform.SetParent(transform, false);
                    lamp.transform.localPosition = new Vector3(side * 5.4f, 3.15f, -10.7f + row * 7.1f);
                    lamp.color = new Color(1f, .88f, .75f);
                    lamp.intensity = 4f;
                    lamp.range = 9.5f;
                    lamp.shadows = LightShadows.None;
                }
            }

            Box("Return door", new Vector3(0, 1.15f, -halfLength + .22f), new Vector3(1.7f, 2.3f, .18f), furniture);
            exit = new GameObject("Nursery exit").transform;
            exit.SetParent(transform, false);
            exit.localPosition = new Vector3(0, .08f, -halfLength + 1.05f);
            AddNurserySign("NURSERY  /  100 BASSINETS", new Vector3(0, 2.48f, halfLength - .15f), Quaternion.identity);
            AddNurserySign("RETURN HOME", new Vector3(0, 2.55f, -halfLength + .43f), Quaternion.Euler(0, 180f, 0));

            for (int side = -1; side <= 1; side += 2)
            {
                Box("Changing counter", new Vector3(side * 6.2f, .47f, -12.65f), new Vector3(3.2f, .94f, .85f), furniture);
                Box("Changing pad", new Vector3(side * 6.2f, 1.01f, -12.65f), new Vector3(1.02f, .14f, .61f), accent);
                AddNurserySign("CHANGING STATION", new Vector3(side * 6.2f, 1.95f, -halfLength + .20f), Quaternion.Euler(0, 180f, 0));
            }

            var cot = Resources.Load<GameObject>("FamilyNursery/NurseryCot");
            for (int i = 0; i < SocialLedger.FamilyLimit; i++)
            {
                Vector3 position = BassinetPosition(i);
                if (cot)
                {
                    var frame = Instantiate(cot, transform, false);
                    frame.name = "Bassinet " + (i + 1).ToString("00");
                    frame.transform.localPosition = position;
                    var obstacle = frame.AddComponent<BoxCollider>();
                    obstacle.center = Vector3.up * .37f;
                    obstacle.size = new Vector3(.80f, .74f, 1.14f);
                    foreach (var renderer in frame.GetComponentsInChildren<Renderer>())
                        renderer.sharedMaterial = furniture;
                }
                else Box("Bassinet " + (i + 1).ToString("00"), position + Vector3.up * .24f,
                    new Vector3(.76f, .48f, 1.12f), furniture);
                Box("Mattress", position + Vector3.up * (MattressTop - .05f), new Vector3(.62f, .10f, .93f), accent);
            }
        }

        static Vector3 BassinetPosition(int index)
        {
            int column = index % BassinetsPerRow;
            float x = (column - 4.5f) * 1.72f + (column < 5 ? -.8f : .8f);
            return new Vector3(x, 0f, -9.7f + (index / BassinetsPerRow) * 2.20f);
        }

        internal void PlaceInfant(Transform infant, int index)
        {
            var local = BassinetPosition(index) + Vector3.up * MattressTop;
            if (infant.localPosition != local) infant.localPosition = local;
        }

        void AddNurserySign(string text, Vector3 position, Quaternion rotation)
        {
            var label = new GameObject(text).AddComponent<TextMesh>();
            label.transform.SetParent(transform, false);
            label.transform.SetLocalPositionAndRotation(position, rotation);
            label.text = text;
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 48;
            label.characterSize = .079f;
            label.color = new Color(.89f, .96f, .95f);
        }
    }
}
