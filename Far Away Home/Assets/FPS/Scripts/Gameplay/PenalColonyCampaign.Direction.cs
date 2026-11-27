using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class PenalColonyCampaign
    {
        PenalColonyCast cast;
        PenalColonyActor firstPatrol, secondPatrol, maraMotion, escortMotion;
        Light firstBeam, secondBeam;
        bool patrolForward = true, sentryForward = true;
        bool maraWalking;
        AudioSource latchSound, gateSound, alarm;
        AudioClip synthesizedAlarm;
        readonly Dictionary<Material, Material> guardSurfaces = new();

        Transform CastActor(Transform parent, string label, Vector3 at, float yaw, bool guard, out PenalColonyActor motion)
        {
            GameObject prefab = cast ? (guard ? cast.Guard : cast.Mara) : null;
            if (!prefab)
            {
                motion = null;
                return Human(parent, label, at, guard ? trim : white);
            }

            var actor = new GameObject(label);
            actor.transform.SetParent(parent, false);
            actor.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var model = Instantiate(prefab, actor.transform, false);
            if (guard) UseUrpArmor(model, guardSurfaces);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var animators = model.GetComponentsInChildren<Animator>(true);
            foreach (var animator in animators)
            {
                if (!animator.avatar || !animator.avatar.isHuman) continue;
                motion = actor.AddComponent<PenalColonyActor>();
                motion.Bind(animator, guard ? cast.GuardIdle : cast.CivilianIdle,
                    guard ? cast.GuardWalk : cast.CivilianWalk, cast.Footstep);
                return actor.transform;
            }
            motion = null;
            return actor.transform;
        }

        internal static void UseUrpArmor(GameObject model, Dictionary<Material, Material> guardSurfaces, Color? armorTint = null)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var source = slots[i];
                    if (!source) continue;
                    var originalShader = source.shader;
                    if (!originalShader || originalShader.name != "Sci-Fi Space Station/PBR Basic") continue;
                    if (!guardSurfaces.TryGetValue(source, out var surface))
                    {
                        surface = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                        {
                            name = source.name + " · URP",
                            color = source.GetColor("_Color") * (armorTint ?? new Color(.61f,.68f,.72f,1f))
                        };
                        surface.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
                        surface.SetTextureScale("_BaseMap", source.GetTextureScale("_MainTex"));
                        surface.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
                        surface.SetFloat("_BumpScale", source.GetFloat("_BumpScale"));
                        surface.EnableKeyword("_NORMALMAP");
                        surface.SetTexture("_MetallicGlossMap", source.GetTexture("_MetallicGlossMap"));
                        surface.SetFloat("_Metallic", .38f);
                        surface.SetFloat("_Smoothness", .52f);
                        surface.EnableKeyword("_METALLICSPECGLOSSMAP");
                        var emissive = source.GetTexture("_EmissionMap");
                        if (emissive && emissive.width > 4)
                        {
                            surface.SetTexture("_EmissionMap", emissive);
                            surface.SetColor("_EmissionColor", source.GetColor("_EmissionColor") * .12f);
                            surface.EnableKeyword("_EMISSION");
                        }
                        guardSurfaces.Add(source, surface);
                    }
                    slots[i] = surface;
                }
                renderer.sharedMaterials = slots;
            }
        }

        Light PatrolLamp(Transform soldier)
        {
            var light = new GameObject("Warden searchlight", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(soldier, false);
            light.transform.localPosition = new Vector3(.24f, 1.44f, .43f);
            light.transform.localRotation = Quaternion.Euler(9,0,0);
            light.type = LightType.Spot;
            light.range = 7f;
            light.spotAngle = 48f;
            light.innerSpotAngle = 26f;
            light.intensity = 2.65f;
            light.shadows = LightShadows.Hard;
            light.color = new Color(1f,.88f,.67f);
            return light;
        }

        bool ScanPatrol(PenalColonyActor actor, Light beam, Vector3 start, Vector3 end, float speed, ref bool forward)
        {
            if (!actor) return false;
            var at = actor.transform.localPosition;
            Vector3 destination = forward ? end : start;
            if ((at - destination).sqrMagnitude < .012f)
            {
                forward = !forward;
                destination = forward ? end : start;
            }
            actor.MoveTowards(destination, speed);

            Vector3 eye = actor.transform.position + Vector3.up * 1.53f;
            Vector3 ray = player.PlayerCamera.transform.position - eye;
            float range = player.IsCrouching ? 2.8f : 6.5f;
            bool seen = ray.sqrMagnitude < range * range &&
                Vector3.Dot(ray.normalized, actor.transform.forward) > .55f &&
                (!Physics.Raycast(eye, ray.normalized, out var hit, ray.magnitude, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(player.transform));
            if (beam) beam.color = seen ? new Color(1f,.3f,.12f) : new Color(1f,.88f,.67f);
            return seen;
        }

        internal static AudioSource SpatialSound(GameObject owner)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 12f;
            return source;
        }

        void SetUpSound(Transform prisonRoot)
        {
            latchSound = SpatialSound(latch.gameObject);
            gateSound = SpatialSound(rescuePanel.gameObject);
            alarm = SpatialSound(warden);
            alarm.maxDistance = 20f;
            if (cast && cast.Machinery)
            {
                var ambience = SpatialSound(prisonRoot.gameObject);
                ambience.maxDistance = 37f;
                ambience.volume = .18f;
                ambience.pitch = .53f;
                ambience.loop = true;
                ambience.clip = cast.Machinery;
                ambience.Play();
            }
        }

        void PlayInterlock(AudioSource source)
        {
            var clip = SciFiSoundBank.Get(SciFiSoundBank.Cue.DoorOpen, cast ? cast.Door : null);
            if (source && clip) source.PlayOneShot(clip, .55f);
        }

        void SoundAlarm()
        {
            if (!alarm) return;
            if (!synthesizedAlarm)
            {
                const int hz = 22050;
                float[] samples = new float[hz / 2];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = i / (float)hz;
                    float envelope = Mathf.Min(1f, t * 85f) * Mathf.Clamp01((.5f-t)*12f);
                    samples[i] = .38f * envelope * Mathf.Sin(2f * Mathf.PI * (650f*t + 410f*t*t));
                }
                synthesizedAlarm = AudioClip.Create("OWD detection alarm", samples.Length, 1, hz, false);
                synthesizedAlarm.SetData(samples,0);
            }
            alarm.PlayOneShot(synthesizedAlarm, .8f);
        }

        void SurfaceMaps(Material surface, bool concrete, Vector2 scale)
        {
            if (!cast) return;
            Texture2D albedo = concrete ? cast.ConcreteAlbedo : cast.SteelAlbedo;
            Texture2D normal = concrete ? cast.ConcreteNormal : cast.SteelNormal;
            if (albedo) surface.SetTexture("_BaseMap", albedo);
            surface.SetTextureScale("_BaseMap", scale);
            if (!normal) return;
            surface.SetTexture("_BumpMap", normal);
            surface.SetFloat("_BumpScale", concrete ? 1f : .65f);
            surface.EnableKeyword("_NORMALMAP");
        }

        void UpdateMara()
        {
            if (!maraMotion || step != Step.Safehouse) return;
            if (maraWalking)
            {
                var stop = citySite.transform.InverseTransformPoint(freedWorker);
                maraMotion.MoveTowards(stop, 1.10f);
                maraWalking = (worker.position - freedWorker).sqrMagnitude > .012f;
                if (maraWalking) return;
            }
            maraMotion.Hold();
            Vector3 look = player.transform.position - worker.position;
            look.y = 0f;
            if (look.sqrMagnitude > .05f && look.sqrMagnitude < 20f)
                worker.rotation = Quaternion.RotateTowards(worker.rotation, Quaternion.LookRotation(look), Time.deltaTime * 125f);
        }

        void DressPumpStation(Transform root)
        {
            var kit = Resources.Load<GameObject>("PenalColonyKit");
            var wall = kit ? kit.transform.Find("ServiceWall") : null;
            if (wall)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    PlaceKit(root, wall, "Annex rear bulkhead", new Vector3(side * 1.8f, .02f, 2.61f), 0);
                    PlaceKit(root, wall, "Annex side bulkhead", new Vector3(side * 3.19f, .02f, .15f), side * 90);
                }
            }

            foreach (int side in new[] { -1, 1 })
            {
                Box(root, "Portal upright", new Vector3(side * 3.28f, 1.32f, -2.88f), new Vector3(.29f, 2.64f, .43f), trim, false);
                Box(root, "Overhead service tray", new Vector3(side * 2.72f, 2.42f, -.24f), new Vector3(.28f, .16f, 4.95f), trim, false);
            }
            Box(root, "Gate lintel", new Vector3(0, 2.53f, -2.89f), new Vector3(6.52f, .22f, .35f), trim, false);
            Box(root, "Threshold", new Vector3(0, .022f, -2.72f), new Vector3(6.36f, .04f, .43f), trim, false);
            Lamp(root, new Vector3(1.65f, 2.18f, -1.84f), new Color(.58f, .77f, 1f), 1.25f, 5f);

            Box(root,"Maintenance gantry",new Vector3(0,2.46f,1.35f),new Vector3(6.4f,.14f,.56f),trim,false);
            Box(root,"Task light above Mara",new Vector3(-1.75f,2.41f,1.35f),new Vector3(1.28f,.05f,.18f),white,false);
            var taskLight = new GameObject("Pump console practical", typeof(Light)).GetComponent<Light>();
            taskLight.transform.SetParent(root, false);
            taskLight.transform.localPosition = new Vector3(-1.72f, 2.34f, -.48f);
            var aim = new Vector3(-1.45f, 1.25f, 1.28f);
            taskLight.transform.localRotation = Quaternion.LookRotation(aim - taskLight.transform.localPosition);
            taskLight.type = LightType.Spot;
            taskLight.spotAngle = 73f;
            taskLight.innerSpotAngle = 42f;
            taskLight.color = new Color(1f, .84f, .66f);
            taskLight.intensity = 6f;
            taskLight.range = 5.5f;
            taskLight.shadows = LightShadows.Soft;
            for(int i=0;i<3;i++)
            {
                var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pipe.name = "Pump return line";
                pipe.transform.SetParent(root,false);
                pipe.transform.localPosition = new Vector3(-2.94f+i*.2f,1.32f,2.53f);
                pipe.transform.localScale = new Vector3(.13f,1.18f,.13f);
                pipe.GetComponent<Collider>().enabled = false;
                pipe.GetComponent<Renderer>().sharedMaterial = i==1?trim:hull;
            }
            Box(root,"Pump control surface",new Vector3(-2.35f,.78f,2.08f),new Vector3(1.25f,.32f,.78f),trim);
            Box(root,"Pump telemetry",new Vector3(-2.3f,1.05f,2.31f),new Vector3(.75f,.22f,.07f),blue,false);
            Box(root,"Locker sill",new Vector3(2.5f,.19f,2.32f),new Vector3(1.45f,.35f,.55f),trim);
        }
    }
}
