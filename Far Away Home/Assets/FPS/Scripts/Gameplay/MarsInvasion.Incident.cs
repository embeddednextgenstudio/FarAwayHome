using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {

        MarsDayNightWeather raidWeather;
        Light playerVisorLight, allyVisorLight, reflectionLight;
        Transform visorAlly, allyVisorHead, reflectionRig;
        Camera reflectionCamera;
        GameObject reflectionAvatar;
        float nextReflectionCheck;
        RenderTexture reflectionTexture;
        Texture2D raidVisorGlass;
        GUIStyle raidVisorCaption;
        bool blackoutRequested, visorActive;
        float blackoutStrength, visorStarted, impactAt = -10f, nextContactCheck;
        int reflectionFrame = -1;
        Combatant visorContact;
        LineRenderer contactProjection;
        Material opticsProjectionMaterial;
        Transform allyOpticIndicator;

        Material savedSky, blackoutSky;
        float savedSkyExposure, savedSkyDaylight, savedAmbientIntensity, savedReflections;
        Color savedAmbient, savedFog;
        UnityEngine.Rendering.AmbientMode savedAmbientMode;
        (Light Light, float Intensity)[] districtSun;
        bool fallbackLighting;
        UnityEngine.SceneManagement.Scene lightingScene;

        void CaptureRaidLighting()
        {
            if (fallbackLighting) return;
            fallbackLighting = true;
            lightingScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbient = RenderSettings.ambientLight;
            savedAmbientIntensity = RenderSettings.ambientIntensity;
            savedReflections = RenderSettings.reflectionIntensity;
            savedFog = RenderSettings.fogColor;
            var lights = new System.Collections.Generic.List<(Light, float)>();
            foreach (var light in FindObjectsByType<Light>())
                if (light.type == LightType.Directional && light.isActiveAndEnabled && light.gameObject.scene == lightingScene)
                    lights.Add((light, light.intensity));
            districtSun = lights.ToArray();

            savedSky = RenderSettings.skybox;
            if (savedSky && (savedSky.HasProperty("_Exposure") || savedSky.HasProperty("_Daylight")))
                blackoutSky = new Material(savedSky) { name = "Invasion blackout sky" };
            else
            {
                var shader = Resources.Load<Shader>("AnimeMarsSky");
                if (shader && shader.isSupported) blackoutSky = new Material(shader) { name = "Invasion blackout sky" };
            }
            if (!blackoutSky) return;
            if (blackoutSky.HasProperty("_Exposure")) savedSkyExposure = blackoutSky.GetFloat("_Exposure");
            if (blackoutSky.HasProperty("_Daylight")) savedSkyDaylight = blackoutSky.GetFloat("_Daylight");
        }

        void ApplyRaidLighting()
        {
            if (!fallbackLighting) return;
            if (blackoutStrength <= 0f) { RestoreRaidLighting(); return; }
            float light = 1f - blackoutStrength;
            foreach (var sun in districtSun)
                if (sun.Light) sun.Light.intensity = sun.Intensity * Mathf.Lerp(.06f, 1f, light);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(new Color(.056f, .078f, .13f), savedAmbient, light);
            RenderSettings.ambientIntensity = savedAmbientIntensity * Mathf.Lerp(.38f, 1f, light);
            RenderSettings.reflectionIntensity = savedReflections * Mathf.Lerp(.25f, 1f, light);
            RenderSettings.fogColor = Color.Lerp(new Color(.056f, .073f, .11f), savedFog, light);
            if (!blackoutSky) return;
            if (RenderSettings.skybox == savedSky) RenderSettings.skybox = blackoutSky;
            if (blackoutSky.HasProperty("_Exposure")) blackoutSky.SetFloat("_Exposure", savedSkyExposure * Mathf.Lerp(.08f, 1f, light));
            if (blackoutSky.HasProperty("_Daylight")) blackoutSky.SetFloat("_Daylight", savedSkyDaylight * light);
        }

        void RestoreRaidLighting()
        {
            if (!fallbackLighting) return;
            fallbackLighting = false;
            foreach (var sun in districtSun)
                if (sun.Light) sun.Light.intensity = sun.Intensity;
            districtSun = null;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene() == lightingScene)
            {
                RenderSettings.ambientMode = savedAmbientMode;
                RenderSettings.ambientLight = savedAmbient;
                RenderSettings.ambientIntensity = savedAmbientIntensity;
                RenderSettings.reflectionIntensity = savedReflections;
                RenderSettings.fogColor = savedFog;
                if (blackoutSky && RenderSettings.skybox == blackoutSky) RenderSettings.skybox = savedSky;
            }
            if (blackoutSky) Destroy(blackoutSky);
            blackoutSky = null;
        }
        void SetRaidBlackout(bool active, bool immediately = false)
        {
            if (active == blackoutRequested && !immediately) return;
            blackoutRequested = active;
            if (active)
            {
                if (!raidWeather) raidWeather = FindAnyObjectByType<MarsDayNightWeather>();
                if (!raidWeather) CaptureRaidLighting();
                if (immediately) blackoutStrength = 1f;
                if (raidWeather) raidWeather.InvasionBlackout = blackoutStrength;
                else ApplyRaidLighting();
            }
        }

        void TickRaidVisors()
        {
            if (!player || (!blackoutRequested && blackoutStrength <= 0f)) return;
            blackoutStrength = Mathf.MoveTowards(blackoutStrength, blackoutRequested ? 1f : 0f,
                Time.unscaledDeltaTime * (blackoutRequested ? 1.6f : 1.15f));
            if (raidWeather) raidWeather.InvasionBlackout = blackoutStrength;
            else ApplyRaidLighting();
            bool openingStreet = phase == Phase.Cutscene && Time.unscaledTime - since >= OpeningStreetAt + 7f;
            bool groundPlay = phase is Phase.Battle or Phase.Portals or Phase.Patrol or Phase.Runway;
            bool active = blackoutRequested && blackoutStrength >= .7f && (openingStreet || phase is Phase.Battle or Phase.Portals or Phase.Patrol) &&
                player && !player.IsDead;
            if (active != visorActive)
            {
                visorActive = active;
                visorStarted = Time.unscaledTime;
                nextContactCheck = 0f;
                visorContact = null;
                if (playerHealth)
                {
                    playerHealth.OnDamaged -= OnVisorDamage;
                    if (active) playerHealth.OnDamaged += OnVisorDamage;
                }
                if (active)
                {
                    InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                    if (!reflectionRig) BuildVisorReflection();
                }
            }
            if (phase == Phase.Cutscene && blackoutStrength > .05f && sceneSky && !orbitalView)
                sceneSky.enabled = false;
            bool allyActive = blackoutRequested && blackoutStrength >= .7f && (phase == Phase.Cutscene || groundPlay);
            Transform ally = phase == Phase.Patrol ? CompanionBedSleep.CommandOwner?.transform : may;
            if (ally && (!ally.gameObject.activeInHierarchy ||
                (phase == Phase.Patrol && (ally.position - player.transform.position).sqrMagnitude > 55f * 55f))) ally = null;
            if (allyActive && ally)
            {
                if (!allyVisorLight) allyVisorLight = CreateVisorSpot("Companion low-light optics", 17f, 75f, 1.6f);
                if (visorAlly != ally)
                {
                    visorAlly = ally;
                    var animator = ally.GetComponentInChildren<Animator>();
                    allyVisorHead = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
                }
                Vector3 eyes = allyVisorHead ? allyVisorHead.position : ally.position + Vector3.up * 1.53f;
                allyVisorLight.transform.SetPositionAndRotation(eyes + ally.forward * .16f,
                    Quaternion.LookRotation(ally.forward + Vector3.down * .12f));
            }
            if (allyVisorLight) allyVisorLight.enabled = allyActive && ally;
            if (allyActive && ally && allyVisorHead)
            {
                if (!allyOpticIndicator) CreateAllyOpticIndicator();
                if (allyOpticIndicator)
                    allyOpticIndicator.SetPositionAndRotation(allyVisorHead.position + Vector3.up * .054f +
                        ally.forward * .08f + ally.right * .082f, ally.rotation);
            }
            if (allyOpticIndicator) allyOpticIndicator.gameObject.SetActive(allyActive && ally && allyVisorHead);

            var view = cinema ? cinema : player.PlayerCamera;
            if (active && view)
            {
                if (!playerVisorLight)
                    playerVisorLight = CreateVisorSpot("Maximus low-light optics", 52f, 115f, 4f);
                playerVisorLight.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
                if (Time.unscaledTime >= nextContactCheck)
                {
                    nextContactCheck = Time.unscaledTime + .1f;
                    FindVisorContact(view);
                }
            }
            if (playerVisorLight) playerVisorLight.enabled = active && view;
            UpdateContactProjection(active && !cinema);
            TickReflectionCapture(active);
        }

        Material ProjectionMaterial()
        {
            if (opticsProjectionMaterial) return opticsProjectionMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader) opticsProjectionMaterial = new Material(shader) { color = new Color(.48f, .85f, .98f) };
            return opticsProjectionMaterial;
        }

        void CreateAllyOpticIndicator()
        {
            var material = ProjectionMaterial();
            if (!material) return;
            var indicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
            indicator.name = "Companion visor status light";
            indicator.GetComponent<Collider>().enabled = false;
            indicator.GetComponent<Renderer>().sharedMaterial = material;
            allyOpticIndicator = indicator.transform;
            allyOpticIndicator.SetParent(transform, false);
            allyOpticIndicator.localScale = new Vector3(.014f, .011f, .031f);
        }

        void UpdateContactProjection(bool active)
        {
            active = active && visorContact != null && visorContact.Alive;
            if (active && !contactProjection)
            {
                var material = ProjectionMaterial();
                if (!material) return;
                contactProjection = new GameObject("Visor contact projection").AddComponent<LineRenderer>();
                contactProjection.transform.SetParent(transform, false);
                contactProjection.sharedMaterial = material;
                contactProjection.useWorldSpace = false;
                contactProjection.loop = true;
                contactProjection.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                contactProjection.widthMultiplier = .016f;
                contactProjection.positionCount = 4;
                contactProjection.SetPositions(new[]{ Vector3.up * .17f, Vector3.right * .14f,
                    Vector3.down * .17f, Vector3.left * .14f });
            }
            if (!contactProjection) return;
            contactProjection.enabled = active;
            if (active) contactProjection.transform.SetPositionAndRotation(visorContact.Aim + Vector3.up * .82f,
                Quaternion.Euler(0, Time.unscaledTime * 92f, 0));
        }

        Light CreateVisorSpot(string label, float range, float angle, float intensity)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = LightType.Spot;
            light.color = new Color(.54f, .83f, 1f);
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .72f;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        void FindVisorContact(Camera view)
        {
            visorContact = null;
            if (attackers == null) return;
            Vector3 eye = view.transform.position;
            float bestAngle = .972f;
            foreach (var enemy in attackers)
            {
                if (!enemy.Alive || !enemy.Body.activeInHierarchy) continue;
                Vector3 delta = enemy.Aim - eye;
                float distance = delta.magnitude;
                if (distance < .2f || distance > 65f) continue;
                float alignment = Vector3.Dot(delta / distance, view.transform.forward);
                if (alignment <= bestAngle) continue;
                if (Physics.Raycast(eye, delta / distance, out var hit, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(enemy.Body.transform)) continue;
                bestAngle = alignment;
                visorContact = enemy;
            }
        }

        void OnVisorDamage(float damage, GameObject source)
        {
            if (!visorActive || damage <= 0f || !source || Time.unscaledTime - impactAt < .22f) return;
            impactAt = Time.unscaledTime;
            if (!reflectionRig) BuildVisorReflection();
        }

        void BuildVisorReflection()
        {
            var model = player.GetComponent<PlayerCompanionActivities>()?.Avatar;
            if (!model) return;
            var stage = new GameObject("Impact reflection stage");
            stage.SetActive(false);
            reflectionRig = stage.transform;
            reflectionRig.SetParent(transform, false);
            reflectionRig.position = new Vector3(0f, -2500f, 0f);
            reflectionAvatar = Instantiate(model, reflectionRig, false);
            reflectionAvatar.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in reflectionAvatar.GetComponentsInChildren<MonoBehaviour>(true))
            {
                var scope = behaviour.GetType().Namespace;
                if (scope != null && (scope == "UMA" || scope.StartsWith("UMA.", System.StringComparison.Ordinal))) continue;
                behaviour.enabled = false;
            }
            foreach (var collider in reflectionAvatar.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in reflectionAvatar.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
            reflectionTexture = new RenderTexture(320, 160, 16, RenderTextureFormat.ARGB32)
                { name = "Visor impact reflection", useMipMap = false };
            reflectionCamera = new GameObject("Visor reflection camera").AddComponent<Camera>();
            reflectionCamera.transform.SetParent(reflectionRig, true);
            reflectionCamera.enabled = false;
            reflectionCamera.fieldOfView = 26f;
            reflectionCamera.nearClipPlane = .08f;
            reflectionCamera.farClipPlane = 1.15f;
            reflectionCamera.clearFlags = CameraClearFlags.SolidColor;
            reflectionCamera.backgroundColor = Color.clear;
            reflectionCamera.allowHDR = false;
            reflectionCamera.allowMSAA = false;
            reflectionCamera.targetTexture = reflectionTexture;
            var data = reflectionCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            reflectionLight = CreateVisorSpot("Reflection fill", 1.1f, 62f, 3f);
            reflectionLight.transform.SetParent(reflectionRig, true);
            reflectionLight.enabled = false;
            stage.SetActive(true);
        }

        void TickReflectionCapture(bool active)
        {
            if (!reflectionRig) return;
            if (!active || reflectionFrame >= 0)
            {
                if (Time.frameCount != reflectionFrame) reflectionRig.gameObject.SetActive(false);
                return;
            }
            if (!reflectionRig.gameObject.activeSelf) reflectionRig.gameObject.SetActive(true);
            if (Time.unscaledTime - impactAt > .32f || Time.unscaledTime < nextReflectionCheck) return;
            nextReflectionCheck = Time.unscaledTime + .06f;
            bool ready = false;
            foreach (var skin in reflectionAvatar.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (skin.sharedMesh && skin.sharedMesh.vertexCount > 0) { ready = true; break; }
            if (!ready) return;
            var animator = reflectionAvatar.GetComponentInChildren<Animator>();
            if (!TryGetReflectionPose(animator, out var position, out var rotation)) return;
            reflectionCamera.transform.SetPositionAndRotation(position, rotation);
            reflectionLight.transform.SetPositionAndRotation(position, rotation);
            reflectionLight.enabled = true;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = reflectionTexture };
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(reflectionCamera, request);
            reflectionLight.enabled = false;
            reflectionFrame = Time.frameCount;
            reflectionRig.gameObject.SetActive(false);
        }

        internal static bool TryGetReflectionPose(Animator animator, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid) return false;

            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (!head) return false;
            var left = animator.GetBoneTransform(HumanBodyBones.LeftEye);
            var right = animator.GetBoneTransform(HumanBodyBones.RightEye);
            bool hasEyes = left && right && (right.position - left.position).sqrMagnitude > .0001f;
            if (!hasEyes)
            {
                left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                if (!left || !right) return false;
            }

            Vector3 eyeLine = right.position - left.position;
            if (eyeLine.sqrMagnitude <= .0001f) return false;
            Vector3 across = eyeLine.normalized;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, across).normalized;
            if (up.sqrMagnitude < .5f) return false;
            Vector3 front = Vector3.Cross(across, up).normalized;
            Vector3 eyes = hasEyes ? (left.position + right.position) * .5f :
                head.position + up * .07f + front * .06f;
            // UMA's animated head can face away from its enclosing transform. The eye line
            // gives the facial plane, and the eyes in front of the head resolve its facing.
            if (hasEyes && Vector3.Dot(eyes - head.position, front) < -.015f) front = -front;
            float distance = hasEyes ? Mathf.Clamp(Vector3.Distance(left.position, right.position) * 6.2f, .38f, .52f) : .45f;
            position = eyes - up * .021f + front * distance;
            rotation = Quaternion.LookRotation(-front, up);
            return true;
        }

        void DrawRaidVisor()
        {
            if (!visorActive || Event.current.type != EventType.Repaint || FieldTerminal.CapturesInput ||
                PhotoMode.CapturesInput || Time.timeScale <= 0f) return;
            var prior = GUI.color;
            float w = Screen.width, h = Screen.height;
            float boot = Mathf.Clamp01((Time.unscaledTime - visorStarted) / .28f);
            if (!raidVisorGlass) raidVisorGlass = CreateVisorGlass();
            GUI.color = new Color(1, 1, 1, boot);
            GUI.DrawTexture(new Rect(0, 0, w, h), raidVisorGlass);
            float impact = Mathf.Clamp01(1f - (Time.unscaledTime - impactAt) / .36f);
            if (impact > 0f)
            {
                if (reflectionTexture && reflectionFrame >= 0 && Time.frameCount > reflectionFrame)
                {
                    GUI.color = new Color(.69f, .87f, 1f, .48f * impact);
                    GUI.DrawTexture(new Rect(w * .19f, h * .25f, w * .62f, h * .50f),
                        reflectionTexture, ScaleMode.ScaleToFit, true);
                }
                VisorStroke(new Rect(0, h * .11f, w * .018f, h * .77f), new Color(1f, .34f, .14f, impact * .26f));
                VisorStroke(new Rect(w * .982f, h * .11f, w * .018f, h * .77f), new Color(1f, .34f, .14f, impact * .26f));
            }
            raidVisorCaption ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold
            };
            raidVisorCaption.fontSize = Mathf.Clamp(Mathf.RoundToInt(h * .019f), 10, 23);
            raidVisorCaption.normal.textColor = new Color(.64f, .91f, .99f, boot);
            GUI.color = Color.white;
            GUI.Label(new Rect(w * .33f, h * .125f, w * .34f, h * .036f),
                impact > .15f ? "IMPACT" : "LOW LIGHT", raidVisorCaption);
            if (!cinema && visorContact != null && visorContact.Alive && player.PlayerCamera)
                DrawVisorContact(player.PlayerCamera, w, h);
            GUI.color = prior;
        }

        void DrawVisorContact(Camera view, float w, float h)
        {
            var point = view.WorldToViewportPoint(visorContact.Aim);
            if (point.z <= 0 || point.x < .05f || point.x > .95f || point.y < .12f || point.y > .85f) return;
            Vector2 center = new(point.x * w, (1f - point.y) * h);
            float radius = Mathf.Clamp(h * 1.04f / point.z, 19f, h * .14f);
            var amber = new Color(1f, .56f, .25f, .92f);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = center.x + side * radius;
                VisorStroke(new Rect(x, center.y - radius, 2f, radius * .45f), amber);
                VisorStroke(new Rect(x, center.y + radius * .55f, 2f, radius * .45f), amber);
                float edge = side < 0 ? x : x - radius * .32f;
                VisorStroke(new Rect(edge, center.y - radius, radius * .32f, 2f), amber);
                VisorStroke(new Rect(edge, center.y + radius, radius * .32f, 2f), amber);
            }
            GUI.color = Color.white;
            raidVisorCaption.normal.textColor = amber;
            var kind = visorContact.Commander ? "EARTH COMMANDER" : "EARTH TROOPER";
            GUI.Label(new Rect(center.x - 110, center.y - radius - 26, 220, 24),
                $"{kind}   {Mathf.RoundToInt(point.z)} m", raidVisorCaption);
        }

        static void VisorStroke(Rect area, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
        }

        static Texture2D CreateVisorGlass()
        {
            const int width = 384, height = 216;
            var glass = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = "Low-light optic glass", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float u = Mathf.Abs(x / (width - 1f) - .5f) * 2f;
                    float v = Mathf.Abs(y / (height - 1f) - .5f) * 2f;
                    float edge = Mathf.Max(u * .92f + v * .19f, v * .87f + u * .22f);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(edge - .91f) * 92f);
                    float frame = Mathf.SmoothStep(0f, .69f, Mathf.InverseLerp(.87f, 1.04f, edge));
                    pixels[y * width + x] = Color.Lerp(new Color(.015f, .12f, .18f,
                        frame + (y % 3 == 0 ? .042f : .018f)), new Color(.35f, .74f, .94f, .74f), rim);
                }
            glass.SetPixels32(pixels);
            glass.Apply(false, true);
            return glass;
        }

        void ReleaseRaidVisors()
        {
            if (raidWeather) raidWeather.InvasionBlackout = 0f;
            RestoreRaidLighting();
            if (playerHealth) playerHealth.OnDamaged -= OnVisorDamage;
            blackoutRequested = visorActive = false;
            blackoutStrength = 0f;
            if (playerVisorLight) Destroy(playerVisorLight.gameObject);
            if (allyVisorLight) Destroy(allyVisorLight.gameObject);
            if (reflectionRig) Destroy(reflectionRig.gameObject);
            if (reflectionTexture) Destroy(reflectionTexture);
            if (raidVisorGlass) Destroy(raidVisorGlass);
            if (allyOpticIndicator) Destroy(allyOpticIndicator.gameObject);
            if (contactProjection) Destroy(contactProjection.gameObject);
            if (opticsProjectionMaterial) Destroy(opticsProjectionMaterial);
        }
        GameObject civilianCar;
        Material flameMaterial, smokeMaterial;
        Texture2D incidentParticle;
        bool streetDamageStarted;

        void PrepareStreetCar()
        {
            var asset = Resources.Load<GameObject>("WorldAdditions/invasion-civilian-car");
            if (!asset) return;
            var position = Ground(raidCenter + new Vector3(-5f, 0f, -5.8f));
            civilianCar = Instantiate(asset, position, Quaternion.Euler(0f, -90f, 0f), group.transform);
        }

        void DamageStreet()
        {
            if (streetDamageStarted || !group) return;
            streetDamageStarted = true;
            var car = civilianCar ? civilianCar.transform.position : raidCenter + new Vector3(-5f, 0f, -5.8f);
            car += Vector3.up * .8f;
            var blast = Resources.Load<GameObject>("WorldAdditions/invasion-explosion");
            if (blast)
            {
                var effect = Instantiate(blast, car, Quaternion.identity, group.transform);
                effect.transform.localScale = Vector3.one * 1.55f;
                foreach (var emitter in effect.GetComponentsInChildren<ParticleSystem>())
                    if (!emitter.isPlaying) emitter.Play(false);
                Destroy(effect, 5f);
            }
            PodImpact(car);
            if (civilianCar)
                civilianCar.transform.rotation *= Quaternion.Euler(0, 0, -7f);
            Burn(car, 1f);
            Burn(car + new Vector3(-1.8f, -.2f, 0), .72f);
            Burn(FacadeFirePoint(3f, 1.55f), 1.55f);
            Burn(FacadeFirePoint(6.2f, 2.35f), 1.35f);
        }

        Vector3 FacadeFirePoint(float offset, float height)
        {
            var start = raidCenter + new Vector3(offset, height, 0f);
            if (Physics.Raycast(start, Vector3.forward, out var wall, 24f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                Mathf.Abs(wall.normal.y) < .35f && !wall.rigidbody)
                return wall.point + wall.normal * .45f;
            return Ground(raidCenter + new Vector3(offset, 0f, 8.4f)) + Vector3.up * height;
        }

        void Burn(Vector3 position, float size, float duration = 0f, Transform parent = null)
        {
            if (!parent) parent = group.transform;
            if (FAHFluidFire.TryAttach(parent, position, size * 4f, size * 6.5f, 1.65f, duration))
                return;

            if (!EnsureIncidentParticleMaterials()) return;

            Emitter(true);
            Emitter(false);

            void Emitter(bool flame)
            {
                var go = new GameObject(flame ? "Street fire" : "Rising smoke");
                if (duration > 0f) Destroy(go, duration);
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(position, Quaternion.Euler(-90f, 0f, 0f));
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.loop = true;
                main.startLifetime = flame ? new ParticleSystem.MinMaxCurve(.4f, 1.1f) : new ParticleSystem.MinMaxCurve(2f, 5.4f);
                main.startSpeed = flame ? new ParticleSystem.MinMaxCurve(1.4f, 4f) : new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
                main.startSize = (flame ? .95f : 2.8f) * size;
                main.startColor = flame ? new Color(1, .45f, .08f, .88f) : new Color(.20f, .19f, .19f, .50f);
                main.maxParticles = 120;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = flame ? 15f : 23f;
                shape.radius = .48f * size;
                var emission = ps.emission;
                emission.rateOverTime = flame ? 29 : 17;
                var life = ps.colorOverLifetime;
                life.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(flame ? new Color(1, .22f, .04f) : new Color(.48f, .48f, .48f), 1) },
                    new[] { new GradientAlphaKey(.25f, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(.65f, .7f), new GradientAlphaKey(0, 1) });
                life.color = gradient;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = flame ? flameMaterial : smokeMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                ps.Play();
            }
        }

        bool EnsureIncidentParticleMaterials()
        {
            if (flameMaterial && smokeMaterial) return true;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) return false;

            const int size = 32;
            incidentParticle = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var colors = new Color32[size * size];
            float center = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float radius = new Vector2(x - center, y - center).magnitude / center;
                    colors[y * size + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1f - radius), 1.55f));
                }
            incidentParticle.SetPixels32(colors);
            incidentParticle.Apply(false, true);
            smokeMaterial = IncidentMaterial(shader, false);
            flameMaterial = IncidentMaterial(shader, true);
            return true;
        }

        Material IncidentMaterial(Shader shader, bool additive)
        {
            var material = new Material(shader);
            material.SetTexture("_BaseMap", incidentParticle);
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Cull", 0);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return material;
        }

        void ReleaseIncidentMaterials()
        {
            if (flameMaterial) Destroy(flameMaterial);
            if (smokeMaterial) Destroy(smokeMaterial);
            if (incidentParticle) Destroy(incidentParticle);
        }
    }
}
