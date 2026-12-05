using System;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed class HomeFoodStation : MonoBehaviour
    {
        internal FreeRoamShop Shop;
        const float RangeSquared = 10.5f;
        static HomeFoodStation opened;
        internal static bool CapturesInput => opened;
        Transform plot, crops;
        Material fridgeMaterial;
        bool fridgeChecked;
        Material soilMaterial, greensMaterial, fruitMaterial;
        float nextSurvey, statusUntil, prepareStarted;
        int recipe, successes, misses;
        bool preparing;
        string status;
        Vector2 scroll;

        static readonly (string Output, string[] Inputs)[] Recipes =
        {
            (FreeRoamEconomy.Salad, new[] { FreeRoamEconomy.Greens, FreeRoamEconomy.Fruit }),
            (FreeRoamEconomy.FruitBowl, new[] { FreeRoamEconomy.Fruit, FreeRoamEconomy.Fruit }),
            (FreeRoamEconomy.Stew, new[] { FreeRoamEconomy.Greens, FreeRoamEconomy.Greens })
        };

        PlayerCharacterController Player => Shop ? Shop.Player : null;
        bool NearKitchen => Player && (Player.transform.position - transform.position).sqrMagnitude <= RangeSquared;
        bool NearPlot => Player && plot && (Player.transform.position - plot.position).sqrMagnitude <= RangeSquared;
        string Fridge => transform.position.x > 500f ? "kitchen:meridian" : "kitchen:helix";

        void Update()
        {
            var economy = FreeRoamEconomy.Instance;
            if (!Player || Player.IsDead || !economy)
            {
                if (opened == this) Close();
                return;
            }
            if (!fridgeChecked && NearKitchen) PlaceFridge();
            if (!plot && Time.time >= nextSurvey)
            {
                nextSurvey = Time.time + 4f;
                if ((Player.transform.position - transform.position).sqrMagnitude < 65f * 65f) TryPlacePlot();
            }
            if (crops && crops.gameObject.activeSelf != economy.CanHarvest) crops.gameObject.SetActive(economy.CanHarvest);
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (opened == this)
            {
                if (!NearKitchen || keys?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
                { Close(); return; }
                if (preparing && (keys?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true))
                    PrepAction(economy);
                else if (!preparing && pad != null)
                {
                    if (pad.dpad.up.wasPressedThisFrame) recipe = (recipe + Recipes.Length - 1) % Recipes.Length;
                    if (pad.dpad.down.wasPressedThisFrame) recipe = (recipe + 1) % Recipes.Length;
                    if (pad.buttonSouth.wasPressedThisFrame) BeginRecipe(economy, recipe);
                }
                return;
            }
            if (opened || (!NearKitchen && !NearPlot) || !Player.isActiveAndEnabled || Time.timeScale <= 0f ||
                !Player.GetComponent<PlayerInputHandler>().CanProcessInput() || Player.GetComponent<PlayerInputHandler>().ActivityCapturesInput)
                return;
            bool interact = keys?.eKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true;
            if (!interact) return;
            if (NearPlot && (!NearKitchen || (Player.transform.position - plot.position).sqrMagnitude <
                (Player.transform.position - transform.position).sqrMagnitude))
            {
                Show(!economy.CanHarvest ? "The garden regrows tomorrow." :
                    economy.Harvest() ? "Picked two fruit and two greens. They are in your backpack." :
                    "Leave room for four food items in your backpack.");
                return;
            }
            opened = this;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Close()
        {
            opened = null;
            preparing = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Show(string value)
        {
            status = value;
            statusUntil = Time.unscaledTime + 4f;
        }

        bool InKitchen(FieldTerminal.InventoryItem item) => string.IsNullOrEmpty(item.Holder) || item.Holder == Fridge;

        FieldTerminal.InventoryItem[] Ingredients(FreeRoamEconomy economy, int selection)
        {
            var stock = economy.Data.inventory.Where(InKitchen).ToList();
            var matches = new FieldTerminal.InventoryItem[Recipes[selection].Inputs.Length];
            for (int i = 0; i < matches.Length; i++)
            {
                var id = Recipes[selection].Inputs[i];
                var match = stock.Find(item => item.Item == id);
                if (match == null) return null;
                matches[i] = match;
                stock.Remove(match);
            }
            return matches;
        }

        void BeginRecipe(FreeRoamEconomy economy, int selection)
        {
            if (Ingredients(economy, selection) == null)
            { Show("Bring the ingredients from your garden or fridge."); return; }
            recipe = selection;
            preparing = true;
            successes = misses = 0;
            prepareStarted = Time.unscaledTime;
        }

        float Timing => Mathf.PingPong((Time.unscaledTime - prepareStarted) * (.83f + recipe * .13f), 1f);

        void PrepAction(FreeRoamEconomy economy)
        {
            if (!preparing) return;
            if (Mathf.Abs(Timing - .54f) > .14f)
            {
                misses++;
                Show("Off beat · Watch the highlighted zone.");
                if (misses >= 3) { preparing = false; Show("Prep interrupted. The ingredients are still available."); }
                return;
            }
            prepareStarted = Time.unscaledTime;
            if (++successes < 3) return;
            var ingredients = Ingredients(economy, recipe);
            if (ingredients == null) { preparing = false; Show("The ingredients are no longer here."); return; }
            foreach (var item in ingredients) economy.Data.inventory.Remove(item);
            var result = Recipes[recipe].Output;
            economy.Data.inventory.Add(new FieldTerminal.InventoryItem { Item = result, Holder = Fridge });
            preparing = false;
            economy.Commit();
            Show(FreeRoamEconomy.FoodName(result) + " is ready in the fridge.");
        }

        bool CanChill(FieldTerminal.InventoryItem item) => FreeRoamEconomy.IsKitchenFood(item.Item) || item.Item == FreeRoamEconomy.Milk;

        void OnGUI()
        {
            var economy = FreeRoamEconomy.Instance;
            if (!economy || !Player || Player.IsDead || PhotoMode.IsActive) return;
            if (opened == this)
            {
                float width = Mathf.Min(570, Screen.width - 28f);
                var area = new Rect((Screen.width - width) * .5f, Mathf.Max(16f, (Screen.height - 520f) * .5f), width,
                    Mathf.Min(Screen.height - 32f, 520f));
                GUI.Box(area, "");
                GUILayout.BeginArea(new Rect(area.x + 16, area.y + 10, area.width - 32f, area.height - 19f));
                GUILayout.Label("KITCHEN & FRIDGE");
                if (preparing)
                {
                    GUILayout.Label(FreeRoamEconomy.FoodName(Recipes[recipe].Output) + " · Steps " + successes + " / 3");
                    var bar = GUILayoutUtility.GetRect(280f, 24f, GUILayout.ExpandWidth(true));
                    GUI.Box(bar, "");
                    var previous = GUI.color;
                    GUI.color = new Color(.19f,.70f,.46f);
                    GUI.DrawTexture(new Rect(bar.x + bar.width * .40f, bar.y + 4f, bar.width * .28f, 15f), Texture2D.whiteTexture);
                    GUI.color = previous;
                    GUI.DrawTexture(new Rect(bar.x + Timing * (bar.width - 4f), bar.y + 2f, 4f, 20f), Texture2D.whiteTexture);
                    if (GUILayout.Button("Prep on the beat · Space / A")) PrepAction(economy);
                }
                else
                {
                    for (int i = 0; i < Recipes.Length; i++)
                    {
                        var available = GUI.enabled;
                        GUI.enabled = Ingredients(economy, i) != null;
                        if (GUILayout.Button((recipe == i ? "› " : "") + FreeRoamEconomy.FoodName(Recipes[i].Output) + " · " +
                            string.Join(" + ", Recipes[i].Inputs.Select(FreeRoamEconomy.FoodName))))
                            BeginRecipe(economy, i);
                        GUI.enabled = available;
                    }
                    if (GUILayout.Button("Chill backpack produce, meals and milk"))
                    {
                        foreach (var item in economy.Data.inventory)
                            if (string.IsNullOrEmpty(item.Holder) && CanChill(item)) item.Holder = Fridge;
                        economy.Commit();
                    }
                    scroll = GUILayout.BeginScrollView(scroll);
                    foreach (var item in economy.Data.inventory.Where(x => x.Holder == Fridge && CanChill(x)).ToArray())
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label(FreeRoamEconomy.FoodName(item.Item));
                        if (GUILayout.Button("Take"))
                        {
                            if (economy.CanAddToBackpack(item.Item)) { item.Holder = null; economy.Commit(); }
                            else Show(FreeRoamEconomy.FoodLimitMessage);
                        }
                        if (FreeRoamEconomy.IsPrepared(item.Item) && GUILayout.Button("Serve family"))
                        {
                            economy.Data.inventory.Remove(item);
                            economy.FeedHousehold(item.Item, Player.GetComponent<Health>());
                            Social.SocialWorld.Instance?.RecordFamilyMeal();
                            economy.Commit();
                            Show("Meal shared with your household.");
                        }
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.EndScrollView();
                }
                if (Time.unscaledTime < statusUntil) GUILayout.Label(status);
                if (GUILayout.Button("Close · Esc / B")) Close();
                GUILayout.EndArea();
                return;
            }
            if (opened || FieldTerminal.CapturesInput || Social.SocialWorld.CapturesInput || HomeCompanionComputer.CapturesInput) return;
            if (!NearKitchen && !NearPlot) return;
            string prompt = Time.unscaledTime < statusUntil ? status : NearPlot ?
                (economy.CanHarvest ? "E / X · Harvest fruit and greens" : "Garden · Regrows tomorrow") : "E / X · Kitchen and fridge";
            GUI.Box(new Rect((Screen.width - 430f) * .5f, Screen.height - 155f, 430f, 38f), prompt);
        }

        void PlaceFridge()
        {
            fridgeChecked = true;
            var kitchen = transform.parent;
            if (!kitchen || kitchen.GetComponentsInChildren<Transform>().Any(t => t.name.IndexOf("fridge", StringComparison.OrdinalIgnoreCase) >= 0))
                return;
            foreach (var side in new[] { transform.right, -transform.right, transform.forward })
            {
                var position = transform.position + side * 1.38f;
                if (!Physics.Raycast(position + Vector3.up, Vector3.down, out var foot, 3.5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    Mathf.Abs(foot.point.y - transform.position.y) > 1.4f ||
                    Physics.CheckBox(foot.point + Vector3.up * .93f, new Vector3(.34f,.86f,.34f), transform.rotation,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                var fridge = new GameObject("Kitchen fridge").transform;
                fridge.SetParent(transform, true);
                fridge.SetPositionAndRotation(foot.point, transform.rotation);
                fridgeMaterial = Paint(new Color(.59f,.64f,.65f));
                Part(fridge, "Fridge body", new Vector3(0,.87f,0), new Vector3(.70f,1.74f,.70f), fridgeMaterial, PrimitiveType.Cube);
                Part(fridge, "Freezer compartment", new Vector3(0,1.48f,.353f), new Vector3(.64f,.46f,.05f), fridgeMaterial, PrimitiveType.Cube);
                Part(fridge, "Fridge handle", new Vector3(.22f,.89f,.398f), new Vector3(.045f,.32f,.07f), fridgeMaterial, PrimitiveType.Cube);
                return;
            }
        }

        void TryPlacePlot()
        {
            for (int ring = 0; ring < 5; ring++)
            for (int dir = 0; dir < 12; dir++)
            {
                Vector3 offset = Quaternion.Euler(0, 30f * dir, 0) * Vector3.forward * (4.5f + ring * 3.5f);
                var query = transform.position + offset;
                if (!Physics.Raycast(query + Vector3.up * 3f, Vector3.down, out var foot, 6f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    foot.normal.y < .84f || Mathf.Abs(foot.point.y - transform.position.y) > 2.1f) continue;
                if (Physics.Raycast(foot.point + Vector3.up * .15f, Vector3.up, 7f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    Physics.CheckBox(foot.point + Vector3.up * .5f, new Vector3(1.3f,.40f,.8f), Quaternion.identity,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                BuildPlot(foot.point);
                return;
            }
        }

        void BuildPlot(Vector3 point)
        {
            plot = new GameObject("Home garden · daily produce").transform;
            plot.SetParent(transform, true);
            plot.position = point;
            soilMaterial = Paint(new Color(.24f,.13f,.09f));
            greensMaterial = Paint(new Color(.24f,.52f,.25f));
            fruitMaterial = Paint(new Color(.85f,.32f,.15f));
            Part(plot, "Raised garden bed", new Vector3(0,.15f,0), new Vector3(2.55f,.30f,1.45f), soilMaterial, PrimitiveType.Cube);
            crops = new GameObject("Ripe fruit and greens").transform;
            crops.SetParent(plot, false);
            for (int i = 0; i < 4; i++)
            {
                float x = -.85f + i * .56f;
                Part(crops,"Greens",new Vector3(x,.40f,-.27f),new Vector3(.35f,.21f,.45f),greensMaterial,PrimitiveType.Sphere);
                Part(crops,"Fruit plant",new Vector3(x,.51f,.28f),new Vector3(.32f,.45f,.38f),greensMaterial,PrimitiveType.Sphere);
                Part(crops,"Ripe fruit",new Vector3(x - .1f,.68f,.30f),Vector3.one * .17f,fruitMaterial,PrimitiveType.Sphere);
            }
        }

        static Material Paint(Color color) => new(Shader.Find("Universal Render Pipeline/Lit")) { color = color };

        static void Part(Transform parent, string title, Vector3 point, Vector3 size, Material material, PrimitiveType shape)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.name = title;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = point;
            obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            obj.GetComponent<Collider>().enabled = false;
        }

        void OnDisable() { if (opened == this) Close(); }
        void OnDestroy()
        {
            if (fridgeMaterial) Destroy(fridgeMaterial);
            if (soilMaterial) Destroy(soilMaterial);
            if (greensMaterial) Destroy(greensMaterial);
            if (fruitMaterial) Destroy(fruitMaterial);
        }
    }
}
