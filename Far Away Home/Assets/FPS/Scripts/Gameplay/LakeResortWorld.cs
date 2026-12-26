using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;
namespace FarAwayHome.Gameplay {
internal sealed class HelixResidentDialogue : MonoBehaviour
{
    const string Folder = "HelixResidents/";
    static HelixResidentDialogue current;
    Unity.FPS.Gameplay.PlayerInputHandler input;
    Transform anchor;
    AudioSource voice;
    CompanionAudioLipSync lipSync;
    string line;
    GUIStyle subtitleStyle;
    Unity.FPS.Gameplay.PlayerCharacterController listener;
    enum Venue { Transit, Lake, Concert, Fire, Sports }
    (Vector3 Position, Venue Venue)[] route;
    int nextStop;
    Quaternion conversationFacing;
    bool dwelling, playerDialogue;
    float leaveAt, nextGreeting;
    Transform guest;
    AudioSource guestVoice;
    string guestLabel, caption;
    AudioClip queuedReply;
    string queuedReplyText;

    static readonly Dictionary<string, string> SocialLines = new()
    {
        ["GioLake"] = "Hey, good to see you out here. You spend a whole shift listening to warning buzzers, and then the lake makes a noise like that. Makes the walk down worth it.",
        ["GioConcert"] = "Hey, you lot know how to enjoy an evening. I was only going to stay a minute. Look how that turned out.",
        ["GioSports"] = "Want me to spot you? Take your time on the way down and keep your back steady. A clean rep beats a fast one.",
        ["GioFire"] = "Is there room for one more? I brought absolutely nothing except a story, and even that one's only half true.",
        ["ValentineLake"] = "Hi! I heard someone laughing from the boardwalk. It's good to see people having fun out here. Mind if I stay a minute?",
        ["ValentineConcert"] = "I'm glad I came down tonight. Look at everyone. You can spend all week passing the same faces and only really meet them at something like this.",
        ["ValentineSports"] = "Hey, that looked good. Want a hand with the next set? Take a breath first. There's no clock on doing it properly.",
        ["ValentineFire"] = "Hey, everyone. I like seeing you all this happy. I was going to head home, but I think I'll stay for one more story.",
        ["ReplyLake"] = "Please do. The lake's at its best when everybody stops rushing.",
        ["ReplyConcert"] = "Stick around. It's good to see more people coming down from the city.",
        ["ReplySports"] = "Thanks. A spot would help. I think I was rushing that last rep.",
        ["ReplyFire"] = "Pull up a seat. The good stories are the ones that get better every time we tell them.",
    };
    Transform rigOffset;
    SkinnedMeshRenderer[] soleMeshes;
    Mesh soleSample;
    readonly List<Vector3> soleVertices = new();
    float waitUntil, walkSpeed;
    readonly RaycastHit[] surfaceHits = new RaycastHit[16];
    const float CruiseWalkSpeed = 1.08f;
    Avatar ownedAvatar;
    Animator animator;
    static readonly int Walking = Animator.StringToHash("IsWalking");
    static readonly int Social = Animator.StringToHash("Social");

    internal static void Spawn(Transform resort, string name, Vector3 position, float facing, string line)
    {
        var prefab = Resources.Load<GameObject>(Folder + name);
        var clip = Resources.Load<AudioClip>(Folder + name + "Voice");
        if (!prefab || !clip)
        {
            Debug.LogWarning("Missing Lake Helix NPC model or dialogue for " + name, resort);
            return;
        }

        var root = new GameObject(name).transform;
        root.SetParent(resort, false);
        root.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, facing, 0f));
        var visual = new GameObject("Grounded visual").transform;
        visual.SetParent(root, false);
        var actor = Instantiate(prefab, visual, false);
        var bones = actor.GetComponentsInChildren<Transform>(true);

        var resident = root.gameObject.AddComponent<HelixResidentDialogue>();
        resident.rigOffset = visual;
        var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
        resident.soleMeshes = skins.Where(skin => skin.sharedMesh &&
            (skin.name.IndexOf("shoe", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
             skin.sharedMesh.name.IndexOf("shoe", System.StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
        if (resident.soleMeshes.Length == 0) resident.soleMeshes = skins;
        resident.soleSample = new Mesh { name = name + " shoe pose sample" };
        resident.line = line;
        resident.SetupRoute(resort);
        resident.BindMixamo(actor, bones);
        resident.GroundShoes();
        var speaker = new GameObject("Dialogue");
        resident.anchor = speaker.transform;
        var head = FindBone(bones, "head");
        resident.anchor.SetParent(head ? head : root, false);
        if (!head) resident.anchor.localPosition = Vector3.up * 1.48f;
        resident.voice = speaker.AddComponent<AudioSource>();
        resident.voice.clip = clip;
        resident.voice.playOnAwake = false;
        resident.voice.spatialBlend = 1f;
        resident.voice.dopplerLevel = 0f;
        resident.voice.pitch = 1f;
        resident.voice.rolloffMode = AudioRolloffMode.Linear;
        resident.voice.minDistance = 2f;
        resident.voice.maxDistance = 9f;
        var jaw = FindBone(bones, "jaw");
        if (jaw)
        {
            resident.lipSync = actor.AddComponent<CompanionAudioLipSync>();
            resident.lipSync.Jaw = jaw;
            // MakeHuman's jaw-local axes are rotated relative to the character.
            resident.lipSync.JawLocalAxis = jaw.InverseTransformDirection(root.right);
            resident.lipSync.MaxJawDegrees = 16f;
            resident.lipSync.AudioSensitivity = 10f;
            resident.lipSync.VoiceSource = resident.voice;
        }
    }

    static Transform FindBone(Transform[] bones, string name) =>
        System.Array.Find(bones, bone => bone.name == name);

    static (Transform Shoulder, Transform Elbow, Transform Wrist) FindArm(Transform[] bones, string side) =>
        (FindBone(bones, "upperarm01" + side), FindBone(bones, "lowerarm01" + side), FindBone(bones, "wrist" + side));

    static void AimBone(Transform joint, Transform next, Vector3 direction)
    {
        if (joint && next && (next.position - joint.position).sqrMagnitude > .0001f)
            joint.rotation = Quaternion.FromToRotation(next.position - joint.position, direction) * joint.rotation;
    }

    void GroundShoes()
    {
        float lowest = float.PositiveInfinity;
        foreach (var renderer in soleMeshes)
        {
            if (!renderer || !renderer.enabled || !renderer.sharedMesh) continue;
            renderer.BakeMesh(soleSample);
            soleSample.GetVertices(soleVertices);
            foreach (var vertex in soleVertices)
                lowest = Mathf.Min(lowest, transform.InverseTransformPoint(renderer.transform.TransformPoint(vertex)).y);
        }
        if (!float.IsInfinity(lowest))
            rigOffset.localPosition -= Vector3.up * lowest;
    }

    void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;
        GroundShoes();
    }

    void BindMixamo(GameObject actor, Transform[] bones)
    {
        var motions = Resources.Load<HelixResidentMotion>(Folder + "SharedCivilianMotion");
        if (!motions || !motions.Controller) return;
        ownedAvatar = BuildMakeHumanAvatar(actor, bones, normalizeLegStance: true);
        if (!ownedAvatar || !ownedAvatar.isValid || !ownedAvatar.isHuman)
        {
            Debug.LogWarning("Could not retarget shared civilian animations to " + name, this);
            return;
        }

        animator = actor.GetComponent<Animator>();
        if (!animator) animator = actor.AddComponent<Animator>();
        animator.avatar = ownedAvatar;
        animator.applyRootMotion = false;
        animator.fireEvents = false;
        animator.runtimeAnimatorController = motions.Controller;
    }

    internal static Avatar BuildMakeHumanAvatar(GameObject actor, Transform[] bones, bool normalizeLegStance = false)
    {
        var map = new List<(string Human, string Bone)>
        {
            ("Hips", "root"), ("Spine", "spine05"), ("Chest", "spine03"),
            ("UpperChest", "spine01"), ("Neck", "neck01"), ("Head", "head")
        };
        foreach (var side in new[] { (Human: "Left", Bone: ".L"), (Human: "Right", Bone: ".R") })
        {
            map.Add((side.Human + "Shoulder", "clavicle" + side.Bone));
            map.Add((side.Human + "UpperArm", "upperarm01" + side.Bone));
            map.Add((side.Human + "LowerArm", "lowerarm01" + side.Bone));
            map.Add((side.Human + "Hand", "wrist" + side.Bone));
            map.Add((side.Human + "UpperLeg", "upperleg01" + side.Bone));
            map.Add((side.Human + "LowerLeg", "lowerleg01" + side.Bone));
            map.Add((side.Human + "Foot", "foot" + side.Bone));
            map.Add((side.Human + "Toes", "toe1-1" + side.Bone));
        }

        // MakeHuman supplies an A-pose. Build the humanoid reference with straight T-pose arms.
        var originalRotations = bones.Select(bone => bone.localRotation).ToArray();
        foreach (var arm in new[] { FindArm(bones, ".L"), FindArm(bones, ".R") })
        {
            if (!arm.Shoulder || !arm.Elbow || !arm.Wrist) continue;
            float side = Mathf.Sign(actor.transform.InverseTransformPoint(arm.Shoulder.position).x);
            Vector3 lateral = actor.transform.right * side;
            AimBone(arm.Shoulder, arm.Elbow, lateral);
            AimBone(arm.Elbow, arm.Wrist, lateral);
        }

        if (normalizeLegStance)
        {
            foreach (string side in new[] { ".L", ".R" })
            {
                var thigh = FindBone(bones, "upperleg01" + side);
                var shin = FindBone(bones, "lowerleg01" + side);
                var foot = FindBone(bones, "foot" + side);
                var toe = FindBone(bones, "toe1-1" + side);
                var soleRotation = foot ? foot.rotation : Quaternion.identity;
                AimBone(thigh, shin, -actor.transform.up);
                AimBone(shin, foot, -actor.transform.up);
                if (foot && toe)
                {
                    foot.rotation = soleRotation;
                    Vector3 toeDirection = toe.position - foot.position;
                    Vector3 aligned = actor.transform.forward * Vector3.ProjectOnPlane(toeDirection, actor.transform.up).magnitude +
                        Vector3.Project(toeDirection, actor.transform.up);
                    AimBone(foot, toe, aligned);
                }
            }
        }

        var description = new HumanDescription
        {
            human = map.Where(pair => FindBone(bones, pair.Bone)).Select(pair => new HumanBone
            {
                humanName = pair.Human, boneName = pair.Bone, limit = new HumanLimit { useDefaultValues = true }
            }).ToArray(),
            skeleton = bones.Select(bone => new SkeletonBone
            {
                name = bone.name, position = bone.localPosition, rotation = bone.localRotation, scale = bone.localScale
            }).ToArray(),
            armStretch = .05f, legStretch = .05f, upperArmTwist = .5f, lowerArmTwist = .5f,
            upperLegTwist = .5f, lowerLegTwist = .5f
        };
        var avatar = AvatarBuilder.BuildHumanAvatar(actor, description);
        for (int i = 0; i < bones.Length; i++) bones[i].localRotation = originalRotations[i];
        return avatar;
    }

    void Update()
    {
        if (!input)
        {
            listener = FindAnyObjectByType<Unity.FPS.Gameplay.PlayerCharacterController>();
            if (listener && listener.TryGetComponent(out input))
                input.RegisterContextInteraction(this, anchor, "Talk to " + name, 3.5f, 29,
                    () => !PhotoMode.CapturesInput && !DialogueCloseUp.IsActive && !voice.isPlaying, Speak);
        }

        if (Time.deltaTime <= 0f) return;
        TickSpeech();
        if (current == this)
        {
            Turn(conversationFacing);
            walkSpeed = 0f;
            if (animator) { animator.SetBool(Walking, false); animator.speed = 1f; }
            return;
        }
        TickRoute();
        GroundRoot();
    }

    void SetupRoute(Transform resort)
    {
        bool gio = name == "Gio";
        float lane = gio ? .45f : -.45f;
        var fire = resort.Find("Helix beach campfire gathering");
        float fireZ = fire ? fire.localPosition.z : -25f;
        route = new[]
        {
            (new Vector3(-129.9f + lane, .62f, -12f), Venue.Lake),
            (new Vector3(-130f + lane, .62f, 0f), Venue.Transit),
            (new Vector3(-130f + lane, .64f, 28f), Venue.Concert),
            (new Vector3(-130f + lane, .62f, 0f), Venue.Transit),
            (new Vector3(-130f + lane, .62f, fireZ), Venue.Transit),
            (new Vector3(-134f, .42f, fireZ + lane), Venue.Fire),
            (new Vector3(-130f + lane, .62f, fireZ), Venue.Transit),
            (new Vector3(-130f + lane, .62f, -49.5f), Venue.Transit),
            (new Vector3(-114f, .63f, -49.5f + lane), Venue.Transit),
            (new Vector3(-114f + lane, .66f, -53.7f), Venue.Sports),
            (new Vector3(-114f, .63f, -49.5f + lane), Venue.Transit),
            (new Vector3(-130f + lane, .62f, -49.5f), Venue.Transit)
        };
        nextStop = gio ? 0 : 4;
        waitUntil = Time.time + (gio ? 3f : 6f);
    }

    void TickRoute()
    {
        var stop = route[nextStop];
        bool walking = false;
        if (dwelling)
        {
            if (Time.time >= nextGreeting && Time.time < leaveAt)
            {
                nextGreeting = Time.time + 1.5f;
                if (TryGreet(stop.Venue)) nextGreeting = float.PositiveInfinity;
            }
            if (Time.time >= leaveAt)
            {
                dwelling = false;
                nextStop = (nextStop + 1) % route.Length;
            }
        }
        else if (Time.time >= waitUntil)
        {
            Vector3 offset = stop.Position - transform.localPosition;
            offset.y = 0f;
            if (stop.Venue == Venue.Transit && offset.sqrMagnitude < .24f)
            {
                nextStop = (nextStop + 1) % route.Length;
                stop = route[nextStop];
                offset = stop.Position - transform.localPosition;
                offset.y = 0f;
            }
            if (offset.sqrMagnitude <= .035f)
            {
                if (stop.Venue == Venue.Transit) nextStop = (nextStop + 1) % route.Length;
                else
                {
                    dwelling = true;
                    nextGreeting = Time.time + 1.25f;
                    leaveAt = Time.time + 14f;
                }
            }
            else
            {
                Quaternion direction = Quaternion.LookRotation(offset);
                Turn(direction);
                float angle = Quaternion.Angle(transform.localRotation, direction);
                float desired = CruiseWalkSpeed * (1f - Mathf.InverseLerp(30f, 110f, angle));
                walkSpeed = Mathf.MoveTowards(walkSpeed, desired, Time.deltaTime * (desired > walkSpeed ? 2.4f : 5f));
                walking = walkSpeed > .08f;
                if (walking)
                {
                    Vector3 flatTarget = new(stop.Position.x, transform.localPosition.y, stop.Position.z);
                    var next = Vector3.MoveTowards(transform.localPosition, flatTarget, walkSpeed * Time.deltaTime);
                    transform.localPosition = next;
                }
            }
        }
        if (!walking) walkSpeed = 0f;
        if (animator)
        {
            animator.SetBool(Walking, walking);
            animator.speed = walking ? Mathf.Clamp(walkSpeed / CruiseWalkSpeed, .25f, 1.05f) : 1f;
        }
    }

    void GroundRoot()
    {
        var parent = transform.parent;
        Vector3 position = transform.localPosition;
        Vector3 origin = parent.TransformPoint(position + Vector3.up * .32f);
        int count = Physics.RaycastNonAlloc(origin, -parent.up, surfaceHits, 3f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float highest = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = surfaceHits[i];
            if (hit.rigidbody || Vector3.Dot(hit.normal, parent.up) < .68f) continue;
            var size = hit.collider.bounds.size;
            if (!(hit.collider is TerrainCollider) && (size.x < 2f || size.z < 2f)) continue;
            float floor = parent.InverseTransformPoint(hit.point).y;
            if (floor <= position.y + .28f) highest = Mathf.Max(highest, floor);
        }
        if (float.IsNegativeInfinity(highest)) return;
        position.y = highest + .012f;
        transform.localPosition = position;
    }

    bool TryGreet(Venue venue)
    {
        if (current || !listener || (listener.transform.position - transform.position).sqrMagnitude > 23f * 23f ||
            FieldTerminal.CapturesInput || PhotoMode.CapturesInput || DialogueCloseUp.IsActive) return false;

        VenuePatrons firePatrons = null;
        switch (venue)
        {
            case Venue.Lake:
                guest = NearestGuest(FindObjectsByType<ResortBeachVisitor>(FindObjectsSortMode.None));
                guestLabel = "Lakeside guest";
                break;
            case Venue.Concert:
                guest = NearestGuest(FindObjectsByType<BeachConcertActor>(FindObjectsSortMode.None).Where(actor => !actor.Singer));
                guestLabel = "Concert guest";
                break;
            case Venue.Fire:
                var fire = transform.parent.Find("Helix beach campfire gathering");
                firePatrons = fire ? fire.GetComponent<VenuePatrons>() : null;
                guest = firePatrons ? firePatrons.FindCampfireGuest(transform.position, 6.2f) : null;
                guestLabel = "Campfire guest";
                break;
            case Venue.Sports:
                guest = NearestGuest(FindObjectsByType<ResortHumanMotion>(FindObjectsSortMode.None)
                    .Where(patron => patron.transform.IsChildOf(transform.parent) && patron.name.StartsWith("Fitness patron")));
                guestLabel = "Gym guest";
                break;
        }
        if (!guest) return false;

        string key = name + venue;
        var clip = Resources.Load<AudioClip>(Folder + key);
        queuedReply = Resources.Load<AudioClip>(Folder + "Reply" + venue);
        if (!clip || !queuedReply) return false;
        queuedReplyText = SocialLines["Reply" + venue];
        if (firePatrons) firePatrons.PauseForResidentGreeting(clip.length + queuedReply.length + 2f);
        playerDialogue = false;
        BeginSpeech(clip, SocialLines[key], guest.position);
        return true;
    }

    Transform NearestGuest<T>(IEnumerable<T> candidates) where T : Component
    {
        Transform closest = null;
        float range = 6.2f * 6.2f;
        foreach (var candidate in candidates)
        {
            if (!candidate || !candidate.gameObject.activeInHierarchy) continue;
            var offset = candidate.transform.position - transform.position;
            if (Mathf.Abs(offset.y) > 1.45f || offset.sqrMagnitude < 1.6f * 1.6f || offset.sqrMagnitude >= range) continue;
            closest = candidate.transform;
            range = offset.sqrMagnitude;
        }
        return closest;
    }

    void Turn(Quaternion facing) =>
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation, facing, 90f * Time.deltaTime);

    void Speak()
    {
        if (current) current.StopSpeech();
        playerDialogue = true;
        var clip = Resources.Load<AudioClip>(Folder + name + "Voice");
        if (clip) BeginSpeech(clip, line, listener ? listener.transform.position : transform.position + transform.forward);
    }

    void BeginSpeech(AudioClip clip, string text, Vector3 face)
    {
        current = this;
        conversationFacing = transform.localRotation;
        Vector3 look = transform.parent.InverseTransformPoint(face) - transform.localPosition;
        look.y = 0f;
        if (look.sqrMagnitude > .04f) conversationFacing = Quaternion.LookRotation(look);
        caption = name + " · " + text;
        voice.clip = clip;
        voice.Play();
        if (lipSync) lipSync.NotifyVoiceStarted(voice, clip);
        if (animator) animator.SetTrigger(Social);
    }

    void TickSpeech()
    {
        if (current != this || voice.isPlaying || (guestVoice && guestVoice.isPlaying)) return;
        if (!playerDialogue && queuedReply && guest && guest.gameObject.activeInHierarchy)
        {
            if (!guestVoice)
            {
                var response = new GameObject("Social guest voice").transform;
                response.SetParent(transform, false);
                guestVoice = response.gameObject.AddComponent<AudioSource>();
                guestVoice.playOnAwake = false;
                guestVoice.spatialBlend = 1f;
                guestVoice.dopplerLevel = 0f;
                guestVoice.rolloffMode = AudioRolloffMode.Linear;
                guestVoice.minDistance = 2f;
                guestVoice.maxDistance = 12f;
            }
            guestVoice.transform.position = guest.position + Vector3.up;
            guestVoice.clip = queuedReply;
            queuedReply = null;
            caption = guestLabel + " · " + queuedReplyText;
            guestVoice.Play();
            return;
        }
        StopSpeech();
    }

    void StopSpeech()
    {
        if (voice) voice.Stop();
        if (guestVoice) guestVoice.Stop();
        if (lipSync) lipSync.StopVoice();
        queuedReply = null;
        guest = null;
        caption = null;
        if (current == this) current = null;
    }

    void OnDestroy()
    {
        if (ownedAvatar) Destroy(ownedAvatar);
        if (soleSample) Destroy(soleSample);
    }

    void OnDisable()
    {
        StopSpeech();
        if (current == this) current = null;
    }

    void OnGUI()
    {
        if (current != this || string.IsNullOrEmpty(caption) || FieldTerminal.CapturesInput || PhotoMode.CapturesInput ||
            !listener || (listener.transform.position - transform.position).sqrMagnitude > 12f * 12f) return;
        subtitleStyle ??= new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.MiddleCenter, fontSize = 17, wordWrap = true, padding = new RectOffset(14, 14, 8, 8)
        };
        float width = Mathf.Min(Screen.width * .82f, 780f);
        string subtitle = caption;
        float height = subtitleStyle.CalcHeight(new GUIContent(subtitle), width);
        GUI.Box(new Rect((Screen.width - width) * .5f, Screen.height * .77f, width, height), subtitle, subtitleStyle);
    }
}

public sealed partial class LakeResortWorld:MonoBehaviour {
 public GameObject[] Fish;public GameObject Dolphin,PlayerAvatar,FemalePatron;public AnimationClip[] FishSwim;public AnimationClip DolphinSwim;public Material WallMaterial,FloorMaterial;
 [Tooltip("Fishing rod prefab with its grip at the origin, pointing along +Z. Add a RodTip transform to attach the fishing line.")]
 public GameObject FishingRodPrefab;
 public AnimationClip FishingRodCast, FishingRodReel;
 LakeWaves lake;readonly List<Object> owned=new();readonly List<NavMeshDataInstance> navigation=new();readonly List<NavMeshLinkInstance> links=new();Material sand,stone,metal,wood,fabric,cyan;Transform building,fishingSpot,deepFishingSpot,towBoatDock;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Register(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
 internal static void Loaded(Scene scene, LoadSceneMode mode){if(scene.name!="Main_Scene"|| FreeRoamSession.ShadowsLaunchRequested || FindAnyObjectByType<LakeResortWorld>())return;var prefab=Resources.Load<LakeResortWorld>("LakeHelixResort");if(prefab)Instantiate(prefab);}
 void Start(){lake=FindAnyObjectByType<LakeWaves>();if(!lake){Destroy(gameObject);return;}transform.SetParent(lake.transform,false);name="Lake Helix · Beach Resort & Sports Center";Build();BuildFishingSpot();BuildTowBoat();StartCoroutine(DressResortTower());RegisterLocations();Point("Dolphin overlook",new Vector3(-130,.65f,-18)).gameObject.AddComponent<HelixDolphinStory>();var shore=transform.Find("Sloping sand beach");if(shore){gameObject.AddComponent<HelixShore>(); HelixShoreAnimals.Install(transform,lake,shore.GetComponent<MeshCollider>()); AddBeachVisitors(shore.GetComponent<MeshCollider>()); AddBeachCampfire(shore.GetComponent<MeshCollider>());} SpawnSocialResidents();}
 void RegisterLocations(){var phone=FindAnyObjectByType<FieldTerminal>();if(!phone)return;var entries=new List<FieldTerminal.Location>(phone.Locations??System.Array.Empty<FieldTerminal.Location>());entries.Add(new FieldTerminal.Location{Name="Helix Beach Resort",Point=Point("Beach arrival",new Vector3(-130,.65f,-18))});entries.Add(new FieldTerminal.Location{Name="Helix Sports Center",Point=Point("Sports arrival",new Vector3(-114,.7f,-47.5f))});if(skateparkArrival)entries.Add(new FieldTerminal.Location{Name="Helix Skatepark",Point=skateparkArrival});entries.Add(new FieldTerminal.Location{Name="Jet ski · Lake Helix dock",Point=Point("Jet ski arrival",new Vector3(-123,.65f,-4))});if(fishingSpot)entries.Add(new FieldTerminal.Location{Name="Fishing · Lake Helix boardwalk",Point=fishingSpot});if(deepFishingSpot)entries.Add(new FieldTerminal.Location{Name="Fishing · Lake Helix deep water",Point=deepFishingSpot});if(towBoatDock)entries.Add(new FieldTerminal.Location{Name="Helix Rescue · Lake Helix",Point=towBoatDock});Transform nightclub=null;foreach(var candidate in FindObjectsByType<Transform>()){string n=candidate.name.ToLowerInvariant();if((n=="red shift"||n=="ion veil")&&!n.Contains("laser")&&!n.Contains("beacon")&&!n.Contains("crowd")){nightclub=candidate;break;}}if(nightclub)entries.Add(new FieldTerminal.Location{Name="Glass Meridian Nightclub",Point=nightclub});phone.Locations=entries.ToArray();}
 Material Mat(string n,Color c,float smooth=.3f,float metallic=0){var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=n};m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",smooth);m.SetFloat("_Metallic",metallic);owned.Add(m);return m;}
 GameObject Box(string n,Vector3 p,Vector3 size,Material m,Transform parent=null,bool solid=true){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(parent?parent:transform,false);g.transform.localPosition=p;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=m;if(!solid)Destroy(g.GetComponent<Collider>());return g;}
 Transform Point(string n,Vector3 p,Transform parent=null){var t=new GameObject(n).transform;t.SetParent(parent?parent:transform,false);t.localPosition=p;return t;}
 void Label(string text,Vector3 p,float size,Transform parent=null){var t=Point(text,p,parent);var tmp=t.gameObject.AddComponent<TextMeshPro>();tmp.text=text;tmp.fontSize=size;tmp.alignment=TextAlignmentOptions.Center;tmp.color=new Color(.62f,.95f,.95f);tmp.textWrappingMode=TextWrappingModes.NoWrap;tmp.rectTransform.sizeDelta=new Vector2(20,3);}
 void Build(){sand=Mat("Helix warm mineral sand",new Color(.73f,.57f,.37f),.12f);stone=Mat("Helix mineral composite",new Color(.22f,.25f,.26f));metal=Mat("Helix brushed alloy",new Color(.13f,.18f,.2f),.6f,.6f);wood=Mat("Helix boardwalk",new Color(.25f,.15f,.09f));fabric=Mat("Helix turquoise upholstery",new Color(.04f,.32f,.35f));cyan=Mat("Helix illuminated wayfinding",new Color(.2f,.8f,.8f));cyan.EnableKeyword("_EMISSION");cyan.SetColor("_EmissionColor",new Color(.15f,.6f,.7f));
 if(WallMaterial){stone=new Material(WallMaterial);owned.Add(stone);}if(FloorMaterial){metal=new Material(FloorMaterial);owned.Add(metal);}SandTexture();Beach();Promenade();Gym();BuildSkatepark();Wildlife();BakeNavigation();}

 // Exterior-only dressing, fitted to the nearest authored tower core at the resort.
 System.Collections.IEnumerator DressResortTower()
 {
     var dressed=new HashSet<Transform>();
     var active=new List<Transform>();
     var accents=new List<Material>();
     var lamps=new List<Light>();
     float nextScan=0;
     while(true){
         if(Time.unscaledTime>=nextScan){
             nextScan=Time.unscaledTime+8f;
             dressed.RemoveWhere(t=>!t);
             active.RemoveAll(t=>!t);
             lamps.RemoveAll(l=>!l);
             accents.RemoveAll(m=>!m);
             foreach(var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)){
                 if(!t || t.name!="Tower core"||!t.GetComponent<Renderer>()||!dressed.Add(t))continue;
                 var root=DressCityTower(t,accents);
                 if(root){
                     active.Add(root);
                     lamps.AddRange(root.GetComponentsInChildren<Light>());
                 }
                 yield return null;
             }
         }
         var player=FindAnyObjectByType<Unity.FPS.Gameplay.PlayerCharacterController>();
         var camera=Camera.main;
         if(player||camera){
             Vector3 eye=player?player.transform.position:camera.transform.position;
             foreach(var lamp in lamps)if(lamp)lamp.enabled=(lamp.transform.position-eye).sqrMagnitude<45f*45f;
         }
         for(int i=0;i<accents.Count;i++){
             if(!accents[i])continue;
             float phase=Mathf.Repeat(Time.unscaledTime+i*2.731f,7f+(i%5));
             float glow=phase<.12f||phase>.24f&&phase<.36f?.08f:1f;
             if(towerDamage.TryGetValue(accents[i],out float until)&&Time.time<until)glow=Time.time<until-8f?0f:Mathf.PingPong(Time.time*5f,1f);
             accents[i].SetColor("_EmissionColor",accents[i].HasProperty("_ServiceColor")
                 ? Color.white*2.6f*glow : new Color(3f,.55f,.08f)*glow);
         }
         yield return new WaitForSecondsRealtime(.1f);
     }
 }
 Transform DressCityTower(Transform core,List<Material> accents)
 {
     var bounds=core.GetComponent<Renderer>().bounds;
     var root=Point("City tower industrial exterior",Vector3.zero);
     root.SetPositionAndRotation(bounds.center,Quaternion.identity);
     root.localScale=new Vector3(1f/transform.lossyScale.x,1f/transform.lossyScale.y,1f/transform.lossyScale.z);
     float x=bounds.extents.x,z=bounds.extents.z,h=bounds.extents.y;
     if(x<1||z<1||h<2){Destroy(root.gameObject);return null;}
     if(core.root.name=="Glass Meridian Integration")
     {
         var shader=Resources.Load<Shader>("MeridianArchitecture");
         if(shader && shader.isSupported)
         {
             var material=new Material(shader);
             material.SetColor("_EmissionColor",Color.white*2.6f);
             material.SetColor("_ServiceColor",Color.white*2.2f);
             var mesh=new MeridianArchitecture().Build(bounds);
             owned.Add(mesh);
             owned.Add(material);
             root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
             root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
             var facade=core.parent.Find("Batched facade");
             if(facade) foreach(var renderer in facade.GetComponentsInChildren<MeshRenderer>())
             {
                 if(!renderer.enabled) continue;
                 renderer.enabled=false;
                 hiddenFacades.Add(renderer);
             }
             accents.Add(material);
             towerSites.Add(new TowerSite{Root=root,Bounds=bounds,Amber=material,Cyan=material});
             return root;
         }
     }
     var pipe=Mat("Helix weathered titanium",new Color(.23f,.27f,.29f),.65f,.85f);
     var flange=Mat("Helix dark pipe joints",new Color(.075f,.09f,.1f),.42f,.7f);
     var brass=Mat("Helix oxidized copper",new Color(.38f,.19f,.09f),.55f,.7f);
     var neon=Mat("Helix cyan neon",new Color(.04f,.65f,.9f));
     neon.EnableKeyword("_EMISSION");neon.SetColor("_EmissionColor",new Color(.04f,1.8f,3.2f));
     var amber=Mat("Helix amber neon",new Color(1f,.35f,.08f));
     amber.EnableKeyword("_EMISSION");amber.SetColor("_EmissionColor",new Color(3f,.55f,.08f));
     accents.Add(amber);
     towerSites.Add(new TowerSite{Root=root,Bounds=bounds,Amber=amber,Cyan=neon});
     int variant=Mathf.Abs(Mathf.RoundToInt(bounds.center.x*3+bounds.center.z*7))%3;
     float scale=Mathf.Clamp(Mathf.Min(x,z)/6f,1f,2.4f);
     for(int side=-1;side<=1;side+=2){
         float face=side*(x+.85f*scale);
         for(int i=0;i<(variant==1?2:3);i++){
             float pz=(i-(variant==1?.5f:1f))*Mathf.Min(z*.6f,2.4f*scale),radius=(i==1?.48f:.31f)*scale;
             Vector3 a=new Vector3(face,-h+1.6f,pz),b=new Vector3(face,h-1.2f,pz);
             TowerPipe(root,a,b,radius,i==1?brass:pipe);
             int rings=Mathf.Clamp(Mathf.CeilToInt(h/2f),5,18);
             for(int j=0;j<rings;j++){
                 float y=Mathf.Lerp(a.y,b.y,j/(float)(rings-1));
                 TowerPipe(root,new Vector3(face,y-.16f,pz),new Vector3(face,y+.16f,pz),radius*1.35f,flange);
                 Box("Heavy pipe mounting bracket",new Vector3(side*(x+.4f*scale),y,pz),new Vector3(1.2f*scale,.28f,.8f*scale),flange,root,false);
             }
             Vector3 end=b+Vector3.right*side*1.25f*scale;
             TowerPipe(root,b,end,radius,pipe);
             TowerPipe(root,end,end+Vector3.up*1.1f,radius,pipe);
             TowerPipe(root,end+Vector3.up*.9f,end+Vector3.up*1.2f,radius*1.35f,flange);
             if(i==1)TowerSteam(root,end+Vector3.up*1.23f);
         }
         // Lower mechanical service banks: visible from the promenade, above pedestrian height.
         float serviceY=-h+Mathf.Min(4.5f,h*.65f);
         for(int j=0;j<2;j++){
             float pz=(j==0?-1:1)*z*.48f;
             Vector3 at=new Vector3(side*(x+.65f),serviceY,pz);
             Box("Ventilation unit alloy casing",at,new Vector3(1.3f,2.4f,2.5f*scale),pipe,root,false);
             Box("Recessed exhaust grille",at+Vector3.right*side*.68f,new Vector3(.1f,1.8f,2.1f*scale),flange,root,false);
             for(int k=0;k<8;k++)
                 Box("Vent louvre",at+new Vector3(side*.78f,-.78f+k*.22f,0),new Vector3(.22f,.085f,2.05f*scale),pipe,root,false);
             Vector3 outlet=at+new Vector3(side*1.1f,1.25f,0);
             TowerPipe(root,at+Vector3.up*.8f,outlet,.36f*scale,brass);
             TowerPipe(root,outlet,outlet+Vector3.up*.85f,.36f*scale,pipe);
             TowerSteam(root,outlet+Vector3.up*.9f);
             Box("Vent status light",at+new Vector3(side*.81f,1.05f,0),new Vector3(.12f,.15f,1.6f*scale),amber,root,false);
         }
         for(int j=0;j<(variant==2?3:4);j++){
             float y=Mathf.Lerp(-h+1.3f,h-1.3f,j/(variant==2?2f:3f));
             Box("Neon structural housing",new Vector3(0,y,side*(z+.22f)),new Vector3(x*1.8f,.55f,.5f),flange,root,false);
             Box("Wide cyan facade strip",new Vector3(0,y,side*(z+.51f)),new Vector3(x*1.76f,.19f,.13f),neon,root,false);
         }
         for(int edge=-1;edge<=1;edge+=2){
             Box("Vertical facade light housing",new Vector3(edge*(x-.42f),0,side*(z+.2f)),new Vector3(.48f,h*1.85f,.45f),flange,root,false);
             Box("Amber vertical service neon",new Vector3(edge*(x-.42f),0,side*(z+.47f)),new Vector3(.18f,h*1.82f,.12f),amber,root,false);
         }
         var light=Point("Service bank cyan illumination",new Vector3(side*(x+1.5f),serviceY,0),root).gameObject.AddComponent<Light>();
         light.type=LightType.Point;light.color=new Color(.12f,.72f,1f);light.range=9f;light.intensity=2.2f;light.shadows=LightShadows.None;
     }
     // Merge static geometry by material to avoid hundreds of draw calls per tower.
     var groups=new Dictionary<Material,List<CombineInstance>>();
     var originals=new List<GameObject>();
     foreach(var filter in root.GetComponentsInChildren<MeshFilter>()){
         var renderer=filter.GetComponent<MeshRenderer>();
         if(!renderer||!filter.sharedMesh||!renderer.sharedMaterial)continue;
         if(!groups.TryGetValue(renderer.sharedMaterial,out var batch)){
             batch=new List<CombineInstance>();groups.Add(renderer.sharedMaterial,batch);
         }
         batch.Add(new CombineInstance{mesh=filter.sharedMesh,transform=root.worldToLocalMatrix*filter.transform.localToWorldMatrix});
         originals.Add(filter.gameObject);
     }
     foreach(var group in groups){
         var mesh=new Mesh{name="Batched city tower details",indexFormat=IndexFormat.UInt32};
         mesh.CombineMeshes(group.Value.ToArray(),true,true);owned.Add(mesh);
         var batch=Point("Batched "+group.Key.name,Vector3.zero,root).gameObject;
         batch.AddComponent<MeshFilter>().sharedMesh=mesh;
         batch.AddComponent<MeshRenderer>().sharedMaterial=group.Key;
     }
     foreach(var original in originals){original.SetActive(false);Destroy(original);}
     return root;
 }
 sealed class TowerSite {
     public Transform Root; public Bounds Bounds; public Material Amber,Cyan; public float Until;
 }
 readonly List<TowerSite> towerSites=new();
 readonly List<MeshRenderer> hiddenFacades=new();
 readonly Dictionary<Material,float> towerDamage=new();
 internal static void ReactToCombatImpact(Vector3 at){
     var resort=FindAnyObjectByType<LakeResortWorld>();
     if(resort)resort.DamageNearbyTowers(at);
 }
 void DamageNearbyTowers(Vector3 at){
     int affected=0;
     foreach(var site in towerSites){
         if(!site.Root||Time.time<site.Until)continue;
         Vector3 hit=site.Bounds.ClosestPoint(at);
         if((hit-at).sqrMagnitude>35f*35f)continue;
         site.Until=Time.time+24f;
         towerDamage[site.Amber]=site.Until;
         StartCoroutine(TowerDamageEffect(site,hit));
         if(++affected>=3)break;
     }
 }
 System.Collections.IEnumerator TowerDamageEffect(TowerSite site,Vector3 hit){
     bool custom=site.Cyan.HasProperty("_ServiceColor");
     var circuit=custom?"_ServiceColor":"_EmissionColor";
     var cyanGlow=custom?Color.white*2.2f:new Color(.04f,1.8f,3.2f);
     site.Cyan.SetColor(circuit,Color.black);
     var root=Point("Temporary battle damage",Vector3.zero,site.Root);
     var vents=site.Root.GetComponentsInChildren<ParticleSystem>();
     Vector3 at=hit;float best=float.PositiveInfinity;
     foreach(var vent in vents){
         float distance=(vent.transform.position-hit).sqrMagnitude;
         if(distance<best){best=distance;at=vent.transform.position;}
     }
     root.position=at;
     TowerSteam(root,Vector3.zero);
     var steam=root.GetComponentInChildren<ParticleSystem>();
     if(steam){var emission=steam.emission;emission.rateOverTime=22f;var main=steam.main;main.startSpeed=new ParticleSystem.MinMaxCurve(2f,4f);}
     TowerDamageParticles(root,true);
     TowerDamageParticles(root,false);
     var light=Point("Electrical fault glow",Vector3.zero,root).gameObject.AddComponent<Light>();
     light.type=LightType.Point;light.color=new Color(1f,.32f,.06f);light.range=5f;light.shadows=LightShadows.None;
     while(root&&Time.time<site.Until){
         float remaining=site.Until-Time.time;
         light.intensity=Random.Range(.2f,2f);
         if(remaining<8f)site.Cyan.SetColor(circuit,cyanGlow*(Random.value>.4f?1f:.05f));
         yield return new WaitForSeconds(.16f);
     }
     if(site.Cyan)site.Cyan.SetColor(circuit,cyanGlow);
     if(root)Destroy(root.gameObject);
 }
 void TowerDamageParticles(Transform root,bool sparks){
     var t=Point(sparks?"Electrical sparks":"Facade fire",Vector3.zero,root);
     var ps=t.gameObject.AddComponent<ParticleSystem>();
     ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
     var main=ps.main;main.loop=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
     main.maxParticles=48;main.startLifetime=sparks?new ParticleSystem.MinMaxCurve(.15f,.55f):new ParticleSystem.MinMaxCurve(.4f,1.2f);
     main.startSpeed=sparks?new ParticleSystem.MinMaxCurve(3f,7f):new ParticleSystem.MinMaxCurve(.6f,1.6f);
     main.startSize=sparks?.09f:.65f;main.startColor=sparks?new Color(1f,.8f,.3f,1f):new Color(1f,.32f,.04f,.85f);
     main.gravityModifier=sparks?.8f:0f;
     var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=sparks?65f:18f;shape.radius=.18f;shape.rotation=new Vector3(-90,0,0);
     var emission=ps.emission;emission.rateOverTime=sparks?15f:9f;
     var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
     gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.8f,.3f,.06f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});fade.color=gradient;
     var source=root.GetComponentInChildren<ParticleSystemRenderer>();
     var renderer=ps.GetComponent<ParticleSystemRenderer>();
     if(source&&source.sharedMaterial)renderer.sharedMaterial=source.sharedMaterial;
     renderer.shadowCastingMode=ShadowCastingMode.Off;ps.Play();
 }
 void TowerPipe(Transform root,Vector3 a,Vector3 b,float radius,Material material){
     var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);g.name="Helix exterior service pipe";
     g.transform.SetParent(root,false);g.transform.localPosition=(a+b)*.5f;
     g.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
     g.transform.localScale=new Vector3(radius*2,(b-a).magnitude*.5f,radius*2);
     g.GetComponent<Renderer>().sharedMaterial=material;Destroy(g.GetComponent<Collider>());
 }
 void TowerSteam(Transform root,Vector3 at){
     var t=Point("Pressure exhaust steam",at,root);var ps=t.gameObject.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
     var main=ps.main;main.loop=true;main.startLifetime=new ParticleSystem.MinMaxCurve(2.5f,4f);main.startSpeed=new ParticleSystem.MinMaxCurve(.65f,1.4f);main.startSize=new ParticleSystem.MinMaxCurve(.55f,1.05f);main.startColor=new Color(.8f,.85f,.88f,.48f);main.maxParticles=48;main.cullingMode=ParticleSystemCullingMode.Automatic;main.prewarm=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
     var emission=ps.emission;emission.rateOverTime=8f;
     var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=16f;shape.radius=.15f;shape.rotation=new Vector3(-90,0,0);
     var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,.5f,1,3.8f));
     var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.15f),new GradientAlphaKey(0,1)});fade.color=gradient;
     var noise=ps.noise;noise.enabled=true;noise.strength=.32f;noise.frequency=.5f;
     var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");if(!shader){Destroy(t.gameObject);return;}
     var mat=new Material(shader){name="Helix soft steam"};owned.Add(mat);
     var tex=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};owned.Add(tex);
     for(int y=0;y<64;y++)for(int x=0;x<64;x++){float d=new Vector2((x-31.5f)/31.5f,(y-31.5f)/31.5f).magnitude;float a=Mathf.Pow(Mathf.Clamp01(1-d),1.6f)*Mathf.Lerp(.55f,1f,Mathf.PerlinNoise(x*.12f,y*.12f));tex.SetPixel(x,y,new Color(1,1,1,a));}tex.Apply();
     mat.SetTexture("_BaseMap",tex);mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",0);mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);mat.SetFloat("_ZWrite",0);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.renderQueue=3000;
     var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.renderMode=ParticleSystemRenderMode.Billboard;ps.Play(true);
 }
 void SandTexture(){const int n=256;var t=new Texture2D(n,n,TextureFormat.RGB24,true){name="Helix sand grains and wind ripples",wrapMode=TextureWrapMode.Repeat,anisoLevel=4};var pixels=new Color[n*n];var rng=new System.Random(414);for(int y=0;y<n;y++)for(int x=0;x<n;x++){float ripple=Mathf.Sin((y+Mathf.Sin(x*.049f)*3)*.32f)*.035f;float noise=Mathf.PerlinNoise(x*.03125f,y*.03125f)*.12f+(float)rng.NextDouble()*.07f;pixels[y*n+x]=new Color(.79f+ripple+noise,.70f+ripple+noise,.54f+ripple+noise);}t.SetPixels(pixels);t.Apply(true,true);owned.Add(t);sand.SetTexture("_BaseMap",t);}
 void Beach(){int nx=52,nz=36;var v=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++){float px=-143+x*1.4f,pz=-59+z*1.4f;float r=new Vector2(px/lake.Radius.x,pz/lake.Radius.y).magnitude;float h=Mathf.Lerp(-4.2f,.36f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,r)));if(r>1)h+=Mathf.Sin(px*.07f)*Mathf.Sin(pz*.05f)*.13f;v.Add(new Vector3(px,h+.045f,pz));uv.Add(new Vector2(px/3,pz/3));if(x<nx&&z<nz){int a=z*(nx+1)+x;tris.AddRange(new[]{a,a+nx+1,a+1,a+1,a+nx+1,a+nx+2});}}
 var mesh=new Mesh{name="Helix sloping sand beach"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();owned.Add(mesh);var g=Point("Sloping sand beach",Vector3.zero).gameObject;g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=sand;g.AddComponent<MeshCollider>().sharedMesh=mesh;
 // Broad, shallow ramp into existing swimmable water; no water-blocking collider.
 for (int i = 0; i < 4; i++)
 {
     float z = -18f - i * 7f;
     const float deckTop = .63f;
     Box("Lounge sun deck", new Vector3(-119f, deckTop - .11f, z), new Vector3(11f, .22f, 5.6f), wood);
     for (int side = 0; side < 2; side++)
     {
         float x = -121f + side * 4f;
         var rest = new Vector3(x, deckTop + .21f, z);
         Box("Recliner base", rest - Vector3.up * .13f, new Vector3(1.36f, .16f, 2.16f), metal);
         Box("Recliner cushion", rest, new Vector3(1.4f, .13f, 2.12f), fabric);
         var back = Box("Recliner back", rest + new Vector3(0f, .36f, .84f),
             new Vector3(1.4f, .84f, .14f), fabric);
         back.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
     }
     Box("Shade canopy", new Vector3(-119f, 3.1f, z), new Vector3(11f, .14f, 5.6f), fabric);
     for (int side = -1; side <= 1; side += 2)
         Box("Canopy column", new Vector3(-119f + side * 5f, (deckTop + 3.04f) * .5f, z + 2.4f),
             new Vector3(.13f, 3.04f - deckTop, .13f), metal);
     Station("Relax by the lake", new Vector3(-121f, 1.05f, z), LakeResortExercise.Use.Relax, new Vector3(4f, 0f, 0f));
 }
 Label("HELIX SHORES · BEACH RESORT",new Vector3(-127,3.9f,-12),1.4f);Label("SWIMMING BEACH  →",new Vector3(-113,1.8f,-44),.85f);
 var pool=lake.GetComponent<CommunalPool>();if(pool){var panel=Box("Resort swim invitations",new Vector3(-111,1,-44),new Vector3(.8f,1,.35f),metal);var localPool=panel.AddComponent<ResortSwimPanel>();localPool.Pool=pool;Label("E / X · SWIM TOGETHER",new Vector3(-111,2,-44.2f),.65f);}}
 void Promenade()
 {
     var boardwalk = CreateLakeSurface("Boardwalk", .19f, owned);
     var promenade = Box("Dock to resort promenade", new Vector3(-130, .51f, -34), new Vector3(4, .22f, 68), wood);
     var sportsPath = Box("Sports entrance path", new Vector3(-122, .51f, -49.5f), new Vector3(16, .22f, 4), wood);
     if (boardwalk)
     {
         AddBoardwalkTop(promenade.transform, boardwalk, owned, false);
         // The first two metres of the spur share the promenade's surface.
         AddBoardwalkTop(sportsPath.transform, boardwalk, owned, true, trimMinX: 2f);
         AddBoardwalkTop(lake.transform.Find("Boardwalk approach step"), boardwalk, owned, true);
         AddBoardwalkTop(lake.transform.Find("Boardwalk middle step"), boardwalk, owned, true);
         AddBoardwalkTop(lake.transform.Find("Connected lake boardwalk"), boardwalk, owned, true);
         // The north two metres of the dock platform sit flush inside the pier.
         AddBoardwalkTop(lake.transform.Find("Dock waiting platform"), boardwalk, owned, false, trimMaxZ: 2f);
     }

     var ivy = CreateLakeSurface("Ivy", .26f, owned);
     var beach = transform.Find("Sloping sand beach").GetComponent<MeshCollider>();
     if (ivy && beach)
     {
         Physics.SyncTransforms();
         AddIvyVerge(beach, ivy, -132.35f, -137f, -57f, -40f);
         AddIvyVerge(beach, ivy, -132.35f, -136f, -36f, -22f);
         AddIvyVerge(beach, ivy, -132.35f, -135.7f, -18f, -10f);
         AddIvyVerge(beach, ivy, -127.65f, -125.6f, -36f, -26f);
     }
     Label("← DOCK    BEACH →    SPORTS ↓", new Vector3(-130, 2.4f, -9), .75f);
 }

 void BuildFishingSpot()
 {
     var pier = lake.transform.Find("Connected lake boardwalk");
     if (!pier || !pier.TryGetComponent<BoxCollider>(out var deck)) return;
     Vector3 position = pier.TransformPoint(deck.center + Vector3.Scale(deck.size, new Vector3(.44f, .5f, .29f)));
     position.y += .045f;
     fishingSpot = Point("Lake Helix fishing spot", transform.InverseTransformPoint(position));
     Vector3 towardsWater = Vector3.ProjectOnPlane(lake.transform.position - position, Vector3.up);
     fishingSpot.rotation = Quaternion.LookRotation(towardsWater);
     SetupFishing(fishingSpot, 0);
     Vector3 alternate = pier.TransformPoint(deck.center + Vector3.Scale(deck.size, new Vector3(.44f, .5f, -.46f)));
     alternate.y += .045f;
     if ((alternate - position).sqrMagnitude >= 4.45f * 4.45f)
     {
         deepFishingSpot = Point("Lake Helix deep-water fishing spot", transform.InverseTransformPoint(alternate));
         deepFishingSpot.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(lake.transform.position - alternate, Vector3.up));
         SetupFishing(deepFishingSpot, 1);
     }
 }

 void SetupFishing(Transform point, int zone)
 {
     var fishing = point.gameObject.AddComponent<LakeFishing>();
     fishing.Configure(lake, Fish, FishSwim, zone);
     fishing.ConfigureRod(FishingRodPrefab, FishingRodCast, FishingRodReel);
 }

 void BuildTowBoat()
 {
     var hull = Resources.Load<GameObject>("LakeHelixBoat/Tow Boat");
     var albedo = Resources.Load<Texture2D>("LakeHelixBoat/HullAlbedo");
     var shader = Shader.Find("Universal Render Pipeline/Lit");
     var pier = lake.transform.Find("Connected lake boardwalk");
     if (!hull || !albedo || !shader || !PlayerAvatar || !pier || !pier.TryGetComponent<BoxCollider>(out var deck))
         return;

     Vector3 pierCenter = pier.TransformPoint(deck.center);
     Vector3 outward = Vector3.ProjectOnPlane(pier.right, Vector3.up).normalized;
     float side = Vector3.Dot(lake.transform.position - pierCenter, outward) >= 0f ? 1f : -1f;
     outward *= side;
     Vector3 edge = pier.TransformPoint(deck.center + Vector3.Scale(deck.size, new Vector3(side * .5f, .5f, 0f)));
     Vector3 dock = edge - outward * .95f + Vector3.up * .06f;
     towBoatDock = Point("Tow Boat boarding", transform.InverseTransformPoint(dock));
     Vector3 alongPier = Vector3.ProjectOnPlane(pier.forward, Vector3.up).normalized;
     Vector3 mooring = lake.ClampToWater(edge + outward * 5.8f, .98f);
     mooring.y = lake.HeightAt(mooring);
     var root = new GameObject("Helix Rescue · Lake Helix");
     root.SetActive(false);
     root.transform.SetParent(transform, false);
     root.transform.SetPositionAndRotation(mooring, Quaternion.LookRotation(alongPier));
     var model = Instantiate(hull, root.transform, false);
     var finish = new Material(shader) { name = "Tow Boat hull" };
     owned.Add(finish);
     var decalShader = Resources.Load<Shader>("LakeHelixBoat/HelixOutboardDecals");
     if (!decalShader || !decalShader.isSupported)
     {
         finish.SetColor("_BaseColor", new Color(.40f, .43f, .46f));
     }
     else
     {
         var decalMaterial = new Material(decalShader);
         var brandedHull = new RenderTexture(albedo.width, albedo.height, 0,
             RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
         {
             name = "Helix Rescue hull livery",
             useMipMap = true,
             autoGenerateMips = false,
             filterMode = FilterMode.Trilinear,
             wrapMode = TextureWrapMode.Clamp
         };
         owned.Add(brandedHull);
         Graphics.Blit(albedo, brandedHull, decalMaterial);
         brandedHull.GenerateMips();
         Destroy(decalMaterial);
         finish.SetTexture("_BaseMap", brandedHull);
     }
     finish.SetFloat("_Smoothness", .44f);
     var normal = Resources.Load<Texture2D>("LakeHelixBoat/HullNormal");
     if (normal)
     {
         finish.SetTexture("_BumpMap", normal);
         finish.EnableKeyword("_NORMALMAP");
     }
     foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
     {
         var materials = renderer.sharedMaterials;
         for (int i = 0; i < materials.Length; i++) materials[i] = finish;
         renderer.sharedMaterials = materials;
     }
     foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

     var body = root.AddComponent<Rigidbody>();
     body.isKinematic = true;
     body.useGravity = false;
     var collision = root.AddComponent<BoxCollider>();
     collision.center = new Vector3(0f, .38f, -.45f);
     collision.size = new Vector3(3.2f, 1.65f, 8.9f);
     var seat = Point("Tow Boat helm", new Vector3(.40f, .52f, -.35f), root.transform);
     var camera = Point("Tow Boat chase camera", Vector3.zero, root.transform).gameObject;
     var chase = camera.AddComponent<Camera>();
     chase.enabled = false;
     camera.AddComponent<AudioListener>().enabled = false;
     var orbit = camera.AddComponent<MarsRoverOrbitCamera>();
     orbit.enabled = false;
     orbit.Target = root.transform;
     orbit.Distance = 9f;
     orbit.Height = 3.4f;
     orbit.FollowVehicleHeading = true;
     var boat = root.AddComponent<LakeJetSki>();
     boat.Lake = lake;
     boat.ChaseCamera = chase;
     boat.TopSpeed = 8.5f;
     boat.EnterDistance = 2.4f;
     boat.MountedPlayerAvatar = PlayerAvatar;
     boat.DriverSeat = new VehicleSeatPose
     {
         Seat = seat, SteeringWheel = true,
         LeftHand = new Vector3(-.26f,.31f,.42f), RightHand = new Vector3(.27f,.31f,.42f),
         LeftFoot = new Vector3(-.19f,-.51f,.31f), RightFoot = new Vector3(.20f,-.51f,.31f)
     };
     var stern = Point("Tow Boat fishing station", new Vector3(.3f, .60f, -3.1f), root.transform);
     stern.localRotation = Quaternion.Euler(0f, 180f, 0f);
     var fishing = stern.gameObject.AddComponent<LakeFishing>();
     fishing.ConfigureBoat(boat);
     fishing.Configure(lake, Fish, FishSwim, 2);
     fishing.ConfigureRod(FishingRodPrefab, FishingRodCast, FishingRodReel);
     boat.ConfigureBoat(towBoatDock, fishing, collision, deck);

     if (lake.Craft != null)
     {
         foreach (var craft in lake.Craft)
         {
             if (!craft || !craft.Engine || !craft.Engine.clip) continue;
             boat.Engine = root.AddComponent<AudioSource>();
             boat.Engine.clip = craft.Engine.clip;
             boat.Engine.loop = true;
             boat.Engine.playOnAwake = false;
             boat.Engine.spatialBlend = 1f;
             boat.Engine.volume = 0f;
             break;
         }
     }
     root.SetActive(true);
     if (boat.Engine) boat.Engine.Play();
 }

 void SpawnSocialResidents()
 {
     HelixResidentDialogue.Spawn(transform, "Gio", new Vector3(-126.3f, .60f, -4.7f), -90f,
         "If the dock lights blink twice, that's me testing a relay. If they blink three times, give the pier a minute. Last week I dropped a wrench in the lake and the race marshal logged it as an unofficial entrant.");
     HelixResidentDialogue.Spawn(transform, "Valentine", new Vector3(-131.3f, .62f, -21f), 90f,
         "I keep a field recorder by the shore. At dusk, the boardwalk creaks before the wind reaches the water. Everybody wants the sound of Mars to be rocket engines. I think it's the little noises people make when they decide to stay.");
 }

 internal static Material CreateLakeSurface(string surface, float smoothness, List<Object> owned)
 {
     const string folder = "LakeHelixSurfaces/";
     var color = Resources.Load<Texture2D>(folder + surface + "Color");
     if (!color) return null;
     var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Helix " + surface };
     material.SetColor("_BaseColor", Color.white);
     material.SetFloat("_Smoothness", smoothness);
     material.SetFloat("_Metallic", 0f);
     owned.Add(material);
     material.SetTexture("_BaseMap", color);
     var normal = Resources.Load<Texture2D>(folder + surface + "Normal");
     if (normal)
     {
         material.SetTexture("_BumpMap", normal);
         material.SetFloat("_BumpScale", surface == "Boardwalk" ? 1.12f : 1f);
         material.EnableKeyword("_NORMALMAP");
     }
     var occlusion = Resources.Load<Texture2D>(folder + surface + "Occlusion");
     if (occlusion)
     {
         material.SetTexture("_OcclusionMap", occlusion);
         material.SetFloat("_OcclusionStrength", .75f);
         material.EnableKeyword("_OCCLUSIONMAP");
     }
     return material;
 }

 internal static void AddBoardwalkTop(Transform deck, Material material, List<Object> owned, bool runsAlongX,
     float trimMinX = 0f, float trimMaxZ = 0f)
 {
     if (!deck || !material || !deck.TryGetComponent<BoxCollider>(out var box)) return;
     Vector3 dimensions = Vector3.Scale(box.size, deck.lossyScale);
     Vector3 min = box.center - box.size * .5f;
     Vector3 max = box.center + box.size * .5f;
     var filter = deck.GetComponent<MeshFilter>();
     if (!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable) return;

     // Replace the original top face while preserving the deck sides and BoxCollider.
     var shell = Instantiate(filter.sharedMesh);
     var shellVertices = shell.vertices;
     var originalTriangles = shell.triangles;
     var sides = new List<int>(originalTriangles.Length);
     for (int i = 0; i < originalTriangles.Length; i += 3)
     {
         int a = originalTriangles[i], b = originalTriangles[i + 1], c = originalTriangles[i + 2];
         if (Mathf.Approximately(shellVertices[a].y, max.y) &&
             Mathf.Approximately(shellVertices[b].y, max.y) &&
             Mathf.Approximately(shellVertices[c].y, max.y)) continue;
         sides.Add(a); sides.Add(b); sides.Add(c);
     }
     shell.SetTriangles(sides, 0);
     filter.sharedMesh = shell;
     owned.Add(shell);

     min.x += trimMinX / deck.lossyScale.x;
     max.z -= trimMaxZ / deck.lossyScale.z;
     float y = max.y;
     var mesh = new Mesh { name = "Weathered boards" };
     mesh.vertices = new Vector3[]
     {
         new(min.x, y, min.z), new(min.x, y, max.z), new(max.x, y, min.z), new(max.x, y, max.z)
     };
     if (runsAlongX)
     {
         float across = dimensions.z / 1.8f;
         float along = (dimensions.x - trimMinX) / 1.65f;
         // Align boards across adjoining steps and the pier using the same parent-space origin.
         float start = (deck.localPosition.x - dimensions.x * .5f + trimMinX) / 1.65f;
         mesh.uv = new Vector2[] { new(across, start), new(0, start), new(across, start + along), new(0, start + along) };
     }
     else
     {
         float across = dimensions.x / 1.8f;
         float along = (dimensions.z - trimMaxZ) / 1.65f;
         mesh.uv = new Vector2[] { Vector2.zero, new(0, along), new(across, 0), new(across, along) };
     }
     mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
     mesh.RecalculateNormals();
     mesh.RecalculateTangents();
     owned.Add(mesh);
     var top = new GameObject("Weathered boards") { layer = deck.gameObject.layer };
     top.transform.SetParent(deck, false);
     top.AddComponent<MeshFilter>().sharedMesh = mesh;
     top.AddComponent<MeshRenderer>().sharedMaterial = material;
 }

 void AddIvyVerge(MeshCollider beach, Material ivy, float inner, float outer, float start, float end)
 {
     const int across = 4;
     int rows = Mathf.CeilToInt(end - start);
     var vertices = new List<Vector3>();
     var uv = new List<Vector2>();
     var triangles = new List<int>();
     for (int row = 0; row <= rows; row++)
     {
         float z = Mathf.Lerp(start, end, (float)row / rows);
         float edge = Mathf.Sin(z * .91f) * .32f;
         float taper = Mathf.SmoothStep(.35f, 1f, Mathf.Min(row, rows - row) / 3f);
         for (int column = 0; column <= across; column++)
         {
             float x = Mathf.Lerp(Mathf.Min(inner, outer), Mathf.Max(inner, outer), (float)column / across);
             x = inner + (x - inner) * taper + edge * .55f;
             var ray = new Ray(transform.TransformPoint(new Vector3(x, 6f, z)), -transform.up);
             if (!beach.Raycast(ray, out var hit, 12f)) return;
             var point = transform.InverseTransformPoint(hit.point) + Vector3.up * .016f;
             vertices.Add(point);
             uv.Add(new Vector2(x, z) / 1.15f);
             if (row == rows || column == across) continue;
             int a = row * (across + 1) + column;
             int b = a + across + 1;
             triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
             triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
         }
     }
     AddLakeSurface("Ivy ground cover", ivy, vertices, uv, triangles);
 }

 void AddLakeSurface(string name, Material material, List<Vector3> vertices, List<Vector2> uv, List<int> triangles)
 {
     var mesh = new Mesh { name = name };
     mesh.SetVertices(vertices);
     mesh.SetUVs(0, uv);
     mesh.SetTriangles(triangles, 0);
     mesh.RecalculateNormals();
     mesh.RecalculateTangents();
     mesh.RecalculateBounds();
     owned.Add(mesh);
     var surface = Point(name, Vector3.zero).gameObject;
     surface.AddComponent<MeshFilter>().sharedMesh = mesh;
     surface.AddComponent<MeshRenderer>().sharedMaterial = material;
 }
 void Station(string n,Vector3 p,LakeResortExercise.Use kind,Vector3 partner,Transform parent=null){var t=Point(n,p,parent);var a=t.gameObject.AddComponent<LakeResortExercise>();a.Activity=kind;a.Label=n;a.Avatar=PlayerAvatar;if(partner.sqrMagnitude>.1f)a.Partner=Point("Ally activity position",partner,t);a.ViewPoint=Point("Activity camera",new Vector3(2,2.3f,4),t);}
 void Gym(){building=Point("HELIX SPORTS · open-air fitness pavilion",new Vector3(-114,.63f,-61));Box("Sports foundation",new Vector3(0,-.25f,0),new Vector3(29,.5f,23),stone,building);Box("Rubber training floor",new Vector3(0,.015f,0),new Vector3(27,.03f,21),metal,building);Box("Roof",new Vector3(0,4.7f,0),new Vector3(29,.3f,23),stone,building);Box("Back wall",new Vector3(0,2.3f,-11),new Vector3(29,4.6f,.3f),stone,building);Box("West wall",new Vector3(-14.3f,2.3f,0),new Vector3(.3f,4.6f,23),stone,building);Box("East wall",new Vector3(14.3f,2.3f,0),new Vector3(.3f,4.6f,23),stone,building);
 // Front remains open: no invisible door or raised threshold to trap followers.
 Label("HELIX SPORTS / WELLNESS",new Vector3(0,4,11.2f),1.2f,building);Label("TRAIN · RECOVER · REPEAT",new Vector3(0,3.3f,11.2f),.6f,building);
 for(int i=0;i<3;i++){float x=-9+i*5;HelixFitnessEquipment.Strength(new Vector3(x,0,3),fabric,metal,stone,(label,pos,size,mat)=>Box(label,pos,size,mat,building));Station("Strength circuit",new Vector3(x,.1f,3),LakeResortExercise.Use.Workout,new Vector3(2.2f,0,0),building);}
 for(int i=0;i<2;i++){float x=-9+i*6;HelixFitnessEquipment.Cardio(new Vector3(x,0,-3),metal,fabric,(label,pos,size,mat)=>Box(label,pos,size,mat,building));Box("Bench seat",new Vector3(x,.5f,-7),new Vector3(3,.2f,.9f),fabric,building);Station("Recovery bench",new Vector3(x,.98f,-7),LakeResortExercise.Use.Relax,new Vector3(1.4f,0,0),building);}
 // Rear washrooms have a 1.2m corridor and individual 1.1m door openings.
 Box("Washroom partition",new Vector3(6,1.6f,-4),new Vector3(.2f,3.2f,14),stone,building);Label("BATHROOMS / SHOWERS",new Vector3(10,3,1),.65f,building);
 for(int i=0;i<2;i++){float z=-3-i*4;Box("Privacy partition",new Vector3(10,1.5f,z-1.5f),new Vector3(8,3,.15f),stone,building);Box("Toilet base",new Vector3(12,.35f,z),new Vector3(.65f,.7f,.8f),stone,building);Box("Toilet seat",new Vector3(12,.72f,z+.12f),new Vector3(.7f,.1f,.8f),fabric,building);Box("Wash basin",new Vector3(8,1,z),new Vector3(.9f,.2f,.6f),stone,building);Station("Wash and refresh",new Vector3(8,.08f,z+.9f),LakeResortExercise.Use.Wash,Vector3.zero,building);Box("Shower head",new Vector3(13,2.5f,z-1),new Vector3(.4f,.1f,.4f),metal,building);}
 var mirror=Box("Fitness reflection mirror",new Vector3(-5,2,-10.78f),new Vector3(14,2.8f,.04f),metal,building);mirror.AddComponent<ResortMirror>();
 for(int i=0;i<2;i++){var light=Point("Fitness ceiling light",new Vector3(-8+i*11,3.8f,0),building).gameObject.AddComponent<Light>();light.type=LightType.Point;light.range=12;light.intensity=2.5f;light.color=new Color(.7f,.88f,1);light.shadows=LightShadows.None;Box("Ceiling light diffuser",new Vector3(-8+i*11,4.4f,0),new Vector3(4,.08f,.4f),cyan,building,false);}
 var population = FindAnyObjectByType<MarsUmaPopulation>();
 AddGymPatron(ResortHumanMotion.PopulationModel(population, false, 0) ?? PlayerAvatar,
     new Vector3(-9,.36f,-2.8f), 1, false, true);
 AddGymPatron(ResortHumanMotion.PopulationModel(population, true, 1) ?? ResortHumanMotion.ClothedModel("Adventurer 1"),
     new Vector3(-3,.36f,-2.8f), 2, true, true);

 AddStrengthPatron("Situps", -8f, 3, false, floorExercise: true);
 AddStrengthPatron("Clean And Jerk", -2f, 4, true, floorExercise: false);
 AddStrengthPatron("Snatch", 4f, 5, false, floorExercise: false);

 void AddStrengthPatron(string activity, float x, int index, bool female, bool floorExercise)
 {
     var clip = ActivityClipPlayback.Load("NpcSports/" + activity);
     if (!clip) return;
     var model = ResortHumanMotion.PopulationModel(population, female, index) ??
         (female ? ResortHumanMotion.ClothedModel("Adventurer 1") : PlayerAvatar);
     Vector3 position = new Vector3(x, .12f, 7.6f);
     Box("Training mat", position - Vector3.up * .06f, new Vector3(2f, .08f, 2.8f), fabric, building);
     AddGymPatron(model, position, index, female, false, clip, floorExercise);
 }
 }
 void AddGymPatron(GameObject prefab, Vector3 at, int index, bool female, bool cardio,
     AnimationClip clip = null, bool floorExercise = false)
 {
     if (!prefab) return;
     var npc = Point("Fitness patron " + (index + 1), at, building);
     if (cardio) npc.localRotation = Quaternion.Euler(0f, 180f, 0f);
     npc.gameObject.SetActive(false);
     var visual = Instantiate(prefab, npc, false);
     ResortHumanMotion.PrepareVisual(visual);
     var motion = npc.gameObject.AddComponent<ResortHumanMotion>();
     motion.Phase = index * 1.7f;
     motion.Cardio = cardio;
     motion.HandWeights = !cardio && !floorExercise;
     motion.ActivityClip = clip;
     motion.FloorExercise = floorExercise;
     motion.NormalizeHeight = true;
     motion.EquipmentMaterial = stone;
     ResortHumanMotion.EnablePatronDialogue(npc.gameObject, index, female);
     var hours = npc.gameObject.AddComponent<ResortPatronHours>();
     hours.SetHours(7f + index, 20f + index, npc.position);
     npc.gameObject.SetActive(true);
 }
 void AddBeachCampfire(MeshCollider beach)
 {
     if(!beach)return;
     // Choose dry sand away from the boardwalk, loungers and sports entrance.
     Vector3 center=Vector3.zero;bool found=false;
     foreach(var candidate in new[]{new Vector3(-138,0,-25),new Vector3(-138,0,-39),new Vector3(-138,0,-15)}){
         Vector3 world=transform.TransformPoint(candidate);
         if(!beach.Raycast(new Ray(world+Vector3.up*6f,Vector3.down),out var hit,12f)||hit.point.y<lake.HeightAt(hit.point)+.15f)continue;
         center=transform.InverseTransformPoint(hit.point);found=true;break;
     }
     if(!found)return;
     var root=Point("Helix beach campfire gathering",center);
     var rock=Mat("Campfire basalt stones",new Color(.23f,.18f,.15f),.15f);
     var charred=Mat("Charred firewood",new Color(.12f,.065f,.035f),.12f);
     var ember=Mat("Glowing coal bed",new Color(.45f,.12f,.025f));ember.EnableKeyword("_EMISSION");ember.SetColor("_EmissionColor",new Color(2.5f,.35f,.025f));
     for(int i=0;i<14;i++){
         float a=i*Mathf.PI*2f/14f;
         var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);g.name="Basalt fire ring";g.transform.SetParent(root,false);
         g.transform.localPosition=new Vector3(Mathf.Cos(a)*.82f,.12f,Mathf.Sin(a)*.82f);
         g.transform.localScale=new Vector3(.43f,.27f,.38f);g.GetComponent<Renderer>().sharedMaterial=rock;Destroy(g.GetComponent<Collider>());
     }
     for(int i=0;i<5;i++){
         float a=i*1.2566f;Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
         TowerPipe(root,-d*.55f+Vector3.up*.13f,d*.55f+Vector3.up*.27f,.095f,charred);
     }
     Box("Glowing coals",new Vector3(0,.08f,0),new Vector3(.85f,.12f,.85f),ember,root,false);
     if (!FAHFluidFire.TryAttach(root, root.position + Vector3.up * .15f, 2.8f, 3.5f, .8f))
     {
         TowerSteam(root,new Vector3(0,.4f,0));
         var smoke=root.GetComponentInChildren<ParticleSystem>();
         if(smoke){var main=smoke.main;main.startColor=new Color(.32f,.28f,.25f,.28f);main.startSize=new ParticleSystem.MinMaxCurve(.25f,.5f);var emission=smoke.emission;emission.rateOverTime=4f;}
         CampfireParticles(root,false);
     }
     CampfireParticles(root,true);
     AddCampfireAudio(root);
     var light=Point("Warm campfire light",new Vector3(0,.85f,0),root).gameObject.AddComponent<Light>();
     light.type=LightType.Point;light.color=new Color(1f,.39f,.12f);light.range=8f;light.intensity=3f;light.shadows=LightShadows.None;
     StartCoroutine(FlickerCampfire(light));
     var seats=new List<Transform>();var avatars=new List<GameObject>();
     var population=FindAnyObjectByType<MarsUmaPopulation>();
     for(int i=0;i<5;i++){
         float a=(i+.5f)*Mathf.PI*2f/5f;Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
         Vector3 p=d*2.15f;Vector3 world=root.TransformPoint(p);
         if(!beach.Raycast(new Ray(world+Vector3.up*4f,Vector3.down),out var hit,8f)||hit.point.y<lake.HeightAt(hit.point)+.12f)continue;
         p=root.InverseTransformPoint(hit.point);
         Vector3 tangent=new Vector3(-d.z,0,d.x);
         TowerPipe(root,p+Vector3.up*.24f-tangent*.58f,p+Vector3.up*.24f+tangent*.58f,.24f,wood);
         for(int end=-1;end<=1;end+=2)
             TowerPipe(root,p+Vector3.up*.24f+tangent*end*.58f,p+Vector3.up*.24f+tangent*end*.59f,.19f,charred);
         if(i==4){
             var spot=Point("Relax at the campfire",center+ p+Vector3.up*.55f);
             spot.localRotation=Quaternion.LookRotation(-d);
             var activity=spot.gameObject.AddComponent<LakeResortExercise>();
             activity.Activity=LakeResortExercise.Use.Relax;activity.Label="Relax at the campfire";activity.Avatar=PlayerAvatar;activity.UsePatronSeat=true;
             activity.ViewPoint=Point("Campfire relaxation camera",new Vector3(2.8f,1.65f,3.8f),spot);
             continue;
         }
         var model=ResortHumanMotion.PopulationModel(population,i%2==1,i+5);
         if(!model)continue;
         var seat=Point("Campfire guest seat",p+Vector3.up*.55f,root);seat.localRotation=Quaternion.LookRotation(-d);
         seats.Add(seat);avatars.Add(model);
     }
     if(avatars.Count>0){var patrons=root.gameObject.AddComponent<VenuePatrons>();patrons.Avatars=avatars.ToArray();patrons.Seats=seats.ToArray();patrons.CampfireConversation=true;}
 }
 void CampfireParticles(Transform root,bool sparks)
 {
     var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");if(!shader)return;
     var tex=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};owned.Add(tex);
     for(int y=0;y<64;y++)for(int x=0;x<64;x++){
         float v=y/63f,u=(x-31.5f)/31.5f;
         float width=Mathf.Lerp(.88f,.08f,v);
         float alpha=Mathf.Clamp01(1f-Mathf.Abs(u+.12f*Mathf.Sin(v*9f))/width)*Mathf.Sin(v*Mathf.PI);
         tex.SetPixel(x,y,new Color(1f,1f,1f,alpha));
     }
     tex.Apply();var mat=new Material(shader){name="Campfire additive flame",renderQueue=3000};owned.Add(mat);
     mat.SetTexture("_BaseMap",tex);mat.SetFloat("_Surface",1);mat.SetFloat("_ZWrite",0);
     mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.One);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
     var ps=Point(sparks?"Flying embers":"Tall animated flames",Vector3.up*.24f,root).gameObject.AddComponent<ParticleSystem>();
     ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
     var main=ps.main;main.loop=true;main.prewarm=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
     main.maxParticles=96;main.startLifetime=sparks?new ParticleSystem.MinMaxCurve(1f,2f):new ParticleSystem.MinMaxCurve(.65f,1.2f);
     main.startSpeed=sparks?new ParticleSystem.MinMaxCurve(1f,2.4f):new ParticleSystem.MinMaxCurve(.65f,1.3f);
     main.startSize=sparks?new ParticleSystem.MinMaxCurve(.035f,.07f):new ParticleSystem.MinMaxCurve(.65f,1.15f);
     main.startColor=new Color(1f,.8f,.3f,1f);main.gravityModifier=sparks?-.04f:0f;
     var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.32f;shape.angle=12f;shape.rotation=new Vector3(-90,0,0);
     var emission=ps.emission;emission.rateOverTime=sparks?12f:65f;
     var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
     gradient.SetKeys(new[]{new GradientColorKey(new Color(1f,1f,.6f),0),new GradientColorKey(new Color(1f,.32f,.04f),.55f),new GradientColorKey(new Color(.65f,.06f,.01f),1)},new[]{new GradientAlphaKey(.8f,0),new GradientAlphaKey(1f,.2f),new GradientAlphaKey(0,1)});fade.color=gradient;
     var noise=ps.noise;noise.enabled=true;noise.strength=.18f;noise.frequency=1.3f;
     var pr=ps.GetComponent<ParticleSystemRenderer>();pr.sharedMaterial=mat;pr.renderMode=ParticleSystemRenderMode.Billboard;pr.shadowCastingMode=ShadowCastingMode.Off;ps.Play(true);
 }
 void AddCampfireAudio(Transform root)
 {
     const int rate=22050;var samples=new float[rate*8];var rng=new System.Random(812);
     float low=0,pop=0;
     for(int i=0;i<samples.Length;i++){
         float white=(float)(rng.NextDouble()*2-1);low=low*.96f+white*.04f;
         if(rng.NextDouble()<.0018)pop=.2f+(float)rng.NextDouble()*.65f;
         samples[i]=(low*.28f+white*pop*.32f)*Mathf.Clamp01(Mathf.Min(i,samples.Length-1-i)/220f);
         pop*=.975f;
     }
     var clip=AudioClip.Create("Procedural fire crackle",samples.Length,1,rate,false);clip.SetData(samples,0);owned.Add(clip);
     var audio=root.gameObject.AddComponent<AudioSource>();audio.clip=clip;audio.loop=true;audio.spatialBlend=1;audio.minDistance=2;audio.maxDistance=16;audio.volume=.45f;audio.Play();
 }
 System.Collections.IEnumerator FlickerCampfire(Light light)
 {
     while(light){light.intensity=2.1f+Mathf.PerlinNoise(Time.time*5f,17f)*2.3f;yield return new WaitForSeconds(.08f);}
 }
 void AddBeachVisitors(MeshCollider beach)
 {
     var pool = lake.GetComponent<CommunalPool>();
     if (!beach || !pool) return;
     string[] labels = { "Chica", "Lili" };
     for (int i = 0; i < labels.Length; i++)
     {
         var prefab = ResortHumanMotion.ClothedModel(labels[i]);
         if (!prefab && labels[i] == "Lili") prefab = ResortHumanMotion.ClothedModel("Bikini visitor · animated");
         if (!prefab) continue;
         var host = Point(prefab.name == "Lili" ? "Lili" : "Beach visitor " + (i + 1), new Vector3(-126f, .45f, -13f - i * 25f));
         var visitor = host.gameObject.AddComponent<ResortBeachVisitor>();
         visitor.Setup(prefab, pool, beach, i);
     }
     // Adopt authored scene instances independently, without duplicating models.
     AdoptBeachVisitor("Diana", pool, beach, 2);
     AdoptBeachVisitor("Lolian", pool, beach, 3);
     AdoptBeachVisitor("Frank", pool, beach, 4, female: false);
     var swimwear = Resources.Load<BeachSwimwear>("Beach Swimwear");
     if (swimwear && swimwear.Visitor)
     {
         var guest = Point("Serah beach NPC", new Vector3(-126f, .45f, -72f));
         guest.gameObject.AddComponent<ResortBeachVisitor>().Setup(swimwear.Visitor, pool, beach, 5, swimwear: swimwear);
     }
 }
 void AdoptBeachVisitor(string characterName, CommunalPool pool, MeshCollider beach, int slot, bool female = true)
 {
     var character = GameObject.Find(characterName);
     if (!character || character.GetComponentInParent<ResortBeachVisitor>()) return;
     var animator = character.GetComponentInChildren<Animator>(true);
     var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
     if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman ||
         !locomotion || !locomotion.Idle || !locomotion.Walk)
     {
         Debug.LogWarning(characterName + ": a valid Humanoid Animator and CityLocomotion clips are required.");
         return;
     }
     var position = character.transform.position;
     // Keep the authored shore position when dry; otherwise use the resort's dry promenade.
     var ray = new Ray(new Vector3(position.x, pool.transform.position.y + 4f, position.z), Vector3.down);
     if (!beach.Raycast(ray, out var sandHit, 9f) || !pool.Waves ||
         sandHit.point.y < pool.Waves.HeightAt(position) + .08f)
         position = transform.TransformPoint(new Vector3(-126f, .45f, -48f + (slot - 2) * 4f));
     var anchor = Point(characterName + " beach NPC", transform.InverseTransformPoint(position));
     anchor.rotation = character.transform.rotation;
     var controller = anchor.gameObject.AddComponent<ResortBeachVisitor>();
     controller.Setup(character, pool, beach, slot, adopt: true, female: female);
 }
 void Wildlife(){for(int i=0;i<18;i++){bool dolphin=i>=16;var prefab=dolphin?Dolphin:Fish!=null&&Fish.Length>0?Fish[i%Fish.Length]:null;if(!prefab)continue;var root=Point(dolphin?"Lake dolphin":"Lake schooling fish",Vector3.zero);var model=Instantiate(prefab,root);var bounds=new Bounds();bool first=true;foreach(var r in model.GetComponentsInChildren<Renderer>()){if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);r.shadowCastingMode=ShadowCastingMode.Off;}float length=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);float scale=(dolphin?2.5f:.38f)/Mathf.Max(.01f,length);model.transform.localScale=Vector3.one*scale;model.transform.localPosition=-root.InverseTransformPoint(bounds.center)*scale;foreach(var c in model.GetComponentsInChildren<Collider>())c.enabled=false;var w=root.gameObject.AddComponent<LakeResortWildlife>();w.Lake=lake;w.Dolphin=dolphin;w.Phase=i*2.399f;w.SwimClip=dolphin?DolphinSwim:FishSwim!=null&&FishSwim.Length>0?FishSwim[i%FishSwim.Length]:null;}}
 void BakeNavigation(){var sources=new List<NavMeshBuildSource>();foreach(var c in GetComponentsInChildren<BoxCollider>())if(c.enabled)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=c.transform.localToWorldMatrix*Matrix4x4.Translate(c.center),size=c.size});foreach(var c in GetComponentsInChildren<MeshCollider>())sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,transform=c.transform.localToWorldMatrix,sourceObject=c.sharedMesh});var settings=NavMesh.GetSettingsByIndex(0);settings.overrideVoxelSize=true;settings.voxelSize=.15f;var data=NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(transform.TransformPoint(new Vector3(-116,2,-62)),new Vector3(70,15,146)),Vector3.zero,Quaternion.identity);if(data){owned.Add(data);navigation.Add(NavMesh.AddNavMeshData(data));links.Add(NavMesh.AddLink(new NavMeshLinkData{startPosition=transform.TransformPoint(new Vector3(-123,.72f,-4)),endPosition=transform.TransformPoint(new Vector3(-123,.54f,-10)),width=2,bidirectional=true,agentTypeID=settings.agentTypeID,costModifier=-1,area=0}));}}
 void OnDestroy(){foreach(var renderer in hiddenFacades)if(renderer)renderer.enabled=true;foreach(var link in links)NavMesh.RemoveLink(link);foreach(var n in navigation)if(n.valid)n.Remove();foreach(var o in owned)if(o)Destroy(o);}
}
public sealed class ResortSwimPanel:MonoBehaviour {
 public CommunalPool Pool;float next;Unity.FPS.Gameplay.PlayerCharacterController player;bool near,invited;
 void Update(){if(Time.time>=next){next=Time.time+.5f;player=FindAnyObjectByType<Unity.FPS.Gameplay.PlayerCharacterController>();}if(!player||!Pool)return;near=player.enabled&&(player.transform.position-transform.position).sqrMagnitude<8;if(near&&!PhotoMode.CapturesInput&&player.GetComponent<Unity.FPS.Gameplay.PlayerInputHandler>().CanProcessInput()&&(UnityEngine.InputSystem.Keyboard.current?.eKey.wasPressedThisFrame==true||UnityEngine.InputSystem.Gamepad.current?.buttonWest.wasPressedThisFrame==true)){if(invited){Pool.ReturnCompanions();invited=false;}else invited=Pool.InviteCompanions()>0;}}
 void OnGUI(){if(near&&!PhotoMode.CapturesInput)GUI.Box(new Rect((Screen.width-440)*.5f,Screen.height*.74f,440,36),"E / X · Invite nearby allies to swim (dock panel returns them)");}
}

internal sealed class ResortPatronHours : MonoBehaviour
{
    MarsDayNightWeather clock;
    Vector3 anchor;
    float open, close, next;
    bool? visible;
    Transform visual;
    internal void SetHours(float from, float to, Vector3 at)
    {
        open = from;
        close = to;
        anchor = at;
        visual = transform.GetChild(0);
        clock = FindAnyObjectByType<MarsDayNightWeather>();
    }
    void Update()
    {
        if (Time.unscaledTime < next || !visual) return;
        next = Time.unscaledTime + .6f;
        float hour = clock ? clock.TimeOfDay : 12f;
        var camera = Camera.main;
        bool show = hour >= open && hour < close && camera &&
            (camera.transform.position - anchor).sqrMagnitude < 90f * 90f;
        if (visible == show) return;
        visible = show;
        visual.gameObject.SetActive(show);
        if (TryGetComponent<ResortHumanMotion>(out var motion)) motion.enabled = show;
        if (TryGetComponent<MarsUmaCivilian>(out var dialogue)) dialogue.enabled = show;
    }
}

internal sealed class ResortBeachVisitor : MonoBehaviour
{
    GameObject model, visual;
    BeachSwimwear beachWardrobe;
    CommunalPool pool;
    MeshCollider beach;
    MarsDayNightWeather clock;
    PoolActorSwimmer swimmer;
    PenalColonyActor stride;
    MarsUmaCivilian speech;
    Animator body;
    Vector3 land, promenade, entry;
    float next, until;
    int phase, index;
    bool visible, adoptSceneModel, evacuating, dialogueFemale;

    internal void Setup(GameObject prefab, CommunalPool venue, MeshCollider sand, int slot, bool adopt = false, bool female = true, BeachSwimwear swimwear = null)
    {
        model = prefab;
        adoptSceneModel = adopt;
        dialogueFemale = female;
        beachWardrobe = swimwear;
        pool = venue;
        beach = sand;
        index = slot;
        clock = FindAnyObjectByType<MarsDayNightWeather>();
        if (adoptSceneModel)
        {
            if (!SandAt(transform.position, out promenade)) promenade = transform.position;
            CreateVisual();
            Spawn();
            Debug.Log(model.name + ": beach NPC initialized; swimming route " + (swimmer ? "ready" : "unavailable"));
        }
    }

    void Update()
    {
        if (Time.unscaledTime >= next)
        {
            next = Time.unscaledTime + .6f;
            var camera = Camera.main;
            float hour = clock ? clock.TimeOfDay : 12f;
            visible = adoptSceneModel || (camera && pool && hour >= 9f + index && hour < 18.5f &&
                (camera.transform.position - transform.position).sqrMagnitude < 85f * 85f);
            if (visible && !visual) Spawn();
            if (visual && visual.activeSelf != visible) visual.SetActive(visible);
            if (swimmer && !visible && phase == 2)
            {
                swimmer.FinishAmbientSwim();
                if (stride) stride.enabled = true;
                transform.SetPositionAndRotation(promenade, Quaternion.identity);
                phase = 0;
            }
            if (speech) speech.enabled = visible && phase != 2;
        }

        if (!visible || !visual) return;
        if (!body || !stride)
        {
            body = visual.GetComponentInChildren<Animator>();
            var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            if (!body || !body.isHuman || !body.avatar || !body.avatar.isValid || !locomotion || !locomotion.Idle || !locomotion.Walk) return;
            body.applyRootMotion = false;
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            ResortHumanMotion.FitStandingRig(body, visual.transform);
            stride = gameObject.AddComponent<PenalColonyActor>();
            stride.Bind(body, locomotion.Idle, locomotion.Walk, null, groundFeet: true);
        }

        if (adoptSceneModel && phase != 2)
        {
            if (CivilianEvacuation.Tick(transform, null, out var escapeSpeed))
            {
                evacuating = true;
                stride.SetLocomotion(escapeSpeed);
                return;
            }
            if (evacuating)
            {
                evacuating = false;
                phase = 3;
                // Evacuation may leave the beach mesh; return to a known safe anchor.
                if (!SandAt(transform.position, out _)) transform.position = promenade;
            }
        }

        if (adoptSceneModel && !swimmer)
        {
            // Dry-land patrol if no safe swimming route exists.
            if (Time.time >= until)
            {
                until = Time.time + 8f;
                land = promenade;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var offset = Random.insideUnitCircle * 5f;
                    if (SandAt(promenade + new Vector3(offset.x, 0, offset.y), out var foot) &&
                        pool.Waves && foot.y > pool.Waves.HeightAt(foot) + .08f)
                    { land = foot; break; }
                }
            }
            var delta = Vector3.ProjectOnPlane(land - transform.position, Vector3.up);
            if (delta.sqrMagnitude > .05f && SandAt(transform.position + Vector3.ClampMagnitude(delta, 1.15f * Time.deltaTime), out var step))
            {
                transform.SetPositionAndRotation(step, Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(delta), 240f * Time.deltaTime));
                stride.SetLocomotion(1.15f);
            }
            else stride.Hold();
            return;
        }

        if (phase == 2)
        {
            if (Time.time < until)
            {
                if (until - Time.time <= 2.2f) swimmer.ApproachEdge(entry, until - Time.time);
                return;
            }
            swimmer.FinishAmbientSwim();
            stride.enabled = true;
            transform.SetPositionAndRotation(entry, Quaternion.identity);
            phase = 3;
        }
        if (phase == 0)
        {
            if (Time.time < until) return;
            phase = 1;
        }
        Vector3 target = phase == 1 ? land : promenade;
        Vector3 heading = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        if (heading.sqrMagnitude > .05f)
        {
            Vector3 step = transform.position + Vector3.ClampMagnitude(heading, 1.15f * Time.deltaTime);
            if (SandAt(step, out var ground))
            {
                transform.SetPositionAndRotation(ground, Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(heading), 240f * Time.deltaTime));
                stride.SetLocomotion(1.15f);
            }
            else
            {
                stride.Hold();
                phase = 0;
                until = Time.time + 5f;
            }
            return;
        }
        stride.Hold();
        if (phase == 1)
        {
            stride.enabled = false;
            speech.enabled = false;
            swimmer.enabled = true;
            phase = 2;
            until = Time.time + 42f;
        }
        else
        {
            phase = 0;
            until = Time.time + 12f + index * 6f;
        }
    }

    void Spawn()
    {
        if (!beach || !pool || !pool.Waves || !SandAt(transform.position, out promenade)) return;
        land = pool.Waves.ClampToWater(promenade, .974f);
        if (!SandAt(land, out land)) return;
        entry = land;
        // The outer lake ellipse includes the shallow sand ramp. Find a route
        // whose entire swimming footprint has clearance above the beach.
        Vector3 swimCenter = default;
        bool foundWater = false;
        for (float limit = .86f; limit >= .55f; limit -= .04f)
        {
            var candidate = pool.Waves.ClampToWater(land, limit);
            bool clear = true;
            for (int sample = 0; sample < 16; sample++)
            {
                float angle = sample * Mathf.PI * 2f / 16f;
                var point = candidate + pool.transform.TransformDirection(
                    new Vector3(Mathf.Cos(angle) * 2.8f, 0f, Mathf.Sin(angle) * 2.1f));
                if ((pool.Waves.ClampToWater(point, .90f) - point).sqrMagnitude > .001f ||
                    (SandAt(point, out var bottom) && pool.Waves.HeightAt(point) - bottom.y < 1.4f))
                {
                    clear = false;
                    break;
                }
            }
            if (!clear) continue;
            swimCenter = candidate;
            foundWater = true;
            break;
        }
        if (!foundWater) return;
        var center = pool.transform.InverseTransformPoint(swimCenter);
        if (!visual) CreateVisual();
        swimmer = gameObject.AddComponent<PoolActorSwimmer>();
        swimmer.enabled = false;
        swimmer.Pool = pool;
        swimmer.ShorelineRoute = true;
        swimmer.ShoreCenter = new Vector2(center.x, center.z);
        swimmer.Phase = Mathf.PI;
        until = Time.time + 3f + index * 5f;
    }

    void CreateVisual()
    {
        if (adoptSceneModel)
        {
            visual = model;
            CaptureImportedHands(visual.GetComponentInChildren<Animator>(true));
            visual.transform.SetParent(transform, true);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
        }
        else visual = Instantiate(model, transform, false);
        ResortHumanMotion.PrepareVisual(visual);
        if (beachWardrobe) beachWardrobe.Apply(visual);
        var capsule = gameObject.AddComponent<CapsuleCollider>();
        capsule.isTrigger = true;
        capsule.height = 1.75f;
        capsule.radius = .26f;
        capsule.center = Vector3.up * .88f;
        transform.position = promenade;
        ResortHumanMotion.EnablePatronDialogue(gameObject, index, dialogueFemale, adoptSceneModel ? model.name : model.name == "Lili" ? "Lili" : null, voiceFemaleOverride: dialogueFemale ? (bool?)null : false);
        speech = GetComponent<MarsUmaCivilian>();
    }

    // Preserve the imported neutral finger rotations after humanoid retargeting.
    readonly List<Transform> relaxedFingers = new();
    readonly List<Quaternion> relaxedFingerRotations = new();

    void CaptureImportedHands(Animator animator)
    {
        if (!adoptSceneModel || !animator || !animator.isHuman) return;
        for (int i = (int)HumanBodyBones.LeftThumbProximal; i <= (int)HumanBodyBones.RightLittleDistal; i++)
        {
            var finger = animator.GetBoneTransform((HumanBodyBones)i);
            if (!finger) continue;
            relaxedFingers.Add(finger);
            relaxedFingerRotations.Add(finger.localRotation);
        }
    }

    void LateUpdate()
    {
        if (!adoptSceneModel) return;
        for (int i = 0; i < relaxedFingers.Count; i++)
            if (relaxedFingers[i]) relaxedFingers[i].localRotation = relaxedFingerRotations[i];
    }

    bool SandAt(Vector3 point, out Vector3 foot)
    {
        var ray = new Ray(new Vector3(point.x, pool.transform.position.y + 4f, point.z), Vector3.down);
        if (beach.Raycast(ray, out var hit, 9f))
        {
            foot = hit.point + Vector3.up * .022f;
            return true;
        }
        foot = default;
        return false;
    }
}

public sealed class ResortMirror:MonoBehaviour {
 public float ViewDistance = 25f;
 Camera reflection;RenderTexture target;Material material;Renderer surface;float next;
 void Start(){surface=GetComponent<Renderer>();material=new Material(Shader.Find("Far Away Home/Planar Mirror") ??
     Shader.Find("Universal Render Pipeline/Unlit"));target=new RenderTexture(512,256,16){name="Shared fitness mirror"};target.Create();var old=RenderTexture.active;RenderTexture.active=target;GL.Clear(true,true,new Color(.08f,.11f,.13f));RenderTexture.active=old;material.SetTexture("_BaseMap",target);surface.sharedMaterial=material;reflection=new GameObject("Nearby fitness reflection").AddComponent<Camera>();reflection.enabled=false;reflection.targetTexture=target;reflection.allowHDR=false;reflection.allowMSAA=false;var data=reflection.GetUniversalAdditionalCameraData();data.renderPostProcessing=false;data.renderShadows=false;data.requiresColorTexture=false;data.requiresDepthTexture=false;}
 void LateUpdate(){if(Time.unscaledTime<next||!Camera.main)return;next=Time.unscaledTime+.2f;Refresh(Camera.main);}
 public void Refresh(Camera source){if(!source||!reflection)return;if((source.transform.position-transform.position).sqrMagnitude>ViewDistance*ViewDistance)return;Vector3 normal=transform.forward;Vector3 pos=transform.position;
 if(Vector3.Dot(source.transform.position-pos,normal)<0f)normal=-normal;
 Vector3 Reflect(Vector3 v)=>v-2*Vector3.Dot(v,normal)*normal;reflection.transform.SetPositionAndRotation(pos+Reflect(source.transform.position-pos),Quaternion.LookRotation(Reflect(source.transform.forward),Reflect(source.transform.up)));reflection.fieldOfView=source.fieldOfView;reflection.aspect=source.aspect;reflection.nearClipPlane=.1f;reflection.farClipPlane=70;reflection.cullingMask=source.cullingMask;Vector3 cp=reflection.worldToCameraMatrix.MultiplyPoint(pos+normal*.035f);Vector3 cn=reflection.worldToCameraMatrix.MultiplyVector(normal);reflection.ResetProjectionMatrix();reflection.projectionMatrix=reflection.CalculateObliqueMatrix(new Vector4(cn.x,cn.y,cn.z,-Vector3.Dot(cp,cn)));surface.enabled=false;try{RenderPipeline.SubmitRenderRequest(reflection,new UniversalRenderPipeline.SingleCameraRequest{destination=target});}finally{surface.enabled=true;}}
 void OnDestroy(){if(reflection)Destroy(reflection.gameObject);if(target){target.Release();Destroy(target);}if(material)Destroy(material);}
}
}
