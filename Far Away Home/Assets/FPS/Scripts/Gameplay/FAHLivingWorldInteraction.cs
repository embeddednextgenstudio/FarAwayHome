using FarAwayHome.Gameplay;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.LivingWorld
{
    /// <summary>Shared civilian prompt, dialogue and adapters to existing player combat events.</summary>
    [DisallowMultipleComponent]
    public sealed class FAHLivingWorldInteraction : MonoBehaviour
    {
        static readonly string[] Questions = { "Say hello", "Ask about your work", "Ask where you're going" };
        public static bool HasViewer { get; private set; }
        public static Vector3 ViewerPosition { get; private set; }
        public FAHLivingWorldAgent PromptTarget { get; private set; }
        public FAHLivingWorldAgent DialogueTarget { get; private set; }
        public string LastReply { get; private set; }

        public int Credits { get; private set; } = 120;

        FAHLivingWorldShop shopPrompt;
        FAHLivingWorldShop openShop;
        string shopMessage;
        PlayerWeaponsManager weapons;
        PlayerInputHandler playerInput;
        CompanionDialogue companion;
        Health playerHealth;
        WeaponController weapon;
        InputAction interact;
        Camera view;
        float nextProbe;
        float nextThreat;
        int selected;

        void OnEnable()
        {
            interact = new InputAction("Civilian interaction", InputActionType.Button, "<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonWest");
            interact.performed += OnInteract;
            interact.Enable();
        }

        void Start()
        {
            weapons = FindFirstObjectByType<PlayerWeaponsManager>();
            if (weapons)
            {
                playerInput = weapons.GetComponent<PlayerInputHandler>();
                playerHealth = weapons.GetComponent<Health>();
            }
            if (playerHealth) playerHealth.OnDamaged += OnPlayerDamaged;
            companion = FindFirstObjectByType<CompanionDialogue>();
        }

        void Update()
        {
            if (Time.unscaledTime >= nextProbe)
            {
                nextProbe = Time.unscaledTime + .10f;
                view = Camera.main;
                HasViewer = view != null;
                if (HasViewer) ViewerPosition = view.transform.position;
                RefreshWeapon();
                shopPrompt = CanUsePrompt() && weapons ? FAHLivingWorldShop.FindTarget(view, 3f) : null;
                PromptTarget = CanUsePrompt() && !shopPrompt ? FAHLivingWorldAgent.FindTalkTarget(view, 3f) : null;
            }
            if (DialogueTarget && (!DialogueTarget.CanInteract || !CanUsePrompt() ||
                Vector3.Distance(ViewerPosition, DialogueTarget.transform.position) > 4.1f))
                CloseDialogue();

            if (openShop && (!CanUsePrompt() || !openShop.isActiveAndEnabled || !openShop.IsOpen ||
                openShop.DistanceTo(DialogueCloseUp.ViewOrigin(view)) > 3.5f))
                CloseShop();

            if (!CanUsePrompt()) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (openShop)
            {
                if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                    (pad != null && pad.buttonEast.wasPressedThisFrame))
                {
                    CloseShop();
                    return;
                }
                int count = openShop.Products.Length;
                if (count == 0) return;
                if ((keyboard != null && keyboard.upArrowKey.wasPressedThisFrame) ||
                    (pad != null && pad.dpad.up.wasPressedThisFrame)) selected = (selected + count - 1) % count;
                if ((keyboard != null && keyboard.downArrowKey.wasPressedThisFrame) ||
                    (pad != null && pad.dpad.down.wasPressedThisFrame)) selected = (selected + 1) % count;
                if ((keyboard != null && keyboard.enterKey.wasPressedThisFrame) ||
                    (pad != null && pad.buttonSouth.wasPressedThisFrame)) BuySelected();
                return;
            }
            if (DialogueTarget)
            {
                if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                    (pad != null && pad.buttonEast.wasPressedThisFrame))
                {
                    CloseDialogue();
                    return;
                }
                if ((keyboard != null && keyboard.upArrowKey.wasPressedThisFrame) ||
                    (pad != null && pad.dpad.up.wasPressedThisFrame)) selected = (selected + Questions.Length - 1) % Questions.Length;
                if ((keyboard != null && keyboard.downArrowKey.wasPressedThisFrame) ||
                    (pad != null && pad.dpad.down.wasPressedThisFrame)) selected = (selected + 1) % Questions.Length;
                if ((keyboard != null && keyboard.enterKey.wasPressedThisFrame) ||
                    (pad != null && pad.buttonSouth.wasPressedThisFrame)) Choose(selected);
                return;
            }

        }

        void OnInteract(InputAction.CallbackContext context)
        {
            if (!CanUsePrompt()) return;
            if (openShop) { BuySelected(); return; }
            if (DialogueTarget) { Choose(selected); return; }
            var target = FAHLivingWorldShop.FindTarget(view, 3f);
            if (target)
            {
                if (target.IsOpen && weapons)
                {
                    openShop = target;
                    selected = 0;
                    shopMessage = null;
                    DialogueCloseUp.Begin(this, target.Attendant);
                    target.PlayGreeting();
                }
                return;
            }
            TryOpen(FAHLivingWorldAgent.FindTalkTarget(view, 3f));
        }

        void CloseShop()
        {
            DialogueCloseUp.End(this);
            if (CanUsePrompt() && openShop.isActiveAndEnabled) openShop.PlayFarewell();
            openShop = null;
        }


        void BuySelected()
        {
            if (!CanUsePrompt() || !openShop || !openShop.IsOpen || !weapons ||
                openShop.DistanceTo(DialogueCloseUp.ViewOrigin(view)) > 3.5f ||
                selected < 0 || selected >= openShop.Products.Length) return;

            var product = openShop.Products[selected];
            if (!product.Weapon || product.Price < 0) shopMessage = "Item unavailable.";
            else if (weapons.HasWeapon(product.Weapon)) shopMessage = "Already owned.";
            else if (Credits < product.Price) shopMessage = "Insufficient credits.";
            else if (!weapons.AddWeapon(product.Weapon)) shopMessage = "No free weapon slot.";
            else
            {
                Credits -= product.Price;
                openShop.PlayPurchaseConfirmation();
                shopMessage = product.Weapon.WeaponName + " added to your inventory.";
            }
        }

        bool CanUsePrompt() => view && Time.timeScale > 0f && (!companion || !companion.IsOpen) &&
            (!playerInput || playerInput.CanProcessInput());

        public bool TryOpen(FAHLivingWorldAgent target)
        {
            if (!target || DialogueTarget || openShop || !target.BeginDialogue()) return false;
            DialogueTarget = target;
            LastReply = null;
            selected = 0;
            return true;
        }

        public string Choose(int option)
        {
            if (!DialogueTarget || option < 0 || option >= Questions.Length) return null;
            LastReply = DialogueTarget.Reply(option);
            return LastReply;
        }

        public void CloseDialogue()
        {
            if (DialogueTarget) DialogueTarget.EndDialogue();
            DialogueTarget = null;
            LastReply = null;
        }

        void RefreshWeapon()
        {
            var current = weapons ? weapons.GetActiveWeapon() : null;
            if (current == weapon) return;
            if (weapon) weapon.OnShootProcessed -= OnShot;
            weapon = current;
            if (weapon) weapon.OnShootProcessed += OnShot;
        }

        void OnShot()
        {
            if (!weapon || Time.time < nextThreat) return;
            nextThreat = Time.time + .35f;
            FAHLivingWorldAgent.PublishEvent(FAHLivingWorldAgent.WorldEvent.Gunfire, weapon.transform.position, 21f);
        }

        void OnPlayerDamaged(float damage, GameObject source)
        {
            if (damage <= 0) return;
            FAHLivingWorldAgent.PublishEvent(FAHLivingWorldAgent.WorldEvent.Combat, playerHealth.transform.position, 23f);
        }

        void OnDisable()
        {
            CloseDialogue();
            PromptTarget = null;
            shopPrompt = null;
            DialogueCloseUp.End(this);
            openShop = null;
            if (weapon) weapon.OnShootProcessed -= OnShot;
            if (playerHealth) playerHealth.OnDamaged -= OnPlayerDamaged;
            weapon = null;
            HasViewer = false;
            if (interact != null)
            {
                interact.performed -= OnInteract;
                interact.Dispose();
            }
            interact = null;
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (!openShop && !DialogueTarget && CanUsePrompt()) FAHLivingWorldShop.DrawWaypoint(view);
            if (openShop)
            {
                float width = Mathf.Min(Screen.width - 30f, 525f);
                var products = openShop.Products;
                float height = 92f + products.Length * 22f;
                var area = new Rect((Screen.width - width) * .5f, Screen.height - height - 24f, width, height);
                GUI.Box(area, openShop.DisplayName + "    |    " + Credits + " credits");
                for (int i = 0; i < products.Length; i++)
                {
                    var item = products[i];
                    string label = item.Weapon ? item.Weapon.WeaponName + "    " + item.Price + " credits" : "Unavailable";
                    GUI.Label(new Rect(area.x + 15f, area.y + 25f + i * 22f, width - 30f, 22f),
                        (i == selected ? "> " : "   ") + label);
                }
                float footer = area.y + 28f + products.Length * 22f;
                if (!string.IsNullOrEmpty(shopMessage))
                    GUI.Label(new Rect(area.x + 15f, footer, width - 30f, 22f), shopMessage);
                GUI.Label(new Rect(area.x + 15f, footer + 25f, width - 30f, 22f),
                    "Up / Down Select    Enter / A Buy    Esc / B Close");
            }
            else if (shopPrompt && !DialogueTarget)
            {
                string message = shopPrompt.IsOpen ? "E / X  Browse " + shopPrompt.DisplayName :
                    shopPrompt.DisplayName + " is closed";
                GUI.Box(new Rect((Screen.width - 360f) * .5f, Screen.height * .64f, 360f, 32f), message);
            }
            else if (DialogueTarget)
            {
                float width = Mathf.Min(Screen.width - 30f, 525f);
                var rectangle = new Rect((Screen.width - width) * .5f, Screen.height - 178f, width, 155f);
                GUI.Box(rectangle, DialogueTarget.DisplayLabel + " · " + DialogueTarget.Profession);
                for (int i = 0; i < Questions.Length; i++)
                    GUI.Label(new Rect(rectangle.x + 15f, rectangle.y + 26f + i * 21f, width - 30f, 20f),
                        (i == selected ? "›  " : "    ") + Questions[i]);
                GUI.Label(new Rect(rectangle.x + 15f, rectangle.y + 89f, width - 30f, 40f),
                    LastReply ?? "Choose a topic.", GUI.skin.textArea);
                GUI.Label(new Rect(rectangle.x + 15f, rectangle.y + 130f, width - 30f, 20f),
                    "↑ ↓ Choose    Enter / A Speak    Esc / B Close");
            }
            else if (PromptTarget)
            {
                GUI.Box(new Rect((Screen.width - 275f) * .5f, Screen.height * .64f, 275f, 32f),
                    "E / X  Talk to " + PromptTarget.DisplayLabel);
            }
        }
    }
}
