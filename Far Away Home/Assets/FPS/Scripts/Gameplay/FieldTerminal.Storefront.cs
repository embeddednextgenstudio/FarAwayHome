using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        enum Department { All, Men, Women, Lingerie }
        enum CatalogOrder { Featured, PriceLow, PriceHigh }
        enum CatalogFilter { Everything, Saved, Owned }

        static readonly string[] DepartmentLabels = { "All clothing", "Menswear", "Womenswear", "Lingerie" };
        static readonly string[] OrderLabels = { "Featured", "Price: low to high", "Price: high to low" };
        static readonly Color ShopPaper = new(.985f, .975f, .955f);
        static readonly Color ShopInk = new(.133f, .134f, .110f);
        static readonly Color ShopMuted = new(.35f, .35f, .31f);
        static readonly Color ShopLine = new(.852f, .841f, .801f);
        static readonly Color ShopTint = new(.927f, .943f, .881f);
        static readonly Color ShopAccent = new(.244f, .312f, .206f);
        static readonly Color ShopWhite = new(1f, 1f, .99f);
        const float CatalogRow = 294f;

        readonly List<int> visibleProducts = new();
        Department department;
        CatalogOrder catalogOrder;
        CatalogFilter catalogFilter;
        Vector2 catalogScroll;
        int catalogFocus;
        string catalogSearch = "", productDetail;
        Texture2D catalogArt, lingerieArt;
        bool loadedCatalogArt, jacketForAlly;
        GUIStyle shopBrand, shopTitle, shopName, shopBody, shopSmall, shopSearch, shopButton, shopButtonLight;

        void InitStoreStyles()
        {
            if (shopBrand != null) return;
            var label = GUI.skin.label;
            GUIStyle Label(int size, Color ink, bool bold = false)
            {
                var style = new GUIStyle(label) { fontSize = size, alignment = TextAnchor.MiddleLeft,
                    fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, padding = new RectOffset() };
                style.normal.textColor = ink;
                return style;
            }
            shopBrand = Label(33, ShopInk, true);
            shopTitle = Label(27, ShopInk, true);
            shopName = Label(17, ShopInk, true);
            shopBody = Label(16, ShopInk);
            shopBody.wordWrap = true;
            shopSmall = Label(14, ShopMuted);
            shopButton = Label(15, ShopInk, true);
            shopButton.alignment = TextAnchor.MiddleCenter;
            shopButtonLight = new GUIStyle(shopButton);
            shopButtonLight.normal.textColor = ShopWhite;
            shopSearch = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 15, padding = new RectOffset(10, 10, 9, 6), alignment = TextAnchor.MiddleLeft
            };
            foreach (var state in new[] { shopSearch.normal, shopSearch.hover, shopSearch.active, shopSearch.focused })
            {
                state.textColor = ShopInk;
                state.background = null;
            }
        }

        void DrawStorefront(FreeRoamEconomy economy)
        {
            InitStoreStyles();
            if (!loadedCatalogArt)
            {
                catalogArt = Resources.Load<Texture2D>("CutAndWeaveCatalog");
                lingerieArt = Resources.Load<Texture2D>("CutAndWeaveLingerie");
                loadedCatalogArt = true;
            }
            ShopFill(new Rect(0, 180, 1000, 470), ShopPaper);
            ShopFill(new Rect(0, 180, 1000, 4), ShopAccent);
            GUI.Label(new Rect(28, 194, 435, 47), "CUT & WEAVE", shopBrand);
            GUI.Label(new Rect(30, 240, 460, 19), "Glass Meridian  /  Silica Arcade", shopSmall);
            ShopFill(new Rect(28, 268, 944, 1), ShopLine);

            var ally = WardrobeAlly();
            int detailIndex = Array.FindIndex(FreeRoamEconomy.ClothingCatalog, item => item.Id == productDetail);
            if (detailIndex >= 0)
            {
                DrawProduct(economy, FreeRoamEconomy.ClothingCatalog[detailIndex], ally);
                return;
            }

            DrawCatalogSearch();
            DrawCatalogFilters();
            FilterCatalog(economy, ally);
            DrawProductGrid(economy, ally);
        }

        void DrawCatalogSearch()
        {
            var box = new Rect(700, 211, 272, 35);
            ShopFill(new Rect(box.x - 1, box.y - 1, box.width + 2, box.height + 2), ShopLine);
            ShopFill(box, ShopWhite);
            GUI.SetNextControlName("CutAndWeaveSearch");
            string query = GUI.TextField(box, catalogSearch, 48, shopSearch);
            if (string.IsNullOrEmpty(query) && GUI.GetNameOfFocusedControl() != "CutAndWeaveSearch")
                GUI.Label(new Rect(box.x + 10, box.y, box.width - 20, box.height), "Search clothing", shopSmall);
            if (query == catalogSearch) return;
            catalogSearch = query;
            ResetCatalogPosition();
        }

        void DrawCatalogFilters()
        {
            GUI.Label(new Rect(30, 284, 170, 23), "Department", shopName);
            for (int i = 0; i < DepartmentLabels.Length; i++)
                if (ShopControl(new Rect(28, 314 + 33 * i, 171, 29), DepartmentLabels[i], (int)department == i))
                    ChangeDepartment((Department)i);
            ShopFill(new Rect(29, 450, 170, 1), ShopLine);
            GUI.Label(new Rect(30, 460, 170, 24), "Show", shopName);
            FilterButton(CatalogFilter.Saved, "Saved items", 490);
            FilterButton(CatalogFilter.Owned, "Owned outfits", 524);
        }

        void FilterButton(CatalogFilter filter, string label, float y)
        {
            bool active = catalogFilter == filter;
            if (!ShopControl(new Rect(28, y, 171, 29), label, active)) return;
            catalogFilter = active ? CatalogFilter.Everything : filter;
            ResetCatalogPosition();
        }

        void FilterCatalog(FreeRoamEconomy economy, CompanionBedSleep ally)
        {
            visibleProducts.Clear();
            var stock = FreeRoamEconomy.ClothingCatalog;
            var query = catalogSearch.Trim();
            for (int i = 0; i < stock.Length; i++)
            {
                var item = stock[i];
                if (department == Department.Men && item.Womenswear ||
                    department == Department.Women && !item.Womenswear ||
                    department == Department.Lingerie && !item.Lingerie)
                    continue;
                if (query.Length > 0 && item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (catalogFilter == CatalogFilter.Saved && !IsSaved(economy, item.Id) ||
                    catalogFilter == CatalogFilter.Owned && !OwnsForEither(economy, item, ally))
                    continue;
                visibleProducts.Add(i);
            }
            if (catalogOrder != CatalogOrder.Featured)
                visibleProducts.Sort((a, b) =>
                {
                    int price = stock[a].Price.CompareTo(stock[b].Price);
                    return price == 0 ? a.CompareTo(b) : catalogOrder == CatalogOrder.PriceLow ? price : -price;
                });
            catalogFocus = Mathf.Clamp(catalogFocus, 0, Mathf.Max(0, visibleProducts.Count - 1));
        }

        void DrawProductGrid(FreeRoamEconomy economy, CompanionBedSleep ally)
        {
            ShopFill(new Rect(214, 284, 1, 347), ShopLine);
            GUI.Label(new Rect(233, 280, 325, 29), DepartmentLabels[(int)department], shopTitle);
            string count = visibleProducts.Count == 1 ? "1 item" : $"{visibleProducts.Count} items";
            GUI.Label(new Rect(235, 310, 260, 22), count, shopSmall);
            if (ShopControl(new Rect(761, 289, 211, 33), "Sort: " + OrderLabels[(int)catalogOrder]))
            {
                catalogOrder = (CatalogOrder)(((int)catalogOrder + 1) % OrderLabels.Length);
                ResetCatalogPosition();
                FilterCatalog(economy, ally);
            }
            if (visibleProducts.Count == 0)
            {
                GUI.Label(new Rect(235, 355, 450, 35), "No items match these filters.", shopBody);
                if (ShopControl(new Rect(235, 402, 151, 34), "Clear filters"))
                {
                    catalogSearch = "";
                    catalogFilter = CatalogFilter.Everything;
                    ChangeDepartment(Department.All);
                }
                return;
            }

            var viewport = new Rect(234, 339, 742, 298);
            int rows = (visibleProducts.Count + 2) / 3;
            catalogScroll = GUI.BeginScrollView(viewport, catalogScroll,
                new Rect(0, 0, 722, rows * CatalogRow), false, rows > 1);
            for (int i = 0; i < visibleProducts.Count; i++)
            {
                var item = FreeRoamEconomy.ClothingCatalog[visibleProducts[i]];
                float x = i % 3 * 242f;
                float y = i / 3 * CatalogRow;
                DrawCard(economy, item, ally, new Rect(x, y, 230, 282), i);
            }
            GUI.EndScrollView();
        }

        void DrawCard(FreeRoamEconomy economy, FreeRoamEconomy.ClothingProduct item, CompanionBedSleep ally,
            Rect frame, int position)
        {
            bool focused = unifiedInput && unifiedInput.UsesGamepad && position == catalogFocus;
            if (focused)
                ShopFill(new Rect(frame.x, frame.y, frame.width, frame.height), ShopAccent);
            ShopFill(new Rect(frame.x + 2, frame.y + 2, frame.width - 4, frame.height - 4), ShopWhite);
            var photo = new Rect(frame.x + 2, frame.y + 2, frame.width - 4, 216);
            DrawCatalogArt(photo, item);
            bool saved = IsSaved(economy, item.Id);
            if (ShopControl(new Rect(photo.xMax - 68, photo.y + 8, 59, 26), saved ? "Saved" : "Save", saved))
                ToggleSaved(economy, item.Id);
            bool owned = OwnsForEither(economy, item, ally);
            GUI.Label(new Rect(frame.x + 10, frame.y + 220, 211, 28), item.Name, shopName);
            GUI.Label(new Rect(frame.x + 10, frame.y + 249, 118, 27), owned ? "Owned" : $"{item.Price} credits", shopSmall);
            if (ShopControl(new Rect(frame.x + 120, frame.y + 248, 99, 27), "View item") ||
                GUI.Button(photo, GUIContent.none, GUIStyle.none))
            {
                OpenProduct(item.Id, position);
                GUI.FocusControl(null);
            }
        }

        void DrawProduct(FreeRoamEconomy economy, FreeRoamEconomy.ClothingProduct item, CompanionBedSleep activeAlly)
        {
            if (ShopControl(new Rect(30, 284, 157, 31), "Back to clothing"))
            {
                CloseProduct();
                return;
            }
            DrawCatalogArt(new Rect(30, 324, 302, 302), item);
            if (!item.Womenswear)
            {
                if (ShopControl(new Rect(370, 447, 123, 32), FAHQuality.Current.player, !jacketForAlly))
                { jacketForAlly = false; browserStatus = null; }
                if (ShopControl(new Rect(503, 447, 179, 32), activeAlly ? FAHQuality.Display(activeAlly.WardrobeName) : "Ally unavailable",
                    jacketForAlly, enabled: activeAlly))
                { jacketForAlly = true; browserStatus = null; }
            }
            bool forAlly = item.Womenswear || jacketForAlly;
            var ally = forAlly ? activeAlly : null;
            bool owned = economy.OwnsClothing(item, ally);
            bool fits = CanWear(item, ally, forAlly);
            bool saved = IsSaved(economy, item.Id);
            GUI.Label(new Rect(370, 317, 340, 23),
                item.Lingerie ? "Lingerie" : item.Womenswear ? "Womenswear" : "Menswear", shopSmall);
            GUI.Label(new Rect(370, 345, 595, 41), item.Name, shopTitle);
            GUI.Label(new Rect(371, 393, 557, 52), ProductDescription(item.Id), shopBody);
            if (item.Womenswear)
                GUI.Label(new Rect(371, 450, 545, 27), "Recipient  ·  " +
                    (forAlly ? (ally ? FAHQuality.Display(ally.WardrobeName) : "No available ally") : FAHQuality.Current.player), shopSmall);
            GUI.Label(new Rect(371, 480, 268, 31), owned ? "In your wardrobe" : $"{item.Price} credits", shopName);
            string action = owned ? "Equip outfit" : "Buy outfit";
            if (ShopControl(new Rect(370, 523, 315, 46), fits ? action : "Unavailable for this ally", primary: true,
                enabled: fits && (owned || economy.Data.credits >= item.Price)))
                OrderFromBrowser(item, ally);
            if (ShopControl(new Rect(698, 523, 171, 46), saved ? "Remove from saved" : "Save item", saved))
                ToggleSaved(economy, item.Id);

            string message = browserStatus;
            if (message == null && !fits)
                message = ally ? "This outfit requires a compatible wardrobe model." : "Choose an active ally to buy womenswear.";
            if (message == null && !owned && economy.Data.credits < item.Price)
                message = "You need more credits to buy this outfit.";
            if (!string.IsNullOrEmpty(message))
                GUI.Label(new Rect(371, 576, 590, 47), message, shopBody);
        }

        static string ProductDescription(string id) => id switch
        {
            "cw-slate" => "Slate-blue utility jacket with a stand collar and front pockets.",
            "cw-russet" => "Rust-colored field jacket with a zip front and reinforced cuffs.",
            "cw-sage" => "Muted sage field jacket with a straight cut and utility pockets.",
            "cw-casual" => "A crewneck tee and straight trousers for everyday wear.",
            "cw-active" => "A sleeveless training top and fitted leggings.",
            "cw-skirt" => "A crewneck tee paired with a mid-length skirt.",
            "cw-plum" => "A plum soft bra and matching briefs.",
            "cw-ivory" => "An ivory soft bra and matching briefs with delicate trim.",
            _ => "",
        };

        void DrawCatalogArt(Rect area, FreeRoamEconomy.ClothingProduct item)
        {
            int tile = item.Id switch
            {
                "cw-slate" => 0, "cw-russet" => 1, "cw-sage" => 2,
                "cw-casual" => 3, "cw-active" => 4, "cw-skirt" => 5, _ => -1,
            };
            Texture2D atlas = item.Lingerie ? lingerieArt : catalogArt;
            if (item.Lingerie) tile = item.Id == "cw-plum" ? 0 : 1;
            if (!atlas || tile < 0)
            {
                ShopFill(area, Color.Lerp(ShopPaper, item.Swatch, .20f));
                return;
            }
            var uv = item.Lingerie ? new Rect(tile * .5f + .004f, .006f, .492f, .988f) :
                new Rect(tile % 3 / 3f + .004f, tile < 3 ? .504f : .004f, 1f / 3f - .008f, .492f);
            float sourceAspect = atlas.width * uv.width / (atlas.height * uv.height);
            float targetAspect = area.width / area.height;
            if (sourceAspect < targetAspect)
            {
                float cropped = uv.height * sourceAspect / targetAspect;
                uv.y += (uv.height - cropped) * .5f;
                uv.height = cropped;
            }
            else
            {
                float cropped = uv.width * targetAspect / sourceAspect;
                uv.x += (uv.width - cropped) * .5f;
                uv.width = cropped;
            }
            GUI.DrawTextureWithTexCoords(area, atlas, uv, false);
        }

        bool UpdateStoreNavigation(Gamepad pad)
        {
            var economy = FreeRoamEconomy.Instance;
            if (!economy) return false;
            if (productDetail != null)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
                {
                    CloseProduct();
                    return true;
                }
                var item = Array.Find(FreeRoamEconomy.ClothingCatalog, product => product.Id == productDetail);
                var activeAlly = WardrobeAlly();
                if (!item.Womenswear && activeAlly &&
                    (pad?.leftShoulder.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true))
                {
                    jacketForAlly = !jacketForAlly;
                    browserStatus = null;
                }
                if (pad?.buttonSouth.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true)
                {
                    bool forAlly = item.Womenswear || jacketForAlly;
                    var ally = forAlly ? activeAlly : null;
                    if (item.Id != null)
                    {
                        if (pad.buttonWest.wasPressedThisFrame) ToggleSaved(economy, item.Id);
                        else if (CanWear(item, ally, forAlly)) OrderFromBrowser(item, ally);
                    }
                }
                return false;
            }
            if (pad == null) return false;
            if (pad.buttonNorth.wasPressedThisFrame)
            {
                if (counterShopping) counterResale = true;
                else VisitCommerceSite(DirectoryAddress);
                return true;
            }
            int section = (pad.rightShoulder.wasPressedThisFrame ? 1 : 0) - (pad.leftShoulder.wasPressedThisFrame ? 1 : 0);
            if (section != 0)
                ChangeDepartment((Department)(((int)department + section + DepartmentLabels.Length) % DepartmentLabels.Length));
            int step = (pad.dpad.right.wasPressedThisFrame ? 1 : 0) - (pad.dpad.left.wasPressedThisFrame ? 1 : 0) +
                (pad.dpad.down.wasPressedThisFrame ? 3 : 0) - (pad.dpad.up.wasPressedThisFrame ? 3 : 0);
            if (step == 0 && !pad.buttonSouth.wasPressedThisFrame) return false;
            FilterCatalog(economy, WardrobeAlly());
            if (visibleProducts.Count == 0) return false;
            catalogFocus = Mathf.Clamp(catalogFocus + step, 0, visibleProducts.Count - 1);
            if (step != 0) catalogScroll.y = catalogFocus / 3 * CatalogRow;
            if (pad.buttonSouth.wasPressedThisFrame)
                OpenProduct(FreeRoamEconomy.ClothingCatalog[visibleProducts[catalogFocus]].Id, catalogFocus);
            return false;
        }

        static bool CanWear(FreeRoamEconomy.ClothingProduct item, CompanionBedSleep ally, bool forAlly) =>
            forAlly ? ally && ally.CanWearStoreOutfit(item.AllyOutfit) : !item.Womenswear;

        static bool OwnsForEither(FreeRoamEconomy economy, FreeRoamEconomy.ClothingProduct item, CompanionBedSleep ally) =>
            (ally && economy.OwnsClothing(item, ally)) || (!item.Womenswear && economy.OwnsClothing(item, null));

        static bool IsSaved(FreeRoamEconomy economy, string id) => economy.Data.savedClothing?.Contains(id) == true;

        static void ToggleSaved(FreeRoamEconomy economy, string id)
        {
            var saved = economy.Data.savedClothing ??= new List<string>();
            if (!saved.Remove(id)) saved.Add(id);
            economy.Commit();
        }

        void OpenProduct(string id, int position)
        {
            productDetail = id;
            catalogFocus = position;
            browserStatus = null;
        }

        void CloseProduct()
        {
            productDetail = null;
            browserStatus = null;
        }

        void ChangeDepartment(Department next)
        {
            department = next;
            ResetCatalogPosition();
        }

        void ResetCatalogPosition()
        {
            catalogFocus = 0;
            catalogScroll = Vector2.zero;
        }

        bool ShopControl(Rect bounds, string label, bool active = false, bool primary = false, bool enabled = true)
        {
            var outer = primary ? ShopAccent : active ? ShopAccent : ShopLine;
            ShopFill(bounds, outer);
            var inside = new Rect(bounds.x + 1, bounds.y + 1, bounds.width - 2, bounds.height - 2);
            bool hover = enabled && bounds.Contains(Event.current.mousePosition);
            ShopFill(inside, !enabled ? ShopLine : primary ? (hover ? ShopInk : ShopAccent) : active || hover ? ShopTint : ShopWhite);
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            bool clicked = GUI.Button(bounds, label, enabled && primary ? shopButtonLight : shopButton);
            GUI.enabled = previous;
            return clicked;
        }

        static void ShopFill(Rect bounds, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
