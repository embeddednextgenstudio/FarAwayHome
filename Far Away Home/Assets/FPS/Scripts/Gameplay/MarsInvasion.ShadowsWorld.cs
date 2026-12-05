using Unity.FPS.Game;
using UnityEngine;
using TMPro;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        internal static readonly Vector3 NewEdenOrigin = SidonSurface.Landing + new Vector3(-126f, 0f, 0f);
        Material shadowsStone, shadowsSteel, shadowsSignal, shadowsWarm;
        ShadowsWorldAssets shadowsAssets;
        Avatar shadowsKaiAvatar;
        static readonly Vector3 VossBaseOrigin = new(-179.6f, -11.4f, 93.77f);
        GameObject shadowsVossBase;
        readonly System.Collections.Generic.List<GameObject> shadowsHiddenBaseSources = new(2);
        Transform[] shadowsDefenseMechs;
        Combatant[] shadowsEarthRaiders;
        float shadowsNextRaidShot, shadowsNextDefenseShot;
        bool shadowsDefenseAuthorized;
        bool shadowsLightingCaptured, previousFog;
        Color previousFogColor;
        FogMode previousFogMode;
        float previousFogDensity;
        Material previousShadowsSky;
        Light shadowsEarthSun;
        Color previousShadowsSunColor, previousShadowsAmbient;
        float previousShadowsCameraFar;

        void ApplyShadowsEarthLighting()
        {
            if (shadowsLightingCaptured) return;
            shadowsLightingCaptured = true;
            previousFog = RenderSettings.fog;
            previousFogColor = RenderSettings.fogColor;
            previousFogMode = RenderSettings.fogMode;
            previousFogDensity = RenderSettings.fogDensity;
            previousShadowsSky = RenderSettings.skybox;
            previousShadowsAmbient = RenderSettings.ambientLight;
            RenderSettings.ambientLight = new Color(.57f, .65f, .69f);
            shadowsEarthSun = RenderSettings.sun;
            if (shadowsEarthSun)
            {
                previousShadowsSunColor = shadowsEarthSun.color;
                shadowsEarthSun.color = new Color(1f, .95f, .88f);
            }
            previousShadowsCameraFar = player.PlayerCamera.farClipPlane;
            player.PlayerCamera.farClipPlane = 740f;
            var shader = Shader.Find("Skybox/Procedural");
            if (shader)
            {
                var sky = new Material(shader);
                sky.SetColor("_SkyTint", new Color(.36f, .43f, .52f));
                sky.SetColor("_GroundColor", new Color(.18f, .18f, .19f));
                sky.SetFloat("_AtmosphereThickness", .95f);
                sky.SetFloat("_Exposure", .72f);
                shadowsMaterials.Add(sky);
                RenderSettings.skybox = sky;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = .0065f;
            RenderSettings.fogColor = new Color(.29f, .34f, .41f);
        }

        void RestoreShadowsEarthLighting()
        {
            if (!shadowsLightingCaptured) return;
            shadowsLightingCaptured = false;
            RenderSettings.skybox = previousShadowsSky;
            RenderSettings.ambientLight = previousShadowsAmbient;
            if (shadowsEarthSun) shadowsEarthSun.color = previousShadowsSunColor;
            if (player && player.PlayerCamera) player.PlayerCamera.farClipPlane = previousShadowsCameraFar;
            RenderSettings.fog = previousFog;
            RenderSettings.fogMode = previousFogMode;
            RenderSettings.fogDensity = previousFogDensity;
            RenderSettings.fogColor = previousFogColor;
        }

        void CreateShadowsMaterials()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            shadowsStone = ShadowsMaterial(shader, new Color(.26f, .22f, .22f));
            shadowsSteel = ShadowsMaterial(shader, new Color(.10f, .16f, .19f));
            shadowsSignal = ShadowsMaterial(shader, new Color(.06f, .64f, .61f), true);
            shadowsWarm = ShadowsMaterial(shader, new Color(.97f, .47f, .16f), true);

        }

        Material ShadowsMaterial(Shader shader, Color color, bool glow = false)
        {
            var material = new Material(shader) { color = color };
            if (glow)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * .65f);
            }
            shadowsMaterials.Add(material);
            return material;
        }

        Transform ShadowsPart(Transform parent, string name, Vector3 point, Vector3 size,
            Material material, bool solid = true, PrimitiveType form = PrimitiveType.Cube)
        {
            var part = GameObject.CreatePrimitive(form);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = point;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) part.GetComponent<Collider>().enabled = false;
            return part.transform;
        }

        Transform ShadowsMarker(Transform parent, string label, Vector3 local)
        {
            var marker = new GameObject(label).transform;
            marker.SetParent(parent, false);
            marker.localPosition = local;
            return marker;
        }

        Transform ShadowsActor(Transform parent, GameObject model, string name, Vector3 at, Vector3 forward)
        {
            if (!model) model = soldierModel;
            var actor = Instantiate(model, parent, false);
            RepairShadowsActorMaterials(actor);
            actor.name = name;
            actor.transform.SetLocalPositionAndRotation(at, Quaternion.LookRotation(forward));
            foreach (var shape in actor.GetComponentsInChildren<Collider>(true)) shape.enabled = false;
            foreach (var body in actor.GetComponentsInChildren<Rigidbody>(true))
            { body.isKinematic = true; body.detectCollisions = false; }
            ImportedFPSLibrary.RemoveAuthoringCameras(actor);
            var rig = actor.GetComponentInChildren<Animator>(true);
            if (rig && rig.isHuman && cast.CivilianIdle)
            {
                var motion = actor.GetComponent<PenalColonyActor>();
                if (!motion) motion = actor.AddComponent<PenalColonyActor>();
                motion.Bind(rig, cast.CivilianIdle, cast.CivilianWalk, null);
            }
            return actor.transform;
        }

        Transform shadowsOutpostSite;
        Transform[] shadowsVossRoute;
        int shadowsVossRouteStep;

        void BuildShadowsMars()
        {
            CreateShadowsMaterials();
            shadowsMarsWorld = new GameObject("Shadows of Earth - Mars");
            shadowsMarsWorld.transform.SetParent(group.transform, false);

            Vector3 roof = Opening + Vector3.up * 18f;
            bool foundRoof = TryRoofSurface(Opening + new Vector3(30f, 0f, 16f), out var sampledRoof);
            if (foundRoof) roof = sampledRoof;
            else
            {
                var deck = ShadowsPart(shadowsMarsWorld.transform, "Meridian rooftop terrace",
                    roof - Vector3.up * .32f, new Vector3(11f, .6f, 8f), shadowsSteel);
                ShadowsPart(shadowsMarsWorld.transform, "Rooftop tower", deck.position - Vector3.up * 9f,
                    new Vector3(10.5f, 17.5f, 7.5f), shadowsStone);
            }
            shadowsRoof = ShadowsMarker(shadowsMarsWorld.transform, "Maximus's rooftop", roof);
            ShadowsPart(shadowsMarsWorld.transform, "Low roof bench", roof + new Vector3(-1.1f, .23f, -.8f),
                new Vector3(.65f, .45f, 2.8f), shadowsSteel);
            for (int i = 0; i < 2; i++)
                ShadowsPart(shadowsMarsWorld.transform, "Warm drink", roof + new Vector3(-1.1f, .55f, -i * 1.3f),
                    new Vector3(.14f, .18f, .14f), shadowsWarm, false, PrimitiveType.Cylinder);

            var gate = Ground(new Vector3(-194.6f, -13.2f, 64.77f));
            var apron = Ground(new Vector3(-168.5f, -13.2f, 60f));
            shadowsOutpostSite = ShadowsMarker(shadowsMarsWorld.transform, "Voss research outpost", VossBaseOrigin);
            shadowsOutpost = ShadowsMarker(shadowsOutpostSite, "Voss research base entrance", gate - VossBaseOrigin);
            shadowsApron = ShadowsMarker(shadowsOutpostSite, "Voss research base landing pad", apron - VossBaseOrigin);
        }

        bool TryFindShadowsDeparture(out Vector3 road, out Quaternion heading)
        {
            Vector3 firstSurveyed = Ground(new Vector3(-194.6f, -13.3f, 13f));
            var route = new System.Collections.Generic.List<Vector3> { firstSurveyed };
            Vector3 surveyedFoot = firstSurveyed;
            // Extend the course across the existing ground only while the driving lane remains clear.
            for (int step = 1; step <= 60; step++)
            {
                Vector3 sample = surveyedFoot + Vector3.back * 2f;
                if (!CityStreet.LocalGround(group.transform, sample, .7f, .8f, out var next)) break;
                Vector3 move = next - surveyedFoot;
                if (Physics.SphereCast(surveyedFoot + Vector3.up * 1.15f, .78f,
                    move.normalized, out _, move.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) break;
                surveyedFoot = next;
                if (step % 10 == 0) route.Add(surveyedFoot);
            }
            route.Reverse();
            route.Add(new Vector3(-194.6f, -13.3f, 32f));
            route.Add(new Vector3(-194.6f, -13.3f, 49f));
            route.Add(shadowsOutpost.position);
            var points = route.ToArray();
            for (int i = 0; i < points.Length; i++)
                points[i] = Ground(points[i]);
            road = points[0];
            heading = Quaternion.LookRotation(Vector3.forward);

            if (CityStreet.LocalGround(group.transform, road, .75f, .8f, out var surveyed)) road = surveyed;
            shadowsTravelMarkers = new GameObject("Voss base access markers");
            shadowsTravelMarkers.transform.SetParent(shadowsMarsWorld.transform, false);
            var markers = shadowsTravelMarkers.transform;
            shadowsVossRoute = new Transform[points.Length - 1];
            for (int i = 1; i < points.Length; i++)
            {
                shadowsVossRoute[i - 1] = ShadowsMarker(markers,
                    i == points.Length - 1 ? "Voss base parking" : "Voss base approach", points[i]);
                foreach (float side in new[] { -1f, 1f })
                    ShadowsPart(markers, "Approach beacon", points[i] + new Vector3(side * 3.6f, .7f, 0f),
                        new Vector3(.18f, 1.4f, .18f), shadowsSignal, false);
            }
            return true;
        }

        internal bool TryGetShadowsVossRoute(Vector3 origin, Vector3 target, out Vector3[] points)
        {
            points = null;
            if (!ShadowsDriving || shadowsVossRoute == null || !shadowsTarget ||
                (target - shadowsTarget.position).sqrMagnitude >= .01f) return false;
            points = new Vector3[shadowsVossRoute.Length - shadowsVossRouteStep + 1];
            points[0] = origin;
            for (int i = 1; i < points.Length; i++) points[i] = shadowsVossRoute[shadowsVossRouteStep + i - 1].position;
            return true;
        }

        void BuildShadowsOutpost()
        {
            if (shadowsVoss) return;
            var site = shadowsOutpostSite;
            Transform lab = site;
            var source = Resources.Load<GameObject>("WorldAdditions/dr-voss-base-mission02");
            if (source)
            {
                foreach (var candidate in FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    if (candidate.gameObject.scene != gameObject.scene || !candidate.gameObject.activeSelf ||
                        (candidate.name != "Base_Wall_Dr_Voss" && candidate.name != "Dr. Voss Base")) continue;
                    if ((candidate.position - VossBaseOrigin).sqrMagnitude > 55f * 55f) continue;
                    shadowsHiddenBaseSources.Add(candidate.gameObject);
                    candidate.gameObject.SetActive(false);
                }
                shadowsVossBase = Instantiate(source, site, false);
                shadowsVossBase.name = "Dr. Voss Research Base";
                SeatShadowsBaseProps();
                lab = shadowsVossBase.transform.Find("Briefing Anchor");
                var door = shadowsVossBase.transform.Find("Pressure door");
                door.gameObject.SetActive(false);
                var sliding = door.GetComponent<FAHModularSlidingDoor>();
                if (!sliding) sliding = door.gameObject.AddComponent<FAHModularSlidingDoor>();
                sliding.leftPanel = door.Find("Left pressure leaf");
                sliding.rightPanel = door.Find("Right pressure leaf");
                sliding.slideDistance = 1.48f;
                sliding.speed = 3.8f;
                sliding.triggerDistance = 4.1f;
                sliding.holdTime = 2.2f;
                door.gameObject.SetActive(true);
                ShadowsWorldLabel(door, "VOSS  /  RESEARCH", new Vector3(0f, 3.95f, -.34f), .48f);
            }
            else
            {
                Debug.LogError("Mission 02: Dr. Voss base prefab is missing.", this);
                lab = ShadowsMarker(site, "Voss fallback briefing point", shadowsOutpost.localPosition + Vector3.right * 5f);
            }

            shadowsAssets ??= Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
            shadowsVoss = SpawnShadowsHuman(lab, "HelixResidents/Valentine", "Dr. Voss", Vector3.zero, ref shadowsVossAvatar);
            StyleShadowsClothing(shadowsVoss, "casualsuit", new Color(.89f, .94f, .95f), false);
            AddShadowsUniformMark(shadowsVoss, shadowsSignal);
            BuildShadowsPad(site, shadowsApron.localPosition, existingGround: true);
            BuildShadowsBaseDefense();
            Physics.SyncTransforms();
        }

        void SeatShadowsBaseProps()
        {
            var root = shadowsVossBase.transform;
            var contents = root.Find("Dr. Voss Base");
            if (contents)
            {
                float bottom = float.PositiveInfinity;
                foreach (var renderer in contents.GetComponentsInChildren<Renderer>(true))
                    bottom = Mathf.Min(bottom, renderer.bounds.min.y);
                if (!float.IsInfinity(bottom))
                    contents.position += Vector3.up * Mathf.Max(0f, root.position.y + .025f - bottom);
            }
            var wall = root.Find("Base_Wall_Dr_Voss");
            if (!wall) return;
            var aperture = root.TransformPoint(new Vector3(-15f, 1.15f, -22.5f));
            foreach (var renderer in wall.GetComponentsInChildren<Renderer>(true))
            {
                var bounds = renderer.bounds;
                bool extraDoorFacing = Mathf.Abs(bounds.center.z - aperture.z) < .70f &&
                    Mathf.Abs(bounds.center.x - aperture.x) < .30f &&
                    bounds.min.y < aperture.y + .3f && bounds.size.x <= 3.2f;
                bool duplicateGlazing = bounds.size.y > 1.2f && Mathf.Min(bounds.size.x, bounds.size.z) < .15f &&
                    System.Array.Exists(renderer.sharedMaterials, m => m && m.renderQueue >= 3000 &&
                        (m.name.Contains("Glass", System.StringComparison.OrdinalIgnoreCase) || m.name.Contains("Window", System.StringComparison.OrdinalIgnoreCase)));
                if (!extraDoorFacing && !duplicateGlazing) continue;
                renderer.enabled = false;
                if (extraDoorFacing)
                    foreach (var collider in renderer.GetComponents<Collider>()) collider.enabled = false;
            }
        }

        bool InsideShadowsVossBase()
        {
            if (!shadowsVossBase || !player || shadowsEarthActive) return false;
            var local = shadowsVossBase.transform.InverseTransformPoint(player.transform.position + Vector3.up);
            return Mathf.Abs(local.x) < 22.25f && Mathf.Abs(local.z) < 22.25f && local.y >= 0f && local.y < 10.4f;
        }

        void BuildShadowsBaseDefense()
        {
            var mech = shadowsAssets ? shadowsAssets.MarsMech : null;
            if (!mech) return;
            shadowsDefenseMechs = new Transform[2];
            var site = shadowsOutpostSite;
            for (int i = 0; i < shadowsDefenseMechs.Length; i++)
            {
                Vector3 foot = Ground(shadowsOutpost.position + new Vector3(i == 0 ? -7.5f : 8.5f, 0, 3.5f));
                var guard = ShadowsMarker(site, $"Mars defense mech {i + 1}", site.InverseTransformPoint(foot));
                guard.localRotation = Quaternion.Euler(0, 180f, 0);
                var armor = DressShadowsStructure(guard, mech, new Vector3(0f, 2.1f, 0f), new Vector3(3.2f, 4.2f, 2.7f),
                    Quaternion.identity, solid: true);
                if (armor) RepairShadowsActorMaterials(armor.gameObject);
                ShadowsPart(guard, "Mars friendly identification light", new Vector3(0f, 2.62f, 1.42f),
                    new Vector3(.38f, .11f, .12f), shadowsSignal, false);
                shadowsDefenseMechs[i] = guard;
            }
        }

        void TickShadowsBaseDefense()
        {
            if (shadowsDefenseMechs == null || shadowsEarthActive || cinema || shadowsStage != ShadowsStage.Outpost) return;
            float now = Time.time;
            if (shadowsEarthRaiders == null)
            {
                if (!NearShadows(shadowsOutpost, 20f) || Time.unscaledTime - shadowsStageStart < 6f) return;
                PrepareShadowsCombatAudio();
                shadowsEarthRaiders = new Combatant[2];
                for (int i = 0; i < 2; i++)
                {
                    Vector3 foot = Ground(shadowsOutpost.position + new Vector3(i == 0 ? -7.5f : 8.5f, 0f, -27f));
                    shadowsEarthRaiders[i] = SpawnEnemy("Earth raider · Voss perimeter", soldierModel, foot, 80f, 1.78f);
                    shadowsEarthRaiders[i].Body.transform.SetParent(shadowsMarsWorld.transform, true);
                    RepairShadowsActorMaterials(shadowsEarthRaiders[i].Body);
                }
                shadowsNextRaidShot = now + 1.25f;
            }

            if (now >= shadowsNextRaidShot)
            {
                shadowsNextRaidShot = now + 1.65f;
                for (int i = 0; i < shadowsEarthRaiders.Length; i++)
                {
                    var raider = shadowsEarthRaiders[i];
                    var mech = shadowsDefenseMechs[i];
                    var hull = mech.position + Vector3.up * 2f;
                    if (!raider.Alive || !LineOfFire(raider.Aim, hull, raider.Body.transform, mech)) continue;
                    Face(raider.Body.transform, hull);
                    raider.Motion?.Fire();
                    Beam(raider.Aim, hull, false);
                    if (!shadowsDefenseAuthorized)
                    {
                        shadowsDefenseAuthorized = true;
                        shadowsNextDefenseShot = now + .55f;
                        Announce("Mars defense mechs returning fire");
                    }
                }
            }

            if (!shadowsDefenseAuthorized || now < shadowsNextDefenseShot) return;
            shadowsNextDefenseShot = now + .88f;
            for (int i = 0; i < shadowsEarthRaiders.Length; i++)
            {
                var raider = shadowsEarthRaiders[i];
                var mech = shadowsDefenseMechs[i];
                Vector3 muzzle = mech.position + Vector3.up * 2.7f + mech.forward * 1.65f;
                if (!raider.Alive || !LineOfFire(muzzle, raider.Aim, mech, raider.Body.transform)) continue;
                Face(mech, raider.Aim);
                Beam(muzzle, raider.Aim, true);
                raider.Health.TakeDamage(29f, mech.gameObject);
            }
        }

        bool AtShadowsLandingPad()
        {
            if (!shadowsApron || !player.IsGrounded || (shadowsBike && shadowsBike.IsDriving)) return false;
            Vector3 offset = player.transform.position - shadowsApron.position;
            return Mathf.Abs(offset.x) <= 6.7f && Mathf.Abs(offset.z) <= 9f &&
                offset.y >= -.4f && offset.y <= 1.65f;
        }

        void BuildShadowsPad(Transform site, Vector3 at, bool existingGround = false)
        {
            if (!existingGround)
            {
                ShadowsPart(site, "Interceptor apron", at - Vector3.up * .18f, new Vector3(14f, .32f, 20f), shadowsSteel);
                for (int side = -1; side <= 1; side += 2)
                    ShadowsPart(site, "Apron strip", at + new Vector3(side * 5.6f, .02f, 0f),
                        new Vector3(.12f, .06f, 15f), shadowsSignal, false);
            }
            else
            {
                for (int side = -1; side <= 1; side += 2)
                for (int row = -1; row <= 1; row++)
                {
                    Vector3 stripe = Ground(site.TransformPoint(at + new Vector3(side * 5f, 0f, row * 4f)));
                    ShadowsPart(site, "Voss apron lamp", site.InverseTransformPoint(stripe) + Vector3.up * .11f,
                        new Vector3(.37f, .14f, .38f), shadowsSignal, false);
                }
            }
            var jet = PlayerJet.LoadPrefab();
            if (!jet) return;
            var display = Fighter(jet, site, "Parked interceptor");
            display.localPosition = at + new Vector3(0f, 1.1f, 2.5f);
            display.localRotation = Quaternion.identity;
            foreach (var collider in display.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in display.GetComponentsInChildren<Rigidbody>(true))
            { body.isKinematic = true; body.detectCollisions = false; }
        }


        Transform CreateShadowsOrbitalEarth(Transform parent, Vector3 position, float diameter)
        {
            shadowsAssets ??= Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
            if (shadowsAssets && shadowsAssets.OrbitalEarth)
            {
                var earth = InstantiateShadowsOrbitalEarth(shadowsAssets.OrbitalEarth, parent, position, diameter);
                if (earth) return earth;
            }
            var shader = Resources.Load<Shader>("ShadowsEarthOrbital");
            if (!shadowsAssets || !shadowsAssets.EarthMap || !shader)
                return FreeCelestial(parent, "Earth", position, diameter, new Color(.22f, .52f, .76f), true, false);

            const int columns = 128, rows = 64;
            var vertices = new Vector3[(columns + 1) * (rows + 1)];
            var uv = new Vector2[vertices.Length];
            var indices = new int[columns * rows * 6];
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= columns; x++)
            {
                float u = (float)x / columns, v = (float)y / rows;
                float longitude = u * Mathf.PI * 2f, latitude = (v - .5f) * Mathf.PI;
                float ring = Mathf.Cos(latitude);
                int i = y * (columns + 1) + x;
                vertices[i] = new Vector3(Mathf.Cos(longitude) * ring, Mathf.Sin(latitude), Mathf.Sin(longitude) * ring);
                uv[i] = new Vector2(u, v);
            }
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                int a = y * (columns + 1) + x, b = a + columns + 1, i = (y * columns + x) * 6;
                indices[i] = a; indices[i + 1] = b; indices[i + 2] = a + 1;
                indices[i + 3] = a + 1; indices[i + 4] = b; indices[i + 5] = b + 1;
            }
            var globe = ShadowsMarker(parent, "Earth", position);
            globe.localScale = Vector3.one * (diameter * .5f);
            globe.localRotation = Quaternion.Euler(0f, 138f, -17f);
            var mesh = new Mesh { name = "Earth orbital globe", vertices = vertices, normals = vertices, uv = uv, triangles = indices };
            mesh.RecalculateBounds();
            var material = new Material(shader);
            material.SetTexture("_BaseMap", shadowsAssets.EarthMap);
            freeOrbitAssets.Add(mesh);
            freeOrbitAssets.Add(material);
            globe.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            globe.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return globe;
        }

        Transform InstantiateShadowsOrbitalEarth(GameObject prefab, Transform parent, Vector3 position, float diameter)
        {
            var globe = ShadowsMarker(parent, "Earth", position);
            globe.gameObject.SetActive(false);
            var visual = Instantiate(prefab, globe, false).transform;
            var glow = visual.Find("EarthGlow");
            if (glow) glow.gameObject.SetActive(false);
            RepairShadowsActorMaterials(visual.gameObject);

            // Colliders belong to neither the approach cinematic nor the escort backdrop.
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (var body in visual.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }

            globe.gameObject.SetActive(true);
            var renderers = visual.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0)
            {
                globe.gameObject.SetActive(false);
                Destroy(globe.gameObject);
                return null;
            }

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (size <= .001f)
            {
                globe.gameObject.SetActive(false);
                Destroy(globe.gameObject);
                return null;
            }

            visual.localPosition -= globe.InverseTransformPoint(bounds.center);
            globe.localScale = Vector3.one * (diameter / size);
            return globe;
        }

        void BuildShadowsEarth()
        {
            if (shadowsEarthWorld) return;
            shadowsAssets ??= Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
            var surface = SidonSurface.Ensure();
            if (!surface) throw new System.InvalidOperationException("Mission 02 requires Earth's Canopy Landing assets.");
            shadowsEarthWorld = new GameObject("New Eden · Canopy Landing industrial district");
            shadowsEarthWorld.transform.SetParent(surface.transform, false);
            shadowsEarthWorld.transform.position = NewEdenOrigin;
            var site = shadowsEarthWorld.transform;
            var brokenWall = shadowsAssets ? shadowsAssets.BrokenWall : null;
            var cableRig = shadowsAssets ? shadowsAssets.CableRig : null;
            var cargoCase = shadowsAssets ? shadowsAssets.CargoCase : null;
            shadowsEarth = ShadowsMarker(site, "New Eden landing checkpoint", new Vector3(0f, .04f, -76f));
            ShadowsPart(site, "Service road", new Vector3(0f, .043f, -5f),
                new Vector3(12f, .025f, 172f), shadowsAssets && shadowsAssets.Asphalt ? shadowsAssets.Asphalt : shadowsSteel, false);
            ShadowsWorldLabel(site, "NEW EDEN  /  EARTH", new Vector3(0f, 4.65f, -56f), 1f);
            ShadowsWorldLabel(site, "WATER EXCHANGE", new Vector3(0f, 4.2f, -44f), .55f);
            for (int i = 0; i < 5; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                float z = -68f + i * 31f;
                Vector3 foot = Ground(site.TransformPoint(new Vector3(side * (27f + 6f * (i % 2)), 0f, z)));
                BuildShadowsTower(site, site.InverseTransformPoint(foot), 5 + (i * 3 % 5));
            }

            var market = ShadowsMarker(site, "Survivor settlement", new Vector3(0f, 0f, -43f));
            var serviceModule = Resources.Load<GameObject>("WorldAdditions/meridian-emergency-command-post");
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float z = (i / 2) * 8f;
                DressShadowsStructure(market, serviceModule, new Vector3(side * 11.6f, 1.45f, z),
                    new Vector3(6f, 3f, 7.5f), Quaternion.Euler(0f, side * 90f, 0f), solid: true);
                if (shadowsAssets)
                {
                    var facing = Quaternion.Euler(0f, side * 90f, 0f);
                    DressShadowsStructure(market, brokenWall,
                        new Vector3(side * 8.25f, 1.45f, z), new Vector3(7.5f, 2.9f, .6f), facing);
                    DressShadowsStructure(market, cableRig,
                        new Vector3(side * 6.1f, 2.42f, z), new Vector3(7f, .65f, .6f), facing);
                    DressShadowsStructure(market, cargoCase,
                        new Vector3(side * 7.1f, .45f, z - 2f), new Vector3(1.7f, .9f, 1.3f), facing);
                }

                ShadowsActor(market, civilianModel, "New Eden survivor", new Vector3(side * 5.7f, 0f, z), Vector3.left * side);
            }
            shadowsFuel = ShadowsPart(market, "Water pump", new Vector3(4.2f, .75f, 7f),
                new Vector3(1.3f, 1.55f, 1.3f), shadowsSignal);
            shadowsMechanic = ShadowsActor(market, civilianModel, "New Eden mechanic", new Vector3(2.8f, 0f, 6.5f), Vector3.back);

            var depot = ShadowsMarker(site, "Pirate logistics depot", new Vector3(0f, 0f, 16f));
            shadowsDepot = ShadowsMarker(depot, "Logistics depot checkpoint", new Vector3(0f, .05f, -18f));
            ShadowsPart(depot, "Detention perimeter west", new Vector3(-19f, 2.6f, 0f), new Vector3(.55f, 5.2f, 29f), shadowsSteel);
            ShadowsPart(depot, "Detention perimeter east", new Vector3(19f, 2.6f, 0f), new Vector3(.55f, 5.2f, 29f), shadowsSteel);
            ShadowsPart(depot, "West frontage", new Vector3(-10f, 2.35f, -14f), new Vector3(12f, 4.7f, .5f), shadowsSteel);
            ShadowsPart(depot, "East frontage", new Vector3(10f, 2.35f, -14f), new Vector3(12f, 4.7f, .5f), shadowsSteel);
            ShadowsPart(depot, "Overhead bridge", new Vector3(0f, 4.9f, -14f), new Vector3(11f, 1.2f, 3f), shadowsSteel);
            for (int i = 0; i < 6; i++)
            {
                float x = i % 2 == 0 ? -7.5f : 8f;
                float z = -9f + i * 3.65f;
                DressShadowsStructure(depot, cargoCase, new Vector3(x, .83f, z), new Vector3(4.4f, 1.65f, 2.4f),
                    Quaternion.identity, solid: true);
            }
            ShadowsPart(depot, "Records divider", new Vector3(6f, 2.5f, 9.5f),
                new Vector3(.38f, 5f, 15f), shadowsSteel);
            ShadowsPart(depot, "Detention divider", new Vector3(-6f, 2.5f, 9.5f),
                new Vector3(.38f, 5f, 15f), shadowsSteel);
            ShadowsPart(depot, "Detention back wall", new Vector3(-10.8f, 2.5f, 13.5f),
                new Vector3(9.5f, 5f, .45f), shadowsSteel);
            ShadowsPart(depot, "Detention outer wall", new Vector3(-15.4f, 2.5f, 9f),
                new Vector3(.45f, 5f, 9f), shadowsSteel);
            shadowsCell = ShadowsMarker(depot, "Kai's cell lock", new Vector3(-10.75f, .04f, 4.6f));
            for (int i = 0; i < 7; i++)
                ShadowsPart(shadowsCell, "Cell locking rail", new Vector3((i - 3) * 1.27f, 1.4f, 0f),
                    new Vector3(.11f, 2.8f, .13f), shadowsSteel);
            ShadowsPart(shadowsCell, "Cell keypad", new Vector3(0f, 1.35f, -.13f),
                new Vector3(.32f, .3f, .15f), shadowsSignal, false);
            shadowsKai = SpawnShadowsKai(depot, new Vector3(-10.9f, 0f, 8.5f));
            shadowsData = ShadowsMarker(depot, "Kai's encrypted module", new Vector3(11f, .05f, 12.5f));
            ShadowsPart(shadowsData, "Encrypted data terminal", new Vector3(0f, .62f, 0f),
                new Vector3(1.7f, 1.25f, .69f), shadowsSignal);
            shadowsEvidence = ShadowsMarker(depot, "Pirate supply records", new Vector3(15f, .05f, -3f));
            ShadowsPart(shadowsEvidence, "Optional evidence console", new Vector3(0f, .62f, 0f),
                new Vector3(.8f, 1.24f, .6f), shadowsWarm);
            if (shadowsHaveEvidence) shadowsEvidence.gameObject.SetActive(false);

            shadowsHangar = ShadowsMarker(site, "Kai's impounded jet", new Vector3(0f, .06f, 61f));
            ShadowsPart(site, "Hangar shelter", new Vector3(0f, 7f, 61f), new Vector3(39f, .45f, 31f), shadowsSteel);
            for (int side = -1; side <= 1; side += 2)
                ShadowsPart(site, "Hangar side wall", new Vector3(side * 19f, 3.5f, 61f),
                    new Vector3(.45f, 7f, 31f), shadowsSteel);
            for (int i = -1; i <= 1; i++) BuildShadowsPad(site, shadowsHangar.localPosition + Vector3.right * (i * 12f));
        }

        void BuildShadowsTower(Transform site, Vector3 foot, int floorCount)
        {
            var tower = ShadowsMarker(site, "Grounded New Eden high-rise", foot);
            const float width = 15f, floorHeight = 3.25f;
            float height = floorCount * floorHeight;
            var concrete = shadowsAssets && shadowsAssets.Concrete ? shadowsAssets.Concrete : shadowsStone;
            var alloy = shadowsAssets && shadowsAssets.OxideSteel ? shadowsAssets.OxideSteel : shadowsSteel;
            ShadowsPart(tower, "Concrete foundation", new Vector3(0f, -.7f, 0f), new Vector3(width + 1f, 2f, width + 1f), concrete);
            ShadowsPart(tower, "Enclosed building core", new Vector3(0f, height * .5f, 0f), new Vector3(width, height, width), concrete);
            ShadowsPart(tower, "Roof slab", new Vector3(0f, height + .21f, 0f), new Vector3(width + .7f, .43f, width + .7f), alloy);
            var windows = shadowsAssets ? shadowsAssets.WindowWall : null;
            for (int face = 0; face < 4; face++)
            {
                var orientation = Quaternion.Euler(0f, 90f * face, 0f);
                var faceRoot = ShadowsMarker(tower, "Exterior elevation", orientation * Vector3.forward * (width * .5f + .2f));
                faceRoot.localRotation = orientation;
                for (int level = 0; level < floorCount; level++)
                    DressShadowsStructure(faceRoot, windows, new Vector3(0f, (level + .5f) * floorHeight, 0f),
                        new Vector3(width + .05f, floorHeight, .44f), Quaternion.identity);
            }
            ShadowsPart(tower, "Roof ventilation unit", new Vector3(-2.8f, height + .9f, 1.6f),
                new Vector3(4.2f, 1.2f, 3.5f), alloy);
            StaticBatchingUtility.Combine(tower.gameObject);
        }

        Avatar shadowsVossAvatar;

        Transform SpawnShadowsKai(Transform parent, Vector3 position)
        {
            var anchor = SpawnShadowsHuman(parent, "HelixResidents/Gio", "Kai", position, ref shadowsKaiAvatar);
            StyleShadowsClothing(anchor, "worksuit", new Color(.43f, .72f, .84f), false);
            AddShadowsUniformMark(anchor, shadowsWarm);
            return anchor;
        }

        Transform SpawnShadowsHuman(Transform parent, string resource, string name, Vector3 position, ref Avatar avatar)
        {
            var model = Resources.Load<GameObject>(resource);
            if (!model) return ShadowsActor(parent, soldierModel, name, position, Vector3.back);
            var anchor = ShadowsMarker(parent, name, position);
            anchor.localRotation = Quaternion.LookRotation(Vector3.back);
            var visual = Instantiate(model, anchor, false);
            var bones = visual.GetComponentsInChildren<Transform>(true);
            if (!avatar) avatar = HelixResidentDialogue.BuildMakeHumanAvatar(visual, bones);
            var animator = visual.GetComponent<Animator>();
            if (!animator) animator = visual.AddComponent<Animator>();
            animator.avatar = avatar;
            if (animator.isHuman && animator.avatar.isValid)
            {
                ResortHumanMotion.FitStandingRig(animator, visual.transform);
                var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
                var motion = anchor.gameObject.AddComponent<PenalColonyActor>();
                motion.Bind(animator, locomotion ? locomotion.Idle : cast.CivilianIdle,
                    locomotion ? locomotion.Walk : cast.CivilianWalk, null);
                anchor.gameObject.AddComponent<ShadowsGroundedVisual>().Bind(visual.transform);
            }

            var jaw = System.Array.Find(bones, bone => bone.name.Equals("jaw", System.StringComparison.OrdinalIgnoreCase));
            if (jaw)
            {
                var lip = anchor.gameObject.AddComponent<CompanionAudioLipSync>();
                lip.Jaw = jaw;
                lip.JawLocalAxis = jaw.InverseTransformDirection(anchor.right);
                lip.AudioSensitivity = 10f;
                lip.MinimumAudibleLevel = .008f;
                lip.MaxJawDegrees = 15f;
            }
            return anchor;
        }

        void StyleShadowsClothing(Transform actor, string piece, Color tint, bool replaceAlbedo)
        {
            foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i] || (!renderer.name.Contains(piece, System.StringComparison.OrdinalIgnoreCase) &&
                        !materials[i].name.Contains(piece, System.StringComparison.OrdinalIgnoreCase))) continue;
                    var material = new Material(materials[i]);
                    if (material.HasProperty("baseColorFactor")) material.SetColor("baseColorFactor", tint);
                    else if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
                    else if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
                    if (replaceAlbedo && material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", null);
                    if (replaceAlbedo && material.HasProperty("_MainTex")) material.SetTexture("_MainTex", null);
                    shadowsMaterials.Add(material);
                    materials[i] = material;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        void AddShadowsUniformMark(Transform actor, Material material)
        {
            var animator = actor.GetComponentInChildren<Animator>(true);
            if (!animator || !animator.isHuman) return;
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!chest) return;
            var badge = ShadowsPart(actor, "Uniform communicator", new Vector3(.105f, 1.33f, .14f),
                new Vector3(.062f, .103f, .018f), material, false);
            badge.SetParent(chest, true);
        }

        void UnloadShadowsEarth()
        {
            if (shadowsEarthWorld) Destroy(shadowsEarthWorld);
            shadowsEarthWorld = null;
        }

        Transform DressShadowsStructure(Transform parent, GameObject model, Vector3 position, Vector3 dimensions, Quaternion facing, bool solid = false)
        {
            if (!model) return null;
            var mount = ShadowsMarker(parent, model.name, position);
            var detail = Instantiate(model, mount, false);
            var renderers = detail.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { Destroy(mount.gameObject); return null; }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                var finish = shadowsAssets ? shadowsAssets.OxideSteel : null;
                if (!finish) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var existing = materials[i];
                    if (!existing || !existing.shader || !existing.shader.isSupported ||
                        existing.shader.name == "Standard" || existing.name == "Default-Material")
                        materials[i] = finish;
                }
                renderer.sharedMaterials = materials;
            }
            foreach (var collider in detail.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var size = bounds.size;
            mount.localScale = new Vector3(dimensions.x / Mathf.Max(size.x, .1f),
                dimensions.y / Mathf.Max(size.y, .1f), dimensions.z / Mathf.Max(size.z, .1f));
            detail.transform.localPosition -= mount.InverseTransformDirection(bounds.center - mount.position);
            mount.localRotation = facing;
            if (solid) mount.gameObject.AddComponent<BoxCollider>().size = bounds.size;
            return mount;
        }

        void ShadowsWorldLabel(Transform parent, string title, Vector3 position, float scale)
        {
            var anchor = ShadowsMarker(parent, title, position);
            var sign = anchor.gameObject.AddComponent<TextMeshPro>();
            sign.text = title;
            sign.alignment = TextAlignmentOptions.Center;
            sign.color = new Color(.64f, .91f, .96f);
            sign.fontSize = scale * 5f;
            sign.rectTransform.sizeDelta = new Vector2(22f, 3f);
        }

        readonly System.Collections.Generic.Dictionary<Material, Material> shadowsUrpMaterials = new();

        void RepairShadowsActorMaterials(GameObject actor)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return;
            foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    var source = slots[i];
                    if (!source) continue;
                    var sourceShader = source.shader;
                    if (sourceShader && sourceShader.isSupported &&
                        source.GetTag("RenderPipeline", false).StartsWith("Universal", System.StringComparison.Ordinal)) continue;
                    if (!shadowsUrpMaterials.TryGetValue(source, out var compatible))
                    {
                        compatible = new Material(shader) { name = source.name + " (Mission 02 URP)" };
                        var albedo = source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") :
                            source.HasProperty("baseColorTexture") ? source.GetTexture("baseColorTexture") : null;
                        if (albedo) compatible.SetTexture("_BaseMap", albedo);
                        compatible.SetColor("_BaseColor", source.HasProperty("_Color")
                            ? source.GetColor("_Color") : new Color(.22f, .25f, .29f));
                        var normal = source.HasProperty("_BumpMap") ? source.GetTexture("_BumpMap") : null;
                        if (normal)
                        {
                            compatible.SetTexture("_BumpMap", normal);
                            compatible.EnableKeyword("_NORMALMAP");
                        }
                        shadowsUrpMaterials.Add(source, compatible);
                        shadowsMaterials.Add(compatible);
                    }
                    slots[i] = compatible;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = slots;
            }
        }

    }
}
