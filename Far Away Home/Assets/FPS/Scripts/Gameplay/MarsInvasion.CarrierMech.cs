using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        Transform carrierMech, mechTorso, mechLeftLeg, mechRightLeg, mechLeftKnee, mechRightKnee, mechLeftMuzzle, mechRightMuzzle;
        Health carrierMechHealth;
        Collider carrierMechArmor;
        Light mechCharge;
        Material mechRewardMaterial;
        Transform carrierReward;
        Vector3 mechLockedPoint;
        float mechShotAt, mechNextAttack, mechGait, mechRecoilUntil;
        int mechSalvo;
        bool mechSecondPhase;
        Vector3 mechRouteTarget;
        float mechStride, mechDestroyedAt;
        Mesh mechRigMesh;
        static readonly Vector2[] MechRoute =
        {
            new(-2.2f, 77f), new(-1.5f, 72f), new(1.9f, 74f),
            new(2.4f, 81f), new(-1.4f, 83f)
        };

        bool MechFightActive => carrierMech && carrierMech.gameObject.activeInHierarchy &&
            carrierMechHealth && carrierMechHealth.CurrentHealth > 0f;
        Vector3 CarrierMechAim => carrierMech.position + Vector3.up * 2.65f;

        void BuildCarrierMech(Material armor, Material steel, Material hot, Material glass)
        {
            mechRewardMaterial = hot;
            mechSalvo = 0;
            mechRouteIndex = 0;
            mechShotAt = mechGait = mechRecoilUntil = mechStride = mechDestroyedAt = 0f;
            mechSecondPhase = false;
            mechLeftLeg = mechRightLeg = mechLeftKnee = mechRightKnee = null;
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
                    RigMechShell(shell, hitbox.size.x);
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

        void RigMechShell(Transform shell, float width)
        {
            var filter = shell.GetComponentInChildren<MeshFilter>();
            if (!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable ||
                !filter.TryGetComponent<MeshRenderer>(out var source)) return;
            float hips = 1.77f;
            float halfStance = Mathf.Clamp(width * .22f, .52f, .86f);
            mechLeftLeg = Pivot("Left hip", new Vector3(-halfStance, hips, 0), carrierMech);
            mechRightLeg = Pivot("Right hip", new Vector3(halfStance, hips, 0), carrierMech);
            mechLeftKnee = Pivot("Left knee", new Vector3(0, -.81f, .03f), mechLeftLeg);
            mechRightKnee = Pivot("Right knee", new Vector3(0, -.81f, .03f), mechRightLeg);
            var bones = new[] { mechTorso, mechLeftLeg, mechRightLeg, mechLeftKnee, mechRightKnee };
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bind.Length; i++)
                bind[i] = bones[i].worldToLocalMatrix * filter.transform.localToWorldMatrix;
            mechRigMesh = Instantiate(filter.sharedMesh);
            mechRigMesh.name = "Articulated Reactor Guard";
            var vertices = mechRigMesh.vertices;
            var weights = new BoneWeight[vertices.Length];
            var toMech = carrierMech.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++)
            {
                var vertex = toMech.MultiplyPoint3x4(vertices[i]);
                int upper = vertex.x < 0 ? 1 : 2;
                float torso = Mathf.InverseLerp(hips - .12f, hips + .25f, vertex.y);
                float shin = 1 - Mathf.InverseLerp(.83f, 1.1f, vertex.y);
                int other = shin > 0 ? upper + 2 : 0;
                float blend = shin > 0 ? shin : torso;
                weights[i] = blend < .5f
                    ? new BoneWeight { boneIndex0 = upper, weight0 = 1 - blend, boneIndex1 = other, weight1 = blend }
                    : new BoneWeight { boneIndex0 = other, weight0 = blend, boneIndex1 = upper, weight1 = 1 - blend };
            }
            mechRigMesh.bindposes = bind;
            mechRigMesh.boneWeights = weights;
            var joint = Pivot("Skinned armor", Vector3.zero, filter.transform);
            var skin = joint.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mechRigMesh;
            skin.sharedMaterials = source.sharedMaterials;
            skin.bones = bones;
            skin.rootBone = filter.transform;
            var bounds = mechRigMesh.bounds;
            bounds.Expand(bounds.size.y * .7f);
            skin.localBounds = bounds;
            source.enabled = false;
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
            if (!carrierMechHealth) return false;
            if (carrierMechHealth.CurrentHealth <= 0f)
            {
                AnimateMechShutdown();
                return Time.time < mechDestroyedAt + 1.28f;
            }
            float now = Time.time;
            if (!MechFightActive)
            {
                carrierMech.gameObject.SetActive(true);
                mechNextAttack = now + 2.2f;
                SelectMechRoute();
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
            float distanceMoved = 0;
            if (!charging && flat.sqrMagnitude < 38f * 38f)
            {
                var local = carrierMech.localPosition;
                Vector3 next = Vector3.MoveTowards(local, mechRouteTarget, (mechSecondPhase ? 3f : 2.1f) * Time.deltaTime);
                Vector3 step = next - local;
                if (step.sqrMagnitude > .000001f && flat.sqrMagnitude > 3.4f * 3.4f)
                {
                    carrierMech.localPosition = next;
                    distanceMoved = step.magnitude;
                    if (now < mechNextAttack - .38f)
                        flat = carrierDeck.TransformDirection(step);
                }
            }
            if (flat.sqrMagnitude > .0001f)
                carrierMech.rotation = Quaternion.RotateTowards(carrierMech.rotation, Quaternion.LookRotation(flat), 120f * Time.deltaTime);
            mechGait += distanceMoved * 3.2f;
            mechStride = Mathf.MoveTowards(mechStride, distanceMoved > .0001f ? 1 : 0, Time.deltaTime * 6f);
            PoseMechLeg(mechLeftLeg, mechLeftKnee, mechGait);
            PoseMechLeg(mechRightLeg, mechRightKnee, mechGait + Mathf.PI);
            float recoil = Mathf.Clamp01((mechRecoilUntil - now) / .32f);
            mechTorso.localPosition = Vector3.up * (2.56f + Mathf.Abs(Mathf.Sin(mechGait)) * .055f * mechStride);
            mechTorso.localRotation = Quaternion.Euler(charging ? -7f : recoil * 12f, 0f, Mathf.Sin(mechGait) * mechStride * 3.5f);
            mechCharge.enabled = charging;
            if (charging) mechCharge.intensity = 4f + Mathf.PingPong(now * 12f, 4f);
            if (charging && now >= mechShotAt)
            {
                FireMechCannon(mechSalvo % 2 == 0 ? mechLeftMuzzle : mechRightMuzzle, target);
                if (mechSecondPhase) FireMechCannon(mechSalvo % 2 == 0 ? mechRightMuzzle : mechLeftMuzzle, target);
                mechRecoilUntil = now + .32f;
                mechSalvo++;
                SelectMechRoute();
                mechShotAt = 0f;
                mechNextAttack = now + (mechSecondPhase ? 1.15f : 1.9f);
                return true;
            }
            if (!charging && now >= mechNextAttack && flat.sqrMagnitude < 35f * 35f &&
                (flat.sqrMagnitude < .01f || Vector3.Angle(carrierMech.forward, flat) < 18f))
            {
                mechLockedPoint = target + Vector3.ClampMagnitude(player.CharacterVelocity * .18f, 1.5f);
                mechShotAt = now + (mechSecondPhase ? .52f : .88f);
                mechCharge.enabled = true;
                mechCharge.intensity = mechSecondPhase ? 6.5f : 4.5f;
            }
            return true;
        }

        int mechRouteIndex;

        void SelectMechRoute()
        {
            var point = MechRoute[mechRouteIndex++ % MechRoute.Length];
            mechRouteTarget = new Vector3(point.x, .04f, point.y);
        }

        void PoseMechLeg(Transform hip, Transform knee, float phase)
        {
            if (!hip) return;
            float lift = Mathf.Max(0, Mathf.Cos(phase)) * mechStride;
            hip.localRotation = Quaternion.Euler(Mathf.Sin(phase) * 20f * mechStride - lift * 11f, 0, 0);
            if (knee) knee.localRotation = Quaternion.Euler(lift * 32f, 0, 0);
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
            mechDestroyedAt = Time.time;
            PodImpact(CarrierMechAim);
            StartCoroutine(FinishMechShutdown());
        }

        System.Collections.IEnumerator FinishMechShutdown()
        {
            var wreck = carrierMech;
            yield return new WaitForSeconds(.65f);
            if (!wreck || wreck != carrierMech) yield break;
            Vector3 at = wreck.position + Vector3.up * 1.5f;
            FAHProceduralCombatFX.EmitSparks(at, wreck.right + Vector3.up, new Color(1f, .5f, .16f), 28, 8f);
            Burn(at, 1.45f, 14f, wreck);
            yield return new WaitForSeconds(.5f);
            if (!wreck || wreck != carrierMech) yield break;
            var drop = carrierMech.localPosition + new Vector3(0f, 1.35f, -3.3f);
            carrierReward = CarrierSupplies(drop, "Kiln Shotgun", mechRewardMaterial);
            Announce("Mech destroyed · Kiln Shotgun available");
        }

        void AnimateMechShutdown()
        {
            if (!carrierMech || mechDestroyedAt <= 0) return;
            float time = Time.time - mechDestroyedAt;
            float buckle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.10f, .67f, time));
            float slump = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.53f, 1.24f, time));
            float shudder = Mathf.Sin(time * 32f) * Mathf.Max(0, 1 - time / .76f);
            mechTorso.localPosition = Vector3.up * (2.56f - buckle * .36f - slump * .37f);
            mechTorso.localRotation = Quaternion.Euler(-shudder * 8f + buckle * 14f + slump * 25f, slump * 13f, -slump * 28f);
            if (mechLeftLeg) mechLeftLeg.localRotation = Quaternion.Euler(-buckle * 34f, 0, -slump * 7f);
            if (mechRightLeg) mechRightLeg.localRotation = Quaternion.Euler(-buckle * 17f, 0, slump * 9f);
            if (mechLeftKnee) mechLeftKnee.localRotation = Quaternion.Euler(buckle * 48f, 0, 0);
            if (mechRightKnee) mechRightKnee.localRotation = Quaternion.Euler(buckle * 27f, 0, 0);
        }
    }
}
