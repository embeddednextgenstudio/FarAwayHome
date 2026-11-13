using System;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    /// <summary>Talk to an NPC with E, then buy multiple different FPS weapon prefabs.</summary>
    [DisallowMultipleComponent]
    public sealed class GunShopNpc : MonoBehaviour
    {
        [Serializable]
        public class StockItem
        {
            public string DisplayName;
            public WeaponController WeaponPrefab;
            [Min(0)] public int Price = 100;
        }

        public string ShopkeeperName = "Nova the Arms Dealer";
        [TextArea] public string Greeting = "Welcome, traveler. Earn credits fighting bots and gear up here.";
        [Min(1)] public float InteractionDistance = 3f;
        public List<StockItem> Stock = new List<StockItem>();

        PlayerWeaponsManager m_Player;
        GunShopWallet m_Wallet;
        bool m_Open;
        string m_Status = "";
        Vector2 m_Scroll;

        void Update()
        {
            if (!m_Player)
            {
                m_Player = FindAnyObjectByType<PlayerWeaponsManager>();
                if (m_Player) m_Wallet = m_Player.GetComponent<GunShopWallet>();
            }
            if (!m_Player || !m_Wallet) return;

            if (Vector3.Distance(m_Player.transform.position, transform.position) > InteractionDistance)
            {
                if (m_Open) Close();
                return;
            }

            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                if (m_Open) Close();
                else Open();
            }
            if (m_Open && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Close();
        }

        void Open()
        {
            m_Open = true;
            m_Status = "";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Close()
        {
            m_Open = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnDisable() { if (m_Open) Close(); }

        void Buy(StockItem item)
        {
            if (item == null || !item.WeaponPrefab) { m_Status = "Weapon unavailable."; return; }
            if (m_Player.HasWeapon(item.WeaponPrefab))
            {
                m_Status = "You already own this gun.";
                return;
            }
            if (!m_Wallet.TrySpend(item.Price))
            {
                m_Status = "Not enough credits. Defeat bots to earn more.";
                return;
            }

            if (m_Player.AddWeapon(item.WeaponPrefab))
            {
                if (!m_Player.GetActiveWeapon()) m_Player.SwitchWeapon(true);
                m_Status = "Purchased " + item.DisplayName + "!";
            }
            else
            {
                m_Wallet.Refund(item.Price);
                m_Status = "Weapon inventory full (9 slots). Credits refunded.";
            }
        }

        void OnGUI()
        {
            if (!m_Player || !m_Wallet) return;
            bool nearby = Vector3.Distance(m_Player.transform.position, transform.position) <= InteractionDistance;
            if (!nearby && !m_Open) return;
            if (!m_Open)
            {
                GUI.Box(new Rect(Screen.width * .5f - 165, Screen.height - 105, 330, 45),
                    "Press E to talk to " + ShopkeeperName);
                return;
            }

            Rect panel = new Rect(Mathf.Max(10, Screen.width * .5f - 240),
                Mathf.Max(10, Screen.height * .5f - 230), 480, Mathf.Min(460, Screen.height - 20));
            GUI.Box(panel, "");
            GUILayout.BeginArea(new Rect(panel.x + 15, panel.y + 12, panel.width - 30, panel.height - 24));
            GUILayout.Label(ShopkeeperName + "  |  " + m_Wallet.Credits + " credits");
            GUILayout.Label(Greeting);
            GUILayout.Space(8);
            m_Scroll = GUILayout.BeginScrollView(m_Scroll, GUILayout.Height(Mathf.Max(90, panel.height - 150)));
            foreach (StockItem item in Stock)
            {
                if (item == null || !item.WeaponPrefab) continue;
                bool owned = m_Player.HasWeapon(item.WeaponPrefab) != null;
                GUILayout.BeginHorizontal();
                GUILayout.Label((string.IsNullOrWhiteSpace(item.DisplayName) ? item.WeaponPrefab.WeaponName : item.DisplayName)
                    + " - " + item.Price + " credits", GUILayout.ExpandWidth(true));
                bool affordable = m_Wallet.Credits >= item.Price;
                GUI.enabled = !owned && affordable;
                if (GUILayout.Button(owned ? "Owned" : affordable ? "Buy" : "Too costly", GUILayout.Width(105)))
                    Buy(item);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.Label(m_Status);
            if (GUILayout.Button("Close (E / Esc)")) Close();
            GUILayout.EndArea();
        }
    }
}
