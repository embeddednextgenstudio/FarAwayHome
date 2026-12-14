using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        const string DirectoryAddress = "meridian.local";
        const string ClothingAddress = "cutandweave.meridian";
        const string ExchangeAddress = "reclaim.meridian";
        static readonly string[] BrowserSites = { DirectoryAddress, ClothingAddress, ExchangeAddress };
        readonly List<string> browserHistory = new();
        int historyIndex = -1, browserSelection;
        string browserSite = DirectoryAddress, browserAddress = DirectoryAddress, browserStatus, addressError;
        bool counterShopping, counterResale;
        bool BrowsingStore => counterShopping ? !counterResale : browserSite == ClothingAddress;

        internal void OpenCommerceBrowser(bool atCounter = false, bool openStore = false)
        {
            if (!Player || !Player.isActiveAndEnabled || Player.IsDead || !FreeRoamEconomy.Instance) return;
            counterShopping = atCounter;
            counterResale = false;
            browserStatus = null;
            addressError = null;
            CloseProduct();
            if (atCounter || openStore) VisitCommerceSite(ClothingAddress);
            else if (historyIndex < 0) VisitCommerceSite(DirectoryAddress);
            SetPage(Page.Browser);
        }

        void VisitCommerceSite(string address)
        {
            string site = (address ?? "").Trim().ToLowerInvariant();
            if (site.StartsWith("https://", StringComparison.Ordinal)) site = site.Substring(8);
            if (site.StartsWith("http://", StringComparison.Ordinal)) site = site.Substring(7);
            site = site.TrimEnd('/');
            if (Array.IndexOf(BrowserSites, site) < 0)
            {
                addressError = "Address unavailable.";
                return;
            }
            if (historyIndex < 0 || browserHistory[historyIndex] != site)
            {
                browserHistory.RemoveRange(historyIndex + 1, browserHistory.Count - historyIndex - 1);
                browserHistory.Add(site);
                historyIndex = browserHistory.Count - 1;
            }
            SetCommerceSite(site);
        }

        void SetCommerceSite(string site)
        {
            browserSite = browserAddress = site;
            browserSelection = 0;
            browserStatus = null;
            addressError = null;
            CloseProduct();
        }

        bool UpdateCommerceBrowser()
        {
            var pad = Gamepad.current;
            if (BrowsingStore) return UpdateStoreNavigation(pad);
            if (pad == null) return false;
            int sideways = (pad.dpad.right.wasPressedThisFrame ? 1 : 0) - (pad.dpad.left.wasPressedThisFrame ? 1 : 0);
            if (sideways != 0)
            {
                if (counterShopping) counterResale = !counterResale;
                else VisitCommerceSite(BrowserSites[(Array.IndexOf(BrowserSites, browserSite) + sideways + 3) % 3]);
                return true;
            }
            bool selling = counterShopping ? counterResale : browserSite == ExchangeAddress;
            int vertical = (pad.dpad.down.wasPressedThisFrame ? 1 : 0) - (pad.dpad.up.wasPressedThisFrame ? 1 : 0);
            browserSelection = Mathf.Clamp(browserSelection + vertical, 0, 1);
            if (!pad.buttonSouth.wasPressedThisFrame) return false;
            if (selling) SellFromBrowser(browserSelection == 0);
            else VisitCommerceSite(browserSelection == 0 ? ClothingAddress : ExchangeAddress);
            return false;
        }

        void DrawCommerceBrowser()
        {
            var economy = FreeRoamEconomy.Instance;
            if (!economy) return;
            GUI.Label(new Rect(621, 28, 207, 32), $"{economy.Data.credits:N0} credits", selected);
            if (counterShopping)
            {
                if (GUI.Button(new Rect(30, 82, 189, 40), "Browse clothing", counterResale ? button : selected))
                { counterResale = false; browserSelection = 0; browserStatus = null; CloseProduct(); }
                if (GUI.Button(new Rect(228, 82, 198, 40), "Sell recovered gear", counterResale ? selected : button))
                { counterResale = true; browserSelection = 0; browserStatus = null; CloseProduct(); }
            }
            else
            {
                if (InventoryButton(historyIndex < 1, new Rect(30, 83, 54, 37), "‹", button))
                    SetCommerceSite(browserHistory[--historyIndex]);
                if (InventoryButton(historyIndex + 1 >= browserHistory.Count, new Rect(91, 83, 54, 37), "›", button))
                    SetCommerceSite(browserHistory[++historyIndex]);
                GUI.SetNextControlName("MeridianBrowserAddress");
                browserAddress = GUI.TextField(new Rect(153, 85, 687, 34), browserAddress, 96);
                var ev = Event.current;
                bool submit = GUI.GetNameOfFocusedControl() == "MeridianBrowserAddress" &&
                    ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter);
                if (GUI.Button(new Rect(849, 83, 122, 37), "Go", button) || submit)
                {
                    if (submit) ev.Use();
                    VisitCommerceSite(browserAddress);
                    GUI.FocusControl(null);
                }
                if (GUI.Button(new Rect(30, 133, 188, 36), "Directory", browserSite == DirectoryAddress ? selected : button))
                    VisitCommerceSite(DirectoryAddress);
                if (GUI.Button(new Rect(227, 133, 188, 36), "Cut & Weave", browserSite == ClothingAddress ? selected : button))
                    VisitCommerceSite(ClothingAddress);
                if (GUI.Button(new Rect(425, 133, 222, 36), "Meridian Reclaim", browserSite == ExchangeAddress ? selected : button))
                    VisitCommerceSite(ExchangeAddress);
                if (addressError != null)
                    GUI.Label(new Rect(659, 133, 311, 36), addressError, body);
            }

            if (BrowsingStore)
            {
                DrawStorefront(economy);
                return;
            }
            if (counterShopping ? counterResale : browserSite == ExchangeAddress) DrawRecoveredStock(economy);
            else
            {
                GUI.Label(new Rect(35, 205, 615, 48), "Meridian local network", title);
                if (GUI.Button(new Rect(37, 276, 455, 56), "Cut & Weave  ·  Clothing", browserSelection == 0 ? selected : button))
                    VisitCommerceSite(ClothingAddress);
                if (GUI.Button(new Rect(37, 348, 455, 56), "Meridian Reclaim  ·  Sell recovered gear", browserSelection == 1 ? selected : button))
                    VisitCommerceSite(ExchangeAddress);
            }
            GUI.Label(new Rect(34, 580, 930, 45), browserStatus ?? "", body);
        }

        void OrderFromBrowser(FreeRoamEconomy.ClothingProduct product, CompanionBedSleep ally)
        {
            var economy = FreeRoamEconomy.Instance;
            if (!economy) return;
            bool owned = economy.OwnsClothing(product, ally);
            if (owned && MarsInvasion.PreventsRest(Player.transform.position))
            {
                browserStatus = "Move to a safe area to change clothes.";
                return;
            }
            browserStatus = economy.OrderClothing(product, ally, equip: owned);
        }

        void DrawRecoveredStock(FreeRoamEconomy economy)
        {
            GUI.Label(new Rect(36, 191, 845, 55), counterShopping ? "Counter buyback" : "Meridian Reclaim", title);
            DrawResaleRow(true, economy.Data.recoveredClothing, 285, "Recovered clothing", FreeRoamEconomy.ClothingResalePrice);
            DrawResaleRow(false, economy.Data.recoveredParts, 378, "Salvaged components", FreeRoamEconomy.PartsResalePrice);
        }

        void DrawResaleRow(bool clothing, int count, float y, string name, int price)
        {
            GUI.Label(new Rect(38, y, 565, 55), $"{name}  ·  {count} in inventory",
                browserSelection == (clothing ? 0 : 1) ? selected : body);
            if (InventoryButton(count == 0, new Rect(670, y, 290, 55), $"Sell one  ·  {price} credits", button))
                SellFromBrowser(clothing);
        }

        void SellFromBrowser(bool clothing)
        {
            if (FreeRoamEconomy.Instance) browserStatus = FreeRoamEconomy.Instance.SellRecovered(clothing);
        }
    }
}
