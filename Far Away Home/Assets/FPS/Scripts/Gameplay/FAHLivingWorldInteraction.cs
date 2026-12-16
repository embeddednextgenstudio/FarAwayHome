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
        static readonly string[] Questions = { "Ask about the neighborhood", "Ask about their work", "Ask about their plans" };
        public static bool HasViewer { get; private set; }
        public static Vector3 ViewerPosition { get; private set; }
        public FAHLivingWorldAgent PromptTarget { get; private set; }
        public FAHLivingWorldAgent DialogueTarget { get; private set; }
        public string LastReply { get; private set; }

        MarsUmaCivilian civilianPrompt, civilianDialogue;
        CityDanceHologram guidePrompt, guideDialogue;
        static FAHLivingWorldInteraction activeGuide;
        static int guideClosedFrame = -1;
        public static bool GuideCapturesInput => (activeGuide && activeGuide.guideDialogue) || guideClosedFrame == Time.frameCount;
        static readonly string[] GuideQuestions = { "Tell me about this city", "Mark a nearby destination", "Track my current mission" };
        string[] ActiveQuestions => guideDialogue ? GuideQuestions : Questions;
        bool HasDialogue => DialogueTarget || civilianDialogue || guideDialogue;

        internal static void Ensure()
        {
            if (!FindAnyObjectByType<FAHLivingWorldInteraction>())
            {
                var host = new GameObject("Civilian interactions");
                host.AddComponent<FAHLivingWorldInteraction>();
            }
        }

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
                if (!playerInput && view) playerInput = view.GetComponentInParent<PlayerInputHandler>();
                HasViewer = view != null;
                if (HasViewer) ViewerPosition = view.transform.position;
                RefreshWeapon();
                bool canProbe = CanUsePrompt() && !HomecomingMission.HasNearbyInteraction;
                shopPrompt = canProbe && weapons ? FAHLivingWorldShop.FindTarget(view, 3f) : null;
                guidePrompt = canProbe && !shopPrompt ? CityDanceHologram.FindGuide(view) : null;
                PromptTarget = canProbe && !shopPrompt && !guidePrompt ? FAHLivingWorldAgent.FindTalkTarget(view, 3f) : null;
                civilianPrompt = canProbe && !shopPrompt && !guidePrompt && !PromptTarget
                    ? MarsUmaCivilian.FindTalkTarget(view, 3.4f) : null;
            }
            if (DialogueTarget && (!DialogueTarget.CanInteract || !CanUsePrompt() ||
                Vector3.Distance(DialogueCloseUp.ViewOrigin(view), DialogueTarget.transform.position) > 4.1f))
                CloseDialogue();

            if (guideDialogue && (!CanUsePrompt() || !guideDialogue.isActiveAndEnabled ||
                !guideDialogue.InGuideRange(DialogueCloseUp.ViewOrigin(view)))) CloseDialogue();

            if (!HasDialogue && LastReply != null) CloseDialogue();
            if (civilianDialogue && (!civilianDialogue.CanTalk || !CanUsePrompt() ||
                (DialogueCloseUp.ViewOrigin(view) - civilianDialogue.transform.position).sqrMagnitude > 4.5f * 4.5f))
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
            if (HasDialogue)
            {
                if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                    (pad != null && pad.buttonEast.wasPressedThisFrame))
                {
                    CloseDialogue();
                    return;
                }
                if ((keyboard != null && keyboard.upArrowKey.wasPressedThisFrame) ||
                    (pad != null && pad.dpad.up.wasPressedThisFrame)) selected = (selected + ActiveQuestions.Length - 1) % ActiveQuestions.Length;
                if ((keyboard != null && keyboard.downArrowKey.wasPressedThisFrame) ||
                    (pad != null && pad.dpad.down.wasPressedThisFrame)) selected = (selected + 1) % ActiveQuestions.Length;
                if ((keyboard != null && keyboard.enterKey.wasPressedThisFrame) ||
                    (pad != null && pad.buttonSouth.wasPressedThisFrame)) Choose(selected);
                return;
            }

        }

        void OnInteract(InputAction.CallbackContext context)
        {
            if (!CanUsePrompt() || (!openShop && !HasDialogue && HomecomingMission.HasNearbyInteraction)) return;
            if (openShop) { BuySelected(); return; }
            if (HasDialogue) { Choose(selected); return; }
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
            var guide = CityDanceHologram.FindGuide(view);
            var player = playerInput ? playerInput.transform : null;
            if (guide && player)
            {
                guideDialogue = guide;
                activeGuide = this;
                selected = 0;
                LastReply = guide.BeginGuide(player);
                return;
            }
            if (TryOpen(FAHLivingWorldAgent.FindTalkTarget(view, 3f))) return;
            var civilian = MarsUmaCivilian.FindTalkTarget(view, 3.4f);
            if (!civilian || !civilian.BeginConversation()) return;
            if (civilian.TryGetComponent<CivilianMedicalResponse>(out var response)) response.KindConversation();
            civilianDialogue = civilian;
            selected = 0;
            DialogueCloseUp.Begin(this, civilian.transform);
            Choose(selected);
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
            !FieldTerminal.CapturesInput && !FarAwayHome.Gameplay.Social.SocialWorld.CapturesInput &&
            !MarsInvasion.CapturesInput && !PhotoMode.IsActive && (!playerInput || playerInput.CanProcessInput());

        public bool TryOpen(FAHLivingWorldAgent target)
        {
            if (!target || HasDialogue || openShop || !target.BeginDialogue()) return false;
            if (target.TryGetComponent<CivilianMedicalResponse>(out var response)) response.KindConversation();
            DialogueTarget = target;
            DialogueCloseUp.Begin(this, target.transform);
            selected = 0;
            Choose(selected);
            return true;
        }

        public string Choose(int option)
        {
            if (!HasDialogue || option < 0 || option >= ActiveQuestions.Length) return null;
            LastReply = guideDialogue ? guideDialogue.GuideReply(option) :
                DialogueTarget ? DialogueTarget.Reply(option) : civilianDialogue.Reply(option);
            return LastReply;
        }

        public void CloseDialogue()
        {
            if (DialogueTarget) DialogueTarget.EndDialogue();
            if (civilianDialogue) civilianDialogue.EndConversation();
            if (guideDialogue) guideDialogue.EndGuide();
            guideDialogue = null;
            if (activeGuide == this)
            {
                activeGuide = null;
                guideClosedFrame = Time.frameCount;
            }
            DialogueCloseUp.End(this);
            DialogueTarget = null;
            civilianDialogue = null;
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
            MarsUmaCivilian.AlertNearby(weapon.transform.position);
            FAHLivingWorldAgent.PublishEvent(FAHLivingWorldAgent.WorldEvent.Gunfire, weapon.transform.position, 21f);
            NpcReactionNotes.Report(NpcReactionNotes.Event.Gunfire, weapon.transform.position);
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
            civilianPrompt = null;
            guidePrompt = null;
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
            if (!openShop && !HasDialogue && CanUsePrompt()) FAHLivingWorldShop.DrawWaypoint(view);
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
            else if (shopPrompt && !HasDialogue)
            {
                string message = shopPrompt.IsOpen ? "E / X  Browse " + shopPrompt.DisplayName :
                    shopPrompt.DisplayName + " is closed";
                GUI.Box(new Rect((Screen.width - 360f) * .5f, Screen.height * .64f, 360f, 32f), message);
            }
            else if (HasDialogue)
            {
                float width = Mathf.Min(Screen.width - 30f, 525f);
                var rectangle = new Rect((Screen.width - width) * .5f, Screen.height - 178f, width, 155f);
                GUI.Box(rectangle, guideDialogue ? CityDanceHologram.GuideLabel : DialogueTarget
                    ? DialogueTarget.DisplayLabel + " · " + DialogueTarget.Profession
                    : civilianDialogue.DialogueLabel + " · " + civilianDialogue.Role);
                for (int i = 0; i < ActiveQuestions.Length; i++)
                    GUI.Label(new Rect(rectangle.x + 15f, rectangle.y + 26f + i * 21f, width - 30f, 20f),
                        (i == selected ? "›  " : "    ") + ActiveQuestions[i]);
                GUI.Label(new Rect(rectangle.x + 15f, rectangle.y + 89f, width - 30f, 40f),
                    LastReply ?? "Choose a topic.", GUI.skin.textArea);
                GUI.Label(new Rect(rectangle.x + 15f, rectangle.y + 130f, width - 30f, 20f),
                    "↑ ↓ Choose    Enter / A Speak    Esc / B Close");
            }
            else if (guidePrompt || PromptTarget || civilianPrompt)
            {
                string label = guidePrompt ? CityDanceHologram.GuideLabel : PromptTarget ? PromptTarget.DisplayLabel : civilianPrompt.DialogueLabel;
                GUI.Box(new Rect((Screen.width - 275f) * .5f, Screen.height * .64f, 275f, 32f),
                    "E / X  Talk to " + label);
            }
        }
    }
}
