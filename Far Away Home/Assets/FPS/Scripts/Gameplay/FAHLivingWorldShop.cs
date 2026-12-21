using FarAwayHome.Gameplay;
using System;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.LivingWorld
{
    [DisallowMultipleComponent]
    public sealed class FAHLivingWorldShop : MonoBehaviour
    {
        [Serializable]
        public struct Product
        {
            public WeaponController Weapon;
            [Min(0)] public int Price;
        }

        public string DisplayName = "Equipment shop";
        public FAHLivingWorldClock Clock;
        [Range(0f, 24f)] public float OpensAt = 8f;
        [Range(0f, 24f)] public float ClosesAt = 20f;
        public Product[] Products = Array.Empty<Product>();

        [Header("Wayfinding")]
        public GameObject AttendantPrefab;
        public string AttendantName = "Armory attendant";
        public Color HighlightColor = new Color(.18f, 1f, .72f);
        public Vector3 AttendantOffset = new Vector3(2.1f, -1.3f, -1.1f);

        [Header("Attendant voice")]
        public AudioClip Greeting;
        public AudioClip PurchaseConfirmation;
        public AudioClip Farewell;

        AudioSource voice;
        CompanionAudioLipSync lipSync;
        Transform attendant;
        internal Transform Attendant => attendant;
        Vector3 CounterMarker => transform.position + Vector3.up * 1.55f;
        Vector3 AttendantPoint => attendant.position + Vector3.up * 1.35f;

        static readonly List<FAHLivingWorldShop> shops = new List<FAHLivingWorldShop>();

        public bool IsOpen
        {
            get
            {
                if (!Clock || OpensAt == ClosesAt) return true;
                float hour = Clock.Hour;
                return OpensAt < ClosesAt ? hour >= OpensAt && hour < ClosesAt :
                    hour >= OpensAt || hour < ClosesAt;
            }
        }

        void Start()
        {
            if (!AttendantPrefab) return;
            Vector3 position = transform.position + transform.rotation * AttendantOffset;
            Quaternion facing = transform.rotation * Quaternion.Euler(0f, 180f, 0f);
            var character = Instantiate(AttendantPrefab, position, facing, transform.parent);
            character.name = AttendantName;
            attendant = character.transform;
            lipSync = character.AddComponent<CompanionAudioLipSync>();
            lipSync.JawLocalAxis = Vector3.left;
            lipSync.AudioSensitivity = 12f;
            lipSync.MaxJawDegrees = 16f;

            var lamp = new GameObject("Armory counter accent light");
            lamp.transform.SetParent(transform, false);
            lamp.transform.position = CounterMarker - transform.forward * 1.4f;
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = HighlightColor;
            light.range = 4f;
            light.intensity = 3f;
        }

        internal void PlayGreeting() => Speak(Greeting ? Greeting : NpcVoice.ShopGreeting.Record(true) ?? NpcVoice.Line("shop_greeting", true));
        internal void PlayPurchaseConfirmation() => Speak(PurchaseConfirmation ? PurchaseConfirmation : NpcVoice.ShopPurchase.Record(true) ?? NpcVoice.Line("shop_purchase", true));
        internal void PlayFarewell() => Speak(Farewell ? Farewell : NpcVoice.ShopFarewell.Record(true) ?? NpcVoice.Line("shop_farewell", true));

        void Speak(AudioClip clip)
        {
            if (!clip) return;
            if (!voice)
            {
                var speaker = new GameObject("Shop voice");
                speaker.transform.SetParent(attendant ? attendant : transform, false);
                speaker.transform.position = attendant ? AttendantPoint : transform.position;
                voice = speaker.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 2f;
                voice.maxDistance = 10f;
                voice.dopplerLevel = 0f;
            }
            voice.clip = clip;
            voice.Play();
            if (lipSync) lipSync.NotifyVoiceStarted(voice, clip);
        }


        void OnDestroy()
        {
            if (attendant) Destroy(attendant.gameObject);
        }

        public float DistanceTo(Vector3 position)
        {
            float distance = Vector3.Distance(position, transform.position);
            return attendant ? Mathf.Min(distance, Vector3.Distance(position, AttendantPoint)) : distance;
        }

        void OnEnable() => shops.Add(this);
        void OnDisable() => shops.Remove(this);

        internal static FAHLivingWorldShop FindTarget(Camera view, float range)
        {
            FAHLivingWorldShop closest = null;
            float best = range;
            foreach (var shop in shops)
            {
                if (shop.TryAimAt(view, shop.transform.position, shop.transform, ref best))
                    closest = shop;
                if (shop.attendant && shop.TryAimAt(view, shop.AttendantPoint, shop.attendant, ref best))
                    closest = shop;
            }
            return closest;
        }

        bool TryAimAt(Camera view, Vector3 point, Transform target, ref float best)
        {
            Vector3 origin = view.transform.position;
            Vector3 offset = point - origin;
            float distance = offset.magnitude;
            if (distance >= best || distance < .1f) return false;
            Vector3 direction = offset / distance;
            if (Vector3.Dot(direction, view.transform.forward) < .92f) return false;
            if (Physics.Raycast(origin, direction, out var hit, distance, ~0, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(target)) return false;
            best = distance;
            return true;
        }

        internal static void DrawWaypoint(Camera view)
        {
            if (MoonMission.AwayFromMars || MarsInvasion.ShadowsOutsideMeridian || MarsInvasion.HideMarsTravelHud ||
                OrbitalPrisonWalkthrough.CampaignTransportActive) return;
            FAHLivingWorldShop target = null;
            float distance = float.PositiveInfinity;
            foreach (var shop in shops)
            {
                if (!shop.AttendantPrefab) continue;
                float candidate = Vector3.Distance(view.transform.position, shop.transform.position);
                if (candidate >= distance) continue;
                target = shop;
                distance = candidate;
            }
            if (!target || distance>85 || FieldTerminal.CapturesInput || DialogueCloseUp.IsActive) return;

            Vector3 point = view.WorldToScreenPoint(target.CounterMarker);
            bool behind = point.z <= 0f;
            bool offLeft = behind ? point.x > Screen.width * .5f : point.x < 96f;
            bool offRight = behind ? !offLeft : point.x > Screen.width - 96f;
            float x = offLeft ? 96f : offRight ? Screen.width - 96f : point.x;
            float y = behind ? Screen.height * .42f : Mathf.Clamp(Screen.height - point.y, 100f, Screen.height - 94f);

            var color = GUI.contentColor;
            GUI.contentColor = target.IsOpen ? target.HighlightColor : new Color(1f, .72f, .3f);
            string direction = offLeft ? "< " : offRight ? "> " : "";
            GUI.Box(ReadableGameText.Marker(x,y,180,40,Screen.width,Screen.height),
                direction + "ARMORY SHOP  " + Mathf.RoundToInt(distance) + " m" +
                (distance < 12f ? "\n" + target.AttendantName : ""));
            GUI.contentColor = color;
        }
    }
}
