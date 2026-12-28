using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Door-mounted rotary cannon for the Mission 1 helicopter. Hold fire to shoot; watch the heat.
    internal sealed partial class MarsInvasion
    {
        const float TurretRate = .07f, TurretDamage = 22f, TurretRange = 140f;
        const float TurretArc = 48f;          // degrees either side of the door
        const float DoorArmour = .75f;         // share of incoming damage the mount absorbs

        Transform turret, turretBarrels, turretMuzzle;
        Material turretBarrelMetal, turretTracerMaterial;
        Light turretFlash;
        LineRenderer turretTracer;
        AudioSource turretAudio, turretTailAudio;
        AudioClip turretLoop, turretTail;
        bool turretSounding;
        PlayerInputHandler turretInput;
        PlayerWeaponsManager turretWeapons;
        bool turretWeaponsWereEnabled, turretSocketWasActive, turretOverheated;
        float turretHeat, turretSpin, turretNextShot, turretFlashUntil, turretLastHealth, turretFov;

        void MountTurret()
        {
            turretInput = player.GetComponent<PlayerInputHandler>();
            turretWeapons = player.GetComponent<PlayerWeaponsManager>();
            if (turretWeapons)
            {
                turretWeaponsWereEnabled = turretWeapons.enabled;
                turretWeapons.enabled = false;
                var socket = turretWeapons.WeaponParentSocket;
                turretSocketWasActive = socket && socket.gameObject.activeSelf;
                if (socket) socket.gameObject.SetActive(false);
            }
            turretHeat = turretSpin = 0f;
            turretOverheated = false;
            turretLastHealth = playerHealth ? playerHealth.CurrentHealth : 0f;

            var steel = HeliMaterial(new Color(.08f, .085f, .09f), .85f, .55f);
            turretBarrelMetal = HeliMaterial(new Color(.12f, .12f, .13f), .9f, .6f);
            turretBarrelMetal.EnableKeyword("_EMISSION");
            turretTracerMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, .75f, .25f) };
            heliAssets.Add(turretTracerMaterial);

            // Parented to the camera so it stays put on screen while the helicopter moves.
            turret = HeliNode("Door turret", player.PlayerCamera.transform, new Vector3(0f, -.43f, 1f));
            turret.localScale = Vector3.one * .6f;
            turretFov = player.PlayerCamera.fieldOfView;
            HeliShape(PrimitiveType.Cube, turret, new Vector3(0f, 0f, 0f), new Vector3(.3f, .26f, .55f), steel);
            HeliShape(PrimitiveType.Cube, turret, new Vector3(.27f, -.08f, -.05f), new Vector3(.22f, .28f, .34f), steel);
            for (int side = -1; side <= 1; side += 2)
                HeliShape(PrimitiveType.Cube, turret, new Vector3(side * .14f, -.02f, -.38f), new Vector3(.06f, .2f, .12f), steel);

            turretBarrels = HeliNode("Barrels", turret, new Vector3(0f, 0f, .3f));
            for (int i = 0; i < 6; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, 0f, i * 60f) * Vector3.up * .08f;
                var barrel = HeliShape(PrimitiveType.Cylinder, turretBarrels, offset + Vector3.forward * .45f,
                    new Vector3(.05f, .45f, .05f), turretBarrelMetal);
                barrel.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            var ring = HeliShape(PrimitiveType.Cylinder, turretBarrels, Vector3.forward * .82f, new Vector3(.24f, .025f, .24f), steel);
            ring.localRotation = Quaternion.Euler(90f, 0f, 0f);

            turretMuzzle = HeliNode("Muzzle", turret, new Vector3(0f, 0f, 1.25f));
            turretFlash = turretMuzzle.gameObject.AddComponent<Light>();
            turretFlash.color = new Color(1f, .65f, .2f);
            turretFlash.range = 7f;
            turretFlash.intensity = 6f;
            turretFlash.enabled = false;

            turretTracer = turretMuzzle.gameObject.AddComponent<LineRenderer>();
            turretTracer.sharedMaterial = turretTracerMaterial;
            turretTracer.positionCount = 2;
            turretTracer.startWidth = .05f;
            turretTracer.endWidth = .02f;
            turretTracer.enabled = false;

            // Recorded minigun loop and tail; the synthesised burst is only a fallback.
            turretLoop = Resources.Load<AudioClip>("HeliTurret/AssaultCanon_1p");
            turretTail = Resources.Load<AudioClip>("HeliTurret/AssaultCanon_1p_tail");
            if (!turretLoop)
            {
                Debug.LogWarning("Turret audio missing: put the AssaultCanon clips in Assets/Resources/HeliTurret.");
                turretLoop = MakeShotClip();
                heliAssets.Add(turretLoop);
            }
            turretSounding = false;
            turretAudio = turret.gameObject.AddComponent<AudioSource>();
            turretAudio.clip = turretLoop;
            turretAudio.loop = true;
            turretAudio.spatialBlend = 0f;
            turretAudio.priority = 0;
            turretAudio.volume = .9f;
            turretTailAudio = turret.gameObject.AddComponent<AudioSource>();
            turretTailAudio.spatialBlend = 0f;
        }

        void SetTurretSound(bool firing)
        {
            if (firing == turretSounding) return;
            turretSounding = firing;
            if (firing)
            {
                turretTailAudio.Stop();
                turretAudio.Play();
            }
            else
            {
                turretAudio.Stop();
                if (turretTail) turretTailAudio.PlayOneShot(turretTail, .9f);
            }
            // Duck the rotor so the gun cuts through.
            if (heli && heli.TryGetComponent<AudioSource>(out var rotor)) rotor.volume = firing ? .25f : .45f;
        }

        void TickTurret()
        {
            if (!turret || !turretInput) return;
            var view = player.PlayerCamera.transform;

            // Keep the gunner facing out of the door.
            float doorYaw = heliGunnerSeat.eulerAngles.y;
            float off = Mathf.DeltaAngle(doorYaw, player.transform.eulerAngles.y);
            if (Mathf.Abs(off) > TurretArc)
                player.transform.rotation = Quaternion.Euler(0f, doorYaw + Mathf.Clamp(off, -TurretArc, TurretArc), 0f);

            // Aim at whatever is under the crosshair, with a little assist.
            Vector3 aim = view.position + view.forward * TurretRange;
            Health target = null;
            if (Physics.SphereCast(view.position + view.forward * 1.5f, .3f, view.forward, out var hit, TurretRange,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                aim = hit.point;
                target = hit.collider.GetComponentInParent<Health>();
            }
            // Hold the gun low in the view so it never covers the crosshair or the soldiers.
            turret.rotation = Quaternion.LookRotation(aim - turret.position, view.up);
            float fov = turretInput.GetAimInputHeld() ? turretFov * .55f : turretFov;
            player.PlayerCamera.fieldOfView = Mathf.Lerp(player.PlayerCamera.fieldOfView, fov, 10f * Time.deltaTime);

            bool trigger = turretInput.CanProcessInput() && turretInput.GetFireInputHeld() && !turretOverheated;
            turretSpin = Mathf.MoveTowards(turretSpin, trigger ? 2200f : 0f, 5000f * Time.deltaTime);
            turretBarrels.Rotate(0f, 0f, turretSpin * Time.deltaTime, Space.Self);
            SetTurretSound(trigger && turretSpin > 900f && Time.timeScale > 0f);

            if (turretSpin <= 900f || turretNextShot <= 0f) turretNextShot = Time.time;
            if (trigger && turretSpin > 900f && Time.time >= turretNextShot)
            {
                // Preserve cadence on slow frames without carrying a backlog after a pause.
                int rounds = 1 + Mathf.Min(2,Mathf.FloorToInt((Time.time-turretNextShot)/TurretRate));
                turretNextShot = Mathf.Max(turretNextShot + rounds*TurretRate, Time.time + .001f);
                turretHeat = Mathf.Min(1f, turretHeat + rounds*.022f);
                turretFlashUntil = Time.time + .03f;
                turretTracer.SetPosition(0, turretMuzzle.position);
                turretTracer.SetPosition(1, aim);
                // Only Earth soldiers take damage.
                foreach (var enemy in attackers)
                    if (enemy.Alive && enemy.Health == target)
                    {
                        target.TakeDamage(TurretDamage*rounds, player.gameObject);
                        break;
                    }
            }
            else if (!trigger)
            {
                turretNextShot = Time.time;
                turretHeat = Mathf.Max(0f, turretHeat - .35f * Time.deltaTime);
            }

            if (turretHeat >= 1f) turretOverheated = true;
            else if (turretHeat < .35f) turretOverheated = false;
            // Barrels glow red as they heat up, which doubles as the heat gauge.
            turretBarrelMetal.SetColor("_EmissionColor", new Color(2.5f, .35f, .05f) * (turretHeat * turretHeat));
            turretFlash.enabled = turretTracer.enabled = Time.time < turretFlashUntil;

            if (!playerHealth) return;
            float lost = turretLastHealth - playerHealth.CurrentHealth;
            if (lost > 0f && playerHealth.CurrentHealth > 0f) playerHealth.Heal(lost * DoorArmour);
            turretLastHealth = playerHealth.CurrentHealth;
        }

        void DismountTurret()
        {
            if (!turretWeapons) return;
            if (player && player.PlayerCamera) player.PlayerCamera.fieldOfView = turretFov;
            turretWeapons.enabled = turretWeaponsWereEnabled;
            var socket = turretWeapons.WeaponParentSocket;
            if (socket) socket.gameObject.SetActive(turretSocketWasActive);
            turretWeapons = null;
            if (turret) Destroy(turret.gameObject);
        }

        static AudioClip MakeShotClip()
        {
            const int rate = 22050, length = 3300;
            var data = new float[length];
            var random = new System.Random(11);
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)rate;
                data[i] = ((float)random.NextDouble() * 2f - 1f) * Mathf.Exp(-45f * t) * .7f +
                          Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-25f * t) * .6f;
            }
            var clip = AudioClip.Create("Turret shot", length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
