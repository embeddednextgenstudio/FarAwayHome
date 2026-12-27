using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    public sealed partial class MeridianSphere : MonoBehaviour
    {
        static readonly string[] Levels = { "Food court", "Fashion", "Print gallery" };
        static readonly string[] Entrances = { "East", "West", "North", "South" };
        readonly Transform[] arrivals = new Transform[3];
        Transform cabin;
        PlayerCharacterController player;
        PlayerInputHandler input;
        string notice;
        float expires;
        int current, destination;
        float departure;
        bool moving;
        Vector3 start, end;

        void Update()
        {
            if (input)
            {
                if (SelectingFloor()) ReadDestination();
                UpdateDoors();
                return;
            }
            player = FieldTerminal.Instance ? FieldTerminal.Instance.Player : FindAnyObjectByType<PlayerCharacterController>();
            if (!player || !player.TryGetComponent(out input)) return;
            cabin = transform.Find("Panoramic lift");
            if (!cabin) return;
            cabin.localPosition += Vector3.up * .055f;
            input.LiftFloorSelectionActive = SelectingFloor;
            if (transform.Find("Street/South"))
            {
                var previous = transform.parent?.Find("Playable floor 1/Passenger door");
                if (previous) previous.gameObject.SetActive(false);
            }
            for (int i = 0; i < Levels.Length; i++)
            {
                int level = i;
                var landing = transform.Find(Levels[i] + "/Landing");
                arrivals[i] = landing.Find("Arrival");
                input.RegisterContextInteraction(this, landing.Find("Call"), "Call lift · " + Levels[i],
                    3.2f, 65, () => Ready && current != level && !InsideCabin(), () => Ride(level), false, true);
                input.RegisterContextInteraction(this, cabin.Find(Levels[i]), "Ride to " + Levels[i],
                    3.4f, 66, () => Ready && current != level && InsideCabin(), () => Ride(level), true, true);
            }
            BuildMarket();
            foreach (var side in Entrances)
            {
                var street = transform.Find("Street/" + side);
                var lobby = transform.Find("Food court/" + side);
                if (!street || !lobby) continue;
                AddDoor(street, lobby);
                AddDoor(lobby, street);
                input.RegisterContextInteraction(this, street.Find("Door"), "Enter Longwave Mall · " + side,
                    3.3f, 72, () => Ready, () => BeginCrossing(lobby.Find("Arrival")), false, true);
                input.RegisterContextInteraction(this, lobby.Find("Door"), "Exit to " + side + " street",
                    3.3f, 72, () => Ready, () => BeginCrossing(street.Find("Arrival")), false, true);
            }
            Register("Food court/Noodle bar", "Noodle bowl · 12 credits", () => Meal(12));
            Register("Food court/Market grill", "Grilled steak · 12 credits", () => Meal(12));
            Register("Food court/Juice bar", "Fresh juice · 4 credits", Juice);
            Register("Fashion/Cut and Weave", "Browse clothing", () => FieldTerminal.Instance?.OpenCommerceBrowser(atCounter: true));
            Register("Fashion/Field outfitter", "Field jacket · 38 credits or switch owned outfit",
                () => Notify(FreeRoamEconomy.Instance.BuyPlayerJacket() ? "Outfit changed" : "Not enough credits"));
            Register("Print gallery/Print shop", "Collect Neon Afterhours · 8 credits", () => BuyPoster("neon-afterhours"));
            Register("Print gallery/Racing prints", "Collect Rocket Racing · 8 credits", () => BuyPoster("rocket-racing"));
            Register("Print gallery/Cabaret prints", "Collect Zero G Cabaret · 8 credits", () => BuyPoster("zero-g-cabaret"));
        }

        void Register(string path, string label, System.Action action)
        {
            var counter = transform.Find(path + "/Checkout");
            if (counter)
                input.RegisterContextInteraction(this, counter, label, 3.2f, 64,
                    () => player && !player.IsDead && FreeRoamEconomy.Instance && !FieldTerminal.CapturesInput,
                    action, useOnPress: true);
        }

        bool Ready => player && !player.IsDead && !player.IsSwimming && !FieldTerminal.CapturesInput && !moving;
        bool SelectingFloor() => this && isActiveAndEnabled && cabin && Ready && InsideCabin()
            && input.CanProcessInput() && !input.ActivityCapturesInput && !PhotoMode.IsActive && Time.timeScale > 0;

        void ReadDestination()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.digit1Key.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
                Ride(0);
            else if (keys?.digit2Key.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
                Ride(1);
            else if (keys?.digit3Key.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true)
                Ride(2);
        }

        void OnDestroy()
        {
            ReleaseMarket();
            if (input && input.LiftFloorSelectionActive == SelectingFloor)
                input.LiftFloorSelectionActive = null;
        }
        bool InsideCabin()
        {
            var p = cabin.InverseTransformPoint(player.transform.position);
            return Mathf.Abs(p.x) < 1.65f && Mathf.Abs(p.z) < 1.65f && Mathf.Abs(p.y) < 1.2f;
        }

        void Transfer(Transform arrival)
        {
            if (!arrival || !player.TryGetComponent<CharacterController>(out var body) || !body.enabled) return;
            body.enabled = false;
            player.transform.SetPositionAndRotation(arrival.position, arrival.rotation);
            player.CharacterVelocity = Vector3.zero;
            body.enabled = true;
        }

        void Ride(int level)
        {
            if (!Ready || current == level) return;
            destination = level;
            start = cabin.localPosition;
            end = new Vector3(start.x, arrivals[level].position.y - transform.position.y - .065f, start.z);
            departure = Time.time;
            moving = true;
            cabin.Find("Gate").gameObject.SetActive(true);
            Notify("Lift · " + Levels[level]);
        }

        void LateUpdate()
        {
            if (!moving) return;
            float t = Mathf.Clamp01((Time.time - departure) / (Mathf.Abs(end.y - start.y) / 5f + .8f));
            var delta = Vector3.Lerp(start, end, Mathf.SmoothStep(0, 1, t)) - cabin.localPosition;
            bool carry = player && !player.IsDead && InsideCabin();
            cabin.localPosition += delta;
            if (carry && player.TryGetComponent<CharacterController>(out var body) && body.enabled)
            {
                body.Move(transform.TransformVector(delta));
                player.CharacterVelocity = Vector3.zero;
            }
            if (t < 1) return;
            moving = false;
            current = destination;
            cabin.Find("Gate").gameObject.SetActive(false);
        }

        void Meal(int price)
        {
            Notify(FreeRoamEconomy.Instance.BuyMeal(player.GetComponent<Health>(), price)
                ? "Meal served" : "Not enough credits");
        }

        void Juice()
        {
            var economy = FreeRoamEconomy.Instance;
            if (economy.Data.credits < 4) { Notify("Not enough credits"); return; }
            economy.Data.credits -= 4;
            economy.EatFood(12, foodPurchased: true);
            economy.Commit();
            Notify("Fresh juice served");
        }

        void BuyPoster(string id)
        {
            var economy = FreeRoamEconomy.Instance;
            var collection = ShipPosterCollection.Ensure(player, economy.GetComponent<FreeRoamSession>());
            if (!collection || collection.Has(id)) { Notify("Already in your poster collection"); return; }
            if (economy.Data.credits < 8) { Notify("Not enough credits"); return; }
            if (!collection.Collect(id)) return;
            economy.Data.credits -= 8;
            economy.Commit();
            Notify("Added to your ship poster collection");
        }

        void Notify(string message)
        {
            notice = message;
            expires = Time.unscaledTime + 2.5f;
        }

        void OnGUI()
        {
            if(shade>0){var c=GUI.color;GUI.color=new Color(0,0,0,shade);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=c;return;}
            if (SelectingFloor())
            {
                var pad = Gamepad.current != null && Keyboard.current == null;
                string controls = pad ? "↓ Food court     → Fashion     ↑ Print gallery"
                    : "1 Food court     2 Fashion     3 Print gallery";
                GUI.Box(new Rect(Screen.width * .5f - 230, Screen.height * .76f, 460, 54),
                    "LIFT   /   " + Levels[current] + "\n" + controls);
            }
            else if (Time.unscaledTime < expires && !PhotoMode.IsActive)
                GUI.Box(new Rect(Screen.width * .5f - 200, Screen.height * .76f, 400, 36), notice);
        }
    }
}
