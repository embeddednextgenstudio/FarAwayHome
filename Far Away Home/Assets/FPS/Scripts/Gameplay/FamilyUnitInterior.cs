using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay.Social
{
    internal sealed partial class FamilyUnitInterior : MonoBehaviour
    {
        static FamilyUnitInterior Current;
        PlayerCharacterController player;
        Vector3 exterior;
        Quaternion outsideRotation;
        Transform exit;
        Material surfaces, furniture, accent;
        float openedAt;

        internal static void Open(PlayerCharacterController player, Transform door, FamilyChild resident)
        {
            if (Current || !player || player.IsDead || !door) return;
            var room = new GameObject("Family apartment · " + resident.name).AddComponent<FamilyUnitInterior>();
            room.player = player;
            room.exterior = player.transform.position;
            room.outsideRotation = player.transform.rotation;
            room.openedAt = Time.unscaledTime;
            room.Build(resident);
            Current = room;
            room.Teleport(room.exit.position + Vector3.forward * 1.15f, Quaternion.identity);
        }

        void Build(FamilyChild resident)
        {
            // This apartment shell lives in the same scene, below the public world.
            transform.position = new Vector3(3400f, -140f, 800f);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            surfaces = new Material(shader) { color = new Color(.21f,.27f,.32f) };
            furniture = new Material(shader) { color = new Color(.39f,.28f,.21f) };
            accent = new Material(shader) { color = Color.HSVToRGB((resident.unit * .171f) % 1f,.44f,.59f) };
            Box("Apartment floor", new Vector3(0,-.15f,0), new Vector3(6f,.3f,7f), surfaces);
            Box("Left wall", new Vector3(-3f,1.45f,0), new Vector3(.18f,2.9f,7f), surfaces);
            Box("Right wall", new Vector3(3f,1.45f,0), new Vector3(.18f,2.9f,7f), surfaces);
            Box("Rear wall", new Vector3(0,1.45f,3.5f), new Vector3(6f,2.9f,.18f), surfaces);
            Box("Entry wall", new Vector3(0,1.45f,-3.5f), new Vector3(6f,2.9f,.18f), surfaces);
            Box("Ceiling", new Vector3(0,2.97f,0), new Vector3(6f,.14f,7f), surfaces);
            Box("Bed and storage", new Vector3(-1.65f,.31f,1.92f), new Vector3(1.35f,.62f,2.15f), furniture);
            Box("Bedspread", new Vector3(-1.65f,.66f,1.83f), new Vector3(1.29f,.12f,1.63f), accent);
            Box("Writing desk",new Vector3(1.84f,.48f,1.93f),new Vector3(1.55f,.96f,.76f),furniture);
            Box("Entry door",new Vector3(0,1.07f,-3.37f), new Vector3(1.20f,2.14f,.16f),accent);
            exit=new GameObject("Apartment exit").transform;
            exit.SetParent(transform, false);
            exit.localPosition = new Vector3(0f,.055f,-2.55f);
            var lamp = new GameObject("Apartment ceiling light").AddComponent<Light>();
            lamp.transform.SetParent(transform,false);
            lamp.transform.localPosition = new Vector3(0,2.60f,0);
            lamp.color = new Color(1f,.82f,.68f);
            lamp.intensity = 4.1f;
            lamp.range = 8f;
            var plaque = new GameObject("Tenant name").AddComponent<TextMesh>();
            plaque.transform.SetParent(transform,false);
            plaque.transform.localPosition = new Vector3(0,1.7f,3.35f);
            plaque.text = resident.name + " · Apartment";
            plaque.anchor = TextAnchor.MiddleCenter;
            plaque.fontSize = 44;
            plaque.characterSize = .085f;
        }

        void Box(string name, Vector3 point, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(transform,false);
            box.transform.localPosition = point;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        void Update()
        {
            if (!player || player.IsDead || (player.transform.position - transform.position).sqrMagnitude > 50f * 50f)
            { Destroy(gameObject); return; }
            if (SocialWorld.CapturesInput || PhotoMode.IsActive || !exit || Time.unscaledTime - openedAt < .7f || (player.transform.position - exit.position).sqrMagnitude > 8f) return;
            if (Keyboard.current?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonWest.wasPressedThisFrame == true)
            {
                Teleport(exterior, outsideRotation);
                Destroy(gameObject);
            }
        }

        void OnGUI()
        {
            if (!exit || !player || PhotoMode.IsActive || SocialWorld.CapturesInput ||
                (player.transform.position - exit.position).sqrMagnitude > 8f) return;
            GUI.Box(new Rect((Screen.width-250f)*.5f, Screen.height-110f,250f,34f),IsNursery ? "E / X · Return home" : "E / X · Return to the city");
        }

        void Teleport(Vector3 point, Quaternion facing)
        {
            var capsule = player.GetComponent<CharacterController>();
            bool wasEnabled = capsule && capsule.enabled;
            if (capsule) capsule.enabled = false;
            player.transform.SetPositionAndRotation(point, facing);
            player.CharacterVelocity = Vector3.zero;
            if (capsule) capsule.enabled = wasEnabled;
        }

        internal static void ExistingSaveLocation(PlayerCharacterController player, ref Vector3 point, ref Quaternion facing)
        {
            if (!Current || Current.player != player || (point - Current.transform.position).sqrMagnitude > 50f * 50f) return;
            point = Current.exterior;
            facing = Current.outsideRotation;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (surfaces) Destroy(surfaces);
            if (furniture) Destroy(furniture);
            if (accent) Destroy(accent);
        }
    }
}
