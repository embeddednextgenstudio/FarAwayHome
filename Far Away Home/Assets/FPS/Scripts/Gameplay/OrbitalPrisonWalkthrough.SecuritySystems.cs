using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class OrbitalPrisonWalkthrough
    {
        sealed class CellSecurity
        {
            public Transform Gate, Emitter;
            public readonly List<Renderer> Beams = new();
            public bool Disabled, Hacked;
        }

        readonly Dictionary<Transform, CellSecurity> cellSecurity = new();
        readonly Dictionary<Transform, Transform> captiveGates = new();
        readonly HashSet<Transform> evacuationStarted = new();
        bool camerasOffline, turretsOffline, biometricOverride, eyeRecovered;
        bool terminalOpen, terminalPlayerEnabled, terminalWeaponEnabled;
        bool terminalHudVisible, terminalWeaponView;
        CursorLockMode terminalCursor;
        bool terminalCursorVisible;
        int terminalCamera, terminalSelection;
        Camera surveillanceView;
        RenderTexture surveillanceFeed;
        Material tabletScreen;
        float terminalOpenedAt;

        CellSecurity InstallCellSecurity(Transform gate, float width, float height, Transform originalButton = null)
        {
            var state = new CellSecurity { Gate = gate };
            cellSecurity.Add(gate, state);
            // Preserve the authored blue status button above each cell. Its visible surface is
            // also the real target, so hitting the original button disables the laser field.
            Transform button = originalButton;
            if (!button)
            {
                button = PrisonShape(gate, "Shootable laser relay", PrimitiveType.Cube,
                    new Vector3(0, height + .075f, -.36f), new Vector3(.45f,.13f,.12f), cameraLens);
            }
            state.Emitter = button;
            var renderer = button.GetComponent<Renderer>();
            var collider = button.GetComponent<BoxCollider>();
            if (!collider) collider = button.gameObject.AddComponent<BoxCollider>();
            if (renderer)
            {
                Bounds visual = renderer.localBounds;
                Vector3 scale = button.lossyScale;
                collider.center = visual.center;
                collider.size = new Vector3(
                    Mathf.Max(visual.size.x, .13f / Mathf.Max(.001f,Mathf.Abs(scale.x))),
                    Mathf.Max(visual.size.y, .20f / Mathf.Max(.001f,Mathf.Abs(scale.y))),
                    Mathf.Max(visual.size.z, .16f / Mathf.Max(.001f,Mathf.Abs(scale.z))));
            }
            collider.enabled = true;
            collider.isTrigger = false;
            var health = button.gameObject.AddComponent<Health>();
            health.MaxHealth = 1f;
            health.Restore(1f);
            button.gameObject.AddComponent<Damageable>();
            health.OnDie += () => DisableCellLaser(state);
            for (int i = 1; i < 6; i++)
            {
                var beam = PrisonShape(gate, "Containment field " + i, PrimitiveType.Cube,
                    new Vector3(0, height * i / 6f, -.26f), new Vector3(width - .06f, .027f, .024f), warning);
                state.Beams.Add(beam.GetComponent<Renderer>());
            }
            return state;
        }
        void DisableCellLaser(CellSecurity state)
        {
            if (state.Disabled) return;
            state.Disabled = true;
            if (state.Emitter) state.Emitter.gameObject.SetActive(false);
            foreach (var beam in state.Beams)
                if (beam) beam.enabled = false;
        }

        void BuildPrisonTablet(Transform mount)
        {
            if (!tabletScreen)
            {
                tabletScreen = PrisonMaterial("Tablet dark display glass", new Color(.018f, .095f, .12f));
                tabletScreen.SetFloat("_Smoothness", .8f);
            }
            PrisonShape(mount, "Tablet armored bezel", PrimitiveType.Cube, Vector3.zero,
                new Vector3(.28f, .40f, .105f), bars);
            PrisonShape(mount, "Tablet inset display", PrimitiveType.Cube, new Vector3(0, .025f, -.058f),
                new Vector3(.232f, .29f, .018f), tabletScreen);
            for (int row = 0; row < 3; row++)
                PrisonShape(mount, "Numeric status row", PrimitiveType.Cube, new Vector3(0, -.065f + row * .055f, -.073f),
                    new Vector3(.16f, .009f, .01f), cameraLens);
            var caption = PrisonObject("Security screen label", mount, new Vector3(0, .125f, -.072f)).gameObject.AddComponent<TextMesh>();
            caption.text = "SECURITY";
            caption.anchor = TextAnchor.MiddleCenter;
            caption.fontSize = 48;
            caption.characterSize = .0105f;
            caption.color = new Color(.6f, .9f, 1f);
            UsePrisonTextDepth(caption);
            PrisonShape(mount, "Biometric reader", PrimitiveType.Cube, new Vector3(0, -.154f, -.068f),
                new Vector3(.14f, .06f, .024f), warning);
        }

        bool ValidateCellAccess(Transform gate, PrisonSection section)
        {
            if (!prisonKeys.Contains(section)) { PrisonNote(section + " access credential required."); return false; }
            if (!cellSecurity.TryGetValue(gate, out var state)) return true;
            if (!state.Disabled)
            {
                PrisonNote("Containment laser active. Shoot the relay above the door or disable fields at security control.");
                return false;
            }
            if (!state.Hacked)
            {
                state.Hacked = true;
                if (prisonLatch) AudioSource.PlayClipAtPoint(prisonLatch, gate.position, .35f);
                PrisonNote("Tablet override accepted. Interact again to open.");
                return false;
            }
            return true;
        }

        void InstallSecurityTerminal(Transform mount)
        {
            if (!mount || !input) return;
            input.RegisterContextInteraction(mount, mount, "Access prison security network", 2.8f, 65,
                () => !terminalOpen && !scanning && !extractionComplete, OpenSecurityTerminal, useOnPress: true);
        }

        void OpenSecurityTerminal()
        {
            terminalOpen = true;
            terminalSelection = 0;
            terminalOpenedAt = Time.unscaledTime;
            terminalPlayerEnabled = player.enabled;
            terminalWeaponEnabled = weapons.enabled;
            terminalHudVisible = gameplayHud && gameplayHud.activeSelf;
            terminalWeaponView = weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            terminalCursor = Cursor.lockState;
            terminalCursorVisible = Cursor.visible;
            player.enabled = false;
            weapons.enabled = false;
            if (gameplayHud) gameplayHud.SetActive(false);
            if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (!surveillanceView)
            {
                surveillanceView = PrisonObject("Security camera monitor", prisonObjects, Vector3.zero).gameObject.AddComponent<Camera>();
                surveillanceFeed = new RenderTexture(640, 360, 16, RenderTextureFormat.ARGB32);
                surveillanceView.targetTexture = surveillanceFeed;
                surveillanceView.fieldOfView = 72f;
                surveillanceView.nearClipPlane = .08f;
                surveillanceView.farClipPlane = 55f;
                surveillanceView.cullingMask = player.PlayerCamera.cullingMask;
                surveillanceView.clearFlags = CameraClearFlags.SolidColor;
                surveillanceView.backgroundColor = Color.black;
            }
            RefreshSurveillance();
        }

        void RefreshSurveillance()
        {
            if (!surveillanceView) return;
            var feeds = prisonSecurity.FindAll(unit => unit.Kind == SecurityKind.Camera && !unit.Destroyed);
            if (camerasOffline || feeds.Count == 0) { surveillanceView.enabled = false; return; }
            terminalCamera = (terminalCamera + feeds.Count) % feeds.Count;
            var sensor = feeds[terminalCamera].Sensor;
            surveillanceView.transform.SetPositionAndRotation(sensor.position + sensor.forward * .15f, sensor.rotation);
            surveillanceView.enabled = true;
        }

        void CloseSecurityTerminal()
        {
            if (!terminalOpen) return;
            terminalOpen = false;
            if (surveillanceView) surveillanceView.enabled = false;
            if (player) player.enabled = terminalPlayerEnabled;
            if (weapons) weapons.enabled = terminalWeaponEnabled;
            if (gameplayHud) gameplayHud.SetActive(terminalHudVisible);
            if (weapons && weapons.WeaponCamera) weapons.WeaponCamera.enabled = terminalWeaponView;
            Cursor.lockState = terminalCursor;
            Cursor.visible = terminalCursorVisible;
        }

        void TickSecurityTerminal()
        {
            if (!terminalOpen) return;
            RefreshSurveillance();
            if (Time.unscaledTime - terminalOpenedAt <= .3f) return;
            var keyboard=Keyboard.current;var pad=Gamepad.current;
            if(keyboard?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true)
            { CloseSecurityTerminal();return; }
            if(keyboard?.upArrowKey.wasPressedThisFrame==true || pad?.dpad.up.wasPressedThisFrame==true)
                terminalSelection=(terminalSelection+7)%8;
            if(keyboard?.downArrowKey.wasPressedThisFrame==true || pad?.dpad.down.wasPressedThisFrame==true)
                terminalSelection=(terminalSelection+1)%8;
            if(keyboard?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true)
                SelectTerminalOption(terminalSelection);
        }

        void DrawSecurityTerminal()
        {
            if (!terminalOpen) return;
            float w = Mathf.Min(Screen.width * .89f, 1250), h = Mathf.Min(Screen.height * .80f, 690);
            var panel = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            var originalColor = GUI.color;
            GUI.color = new Color(.035f, .065f, .095f, .98f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(.17f, .68f, .87f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 3f), Texture2D.whiteTexture);
            GUI.color = originalColor;
            var title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Clamp((int)(h / 23f), 18, 30), fontStyle = FontStyle.Bold };
            title.normal.textColor = new Color(.72f, .94f, 1f);
            var label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Clamp((int)(h / 36f), 12, 19) };
            label.normal.textColor = new Color(.72f, .83f, .9f);
            var button = new GUIStyle(GUI.skin.button) { fontSize = label.fontSize, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 8, 4, 4) };
            float row = Mathf.Clamp(h / 13f, 24, 46);
            GUILayout.BeginArea(new Rect(panel.x + 18f, panel.y + 12f, panel.width - 36f, panel.height - 24f));
            GUILayout.Label("ORBITAL PRISON / NETWORK CONTROL", title);
            GUILayout.Label("Security network  •  Local access", label);
            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(w * .53f));
            GUILayout.Label(camerasOffline ? "SURVEILLANCE DISABLED" : "LIVE SURVEILLANCE / CAMERA " + (terminalCamera + 1), label);
            if (surveillanceView && surveillanceView.enabled)
            {
                var rect = GUILayoutUtility.GetRect(w * .51f, h * .47f);
                GUI.DrawTexture(rect, surveillanceFeed, ScaleMode.ScaleToFit);
            }
            else GUILayout.Box("NO LIVE SIGNAL", GUILayout.Height(h * .47f));
            GUILayout.BeginHorizontal();
            TerminalButton(0,"Previous feed",button,row);
            TerminalButton(1,"Next feed",button,row);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.Space(12f);
            GUILayout.BeginVertical();
            GUILayout.Label("SECURITY OVERRIDES", label);
            TerminalButton(2,camerasOffline ? "Cameras OFFLINE" : "Disable surveillance",button,row);
            TerminalButton(3,turretsOffline ? "Turrets OFFLINE" : "Disable automated turrets",button,row);
            TerminalButton(4,"Override laser containment",button,row);
            TerminalButton(5,biometricOverride?"Credentials decrypted":"Decrypt access credentials",button,row);
            TerminalButton(6,MainPower && !MainPower.activeSelf ? "Main power OFFLINE" : "Cut main power",button,row);
            GUILayout.Space(12);
            TerminalButton(7,"Disconnect / Esc / B",button,row);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void TerminalButton(int option,string label,GUIStyle style,float height)
        {
            var tint = GUI.backgroundColor;
            if (terminalSelection==option) GUI.backgroundColor = new Color(.35f,.86f,1f);
            if(GUILayout.Button((terminalSelection==option?"› ":"  ")+label,style,GUILayout.Height(height)))
            {
                terminalSelection=option;
                SelectTerminalOption(option);
            }
            GUI.backgroundColor=tint;
        }

        void SelectTerminalOption(int option)
        {
            switch(option)
            {
                case 0: terminalCamera--;RefreshSurveillance();break;
                case 1: terminalCamera++;RefreshSurveillance();break;
                case 2: ShutdownPrisonDevices(SecurityKind.Camera);break;
                case 3: ShutdownPrisonDevices(SecurityKind.Turret);break;
                case 4: foreach(var state in cellSecurity.Values)DisableCellLaser(state);break;
                case 5:
                    foreach(PrisonSection section in System.Enum.GetValues(typeof(PrisonSection)))prisonKeys.Add(section);
                    biometricOverride=true;
                    OpenPrisonGate(intakeGate);
                    PrisonNote("Network credentials copied. K-07 still requires the guard's eye or cooperation.");
                    break;
                case 6: if(MainPower)MainPower.SetActive(false);break;
                case 7: CloseSecurityTerminal();break;
            }
        }

        void ShutdownPrisonDevices(SecurityKind kind)
        {
            if (kind == SecurityKind.Camera) camerasOffline = true;
            else turretsOffline = true;
            foreach (var unit in prisonSecurity)
            {
                if (unit.Kind != kind) continue;
                if (unit.Signal) unit.Signal.enabled = false;
                if (unit.MuzzleFlash) unit.MuzzleFlash.enabled = false;
                if (unit.Tracer) unit.Tracer.enabled = false;
            }
            RefreshSurveillance();
        }

        bool SecurityDeviceOffline(Security unit) =>
            unit.Kind == SecurityKind.Camera && camerasOffline || unit.Kind == SecurityKind.Turret && turretsOffline;

        void DisposeSecurityTerminal()
        {
            CloseSecurityTerminal();
            if (surveillanceView) Destroy(surveillanceView.gameObject);
            if (surveillanceFeed) { surveillanceFeed.Release(); Destroy(surveillanceFeed); }
            if (tabletScreen) Destroy(tabletScreen);
        }
    }
}
