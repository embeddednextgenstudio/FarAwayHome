using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class MeridianSkyPoolGuests : MonoBehaviour
    {
        const string Civilian = "WorldAdditions/invasion-civilian";
        static readonly string[] GuestModels =
        {
            "CommunityCharacters/Joy", "CommunityCharacters/Lili", "CommunityCharacters/Molly", Civilian
        };
        static readonly string[] Conversation =
        {
            "The city looks beautiful from here at night.",
            "Funny how different it feels when you are not rushing to work.",
            "We should make this a regular thing.",
            "Agreed. Same place next week?"
        };

        CommunalPool pool;
        Material cupMaterial;
        MeridianSkyPoolPartyAssets assets;
        Transform crowd;
        AudioSource music;
        AudioClip[] lines;
        readonly List<Guest> dancers = new();
        readonly List<Guest> friends = new();
        int deck, turn;
        float nextCheck, nextLine;
        bool nearby;

        internal void Setup(CommunalPool venue, int index, Material cups)
        {
            pool = venue;
            deck = index;
            cupMaterial = cups;
        }

        void Update()
        {
            float now = Time.time;
            var camera = Camera.main;
            if (now >= nextCheck)
            {
                nextCheck = now + .5f;
                bool inRange = camera && (camera.transform.position - transform.position).sqrMagnitude < 58f * 58f;
                if (inRange != nearby)
                {
                    nearby = inRange;
                    if (nearby && !crowd) Populate();
                    if (crowd) crowd.gameObject.SetActive(nearby);
                    if (nearby && music) music.Play();
                    nextLine = now + 2f + deck;
                }
            }

            if (!nearby || !crowd) return;
            foreach (var guest in dancers)
            {
                if (guest.Dance != null) guest.Dance.Tick(now);
                else guest.Idle?.Sample(0, now);
            }
            foreach (var guest in friends) guest.Pose(now);

            if (friends.Count < 2 || now < nextLine || !camera ||
                (camera.transform.position - friends[0].Root.position).sqrMagnitude > 13f * 13f) return;
            var friend = friends[turn % 2];
            var clip = lines[turn];
            float duration = clip ? clip.length : 3.2f;
            friend.Speak(clip, now + duration);
            if (++turn == Conversation.Length)
            {
                turn = 0;
                nextLine = now + duration + 16f;
            }
            else nextLine = now + duration + .55f;
        }

        void Populate()
        {
            crowd = new GameObject("Rooftop guests").transform;
            crowd.SetParent(transform, false);
            var city = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            var swimwear = Resources.Load<BeachSwimwear>("Beach Swimwear");
            assets = Resources.Load<MeridianSkyPoolPartyAssets>("Meridian Sky Pool Party");
            if (swimwear && swimwear.Visitor)
                for (int i = 0; i < 3; i++)
                {
                    var guest = Spawn(swimwear.Visitor, "Pool swimmer", Vector3.up * pool.Surface, 0);
                    if (guest == null) continue;
                    swimwear.Apply(guest.Root.gameObject);
                    var swimmer = guest.Root.gameObject.AddComponent<PoolActorSwimmer>();
                    swimmer.Pool = pool;
                    swimmer.Phase = deck * .35f + i * (Mathf.PI * 2f / 3f);
                }

            if (!city || !city.Idle) return;
            for (int i = 0; i < 4; i++)
            {
                var dancer = Spawn(PartyModel(i), "Rooftop dancer", new Vector3(-5.4f + i % 2 * 2.8f,
                    .025f, 11.45f + i / 2 * 3.5f), i % 2 == 0 ? 50 : -130);
                if (dancer == null) continue;
                if (assets && FAHClubDancePlayback.CanPlay(assets.Dances))
                {
                    dancer.Animator.applyRootMotion = false;
                    dancer.Dance = new FAHClubDancePlayback(dancer.Animator, assets.Dances, deck * 103 + i * 19, Time.time);
                }
                else dancer.Idle = new ActivityClipPlayback(dancer.Animator, city.Idle);
                dancers.Add(dancer);
            }

            for (int i = 0; i < 3; i++)
            {
                var position = new Vector3(8.7f + Mathf.Cos(i * 2.1f) * 1.15f, .025f,
                    13.9f + Mathf.Sin(i * 2.1f) * 1.15f);
                var model = Resources.Load<GameObject>(i == 0 ? Civilian : GuestModels[(i + deck) % 3]);
                var friend = Spawn(model, "Guest with juice", position, 0);
                if (friend == null) continue;
                friend.Root.localRotation = Quaternion.LookRotation(new Vector3(8.7f,position.y,13.9f)-position);
                friend.InitializeSocial(city.Idle, cupMaterial, i * 3.8f + deck);
                friends.Add(friend);
            }

            lines = new AudioClip[Conversation.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                using var sha = System.Security.Cryptography.SHA256.Create();
                string key = System.BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(Conversation[i])))
                    .Replace("-", "").ToLowerInvariant();
                lines[i] = Resources.Load<AudioClip>($"CampfireVoiceV2/{i + 1}/{key}");
            }
            if (assets && assets.Music)
            {
                var source = new GameObject("Rooftop speakers").transform;
                source.SetParent(crowd, false);
                source.localPosition = new Vector3(-4.3f,1.4f,13.2f);
                music = SpatialAudio(source.gameObject, .22f, 22f);
                music.clip = assets.Music;
                music.loop = true;
                music.time = Mathf.Repeat(deck * 19f, assets.Music.length);
            }
        }

        GameObject PartyModel(int i) => Resources.Load<GameObject>(GuestModels[(i + deck) % GuestModels.Length]);

        Guest Spawn(GameObject prefab, string label, Vector3 position, float facing)
        {
            if (!prefab) return null;
            var root = new GameObject(label).transform;
            root.SetParent(crowd, false);
            root.localPosition = position;
            root.localRotation = Quaternion.Euler(0, facing, 0);
            var visual = Instantiate(prefab, root, false);
            ResortHumanMotion.PrepareVisual(visual);
            var animator = visual.GetComponentInChildren<Animator>(true);
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid)
            {
                Destroy(root.gameObject);
                return null;
            }
            animator.fireEvents = false;
            ResortHumanMotion.FitStandingRig(animator, visual.transform);
            if (label != "Pool swimmer") root.gameObject.AddComponent<ShadowsGroundedVisual>().Bind(visual.transform);
            return new Guest(root, animator);
        }

        static AudioSource SpatialAudio(GameObject owner, float volume, float range)
        {
            var audio = owner.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1;
            audio.dopplerLevel = 0;
            audio.minDistance = 1.8f;
            audio.maxDistance = range;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.volume = volume;
            return audio;
        }

        void OnDestroy()
        {
            foreach (var guest in dancers)
            {
                guest.Dance?.Dispose();
                guest.Idle?.Dispose();
            }
            foreach (var guest in friends) guest.Idle?.Dispose();
        }

        sealed class Guest
        {
            internal readonly Transform Root;
            internal readonly Animator Animator;
            internal FAHClubDancePlayback Dance;
            internal ActivityClipPlayback Idle;
            Transform head, upper, forearm, hand, cup;
            AudioSource voice;
            CompanionAudioLipSync lipSync;
            float offset, speakingUntil;

            internal Guest(Transform root, Animator animator)
            {
                Root = root;
                Animator = animator;
            }

            internal void InitializeSocial(AnimationClip idle, Material material, float phase)
            {
                Idle = new ActivityClipPlayback(Animator, idle);
                offset = phase;
                head = Animator.GetBoneTransform(HumanBodyBones.Head);
                upper = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                forearm = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                hand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
                var prop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(prop.GetComponent<Collider>());
                prop.name = "Juice cup";
                cup = prop.transform;
                cup.SetParent(Root, false);
                cup.localScale = new Vector3(.084f,.067f,.084f);
                prop.GetComponent<Renderer>().sharedMaterial = material;
                var speaker = new GameObject("Conversation voice");
                speaker.transform.SetParent(Root, false);
                speaker.transform.localPosition = Vector3.up * 1.5f;
                voice = SpatialAudio(speaker, .75f, 13);
                lipSync = Root.gameObject.AddComponent<CompanionAudioLipSync>();
            }

            internal void Speak(AudioClip clip, float until)
            {
                speakingUntil = until;
                if (!clip || !voice) return;
                voice.clip = clip;
                voice.Play();
                lipSync.NotifyVoiceStarted(voice, clip);
            }

            internal void Pose(float now)
            {
                Idle?.Sample(0, now + offset);
                if (!head || !upper || !forearm || !hand || !cup) return;
                bool speaking = now < speakingUntil;
                float phase = Mathf.Repeat(now + offset, 15f);
                float sip = speaking ? 0f : Mathf.SmoothStep(0, 1, Mathf.Min(phase, 2.7f - phase) * 1.2f);
                if (speaking) head.rotation = Quaternion.AngleAxis(Mathf.Sin(now*5f)*5f,Root.right) * head.rotation;
                var hold = forearm.position + Root.forward*.21f + Root.right*.06f;
                var mouth = head.position + Root.forward*.14f - Root.up*.11f;
                var target = Vector3.Lerp(hold, mouth, sip);
                // Bend in an outward-facing plane so the cup clears the torso.
                var shoulder = upper.position;
                float a = Vector3.Distance(shoulder, forearm.position), b = Vector3.Distance(forearm.position, hand.position);
                var axis = (target - shoulder).normalized;
                float reach = Mathf.Clamp(Vector3.Distance(shoulder, target), Mathf.Abs(a-b)+.002f, a+b-.002f);
                float along = (a*a - b*b + reach*reach)/(2*reach);
                var bend = Vector3.ProjectOnPlane(Root.right-Root.up,axis).normalized;
                var elbow = shoulder+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                upper.rotation = Quaternion.FromToRotation(forearm.position-shoulder,elbow-shoulder) * upper.rotation;
                forearm.rotation = Quaternion.FromToRotation(hand.position-forearm.position,shoulder+axis*reach-forearm.position) * forearm.rotation;
                cup.position = hand.position + Root.up * .06f;
                cup.rotation = Quaternion.AngleAxis(30f*sip,Root.right);
            }
        }
    }
}
