using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        sealed class Interceptor
        {
            public Transform craft;
            public float hull = 90f;
            public float orbitOffset;
            public float nextAttack;
        }

        static readonly Vector3 FlightOrigin = LunarOrigin + new Vector3(0, 500, -200);
        readonly List<Interceptor> interceptors = new();
        bool flyingMission, controllerWasEnabled, motorWasEnabled, weaponsWereEnabled, weaponViewWasEnabled, flightPaused;
        CharacterController flightMotor;
        PlayerWeaponsManager flightWeapons;
        int flightWeaponSlot;
        float flightCameraFar;
        float shipHull, shipYaw, shipPitch, nextLaser, flightClock;
        Vector3 flightPosition, cameraPosition;
        Quaternion cameraRotation;
        Transform ship, wingKai, wingMaxime, beacon;
        WeaponController hiddenWeapon;

        void BeginFlight(Phase phase)
        {
            district = new GameObject("Mission 03 · Lunar approach and flight").transform;
            district.SetParent(transform, false);
            district.position = FlightOrigin;
            steel = MakeMaterial("Fighter steel", new Color(.30f,.39f,.48f));
            dark = MakeMaterial("Planet surface", phase == Phase.MarsLanding ? new Color(.55f,.19f,.095f) : new Color(.27f,.28f,.29f));
            cyan = MakeMaterial("Landing marker", new Color(.05f,.85f,.95f), true);
            amber = MakeMaterial("Hostile marking", new Color(.95f,.25f,.08f), true);
            if (phase == Phase.MarsLanding)
                Block("Mars", new Vector3(0,-510,400), new Vector3(920,920,920), dark, PrimitiveType.Sphere);
            else
            {
                // Real cratered lunar surface under the formation and a properly shaded Earth.
                stone = LunarRegolith();
                BuildLunarTerrain(new Vector3(0,-170,300), 2400f, 150, new Vector2(900,0), false, stone, false);
                MakeEarth(new Vector3(-260,70,480), 220f);
            }
            var sun = new GameObject("Lunar sunlight").AddComponent<Light>();
            sun.transform.SetParent(district, false);
            sun.transform.rotation = Quaternion.Euler(35,-35,0);
            sun.type = LightType.Directional;
            sun.intensity = 1.7f;
            ship = Fighter("Maximus · fighter", Vector3.zero, steel);
            wingKai = Fighter("Kai · wingmate", new Vector3(7,0,-6), steel);
            wingMaxime = Fighter("Maxime · wingmate", new Vector3(-7,0,-6), steel);
            flightPosition = FlightOrigin;
            shipYaw = shipPitch = flightClock = nextLaser = 0f;
            shipHull = 150f;
            beacon = BuildBeaconRing("Approach beacon", phase == Phase.Landing && checkpoint.highAlert ? new Vector3(35,-10,180) : new Vector3(0,0,180), 9f);
            for (int i = 0; i < (phase == Phase.Escape ? 4 : phase == Phase.PatrolFight ? 3 : 0); i++)
            {
                float offset = i * 1.9f;
                var fighter = Fighter((phase == Phase.PatrolFight ? "Lunar patrol fighter " : "Kron interceptor ") + (i + 1),
                    new Vector3(Mathf.Sin(offset)*55,0,80 + i*12), amber,true);
                interceptors.Add(new Interceptor { craft = fighter, orbitOffset = offset, nextAttack = 5f+i });
            }
            controllerWasEnabled = player.enabled;
            flightMotor = player.GetComponent<CharacterController>();
            motorWasEnabled = flightMotor && flightMotor.enabled;
            flightWeapons = player.GetComponent<PlayerWeaponsManager>();
            weaponsWereEnabled = flightWeapons && flightWeapons.enabled;
            weaponViewWasEnabled = flightWeapons && flightWeapons.WeaponCamera && flightWeapons.WeaponCamera.enabled;
            flightWeaponSlot = flightWeapons ? flightWeapons.ActiveWeaponIndex : -1;
            flightCameraFar = player.PlayerCamera.farClipPlane;
            player.PlayerCamera.farClipPlane = Mathf.Max(flightCameraFar,1000f);
            cameraPosition = player.PlayerCamera.transform.localPosition;
            cameraRotation = player.PlayerCamera.transform.localRotation;
            hiddenWeapon = flightWeapons ? flightWeapons.GetActiveWeapon() : null;
            if (hiddenWeapon) hiddenWeapon.ShowWeapon(false);
            if (flightWeapons)
            {
                flightWeapons.enabled = false;
                if (flightWeapons.WeaponCamera) flightWeapons.WeaponCamera.enabled = false;
            }
            if (flightMotor) flightMotor.enabled = false;
            player.enabled = false;
            flyingMission = true;
            Say(phase == Phase.MarsLanding ? "VOSS  Welcome back. The Mars landing corridor is clear." : phase == Phase.Patrol ? "Formation arriving at the Moon. Incoming security hail." : phase == Phase.Landing ? (checkpoint.highAlert ? "VOSS  Emergency service pad. Align with the outer docking beacon." : "VOSS  Civilian clearance granted. Align with the commercial docking beacon.") :
                phase == Phase.PatrolFight ? "KAI  Disable the patrol and reach the emergency landing beacon." :
                "MAXIME  Stay in formation. Clear Kron's interceptors and reach the escape corridor.");
            PositionFlightCamera();
        }

        Transform Fighter(string title, Vector3 position, Material fallback, bool hostile = false)
        {
            var prefab = hostile ? Resources.Load<GameObject>("WorldAdditions/invasion-earth-fighter") : PlayerJet.LoadPrefab();
            if (prefab)
                return DisplayModel(prefab, title, position, 2.4f).transform;
            return Block(title, position, new Vector3(4,1,7), fallback);
        }

        void UpdateFlight()
        {
            if (Time.timeScale <= 0f || player.IsDead) return;
            var key = Keyboard.current; var pad = Gamepad.current;
            if (key?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                flightPaused = true;
                ShowModal("Flight paused. Returning to the title saves the current stable flight checkpoint.", "Resume flight", "Save and return to title");
                return;
            }
            Vector2 steer = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
            if (key != null)
            {
                steer.x += (key.dKey.isPressed || key.rightArrowKey.isPressed ? 1f : 0f) -
                    (key.aKey.isPressed || key.leftArrowKey.isPressed ? 1f : 0f);
                steer.y += (key.wKey.isPressed || key.upArrowKey.isPressed ? 1f : 0f) -
                    (key.sKey.isPressed || key.downArrowKey.isPressed ? 1f : 0f);
            }
            shipYaw += Mathf.Clamp(steer.x,-1,1)*90f*Time.deltaTime;
            shipPitch = Mathf.Clamp(shipPitch - Mathf.Clamp(steer.y,-1,1)*70f*Time.deltaTime,-65f,65f);
            var facing = Quaternion.Euler(shipPitch,shipYaw,0);
            float throttle = key?.leftShiftKey.isPressed == true || pad?.leftTrigger.isPressed == true ? 43f : 24f;
            flightPosition += facing*Vector3.forward*throttle*Time.deltaTime;
            if ((flightPosition-FlightOrigin).magnitude > 320f)
            {
                var heading = Quaternion.LookRotation(FlightOrigin-flightPosition);
                facing = heading;
                shipYaw = heading.eulerAngles.y;
                shipPitch = heading.eulerAngles.x > 180f ? heading.eulerAngles.x-360f : heading.eulerAngles.x;
            }
            flightClock += Time.deltaTime;
            ship.SetPositionAndRotation(flightPosition, facing);
            wingKai.SetPositionAndRotation(flightPosition+facing*new Vector3(8,0,-7), facing);
            wingMaxime.SetPositionAndRotation(flightPosition+facing*new Vector3(-8,0,-7), facing);
            foreach (var enemy in interceptors)
            {
                if (!enemy.craft) continue;
                float angle = enemy.orbitOffset + flightClock*.22f;
                var orbit = FlightOrigin + new Vector3(Mathf.Sin(angle)*80, Mathf.Sin(angle*1.6f)*18, 90 + Mathf.Cos(angle)*65);
                var direction = orbit-enemy.craft.position;
                if (direction.sqrMagnitude > .5f) enemy.craft.rotation = Quaternion.LookRotation(direction);
                enemy.craft.position = Vector3.MoveTowards(enemy.craft.position,orbit,19*Time.deltaTime);
                if (enemy.nextAttack <= flightClock && Vector3.Distance(enemy.craft.position, flightPosition) < 110f)
                {
                    enemy.nextAttack = flightClock + 3.2f;
                    shipHull -= 5f;
                    HellraizerPulse.DrawArc(enemy.craft.position,flightPosition);
                }
            }
            bool fire = Mouse.current?.leftButton.isPressed == true || key?.spaceKey.isPressed == true ||
                pad?.rightTrigger.isPressed == true;
            if (fire && flightClock >= nextLaser)
            {
                nextLaser = flightClock+.22f;
                Interceptor target = null;
                float best = .92f;
                foreach (var item in interceptors)
                {
                    if (!item.craft) continue;
                    Vector3 delta = item.craft.position-flightPosition;
                    if (delta.magnitude > 160f) continue;
                    float alignment = Vector3.Dot(delta.normalized, facing*Vector3.forward);
                    if (alignment <= best) continue;
                    best = alignment; target = item;
                }
                HellraizerPulse.DrawArc(flightPosition, target != null ? target.craft.position : flightPosition + facing*Vector3.forward*160f);
                if (target != null)
                {
                    target.hull -= 30f;
                    if (target.hull <= 0f)
                    {
                        Destroy(target.craft.gameObject);
                        interceptors.Remove(target);
                    }
                }
            }
            PositionFlightCamera();
            if (shipHull <= 0f) { RetryCheckpoint(); return; }
            if (interceptors.Count == 0 && Vector3.Distance(beacon.position, flightPosition) < 11f)
                Enter(checkpoint.phase == Phase.PatrolFight ? Phase.Landing : checkpoint.phase == Phase.Landing ? Phase.Surface : checkpoint.phase == Phase.Escape ? Phase.MarsLanding : Phase.Debrief);
        }

        void PositionFlightCamera()
        {
            player.transform.SetPositionAndRotation(flightPosition, Quaternion.Euler(shipPitch,shipYaw,0));
            player.PlayerCamera.transform.localPosition = new Vector3(0,4,-12);
            player.PlayerCamera.transform.localRotation = Quaternion.Euler(8,0,0);
        }

        void StopFlight()
        {
            if (!flyingMission) return;
            flyingMission = false;
            flightPaused = false;
            interceptors.Clear();
            if (player)
            {
                player.enabled = controllerWasEnabled;
                if (flightMotor) flightMotor.enabled = motorWasEnabled;
                if (flightWeapons)
                {
                    flightWeapons.enabled = weaponsWereEnabled;
                    if (flightWeapons.WeaponCamera) flightWeapons.WeaponCamera.enabled = weaponViewWasEnabled;
                    if (weaponsWereEnabled) flightWeapons.RestoreAfterMissionTransfer(flightWeaponSlot);
                }
                player.PlayerCamera.farClipPlane = flightCameraFar;
                player.PlayerCamera.transform.localPosition = cameraPosition;
                player.PlayerCamera.transform.localRotation = cameraRotation;
                player.CharacterVelocity = Vector3.zero;
            }
            hiddenWeapon = null;
            flightMotor = null;
            flightWeapons = null;
        }

        void DrawFlightHud()
        {
            string target = interceptors.Count == 0 ? "Fly through the cyan beacon" : "Disable interceptors · " + interceptors.Count + " remaining";
            GUI.Box(new Rect(18,110,410,105),"GHOSTS OF THE MOON  /  FORMATION\nHull " + Mathf.CeilToInt(shipHull) + " / 150\n" + target,panelStyle);
            GUI.Label(new Rect(22,225,475,55),"WASD / Right stick · Steer    Space / RT · Fire\nShift / LT · Boost    Esc / B · Pause",labelStyle);
            var center = new Vector2(Screen.width/2f,Screen.height/2f);
            GUI.Label(new Rect(center.x-9,center.y-13,30,30),"+",labelStyle);
            if (beacon)
            {
                var point = player.PlayerCamera.WorldToScreenPoint(beacon.position);
                float distance = Vector3.Distance(beacon.position,flightPosition);
                if (point.z > 0 && point.x >= 0 && point.x <= Screen.width && point.y >= 0 && point.y <= Screen.height)
                    GUI.Label(new Rect(point.x-36,Screen.height-point.y-15,200,40),"BEACON " + Mathf.RoundToInt(distance)+" m",labelStyle);
                else
                {
                    var offset = ship.InverseTransformPoint(beacon.position);
                    float bearing = Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg;
                    GUI.Label(new Rect(center.x-180,center.y+70,360,45),"BEACON  " + Mathf.RoundToInt(distance) + " m · Turn " +
                        (bearing < 0 ? "left " : "right ") + Mathf.RoundToInt(Mathf.Abs(bearing)) + "°",labelStyle);
                }
            }
            if (Time.unscaledTime < subtitleUntil)
                GUI.Box(new Rect(Screen.width*.2f, Screen.height*.83f, Screen.width*.6f,72), subtitle, panelStyle);
            foreach (var item in interceptors)
            {
                if (!item.craft) continue;
                var point = player.PlayerCamera.WorldToScreenPoint(item.craft.position);
                if (point.z > 0) GUI.Label(new Rect(point.x-35,Screen.height-point.y-14,140,38),"◇ " + Mathf.CeilToInt(item.hull),labelStyle);
            }
        }
    }
}
