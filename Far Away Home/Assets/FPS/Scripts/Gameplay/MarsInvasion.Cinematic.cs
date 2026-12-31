using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public static class HomecomingPrologue
    {
        static GUIStyle continueButton;
        public static int Length => MarsInvasion.Prologue.Length;
        public static bool Draw(ref GUIStyle style, int characterCount)
        {
            float w = Screen.width, h = Screen.height;
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.blackTexture);
            style ??= new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.MiddleLeft };
            style.fontSize = Mathf.RoundToInt(Mathf.Clamp(Mathf.Min(w / 32f, h / 26f), 20f, 42f));
            GUI.Label(new Rect(w * .09f, h * .07f, w * .82f, h * .77f), MarsInvasion.Prologue.Substring(0, Mathf.Clamp(characterCount, 0, Length)), style);
            continueButton ??= new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, wordWrap = true };
            continueButton.fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .031f, 18f, 34f));
            return GUI.Button(new Rect(w * .25f, h * .875f, w * .5f, Mathf.Max(36f, h * .07f)),
                characterCount < Length ? "Enter / A · Reveal text" : "Enter / A · Continue", continueButton);
        }
    }

    internal sealed partial class MarsInvasion
    {
        const int OrbitalLayer = 2;
        GameObject orbit, carrier, globe;
        Transform orbitalPods;
        Transform[] landingPods;
        Vector3[] touchdown;
        bool[] impactPlayed;
        float lastImpact = -10f;
        Material podHull, podHeat, starMaterial;
        int streetMask;
        CameraClearFlags streetClear;
        Color streetBackground;
        float streetFar, streetFov;
        bool orbitalView, podsLanded;

        AudioClip shipEngine, carrierEngine, shipCannon, shipExplosion;
        Transform openingInvader, openingInvaderCockpit;
        LineRenderer[] orbitalEntryStreaks;
        Material orbitalEntryMaterial;

        void LoadEnemyAudio()
        {
            var sounds = Resources.Load<GameObject>("WorldAdditions/invasion-audio");
            var ships = Resources.Load<GameObject>("WorldAdditions/spaceship-audio");
            if (ships)
            {
                AudioClip Clip(string cue) => ships.transform.Find(cue)?.GetComponent<AudioSource>()?.clip;
                shipEngine = Clip("Interceptor");
                carrierEngine = Clip("Carrier");
                shipCannon = Clip("Cannon");
                shipExplosion = Clip("Explosion");
            }
            carrierEngine = SciFiSoundBank.Get(SciFiSoundBank.Cue.ShipHum, carrierEngine);
            shipCannon = SciFiSoundBank.Get(SciFiSoundBank.Cue.Cannon, shipCannon);
            if (!sounds) return;
            commanderShot = sounds.transform.Find("Turret_Attack")?.GetComponent<AudioSource>()?.clip;
            soldierShot = sounds.transform.Find("Hoverbot_Attack")?.GetComponent<AudioSource>()?.clip;
            commanderDeath = sounds.transform.Find("Turret_Death")?.GetComponent<AudioSource>()?.clip;
            soldierDeath = sounds.transform.Find("Hoverbot_Death")?.GetComponent<AudioSource>()?.clip;
        }

        static void AddShipEngine(Transform ship, AudioClip clip, float volume, float spatialBlend = 1f)
        {
            if (!ship || !clip) return;
            var audio = ship.gameObject.AddComponent<AudioSource>();
            audio.clip = clip;
            audio.playOnAwake = false;
            audio.loop = true;
            audio.volume = volume;
            audio.spatialBlend = spatialBlend;
            audio.minDistance = 12f;
            audio.maxDistance = 115f;
            audio.dopplerLevel = 0f;
            audio.Play();
        }

        Transform surfaceCombatAudio;
        readonly System.Collections.Generic.List<AudioSource> combatChannels=new(24);
        Transform combatBus;

        void StopSurfaceCombatAudio()
        {
            if (!surfaceCombatAudio) return;
            surfaceCombatAudio.gameObject.SetActive(false);
            Destroy(surfaceCombatAudio.gameObject);
            surfaceCombatAudio = null;
        }

        void PlayEnemySound(AudioClip clip, Vector3 position, float volume, float pitch, float spatialBlend = 1f,
            float surfaceRange = 0f)
        {
            if (!clip || (surfaceRange > 0f && SuppressSurfaceWeather)) return;
            if(!combatBus)
            {
                combatBus=new GameObject("Mission effects").transform;
                combatBus.SetParent(transform,false);
            }
            AudioSource audio=null;
            for(int i=combatChannels.Count-1;i>=0;i--)
            {
                var channel=combatChannels[i];
                if(!channel){combatChannels.RemoveAt(i);continue;}
                if(!channel.isPlaying && channel.gameObject.activeInHierarchy){audio=channel;break;}
            }
            if(!audio)
            {
                if(combatChannels.Count>=24 && spatialBlend>0) return;
                if(combatChannels.Count>=28) return;
                audio=new GameObject("Invasion audio").AddComponent<AudioSource>();
                audio.playOnAwake=false;
                combatChannels.Add(audio);
            }
            var source=audio.gameObject;
            if (surfaceRange > 0f)
            {
                if (!surfaceCombatAudio)
                {
                    surfaceCombatAudio = new GameObject("Mission surface combat audio").transform;
                    surfaceCombatAudio.SetParent(transform, false);
                }
                source.transform.SetParent(surfaceCombatAudio, false);
            }
            source.transform.position = position;
            if(surfaceRange<=0f) source.transform.SetParent(combatBus,true);
            audio.spatialBlend = surfaceRange > 0f ? 1f : spatialBlend;
            audio.minDistance = surfaceRange > 100f ? 16f : 5f;
            audio.maxDistance = surfaceRange > 0f ? surfaceRange : 75f;
            audio.rolloffMode = surfaceRange>0f ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
            audio.dopplerLevel=0;
            audio.pitch = pitch;
            audio.PlayOneShot(clip, volume);

        }

        void PrepareLanding()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader)
            {
                podHull = new Material(shader) { color = new Color(.13f, .18f, .22f) };
                podHull.SetFloat("_Metallic", .8f);
                podHull.SetFloat("_Smoothness", .49f);
                podHeat = new Material(shader) { color = new Color(.7f, .17f, .055f) };
                podHeat.EnableKeyword("_EMISSION");
                podHeat.SetColor("_EmissionColor", new Color(1.4f, .2f, .04f));
            }

            landingPods = new Transform[3];
            touchdown = new Vector3[landingPods.Length];
            impactPlayed = new bool[landingPods.Length];
            for (int i = 0; i < landingPods.Length; i++)
            {
                landingPods[i] = MakePod(group.transform, 1f);
                touchdown[i] = Ground(raidCenter + new Vector3(8f + (i == 1 ? 3.7f : 0f), 0, (i - 1) * 5f));
                landingPods[i].gameObject.SetActive(false);
            }

            var globeAsset = Resources.Load<GameObject>("WorldAdditions/invasion-mars");
            if (!cinema || !globeAsset) return;
            orbit = new GameObject("Orbital approach");
            orbit.transform.SetParent(group.transform, false);
            orbit.transform.position = Vector3.up * 2400f;
            globe = Instantiate(globeAsset, orbit.transform, false);
            globe.transform.localPosition = new Vector3(14, -6, 95);
            globe.transform.localScale = Vector3.one * .105f;
            var orbitalHull = MakeCarrierHull(orbit.transform, 25f);
            if (!orbitalHull)
            {
                Destroy(orbit);
                return;
            }
            carrier = orbitalHull.gameObject;
            AddShipEngine(carrier.transform, carrierEngine, .18f);
            PlayEnemySound(SciFiSoundBank.Get(SciFiSoundBank.Cue.Flyby),carrier.transform.position,.26f,1f,.15f);
            carrier.transform.localRotation = Quaternion.Euler(9f, 33f, -13f);
            orbitalPods = new GameObject("Pod release").transform;
            orbitalPods.SetParent(carrier.transform, false);
            for (int i = 0; i < 3; i++)
            {
                var pod = MakePod(orbitalPods, .48f);
                pod.localPosition = new Vector3((i - 1) * 2.3f, -3.65f, -2f + i);
                pod.localRotation = Quaternion.Euler(34, 0, 12);
            }
            var invader = Resources.Load<GameObject>("WorldAdditions/invasion-earth-gunship");
            if (invader)
            {
                openingInvader = Fighter(invader, orbit.transform, "Invasion escort");
                var cockpit = Resources.Load<GameObject>("WorldAdditions/invasion-wasp-cockpit");
                if (cockpit)
                {
                    openingInvaderCockpit = Instantiate(cockpit, openingInvader, false).transform;
                    openingInvaderCockpit.localPosition = new Vector3(0f, 1.19f, .48f);
                    openingInvaderCockpit.gameObject.SetActive(false);
                }
            }
            BuildOrbitalEntryStreaks();
            AddStarField(orbit.transform, 185f);
            foreach (var child in orbit.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = OrbitalLayer;
            var key = new GameObject("Orbital lighting").AddComponent<Light>();
            key.transform.SetParent(orbit.transform, false);
            key.type = LightType.Directional;
            key.cullingMask = 1 << OrbitalLayer;
            key.color = new Color(1f, .83f, .7f);
            key.intensity = 2.1f;
            key.transform.localRotation = Quaternion.Euler(27f, -34f, 0f);
            streetMask = cinema.cullingMask;
            streetClear = cinema.clearFlags;
            streetBackground = cinema.backgroundColor;
            streetFar = cinema.farClipPlane;
            streetFov = cinema.fieldOfView;
            cinema.cullingMask = 1 << OrbitalLayer;
            cinema.clearFlags = CameraClearFlags.SolidColor;
            cinema.backgroundColor = new Color(.007f, .01f, .025f);
            cinema.farClipPlane = 250f;
            ApplySpaceSky();
            orbitalView = true;
        }

        void AddStarField(Transform parent, float radius)
        {
            if (!starMaterial)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) return;
                starMaterial = new Material(shader) { color = new Color(.88f, .92f, 1f) };
                starMaterial.SetFloat("_Cull", 0);
            }
            const int count = 360;
            var vertices = new Vector3[count * 4];
            var indices = new int[count * 6];
            var random = new System.Random(7812);
            for (int i = 0; i < count; i++)
            {
                float y = (float)random.NextDouble() * 2f - 1f;
                float azimuth = (float)random.NextDouble() * 2f * Mathf.PI;
                float flat = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                var unit = new Vector3(Mathf.Cos(azimuth) * flat, y, Mathf.Sin(azimuth) * flat);
                var point = unit * radius;
                float size = radius * Mathf.Lerp(.0008f, .002f, (float)random.NextDouble());
                var right = Vector3.Cross(Vector3.up, unit).normalized * size;
                var upward = Vector3.Cross(unit, right).normalized * size;
                int v = i * 4;
                vertices[v] = point - right - upward;
                vertices[v + 1] = point + right - upward;
                vertices[v + 2] = point + right + upward;
                vertices[v + 3] = point - right + upward;
                int index = i * 6;
                indices[index] = v;
                indices[index + 1] = v + 1;
                indices[index + 2] = v + 2;
                indices[index + 3] = v;
                indices[index + 4] = v + 2;
                indices[index + 5] = v + 3;
            }
            var stars = new GameObject("Orbital star field");
            stars.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "Orbital star field", vertices = vertices, triangles = indices };
            mesh.RecalculateBounds();
            stars.AddComponent<MeshFilter>().sharedMesh = mesh;
            stars.AddComponent<MeshRenderer>().sharedMaterial = starMaterial;
            if (radius < 300f) openingStars = mesh;
            else fightStars = mesh;
        }

        Mesh openingStars, fightStars;

        Transform MakePod(Transform parent, float scale)
        {
            var root = new GameObject("Earth assault pod").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;
            if (AddImportedPod(root, "drop-pod-closed")) return root;
            Part(PrimitiveType.Cylinder, new Vector3(0, 2.5f, 0), new Vector3(2.85f, 2.05f, 2.85f), podHull);
            Part(PrimitiveType.Sphere, new Vector3(0, 4.5f, 0), new Vector3(2.85f, 1.65f, 2.85f), podHull);
            for (int i = 0; i < 8; i++)
            {
                var radial = Quaternion.Euler(0, i * 45f, 0);
                var armor = Part(PrimitiveType.Cube, radial * new Vector3(0,2.7f,1.42f), new Vector3(.92f,3.15f,.22f),podHull);
                armor.localRotation = radial;
                var rib = Part(PrimitiveType.Cube,radial * new Vector3(.43f,2.7f,1.56f),new Vector3(.12f,3.4f,.16f),podHull);
                rib.localRotation = radial;
                var vent = Part(PrimitiveType.Cube,radial * new Vector3(0,1.15f,1.57f),new Vector3(.48f,.12f,.09f),podHeat);
                vent.localRotation = radial;
                for(int j=0;j<4;j++)
                {
                    var grille=Part(PrimitiveType.Cube,radial*new Vector3(0,3.15f+j*.19f,1.57f),new Vector3(.55f,.07f,.12f),podHull);
                    grille.localRotation=radial;
                }
            }
            Part(PrimitiveType.Cylinder,new Vector3(0,.35f,0),new Vector3(2.1f,.32f,2.1f),podHull);
            Part(PrimitiveType.Cylinder,new Vector3(0,4.7f,0),new Vector3(1.7f,.12f,1.7f),podHull);
            Part(PrimitiveType.Cylinder, new Vector3(0, .76f, 0), new Vector3(3.15f, .12f, 3.15f), podHeat);
            Part(PrimitiveType.Cube, new Vector3(0, 1.94f, -1.5f), new Vector3(1.2f, 2.72f, .32f), podHull);
            for (int i = 0; i < 4; i++)
            {
                var arm = Quaternion.Euler(0, i * 90f, 0);
                var foot = Part(PrimitiveType.Cube, arm * new Vector3(0, .38f, 1.82f), new Vector3(.75f, .7f, 1.22f), podHull);
                foot.localRotation = arm;
            }
            return root;

            Transform Part(PrimitiveType type, Vector3 position, Vector3 size, Material material)
            {
                var part = GameObject.CreatePrimitive(type);
                part.transform.SetParent(root, false);
                part.transform.localPosition = position;
                part.transform.localScale = size;
                part.GetComponent<Collider>().enabled = false;
                if (material) part.GetComponent<Renderer>().sharedMaterial = material;
                return part.transform;
            }
        }

        bool AddImportedPod(Transform root, string resource)
        {
            var prefab = Resources.Load<GameObject>("WorldAdditions/" + resource);
            if (!prefab) { Debug.LogError("Missing imported pod prefab: Resources/WorldAdditions/" + resource); return false; }
            var model = Instantiate(prefab, root, false);
            // The opened Astro Drop Pod is authored horizontally.
            if (resource == "drop-pod-open")
                model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f) * model.transform.localRotation;
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { Debug.LogError("Pod has no renderers: " + resource); Destroy(model); return false; }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float height = bounds.size.y / Mathf.Max(.001f, root.lossyScale.y);
            if (height < .001f) { Destroy(model); return false; }
            model.transform.localScale *= 5.3f / height;
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            model.transform.position += root.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            return true;
        }

        void OpenImportedPod(Transform root)
        {
            int oldCount = root.childCount;
            if (!AddImportedPod(root, "drop-pod-open")) return;
            for (int i = 0; i < oldCount; i++)
            {
                var old = root.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }
        }

        void BuildOrbitalEntryStreaks()
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) return;
            orbitalEntryMaterial = new Material(shader);
            orbitalEntryMaterial.SetFloat("_Surface", 1f);
            orbitalEntryMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            orbitalEntryMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            orbitalEntryMaterial.SetFloat("_ZWrite", 0f);
            orbitalEntryMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            orbitalEntryStreaks = new LineRenderer[7];
            for (int i = 0; i < orbitalEntryStreaks.Length; i++)
            {
                var streak = new GameObject("Atmospheric entry streak").AddComponent<LineRenderer>();
                streak.transform.SetParent(orbit.transform, false);
                streak.sharedMaterial = orbitalEntryMaterial;
                streak.useWorldSpace = false;
                streak.startWidth = .16f;
                streak.endWidth = .015f;
                streak.startColor = new Color(1f, .66f, .34f, .93f);
                streak.endColor = new Color(1f, .22f, .07f, 0f);
                streak.positionCount = 2;
                streak.enabled = false;
                orbitalEntryStreaks[i] = streak;
            }
        }

        void TickOrbitalEntryStreaks(float time)
        {
            if (orbitalEntryStreaks == null) return;
            for (int i = 0; i < orbitalEntryStreaks.Length; i++)
            {
                var streak = orbitalEntryStreaks[i];
                float progress = Mathf.InverseLerp(2.65f + i * .12f, 5f, time);
                streak.enabled = progress > 0f;
                var origin = new Vector3(-21f + i * 7.6f, 12f + i % 3 * 3f, 48f + i * 4f);
                var motion = new Vector3(6f + i * .75f, -23f, 36f);
                Vector3 head = origin + motion * progress;
                streak.SetPosition(0, head);
                streak.SetPosition(1, head - motion * Mathf.Lerp(.05f, .45f, progress));
            }
        }

        void ShowOrbit(float time)
        {
            if (!orbitalView || !cinema) return;
            float t = Mathf.Clamp01(time / 5f);
            carrier.transform.localPosition = Vector3.Lerp(new Vector3(-9, 5, 24), new Vector3(0, 1, 57), t);
            globe.transform.localRotation = Quaternion.Euler(9f, 110f + time * 1.5f, 11f);
            for (int i = 0; i < orbitalPods.childCount; i++)
            {
                var p = orbitalPods.GetChild(i);
                float drop = Mathf.Max(0, time - 2.2f - i * .28f);
                p.localPosition = new Vector3((i - 1) * (2.3f + drop), -3.65f - 2f * drop, -2 + i + 9f * drop);
            }
            if (openingInvader)
            {
                openingInvader.localPosition = Vector3.Lerp(new Vector3(-9f, 2.3f, 10f),
                    new Vector3(8f, -2f, 42f), t);
                openingInvader.localRotation = Quaternion.Euler(8f, 12f, -7f + 12f * t);
            }
            TickOrbitalEntryStreaks(time);
            bool cockpitShot = openingInvaderCockpit && time >= 1.55f && time < 3.05f;
            if (openingInvaderCockpit)
            {
                openingInvaderCockpit.gameObject.SetActive(cockpitShot);
                foreach (var renderer in openingInvader.GetComponentsInChildren<Renderer>(true))
                    if (!renderer.transform.IsChildOf(openingInvaderCockpit))
                        renderer.forceRenderingOff = cockpitShot;
            }
            if (cockpitShot)
            {
                cinema.fieldOfView = 64f;
                Vector3 eye = openingInvader.TransformPoint(new Vector3(.26f, 1.63f, .32f));
                cinema.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(globe.transform.position - eye, openingInvader.up));
                return;
            }
            var offset = time >= 3.05f ? new Vector3(-11f, 4.9f, -6f) : new Vector3(-3f, 2.8f, 0f);
            if (storyboardPresentation)
            {
                float push = Mathf.SmoothStep(0f, 1f, t);
                offset += new Vector3(3.2f, -1.5f, 5.5f) * push;
                cinema.fieldOfView = Mathf.Lerp(63f, 49f, push);
            }
            cinema.transform.SetPositionAndRotation(orbit.transform.position + offset,
                Quaternion.Euler(0f, 5f, 0f));
        }

        void EndOrbitalShot()
        {
            CompanionCameraOverlay.SetFlightComms(may, false);
            if (!orbitalView) return;
            orbitalView = false;
            if (cinema)
            {
                cinema.cullingMask = streetMask;
                cinema.clearFlags = streetClear;
                cinema.backgroundColor = streetBackground;
                cinema.farClipPlane = streetFar;
                cinema.fieldOfView = streetFov;
                RestoreStreetSky();
            }
            if (orbit) Destroy(orbit);
            openingInvader = openingInvaderCockpit = null;
            orbitalEntryStreaks = null;
            if (orbitalEntryMaterial) Destroy(orbitalEntryMaterial);
            orbitalEntryMaterial = null;
            if (openingStars) { Destroy(openingStars); openingStars = null; }
            if (fightStars) { Destroy(fightStars); fightStars = null; }
        }

        Vector3 ImpactShake()
        {
            float elapsed = Time.unscaledTime - lastImpact;
            float duration = storyboardPresentation ? .62f : .46f;
            if (elapsed >= duration) return Vector3.zero;
            float strength = storyboardPresentation ? .63f * storyboardImpactMotion : .35f;
            float intensity = strength * Mathf.Pow(1f - elapsed / duration, 2);
            return new Vector3(Mathf.Sin(elapsed * 109f), Mathf.Cos(elapsed * 146f), 0) * intensity;
        }

        void PodImpact(Vector3 at)
        {
            LakeResortWorld.ReactToCombatImpact(at);
            lastImpact = Time.unscaledTime;
            PlayEnemySound(commanderDeath, at, 1.2f, .57f, surfaceRange: phase == Phase.CarrierDeck ? 0f : 110f);
            var flare = new GameObject("Pod impact flare").AddComponent<Light>();
            flare.transform.position = at + Vector3.up;
            flare.range = storyboardPresentation ? 16f : 10f;
            flare.color = new Color(1f, .23f, .045f);
            flare.intensity = storyboardPresentation ? 13f : 4f;
            Destroy(flare.gameObject, .16f);
            if (storyboardPresentation)
            {
                int count = QualitySettings.GetQualityLevel() == 0 ? 14 : 32;
                FAHProceduralCombatFX.EmitSparks(at + Vector3.up * .25f, new Vector3(.3f, 1f, 0f),
                    new Color(1f, .52f, .16f), count, 16f);
            }
        }

        void LandPods(bool instantly, float time = 0)
        {
            if (landingPods == null || podsLanded) return;
            bool allLanded = true;
            for (int i = 0; i < landingPods.Length; i++)
            {
                float progress = instantly ? 1f : Mathf.Clamp01((time - i * .37f) / 2.75f);
                var pod = landingPods[i];
                pod.gameObject.SetActive(true);
                pod.SetPositionAndRotation(touchdown[i] + new Vector3(5f, 43f, 0f) * Mathf.Pow(1f - progress, 1.6f),
                    Quaternion.Euler(0f, -90f, Mathf.Lerp(-18f, 0f, progress)));
                if (progress >= 1f && !impactPlayed[i])
                {
                    impactPlayed[i] = true;
                    OpenImportedPod(pod);
                    if (!instantly) PodImpact(touchdown[i]);
                }
                allLanded &= progress >= 1f;
            }
            podsLanded = allLanded;
        }
    }
}
