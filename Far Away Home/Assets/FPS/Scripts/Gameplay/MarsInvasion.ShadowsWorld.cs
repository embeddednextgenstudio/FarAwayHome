using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        static readonly Vector3 NewEdenOrigin = new(4200f, 1260f, -3600f);
        Material shadowsStone, shadowsSteel, shadowsSignal, shadowsWarm, shadowsGreen, shadowsGlass;
        Transform shadowsSauropod;
        Transform[] shadowsSauropodLegs;
        bool shadowsLightingCaptured, previousFog;
        Color previousFogColor;
        FogMode previousFogMode;
        float previousFogDensity;
        Material previousShadowsSky;

        void ApplyShadowsEarthLighting()
        {
            if (shadowsLightingCaptured) return;
            shadowsLightingCaptured = true;
            previousFog = RenderSettings.fog;
            previousFogColor = RenderSettings.fogColor;
            previousFogMode = RenderSettings.fogMode;
            previousFogDensity = RenderSettings.fogDensity;
            previousShadowsSky = RenderSettings.skybox;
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
            shadowsGreen = ShadowsMaterial(shader, new Color(.22f, .38f, .23f));
            shadowsGlass = ShadowsMaterial(shader, new Color(.28f, .68f, .63f, .17f));
            if (shadowsGlass.HasProperty("_Surface"))
            {
                shadowsGlass.SetFloat("_Surface", 1f);
                shadowsGlass.SetOverrideTag("RenderType", "Transparent");
                shadowsGlass.SetFloat("_SrcBlend", 5f);
                shadowsGlass.SetFloat("_DstBlend", 10f);
                shadowsGlass.SetFloat("_ZWrite", 0f);
                shadowsGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                shadowsGlass.renderQueue = 3000;
            }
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
            actor.name = name;
            actor.transform.SetLocalPositionAndRotation(at, Quaternion.LookRotation(forward));
            foreach (var shape in actor.GetComponentsInChildren<Collider>(true)) shape.enabled = false;
            foreach (var body in actor.GetComponentsInChildren<Rigidbody>(true))
            { body.isKinematic = true; body.detectCollisions = false; }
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

            Vector3 outpost = Opening + new Vector3(-382f, 0f, 150f);
            if (TryAssaultGround(outpost, out var outpostFoot)) outpost = outpostFoot;
            shadowsOutpostSite = ShadowsMarker(shadowsMarsWorld.transform, "Voss research outpost", outpost + Vector3.up * .16f);
            shadowsOutpost = ShadowsMarker(shadowsOutpostSite, "Outpost gate", new Vector3(0f, .12f, -19f));
        }

        bool TryFindShadowsDeparture(out Vector3 road, out Quaternion heading)
        {
            Vector3 requested = Opening + new Vector3(-90f, 0f, 45f);
            for (int i = 0; i < 144; i++)
            {
                float angle = i * 2.399963f;
                float radius = 8f * Mathf.Sqrt(i);
                Vector3 candidate = requested + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!CityStreet.LocalGround(group.transform, candidate, 1.4f, 12f, out road)) continue;
                Vector3 approach = shadowsOutpost.position - Vector3.forward * 12f;
                Vector3 bearing = Vector3.ProjectOnPlane(approach - road, Vector3.up);
                if (bearing.sqrMagnitude < 40f * 40f) continue;
                Vector3 forward = bearing.normalized;
                heading = Quaternion.LookRotation(forward);
                if (!ClearShadowsDeparture(road, forward, heading * Vector3.right) ||
                    !TraceShadowsAccessLane(road, forward, bearing.magnitude, approach.y)) continue;
                MarkShadowsAccessLane(road, forward, bearing.magnitude);
                return true;
            }
            road = default;
            heading = Quaternion.identity;
            return false;
        }

        bool ClearShadowsDeparture(Vector3 road, Vector3 forward, Vector3 right)
        {
            for (int lane = -1; lane <= 1; lane++)
            {
                Vector3 previous = road + right * (lane * 3f) - forward * 3f;
                if (!CityStreet.LocalGround(group.transform, previous, 1.1f, 1.1f, out previous)) return false;
                for (int step = 0; step < 19; step++)
                {
                    if (Physics.CheckCapsule(previous + Vector3.up * 1.05f, previous + Vector3.up * 2.25f,
                        .95f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                    if (step == 18) break;
                    Vector3 next = previous + forward * 1.5f;
                    if (!CityStreet.LocalGround(group.transform, next, .6f, .6f, out next) ||
                        Physics.SphereCast(previous + Vector3.up * 1.15f, .8f, (next - previous).normalized,
                            out _, (next - previous).magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        return false;
                    previous = next;
                }
            }
            return true;
        }

        bool TraceShadowsAccessLane(Vector3 road, Vector3 forward, float distance, float gateHeight)
        {
            var previous = road;
            for (float meters = 1.5f; meters < distance; meters += 1.5f)
            {
                var next = previous + forward * 1.5f;
                if (!CityStreet.LocalGround(group.transform, next, .9f, .9f, out next)) return false;
                Vector3 step = next - previous;
                if (Physics.SphereCast(previous + Vector3.up * 1.25f, .8f, step.normalized,
                    out _, step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                previous = next;
            }
            return Mathf.Abs(previous.y - gateHeight) <= 5f;
        }

        void MarkShadowsAccessLane(Vector3 road, Vector3 forward, float distance)
        {
            shadowsTravelMarkers = new GameObject("Outpost access lane markers");
            shadowsTravelMarkers.transform.SetParent(shadowsMarsWorld.transform, false);
            var position = road;
            for (int step = 1; step * 1.5f < distance; step++)
            {
                if (!CityStreet.LocalGround(group.transform, position + forward * 1.5f, .9f, .9f, out position))
                    break;
                if (step % 12 != 0) continue;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                for (int side = -1; side <= 1; side += 2)
                    ShadowsPart(shadowsTravelMarkers.transform, "Outpost lane beacon",
                        position + right * (side * 2.1f) + Vector3.up * 1.3f,
                        new Vector3(.22f, 2.6f, .22f), shadowsSignal, false);
            }
        }

        void BuildShadowsOutpost()
        {
            if (shadowsVoss) return;
            var site = shadowsOutpostSite;
            ShadowsPart(site, "Outpost foundation", new Vector3(0f, -.25f, 3f),
                new Vector3(53f, .5f, 62f), shadowsStone);
            for (int side = -1; side <= 1; side += 2)
            {
                ShadowsPart(site, "Security gate pier", new Vector3(side * 5f, 2.5f, -20f),
                    new Vector3(1.25f, 5f, 1.25f), shadowsSteel);
                ShadowsPart(site, "Gate status", new Vector3(side * 5f, 3.8f, -20.65f),
                    new Vector3(.64f, .25f, .07f), shadowsSignal, false);
            }
            ShadowsPart(site, "Sanctuary habitat", new Vector3(-13f, .28f, 4f),
                new Vector3(19f, .55f, 24f), shadowsGreen);
            ShadowsPart(site, "Sanctuary viewing glass", new Vector3(-3.35f, 2.45f, 4f),
                new Vector3(.11f, 4.8f, 24f), shadowsGlass);
            ShadowsPart(site, "Sanctuary canopy", new Vector3(-13f, 5.2f, 4f),
                new Vector3(19f, .4f, 24f), shadowsSteel);
            for (int i = 0; i < 8; i++)
            {
                float x = -20f + (i % 3) * 4.3f;
                float z = -4f + i * 2.3f;
                ShadowsPart(site, "Habitat planting", new Vector3(x, .92f, z), new Vector3(2f, 1.8f, 2.2f),
                    shadowsGreen, false, PrimitiveType.Sphere);
            }
            BuildShadowsSauropod(site);
            var lab = ShadowsMarker(site, "Voss briefing lab", new Vector3(8f, 0f, 14f));
            ShadowsPart(lab, "Briefing room rear", new Vector3(0f, 2.1f, 5.8f),
                new Vector3(15f, 4.4f, .35f), shadowsSteel);
            ShadowsPart(lab, "Briefing roof", new Vector3(0f, 4.4f, 0f),
                new Vector3(15f, .45f, 12f), shadowsSteel);
            ShadowsPart(lab, "Flight recorder table", new Vector3(0f, .67f, 2.9f),
                new Vector3(2.5f, 1.32f, .9f), shadowsSteel);
            ShadowsPart(lab, "Recorder projection", new Vector3(0f, 2.35f, 3.1f),
                new Vector3(1.75f, 1.75f, 1.75f), shadowsSignal, false, PrimitiveType.Sphere);
            shadowsVoss = ShadowsActor(lab, Resources.Load<GameObject>("Genesis/Scientist"),
                "Dr. Elias Voss", new Vector3(-2.2f, 0f, 1f), Vector3.back);
            shadowsApron = ShadowsMarker(site, "Outpost interceptor", new Vector3(17f, .05f, -12f));
            BuildShadowsPad(site, shadowsApron.localPosition);
        }

        void BuildShadowsPad(Transform site, Vector3 at)
        {
            ShadowsPart(site, "Interceptor apron", at - Vector3.up * .18f, new Vector3(14f, .32f, 20f), shadowsSteel);
            for (int side = -1; side <= 1; side += 2)
                ShadowsPart(site, "Apron strip", at + new Vector3(side * 5.6f, .02f, 0f),
                    new Vector3(.12f, .06f, 15f), shadowsSignal, false);
            var jet = PlayerJet.LoadPrefab();
            if (!jet) return;
            var display = Fighter(jet, site, "Parked interceptor");
            display.localPosition = at + new Vector3(0f, 1.1f, 2.5f);
            display.localRotation = Quaternion.identity;
            foreach (var collider in display.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in display.GetComponentsInChildren<Rigidbody>(true))
            { body.isKinematic = true; body.detectCollisions = false; }
        }

        void BuildShadowsSauropod(Transform site)
        {
            shadowsSauropod = ShadowsMarker(site, "Reconstructed sauropod", new Vector3(-12f, .51f, 2.4f));
            ShadowsPart(shadowsSauropod, "Body", new Vector3(0f, 2.08f, 0f), new Vector3(1.65f, 1.7f, 4.5f),
                shadowsGreen, false, PrimitiveType.Sphere);
            var neck = ShadowsPart(shadowsSauropod, "Neck", new Vector3(0f, 3.1f, 1.45f),
                new Vector3(.54f, 2.64f, .59f), shadowsGreen, false, PrimitiveType.Capsule);
            neck.localRotation = Quaternion.Euler(24f, 0f, 0f);
            ShadowsPart(shadowsSauropod, "Head", new Vector3(0f, 4.65f, 2.3f), new Vector3(.61f, .54f, 1.02f),
                shadowsGreen, false, PrimitiveType.Sphere);
            var tail = ShadowsPart(shadowsSauropod, "Tail", new Vector3(0f, 1.85f, -2.95f),
                new Vector3(.4f, .42f, 3.85f), shadowsGreen, false, PrimitiveType.Sphere);
            tail.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            shadowsSauropodLegs = new Transform[4];
            for (int i = 0; i < 4; i++)
                shadowsSauropodLegs[i] = ShadowsPart(shadowsSauropod, "Leg",
                    new Vector3(i % 2 == 0 ? -.57f : .57f, 1.02f, i < 2 ? -1.02f : 1.05f),
                    new Vector3(.4f, 1.04f, .43f), shadowsGreen, false, PrimitiveType.Capsule);
        }

        void TickShadowsSanctuary()
        {
            if (!shadowsSauropod || (shadowsSauropod.position - player.transform.position).sqrMagnitude > 55f * 55f)
                return;
            float walk = Time.time * .18f;
            shadowsSauropod.localPosition = new Vector3(-12f + Mathf.Cos(walk) * 2.25f, .51f,
                2.4f + Mathf.Sin(walk) * 4.8f);
            shadowsSauropod.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(walk), 0f, Mathf.Cos(walk) * 2f));
            for (int i = 0; i < shadowsSauropodLegs.Length; i++)
                shadowsSauropodLegs[i].localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 2.6f + i * Mathf.PI * .5f) * 12f, 0f, 0f);
        }

        void BuildShadowsEarth()
        {
            if (shadowsEarthWorld) return;
            shadowsEarthWorld = new GameObject("Shadows of Earth - New Eden");
            shadowsEarthWorld.transform.SetParent(group.transform, false);
            shadowsEarthWorld.transform.position = NewEdenOrigin;
            var site = shadowsEarthWorld.transform;
            shadowsEarth = ShadowsMarker(site, "New Eden landing checkpoint", new Vector3(0f, .04f, -76f));
            ShadowsPart(site, "New Eden terrain", new Vector3(0f, -.5f, 0f),
                new Vector3(176f, 1f, 228f), shadowsStone);
            ShadowsPart(site, "Service road", new Vector3(0f, .013f, -5f),
                new Vector3(12f, .025f, 172f), shadowsSteel, false);
            for (int i = 0; i < 5; i++)
            {
                float z = -73f + i * 34f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float height = 11f + (i * 11 % 19);
                    var shell = ShadowsPart(site, "Ruined arcology", new Vector3(side * (40f + i * 3f), height * .5f, z),
                        new Vector3(12f + i * 2f, height, 17f), shadowsSteel);
                    shell.localRotation = Quaternion.Euler(0f, side * (i * 9f), side * (2f + i));
                    ShadowsPart(site, "Collapsed facade", new Vector3(side * 25f, 2.8f, z + 6f),
                        new Vector3(9f, 5.5f, .8f), shadowsStone).localRotation = Quaternion.Euler(13f, side * 22f, 0f);
                }
            }

            var market = ShadowsMarker(site, "Survivor settlement", new Vector3(0f, 0f, -43f));
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float z = (i / 2) * 8f;
                ShadowsPart(market, "Shelter wall", new Vector3(side * 8.5f, 1.35f, z),
                    new Vector3(.35f, 2.7f, 8f), shadowsStone);
                ShadowsPart(market, "Market awning", new Vector3(side * 6.9f, 2.65f, z),
                    new Vector3(4.5f, .25f, 7.5f), shadowsWarm, false);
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
                ShadowsPart(depot, "Cargo cover", new Vector3(x, .83f, z), new Vector3(4.4f, 1.65f, 2.4f), shadowsStone);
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
            shadowsKai = ShadowsActor(depot, soldierModel, "Kai", new Vector3(-10.9f, 0f, 8.5f), Vector3.back);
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

        void BuildShadowsKronRoom()
        {
            shadowsKronWorld = new GameObject("Kron's command chamber");
            shadowsKronWorld.transform.SetParent(group.transform, false);
            shadowsKronWorld.transform.position = NewEdenOrigin + new Vector3(185f, 84f, 15f);
            var room = shadowsKronWorld.transform;
            ShadowsPart(room, "Command deck", new Vector3(0f, -.2f, 0f), new Vector3(14f, .4f, 13f), shadowsSteel);
            ShadowsPart(room, "Observation port", new Vector3(0f, 2.5f, 5.8f), new Vector3(13.5f, 5f, .4f), shadowsSteel);
            ShadowsPart(room, "Mars projection", new Vector3(.7f, 1.43f, 1f), new Vector3(1.15f, 1.15f, 1.15f),
                shadowsWarm, false, PrimitiveType.Sphere);
            shadowsKron = ShadowsActor(room, commanderModel, "Captain Kron", new Vector3(.6f, 0f, 2.2f), Vector3.back);
            shadowsLieutenant = ShadowsActor(room, soldierModel, "Lieutenant", new Vector3(-1.7f, 0f, .7f), Vector3.right);
            var light = new GameObject("Command chamber rim light").AddComponent<Light>();
            light.transform.SetParent(room, false);
            light.transform.localPosition = new Vector3(-2.2f, 3.5f, 1.2f);
            light.type = LightType.Point;
            light.color = new Color(.28f, .61f, 1f);
            light.intensity = 4f;
            light.range = 10f;
        }
    }
}
