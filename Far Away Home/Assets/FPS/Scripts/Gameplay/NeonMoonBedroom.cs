using System.Collections.Generic;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class NeonMoonBedroom : MonoBehaviour
    {
        const string RoomResource = "NeonMoon/Bedroom";
        const float Scale = .85f;
        const float FloorY = -2.96f;
        static readonly Vector3 SuiteOrigin = new(0f, -465f, 0f);
        static readonly string[] Homes = { "Glass Meridian Player Home", "FAH_ReadyMade_PlayerHome" };
        readonly Dictionary<Transform, Transform> entrances = new();
        readonly Dictionary<string, Material> materials = new();
        FreeRoamSession session;
        PlayerInputHandler input;
        Transform suite, exit;
        Transform selectedEntrance;
        Vector3 returnPosition;
        Quaternion returnRotation;
        float nextScan, nextInteraction;
        bool inSuite, unavailable;
        string notice;

        internal static NeonMoonBedroom Install(FreeRoamSession session)
        {
            var bedroom = session.gameObject.AddComponent<NeonMoonBedroom>();
            bedroom.session = session;
            bedroom.input = session.Player.GetComponent<PlayerInputHandler>();
            return bedroom;
        }

        internal void ExistingSaveLocation(ref Vector3 position, ref Quaternion rotation)
        {
            if (!IsInside(position)) return;
            position = returnPosition;
            rotation = returnRotation;
        }

        bool IsInside(Vector3 position) => inSuite && (position - SuiteOrigin).sqrMagnitude < 24f * 24f;

        void Update()
        {
            var player = session.Player;
            if (!player || !player.isActiveAndEnabled || player.IsDead || player.PickupSeat || unavailable) return;
            Vector3 position = player.transform.position;
            if (inSuite && !IsInside(position))
            {
                inSuite = false;
                if (suite) suite.gameObject.SetActive(false);
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 3f;
                FindEntrances();
            }

            selectedEntrance = null;
            float distance = 1.75f * 1.75f;
            if (!inSuite)
                foreach (var pair in entrances)
                {
                    var anchor = pair.Value;
                    if (!anchor || !anchor.gameObject.activeInHierarchy) continue;
                    float candidate = (position - anchor.position).sqrMagnitude;
                    if (candidate >= distance) continue;
                    distance = candidate;
                    selectedEntrance = anchor;
                }

            if (!input || !input.CanProcessInput() || FieldTerminal.CapturesInput || MarsInvasion.CapturesInput ||
                PhotoMode.CapturesInput || Time.unscaledTime < nextInteraction) return;
            bool pressed = Keyboard.current?.bKey.wasPressedThisFrame == true ||
                Gamepad.current?.rightStickButton.wasPressedThisFrame == true;
            if (!pressed) return;

            if (inSuite && NearExit(position))
            {
                inSuite = false;
                session.TravelOnMars(returnPosition, returnRotation);
                suite.gameObject.SetActive(false);
                InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                nextInteraction = Time.unscaledTime + .45f;
            }
            else if (!inSuite && selectedEntrance && EnsureRoom())
            {
                returnPosition = position;
                returnRotation = player.transform.rotation;
                suite.gameObject.SetActive(true);
                inSuite = true;
                session.TravelOnMars(suite.TransformPoint(new Vector3(-4.85f, FloorY + .06f, 0f)),
                    Quaternion.LookRotation(Vector3.right));
                InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                nextInteraction = Time.unscaledTime + .45f;
            }
        }

        void FindEntrances()
        {
            foreach (string name in Homes)
            {
                var home = GameObject.Find(name);
                if (!home || entrances.ContainsKey(home.transform)) continue;
                var computer = home.GetComponentInChildren<HomeCompanionComputer>(true);
                var point = computer ? computer.ArrivalPoint : null;
                if (point) entrances.Add(home.transform, point);
            }
        }

        bool EnsureRoom()
        {
            if (suite) return true;
            var template = Resources.Load<GameObject>(RoomResource);
            if (!template || !Shader.Find("Universal Render Pipeline/Lit"))
            {
                unavailable = true;
                notice = "Neon Moon Bedroom could not load.";
                return false;
            }

            suite = new GameObject("Neon Moon Bedroom · player home extension").transform;
            suite.SetParent(transform, true);
            suite.position = SuiteOrigin;
            suite.localScale = Vector3.one * Scale;
            var model = Instantiate(template, suite, false);
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = RoomMaterial(renderer.name, slots[i] ? slots[i].name : "");
                renderer.sharedMaterials = slots;
            }

            Collision("Floor", new Vector3(0f, FloorY - .18f, 0f), new Vector3(12f, .36f, 10.2f));
            Collision("Roof", new Vector3(0, 3.14f, 0), new Vector3(12f, .22f, 10.2f));
            Collision("Window limit", new Vector3(0, .05f, -5.1f), new Vector3(12f, 6.2f, .16f));
            Collision("Side wall", new Vector3(0, .05f, 5.1f), new Vector3(12f, 6.2f, .16f));
            Collision("Headboard wall", new Vector3(6.02f, .05f, 0f), new Vector3(.16f, 6.2f, 10.2f));
            var mattress = Collision("Bed", new Vector3(1.3f, -2.32f, 0f), new Vector3(8.8f, 1.3f, 6.15f));
            mattress.gameObject.tag = "bed";
            Collision("Left end table", new Vector3(5.36f, -2.29f, -4.28f), new Vector3(1.25f, 1.25f, 1.2f));
            Collision("Right end table", new Vector3(5.36f, -2.29f, 4.28f), new Vector3(1.25f, 1.25f, 1.2f));
            var rear = new GameObject("Suite entrance wall");
            rear.transform.SetParent(suite, false);
            rear.transform.localPosition = new Vector3(-5.98f, .05f, 0);
            var block = rear.AddComponent<BoxCollider>();
            block.size = new Vector3(.17f, 6.2f, 10.2f);
            BoxVisual("Entrance wall finish", new Vector3(-5.99f, .05f, 0), new Vector3(.14f, 6.2f, 10.2f),
                RoomMaterial("Structure", "Wall"));
            BoxVisual("Return door frame", new Vector3(-5.86f, -1.51f, 0), new Vector3(.13f, 2.65f, 1.72f),
                RoomMaterial("Structure", "Panel Emission"));
            BoxVisual("Return door", new Vector3(-5.77f, -1.51f, 0), new Vector3(.11f, 2.47f, 1.51f),
                RoomMaterial("Structure", "Wood Panelling"));
            HangPrint("Brushwork", "Painterly brushwork study with Pchan's painting", -2.65f);
            HangPrint("StillLife", "Still life, Based on Heather's artwork", 2.65f);
            exit = new GameObject("Return to player home").transform;
            exit.SetParent(suite, false);
            exit.localPosition = new Vector3(-5.15f, FloorY, 0f);

            PointLight(new Vector3(0, 1.35f, 0), new Color(.69f, .67f, 1f), 3.7f, 9f);
            PointLight(new Vector3(4.25f, -.8f, 0), new Color(1f, .25f, .52f), 2.4f, 6f);
            PointLight(new Vector3(-4.3f, -.7f, .2f), new Color(.49f, .70f, 1f), 1.7f, 4.5f);
            return true;
        }

        void HangPrint(string asset, string title, float offset)
        {
            var artwork = Resources.Load<Texture2D>("HomeGallery/" + asset);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!artwork || !shader) return;
            var print = new Material(shader) { name = title + " · Omar Faruq Tawsif" };
            print.SetTexture("_BaseMap", artwork);
            materials.Add("Gallery/" + asset, print);
            const float width = 1.82f;
            float height = width * artwork.height / artwork.width;
            var frame = RoomMaterial("Gallery frame", "Graphite");
            frame.color = new Color(.055f, .041f, .063f);
            BoxVisual(title + " · frame", new Vector3(-5.87f, -.8f, offset),
                new Vector3(.085f, height + .13f, width + .13f), frame);
            var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.name = title;
            panel.transform.SetParent(suite, false);
            panel.transform.SetLocalPositionAndRotation(new Vector3(-5.82f, -.8f, offset), Quaternion.Euler(0f, -90f, 0f));
            panel.transform.localScale = new Vector3(width, height, 1f);
            panel.GetComponent<Collider>().enabled = false;
            panel.GetComponent<Renderer>().sharedMaterial = print;
        }

        Material RoomMaterial(string part, string slot)
        {
            string key = part + "/" + slot;
            if (materials.TryGetValue(key, out var existing)) return existing;
            bool backdrop = part == "Background";
            var shader = Shader.Find(backdrop ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader) { name = "Neon Moon · " + slot };
            string baseTexture = part switch
            {
                "Background" => "City",
                "Structure" => slot == "Window" ? null : "Structure_Diffuse",
                "Bed" => "Bed_Diffuse",
                "Mattress" => "Mattress_Diffuse",
                "Pillows" => "Pillows_Diffuse",
                "Sheet" => "Sheet_Diffuse",
                "Top Sheet" => "Top_Sheet_Diffuse",
                "Carpet" => "Carpet_Diffuse",
                "Book" => "Book_Diffuse",
                "End Tables" => "End_Table_Diffuse",
                "Moon" => "Moon_Diffuse",
                "Painting" => "Painting_Diffuse",
                "Left Pot" => "Left_Pot_Diffuse",
                "Right Pot" => "Right_Pot_Diffuse",
                "Left Pot Plant" => "Left_Pot_Plant_Diffuse",
                "Right Pot Plant" => "Right_Pot_Plant_Diffuse",
                _ => null
            };
            if (baseTexture != null)
            {
                var texture = Resources.Load<Texture2D>("NeonMoon/" + baseTexture);
                if (texture) material.SetTexture("_BaseMap", texture);
            }
            else material.color = new Color(.18f, .135f, .22f);
            if (!backdrop) material.SetFloat("_Smoothness", .22f);

            if (part == "Structure" && slot == "Window")
            {
                material.color = new Color(.30f, .43f, .70f, .16f);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetShaderPassEnabled("ShadowCaster", false);
            }
            else if (slot.Contains("Emission") || slot.Contains("Lamp") || slot.Contains("Underlamp") || slot == "Hanging Lights")
            {
                string emission = part switch
                {
                    "Structure" => "Structure_Emission",
                    "Lights" => "Hanging_Light_Emission",
                    "Bed Lamps" => "Bed_Side_Lamp_Emission",
                    "End Tables" => "End_Table_Emission",
                    "Moon" => "Moon_Emission",
                    _ => null
                };
                if (emission != null)
                {
                    var texture = Resources.Load<Texture2D>("NeonMoon/" + emission);
                    if (texture) material.SetTexture("_EmissionMap", texture);
                }
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(1.7f, .62f, 1.37f));
            }

            materials.Add(key, material);
            return material;
        }

        BoxCollider Collision(string label, Vector3 localCenter, Vector3 size)
        {
            var chunk = new GameObject(label);
            chunk.transform.SetParent(suite, false);
            chunk.transform.localPosition = localCenter;
            var collider = chunk.AddComponent<BoxCollider>();
            collider.size = size;
            return collider;
        }

        void BoxVisual(string label, Vector3 center, Vector3 scale, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = label;
            box.transform.SetParent(suite, false);
            box.transform.localPosition = center;
            box.transform.localScale = scale;
            box.GetComponent<Collider>().enabled = false;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        void PointLight(Vector3 position, Color color, float intensity, float range)
        {
            var fixture = new GameObject("Suite light").AddComponent<Light>();
            fixture.transform.SetParent(suite, false);
            fixture.transform.localPosition = position;
            fixture.type = LightType.Point;
            fixture.color = color;
            fixture.intensity = intensity;
            fixture.range = range;
            fixture.shadows = LightShadows.None;
        }

        bool NearExit(Vector3 position) => exit && (exit.position - position).sqrMagnitude < 2.25f;

        void OnGUI()
        {
            if (!session || !session.Player || !session.Player.isActiveAndEnabled || session.Player.IsDead ||
                FieldTerminal.CapturesInput || MarsInvasion.CapturesInput || PhotoMode.CapturesInput) return;
            string cue = inSuite && NearExit(session.Player.transform.position) ? "Return home" :
                !inSuite && selectedEntrance ? (notice ?? "Neon Moon Bedroom") : null;
            if (cue == null) return;
            string key = Gamepad.current != null ? "Right stick" : "B";
            GUI.Box(new Rect((Screen.width - 290f) * .5f, Screen.height * .76f, 290f, 37f), key + "  ·  " + cue);
        }

        void OnDestroy()
        {
            foreach (var material in materials.Values)
                if (material) Destroy(material);
        }
    }
}
