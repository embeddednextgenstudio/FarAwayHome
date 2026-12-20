using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class OrbitalPrisonWalkthrough
    {
        Material prisonPressureGlass;
        Transform dockingPressureDoor;

        Material PressureGlass()
        {
            if (prisonPressureGlass) return prisonPressureGlass;
            // Dedicated unlit glass avoids the expensive transparent Lit lighting variant.
            var shader = Resources.Load<Shader>("FAHPrisonPressureGlass");
            var glass = new Material(shader)
            {
                name = "Armored observation glazing",
                color = new Color(.22f,.52f,.64f,.18f)
            };
            prisonWardrobeMaterials.Add(glass);
            prisonPressureGlass = glass;
            return glass;
        }

        void InstallPrisonComputerStations(Transform prison)
        {
            var intake = prison.Find("02 Intake and power control");
            var obsolete = intake.Find("Blackout console placeholder");
            if (obsolete) obsolete.gameObject.SetActive(false);
            var indicator = intake.Find("Console indicator");
            if (indicator) indicator.gameObject.SetActive(false);
            foreach (var light in prison.GetComponentsInChildren<Light>(true))
                if (light.name == "Power console standby") light.transform.position = PrisonPoint(new Vector3(-3.65f,2.4f,-.85f));
            var label = intake.Find("POWER CONTROL");
            if (label)
            {
                label.position = PrisonPoint(new Vector3(-4.65f,2.38f,-.85f));
                label.rotation = Quaternion.Euler(0,-90,0);
                if (label.TryGetComponent<TextMesh>(out var text))
                {
                    text.text = "SECURITY NETWORK";
                    text.characterSize = .055f;
                }
            }

            // Use the actual freestanding terminal models already authored in this scene.
            // Docking-bay machines remain passenger terminals; network access begins at intake.
            var computers = new List<Transform>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (!root.name.StartsWith("ATM_Coral", System.StringComparison.Ordinal)) continue;
                if ((root.transform.position - missionOrigin).z < -4f) continue;
                computers.Add(root.transform);
            }
            computers.Sort((a,b) => a.position.z.CompareTo(b.position.z));
            if (computers.Count > 3)
            {
                // Move one of the detention machines onto the upper gallery, where the rear
                // bulkhead supports it and its screen faces the accessible crossbridge.
                var upper = computers[computers.Count-1];
                upper.SetPositionAndRotation(PrisonPoint(new Vector3(-7.65f,4f,35.22f)), Quaternion.Euler(0,180,0));
            }
            foreach (var computer in computers)
            {
                if (!computer.TryGetComponent<Renderer>(out var visual)) continue;
                Bounds bounds = visual.bounds;
                Vector3 facing = computer.forward;
                float depth = Mathf.Abs(facing.x)*bounds.extents.x + Mathf.Abs(facing.z)*bounds.extents.z;
                var screen = PrisonObject("Security network interaction", computer, Vector3.zero);
                screen.position = bounds.center + facing*(depth + .12f);
                screen.position = new Vector3(screen.position.x, bounds.min.y + Mathf.Min(1.35f,bounds.size.y*.75f),screen.position.z);
                InstallSecurityTerminal(screen);
            }
        }

        void SealCellCeiling(Transform cell, Transform lintel)
        {
            var divider = cell.Find("Cell divider");
            var renderer = divider ? divider.GetComponent<Renderer>() : null;
            if (!renderer) return;
            Vector3 at = prisonObjects.InverseTransformPoint(lintel.position);
            float side = Mathf.Sign(at.x);
            at.x = side*10.35f;
            at.y += .18f;
            var ceiling = PrisonShape(prisonObjects,"Reinforced cell ceiling",PrimitiveType.Cube,at,
                new Vector3(3.35f,.22f,4.03f),renderer.sharedMaterial);
            ceiling.GetComponent<Collider>().enabled = true;
        }

        void SealPrisonPressureHull(Transform prison, Transform atrium, Transform isolation)
        {
            var glass = PressureGlass();
            var roof = atrium.Find("Atrium roof");
            if (!roof || !roof.TryGetComponent<Renderer>(out var roofRenderer)) return;
            Material armor = roofRenderer.sharedMaterial;
            // The original rear wall stops at y=7.6, leaving an open horizontal slot below
            // the roof. Close that slot with continuous, framed and indestructible glazing.
            var rear = atrium.Find("Rear wall above lower access");
            if (rear && rear.TryGetComponent<Renderer>(out var rearRenderer))
            {
                Bounds wall = rearRenderer.bounds;
                Bounds top = roofRenderer.bounds;
                float low = wall.max.y-.025f, high = top.min.y+.025f;
                float width = wall.size.x/6f;
                for (int i=0;i<6;i++)
                {
                    Vector3 center = new Vector3(wall.min.x+width*(i+.5f),(low+high)*.5f,wall.center.z);
                    Vector3 local = prisonObjects.InverseTransformPoint(center);
                    SealPrisonBlock("Indestructible atrium pressure viewport",local,new Vector3(width+.04f,high-low,.22f),glass);
                    PrisonShape(prisonObjects,"Armored viewport frame",PrimitiveType.Cube,local+Vector3.left*width*.5f,
                        new Vector3(.16f,high-low+.03f,.32f),bars);
                }
            }
            SealPrisonBlock("Atrium sealed lower hull",new Vector3(0,-4.53f,22f),new Vector3(24.45f,.40f,28.2f),armor);
            SealPrisonBlock("Atrium forward lower pressure bulkhead",new Vector3(0,-2.05f,8f),new Vector3(24.45f,4.2f,.40f),armor);
            foreach(int side in new[]{-1,1}) SealPrisonBlock("Lower hull pressure seam",new Vector3(side*12f,-4.15f,22f),new Vector3(.45f,.40f,28.2f),armor);
            var dock = prison.Find("01 Docking bay");
            var aperture = dock ? dock.Find("Docking aperture safety plane") : null;
            if (aperture && aperture.TryGetComponent<Renderer>(out var apertureRenderer))
            {
                // Replace the authored safety plane with fixed panes and a retractable seal.
                apertureRenderer.enabled = false;
                var collider = aperture.GetComponent<Collider>();
                if (collider) collider.enabled = false;
                Vector3 center = prisonObjects.InverseTransformPoint(aperture.position);
                const float portalWidth = 3.25f, portalHeight = 3.2f;
                float sideWidth = (14f - portalWidth) * .5f;
                foreach (int side in new[] { -1, 1 })
                    SealPrisonBlock("Docking pressure viewport", center + Vector3.right * side * (portalWidth + sideWidth) * .5f,
                        new Vector3(sideWidth, 8f, .26f), glass);
                SealPrisonBlock("Docking upper pressure viewport", center + Vector3.up * portalHeight * .5f,
                    new Vector3(portalWidth, 8f - portalHeight, .26f), glass);
                dockingPressureDoor = PrisonShape(prisonObjects, "Retractable docking pressure seal", PrimitiveType.Cube,
                    center + Vector3.down * (8f - portalHeight) * .5f, new Vector3(portalWidth, portalHeight, .26f), glass);
                dockingPressureDoor.GetComponent<Collider>().enabled = true;
            }

            // Use the existing cutscene prison hull as the permanent lower chassis, anchored
            // against the outer pressure deck. Real structural plating joins the level to it.
            var exterior = PrisonObject("Orbital prison exterior chassis",prisonObjects,Vector3.zero);
            var hull = BuildPrisonRescueHull(exterior);
            if (hull && MarsInvasion.TryGetModelBounds(hull,out var modelBounds))
            {
                hull.localScale *= .52f;
                hull.localPosition = new Vector3(0,-4.65f,10f)-Vector3.Scale(
                    new Vector3(modelBounds.center.x,modelBounds.max.y,modelBounds.center.z),hull.localScale);
            }
            foreach (int side in new[]{-1,1})
            {
                for (int rib=0;rib<6;rib++)
                {
                    float z = 10.5f + rib*4.6f;
                    PrisonShape(prisonObjects,"Exterior armored hull rib",PrimitiveType.Cube,
                        new Vector3(side*12.44f,3.55f,z),new Vector3(.55f,15.2f,.52f),armor);
                }
                PrisonShape(prisonObjects,"Outer hull keel joint",PrimitiveType.Cube,
                    new Vector3(side*11.7f,-3.25f,22f),new Vector3(1.1f,3.1f,28f),bars);
            }
        }

        void SealPrisonBlock(string name, Vector3 position, Vector3 size, Material material)
        {
            var block = PrisonShape(prisonObjects,name,PrimitiveType.Cube,position,size,material);
            block.GetComponent<Collider>().enabled = true;
        }
#if UNITY_EDITOR
        public string VerifyPrisonRescueDock(Transform prison)
        {
            biometricOverride = true;
            BeginKaiScan();
            BeginKaiScan();
            bool blocked = !kaiFreed && !scanning;
            bool sealedBeforeDock = dockingPressureDoor && dockingPressureDoor.gameObject.activeSelf &&
                dockingPressureDoor.GetComponent<Collider>().enabled;
            var dock = BuildRescueDock();
            var aperture = prison.Find("01 Docking bay/Docking aperture safety plane");
            bool opened = dockingPressureDoor && !dockingPressureDoor.gameObject.activeSelf &&
                aperture && !aperture.GetComponent<Renderer>().enabled;
            int tunnelColliders = 0, invalidMaterials = 0;
            foreach (var collider in dock.GetComponentsInChildren<Collider>())
                if (collider.enabled) tunnelColliders++;
            foreach (var renderer in dock.GetComponentsInChildren<Renderer>())
                foreach (var material in renderer.sharedMaterials)
                    if (!material || !material.shader || !material.shader.isSupported || material.shader.name == "Hidden/InternalErrorShader") invalidMaterials++;
            return $"Network-only release blocked={blocked}; sealed before dock={sealedBeforeDock}; open and original plane hidden={opened}; tunnel colliders={tunnelColliders}; unsupported materials={invalidMaterials}";
        }

        /// <summary>Exercise the authored layout and release sequence in a disposable editor preview scene.</summary>
        public string VerifyPrisonPressureRepairs(Transform prison)
        {
            var atrium = prison.Find("03 Detention atrium | three levels");
            var isolation = prison.Find("04 Isolation and Kai");
            prisonObjects = PrisonObject("Prison repair verification", prison, Vector3.zero);
            bars = PrisonMaterial("Verification steel", new Color(.16f,.19f,.22f));
            cameraLens = PrisonMaterial("Verification blue", new Color(.2f,.7f,1f),true);
            warning = PrisonMaterial("Verification field", new Color(1f,.2f,.1f),true);
            turretStripe = bars;
            SealPrisonPressureHull(prison, atrium, isolation);
            InstallPrisonComputerStations(prison);
            int cells = 0, genuineButtons = 0, blockedShots = 0;
            var targets = new List<Transform>();
            Transform first = null;
            foreach (Transform cell in atrium)
            {
                if (!cell.name.StartsWith("General population |") && !cell.name.StartsWith("Observation cell |")) continue;
                var lintel = cell.Find("Cell lintel");
                var button = cell.Find("Cell status lamp");
                if (!lintel || !button) continue;
                Vector3 p = lintel.position;
                float side = Mathf.Sign(p.x);
                var gate = PrisonGate("Cell verification",p-Vector3.up*2.74f,Quaternion.Euler(0,90f*side,0),1.36f,2.60f);
                var state = InstallCellSecurity(gate,1.36f,2.60f,button);
                SealCellCeiling(cell,lintel);
                if (state.Emitter == button && button.TryGetComponent<Unity.FPS.Game.Damageable>(out _)) genuineButtons++;
                targets.Add(button);
                if (!first) first = gate;
                cells++;
            }
            Physics.SyncTransforms();
            var colliders = new List<Collider>();
            foreach (var root in gameObject.scene.GetRootGameObjects()) colliders.AddRange(root.GetComponentsInChildren<Collider>());
            foreach (var button in targets)
            {
                var hitbox = button.GetComponent<BoxCollider>();
                Vector3 origin = hitbox.bounds.center - Vector3.right*Mathf.Sign(button.position.x)*2.1f - Vector3.up*.6f;
                Ray ray = new Ray(origin,(hitbox.bounds.center-origin).normalized);
                Collider nearest = null;
                float distance = 4f;
                foreach (var candidate in colliders)
                {
                    if (!candidate.enabled || candidate.isTrigger || !candidate.gameObject.activeInHierarchy) continue;
                    if (candidate.Raycast(ray,out var hit,distance)) { distance=hit.distance; nearest=candidate; }
                }
                if (nearest != hitbox) blockedShots++;
            }
            bool correctOrder = false;
            if (first)
            {
                var state = cellSecurity[first];
                bool needsKey = !ValidateCellAccess(first,PrisonSection.Detention);
                prisonKeys.Add(PrisonSection.Detention);
                bool needsShot = !ValidateCellAccess(first,PrisonSection.Detention);
                state.Emitter.GetComponent<Unity.FPS.Game.Damageable>().InflictDamage(1f,false,null);
                bool needsPanel = !ValidateCellAccess(first,PrisonSection.Detention);
                correctOrder = needsKey && needsShot && state.Disabled && needsPanel && ValidateCellAccess(first,PrisonSection.Detention);
            }
            int terminals = 0, raisedTerminal = 0;
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root.transform.Find("Security network interaction")) { terminals++; if (root.transform.position.y > 3.9f) raisedTerminal++; }
            return $"Cells={cells}; original shootable buttons={genuineButtons}; obstructed button rays={blockedShots}; release order={correctOrder}; computer stations={terminals}; upper terminals={raisedTerminal}";
        }
#endif
    }
}
