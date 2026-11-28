using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        Transform carrierMech, mechTorso, mechLeftLeg, mechRightLeg, mechLeftMuzzle, mechRightMuzzle;
        Health carrierMechHealth;
        Collider carrierMechArmor;
        Light mechCharge;
        Material mechRewardMaterial;
        Transform carrierReward;
        Vector3 mechLockedPoint;
        float mechShotAt, mechNextAttack, mechGait, mechRecoilUntil;
        int mechSalvo;
        bool mechSecondPhase;

        bool MechFightActive => carrierMech && carrierMech.gameObject.activeInHierarchy &&
            carrierMechHealth && carrierMechHealth.CurrentHealth > 0f;
        Vector3 CarrierMechAim => carrierMech.position + Vector3.up * 2.65f;

        void BuildCarrierMech(Material armor, Material steel, Material hot, Material glass)
        {
            mechRewardMaterial = hot;
            carrierMech = new GameObject("Earth reactor guard · piloted mech").transform;
            carrierMech.SetParent(carrierDeck, false);
            carrierMech.localPosition = new Vector3(0f, .04f, 80f);
            carrierMech.localRotation = Quaternion.Euler(0f, 180f, 0f);
            carrierMechArmor = carrierMech.gameObject.AddComponent<BoxCollider>();
            var hitbox = (BoxCollider)carrierMechArmor;
            hitbox.center = Vector3.up * 2.08f;
            hitbox.size = new Vector3(3.88f, 4.07f, 2.12f);
            carrierMechHealth = carrierMech.gameObject.AddComponent<Health>();
            carrierMechHealth.MaxHealth = 540f;
            carrierMechHealth.Restore(540f);
            carrierMechHealth.OnDie += DecommissionCarrierMech;
            carrierMech.gameObject.AddComponent<Damageable>();

            mechTorso = Pivot("Armored torso", Vector3.up * 2.56f, carrierMech);
            var model = Resources.Load<GameObject>("WorldAdditions/invasion-neurokron");
            if (model)
            {
                var shell = Instantiate(model, mechTorso, false).transform;
                if (TryGetModelBounds(shell, out var bounds))
                {
                    float scale = 4.05f / Mathf.Max(.01f, bounds.size.y);
                    shell.localScale *= scale;
                    foreach (var collider in shell.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                    shell.localPosition = new Vector3(-bounds.center.x * scale,
                        -mechTorso.localPosition.y - bounds.min.y * scale, -bounds.center.z * scale);
                    hitbox.size = bounds.size * scale;
                    hitbox.center = Vector3.up * hitbox.size.y * .5f;
                }
                mechLeftMuzzle = Pivot("Left cannon muzzle", new Vector3(-1.38f, -.04f, 1.35f), mechTorso);
                mechRightMuzzle = Pivot("Right cannon muzzle", new Vector3(1.38f, -.04f, 1.35f), mechTorso);
            }
            else
            {
                Shell("Torso armor", Vector3.up * .28f, new Vector3(2.45f, 1.45f, 1.88f), armor, mechTorso);
                Shell("Piloted cockpit", new Vector3(0f, .53f, .96f), new Vector3(1.16f, .52f, .18f), glass, mechTorso);
                Shell("Cockpit hood", new Vector3(0f, .92f, .88f), new Vector3(1.52f, .20f, .45f), steel, mechTorso);
                Shell("Power indicator", new Vector3(0f, -.27f, .98f), new Vector3(.68f, .22f, .13f), hot, mechTorso);
                Shell("Hip actuator", new Vector3(0f, 1.83f, 0f), new Vector3(2.13f, .54f, 1.25f), steel, carrierMech);

                mechLeftLeg = BuildLeg(-1);
                mechRightLeg = BuildLeg(1);
                mechLeftMuzzle = BuildGun(-1);
                mechRightMuzzle = BuildGun(1);
            }

            mechCharge = mechTorso.gameObject.AddComponent<Light>();
            mechCharge.type = LightType.Point;
            mechCharge.color = new Color(1f, .24f, .08f);
            mechCharge.range = 6.7f;
            mechCharge.enabled = false;
            carrierMech.gameObject.SetActive(false);

            Transform BuildLeg(int side)
            {
                var leg = Pivot("Hydraulic leg", new Vector3(side * .91f, 1.89f, 0f), carrierMech);
                Shell("Upper leg", new Vector3(0f, -.42f, -.09f), new Vector3(.76f, .9f, .87f), armor, leg);
                Shell("Knee", new Vector3(0f, -.92f, .18f), new Vector3(.8f, .46f, .63f), steel, leg);
                Shell("Lower leg", new Vector3(0f, -1.3f, -.14f), new Vector3(.68f, .79f, .75f), armor, leg);
                Shell("Wide stabilizer foot", new Vector3(0f, -1.72f, .28f), new Vector3(1.03f, .28f, 1.48f), steel, leg);
                return leg;
            }

            Transform BuildGun(int side)
            {
                var gun = Pivot("Cannon mount", new Vector3(side * 1.56f, .20f, .11f), mechTorso);
                Shell("Shoulder armor", Vector3.up * .23f, new Vector3(.79f, .62f, 1.05f), armor, gun);
                Shell("Cannon housing", new Vector3(0f, -.45f, .27f), new Vector3(.53f, .76f, 1.41f), steel, gun);
                Shell("Cannon coil", new Vector3(0f, -.40f, .89f), new Vector3(.32f, .33f, .27f), hot, gun);
                return Pivot("Cannon muzzle", new Vector3(0f, -.4f, 1.14f), gun);
            }

            void Shell(string label, Vector3 at, Vector3 size, Material surface, Transform parent)
            {
                Plate(label, at, size, surface, false, parent);
            }
        }

        static Transform Pivot(string label, Vector3 position, Transform parent)
        {
            var joint = new GameObject(label).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        bool TickCarrierMech()
        {
            if (!carrierMechHealth || carrierMechHealth.CurrentHealth <= 0f) return false;
            float now = Time.time;
            if (!MechFightActive)
            {
                carrierMech.gameObject.SetActive(true);
                mechNextAttack = now + 2.2f;
                Speak(null, "Maxime", "Reactor guard. That mech is charging its cannons. Move when the warning light comes on.", true);
            }
            if (!mechSecondPhase && carrierMechHealth.GetRatio() < .45f)
            {
                mechSecondPhase = true;
                PodImpact(CarrierMechAim);
                Speak(null, "Maxime", "It’s firing both cannons. Keep moving.", true);
            }

            Vector3 target = player.transform.position + Vector3.up * 1.24f;
            Vector3 flat = Vector3.ProjectOnPlane(target - carrierMech.position, Vector3.up);
            bool charging = mechShotAt > 0f;
            if (flat.sqrMagnitude > .05f)
                carrierMech.rotation = Quaternion.RotateTowards(carrierMech.rotation, Quaternion.LookRotation(flat), 80f * Time.deltaTime);
            if (!charging && flat.sqrMagnitude < 38f * 38f)
            {
                var local = carrierMech.localPosition;
                float desired = Mathf.Clamp(carrierDeck.InverseTransformPoint(player.transform.position).x * .55f + Mathf.Sin(now * .9f) * 1.8f, -3.15f, 3.15f);
                float step = Mathf.MoveTowards(local.x, desired, (mechSecondPhase ? 2.4f : 1.45f) * Time.deltaTime);
                if (Mathf.Abs(step - local.x) > .001f) mechGait += Time.deltaTime * 8.4f;
                float playerZ = carrierDeck.InverseTransformPoint(player.transform.position).z;
                float desiredZ = Mathf.Clamp(playerZ + (playerZ < local.z ? 7f : -7f), 72f, 84f);
                float z = Mathf.MoveTowards(local.z, desiredZ, (mechSecondPhase ? 2.2f : 1.2f) * Time.deltaTime);
                carrierMech.localPosition = new Vector3(step, local.y, z);
                mechGait += Time.deltaTime * 4f;
                float stride = Mathf.Sin(mechGait);
                if (mechLeftLeg && mechRightLeg)
                {
                    mechLeftLeg.localRotation = Quaternion.Euler(stride * 14f, 0f, 0f);
                    mechRightLeg.localRotation = Quaternion.Euler(-stride * 14f, 0f, 0f);
                }
                else mechTorso.localRotation = Quaternion.Euler(0f, 0f, stride * 1.8f);
            }
            float recoil = Mathf.Clamp01((mechRecoilUntil - now) / .32f);
            mechTorso.localRotation = Quaternion.Euler(charging ? -7f : recoil * 12f, 0f, Mathf.Sin(mechGait) * 2.5f);
            mechCharge.enabled = charging;
            if (charging) mechCharge.intensity = 4f + Mathf.PingPong(now * 12f, 4f);
            if (charging && now >= mechShotAt)
            {
                FireMechCannon(mechSalvo % 2 == 0 ? mechLeftMuzzle : mechRightMuzzle, target);
                if (mechSecondPhase) FireMechCannon(mechSalvo % 2 == 0 ? mechRightMuzzle : mechLeftMuzzle, target);
                mechRecoilUntil = now + .32f;
                mechSalvo++;
                mechShotAt = 0f;
                mechNextAttack = now + (mechSecondPhase ? 1.15f : 1.9f);
                return true;
            }
            if (!charging && now >= mechNextAttack && flat.sqrMagnitude < 35f * 35f)
            {
                mechLockedPoint = target + Vector3.ClampMagnitude(player.CharacterVelocity * .18f, 1.5f);
                mechShotAt = now + (mechSecondPhase ? .52f : .88f);
                mechCharge.enabled = true;
                mechCharge.intensity = mechSecondPhase ? 6.5f : 4.5f;
            }
            return true;
        }

        void FireMechCannon(Transform muzzle, Vector3 playerPoint)
        {
            Vector3 start = muzzle.position;
            Vector3 delta = mechLockedPoint - start;
            Vector3 end = mechLockedPoint;
            bool blocked = false;
            foreach (var hit in Physics.RaycastAll(start, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(carrierMech) || hit.transform.IsChildOf(player.transform)) continue;
                if ((hit.point - start).sqrMagnitude < (end - start).sqrMagnitude) { end = hit.point; blocked = true; }
            }
            Beam(start, end, false, true);
            if (!blocked && (playerPoint - mechLockedPoint).sqrMagnitude < 2.25f)
                playerHealth?.TakeDamage(mechSecondPhase ? 28f : 42f, carrierMech.gameObject);
        }

        void DecommissionCarrierMech()
        {
            mechCharge.enabled = false;
            carrierMechArmor.enabled = false;
            PodImpact(CarrierMechAim);
            Burn(CarrierMechAim, 1.45f, 14f);
            mechTorso.localRotation = Quaternion.Euler(22f, 0f, -14f);
            mechTorso.localPosition += Vector3.down * .42f;
            carrierMech.localPosition += Vector3.down * .31f;
            var drop = carrierMech.localPosition + new Vector3(0f, 1.35f, -3.3f);
            carrierReward = CarrierSupplies(drop, "Thunderforge Shotgun", mechRewardMaterial);
            Announce("Mech destroyed · Cinderbreaker available");
        }
    }
}
