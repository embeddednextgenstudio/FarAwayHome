using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Monitors distance to a rectangular terrain perimeter and plays a user-supplied
    /// warning once per approach. Physical barriers are separate BoxColliders.
    /// </summary>
    public sealed class MarsDangerBoundary : MonoBehaviour
    {
        [Header("Perimeter (world coordinates)")]
        public Vector2 WorldMinXZ;
        public Vector2 WorldMaxXZ;
        [Min(1f)] public float WarningDistance = 30f;
        [Min(1f)] public float ResetDistance = 45f;
        [Min(0f)] public float RepeatCooldown = 15f;

        [Header("Warning audio")]
        public AudioClip WarningClip;
        [Range(0f,1f)] public float WarningVolume = 1f;
        public AudioSource WarningSource;
        public Transform Player;
        [Tooltip("If checked, replay after the cooldown while the player remains near the boundary.")]
        public bool RepeatWhileNear = false;

        bool armed = true;
        float nextAllowedTime;

        void Update()
        {
            if (MarsInvasion.OnShadowsEarth || MoonMission.AwayFromMars) return;
            UpdateBoundary();
        }

        void UpdateBoundary()
        {
            if (Player == null)
            {
                GameObject tagged = GameObject.FindGameObjectWithTag("Player");
                if (tagged != null) Player = tagged.transform;
                else if (Camera.main != null) Player = Camera.main.transform;
            }
            if (Player == null) return;

            Vector3 p = Player.position;
            float dx = Mathf.Min(p.x - WorldMinXZ.x, WorldMaxXZ.x - p.x);
            float dz = Mathf.Min(p.z - WorldMinXZ.y, WorldMaxXZ.y - p.z);
            float distance = Mathf.Min(dx,dz);

            if (distance > Mathf.Max(ResetDistance,WarningDistance + 1f))
            {
                armed = true;
                return;
            }

            if (distance > WarningDistance) return;
            if (!armed && !RepeatWhileNear) return;
            if (Time.time < nextAllowedTime) return;

            if (WarningClip != null && WarningSource != null)
            {
                WarningSource.PlayOneShot(WarningClip,WarningVolume);
                armed = false;
                nextAllowedTime = Time.time + RepeatCooldown;
            }
        }

        void OnValidate()
        {
            ResetDistance = Mathf.Max(ResetDistance,WarningDistance + 1f);
        }

        void OnDrawGizmosSelected()
        {
            Vector3 center = new Vector3((WorldMinXZ.x+WorldMaxXZ.x)*.5f,transform.position.y,
                (WorldMinXZ.y+WorldMaxXZ.y)*.5f);
            Vector3 size = new Vector3(Mathf.Max(0f,WorldMaxXZ.x-WorldMinXZ.x),
                1f,Mathf.Max(0f,WorldMaxXZ.y-WorldMinXZ.y));
            Gizmos.color = new Color(1f,.3f,.1f,.8f);
            Gizmos.DrawWireCube(center,size);
        }
    }
}
