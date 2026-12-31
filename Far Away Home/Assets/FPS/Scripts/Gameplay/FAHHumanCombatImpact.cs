using System.Collections.Generic;
using UnityEngine;
using Unity.FPS.Game;

namespace FarAwayHome.Gameplay
{
    internal enum HumanHitRegion { Body, Head, LeftArm, RightArm, LeftLeg, RightLeg }

    internal sealed class FAHHumanHitZone : MonoBehaviour
    {
        internal HumanHitRegion Region;
    }

    internal sealed class FAHHumanCombatImpact : MonoBehaviour
    {
        Animator animator;
        Transform head, leftArm, rightArm;
        bool severeImpact, shattered;
        internal bool IsCorpse { get; private set; }
        readonly HashSet<HumanHitRegion> detached = new();
        internal bool HasSevereImpact => severeImpact;
        static GameObject breakupEffect;
        static Material blood, earthMark, marsMark;

        internal void Configure(Animator rig, bool friendly, bool officer, bool factionBadge = true)
        {
            animator = rig;
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid) return;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            AddZone(head, HumanHitRegion.Head, .17f, .08f);
            AddZone(leftArm, HumanHitRegion.LeftArm, .115f, 0);
            AddZone(rightArm, HumanHitRegion.RightArm, .115f, 0);

            if (!factionBadge) return;
            Color faction = friendly ? new Color(.09f,.58f,.91f) : new Color(.9f,.18f,.15f);
            var material = friendly ? marsMark : earthMark;
            if (!material)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) return;
                material = new Material(shader) { color = faction };
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", faction * .6f);
                if (friendly) marsMark = material;
                else earthMark = material;
            }
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!chest) return;
            for (int side = -1; side <= 1; side += 2)
            {
                var bone = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
                if (!bone) bone = chest;
                var badge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                badge.name = friendly ? "Martian blue identification" : "Earth red identification";
                badge.GetComponent<Collider>().enabled = false;
                badge.GetComponent<Renderer>().sharedMaterial = material;
                badge.transform.SetPositionAndRotation(bone.position +
                    transform.forward * .10f + transform.right * (side * .065f), transform.rotation);
                badge.transform.localScale = new Vector3(officer ? .105f : .073f,.055f,.017f);
                badge.transform.SetParent(bone, true);
            }
        }

        internal void MakeCorpse(float height)
        {
            IsCorpse = true;
            EmitBlood(transform.position + Vector3.up * height * .62f, -transform.forward, 18);
            foreach (var zone in GetComponentsInChildren<FAHHumanHitZone>())
                zone.GetComponent<Collider>().enabled = !detached.Contains(zone.Region);
            if (!head)
            {
                var capsule = GetComponent<CapsuleCollider>();
                capsule.isTrigger = true;
                capsule.enabled = true;
                capsule.direction = 0;
                capsule.center = new Vector3(-height * .5f, .3f, 0);
                return;
            }
            AddZone(animator.GetBoneTransform(HumanBodyBones.Chest), HumanHitRegion.Body, .27f, 0);
            AddZone(animator.GetBoneTransform(HumanBodyBones.Hips), HumanHitRegion.Body, .24f, 0);
            AddZone(animator.GetBoneTransform(HumanBodyBones.LeftHand), HumanHitRegion.LeftArm, .13f, 0);
            AddZone(animator.GetBoneTransform(HumanBodyBones.RightHand), HumanHitRegion.RightArm, .13f, 0);
            AddZone(animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), HumanHitRegion.LeftLeg, .15f, 0);
            AddZone(animator.GetBoneTransform(HumanBodyBones.RightLowerLeg), HumanHitRegion.RightLeg, .15f, 0);
            AddZone(animator.GetBoneTransform(HumanBodyBones.LeftFoot), HumanHitRegion.LeftLeg, .14f, 0);
            AddZone(animator.GetBoneTransform(HumanBodyBones.RightFoot), HumanHitRegion.RightLeg, .14f, 0);
        }

        void AddZone(Transform bone, HumanHitRegion region, float radius, float worldY)
        {
            if (!bone || detached.Contains(region)) return;
            var zone = new GameObject(region + " projectile zone");
            zone.layer = gameObject.layer;
            zone.transform.SetParent(bone, false);
            zone.transform.position += Vector3.up * worldY;
            var scale = bone.lossyScale;
            var collider = zone.AddComponent<SphereCollider>();
            collider.radius = radius / Mathf.Max(.001f, Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            collider.isTrigger = true;
            zone.AddComponent<FAHHumanHitZone>().Region = region;
        }

        internal HumanHitRegion RegionAt(Collider collider, Vector3 point)
        {
            if (collider.TryGetComponent<FAHHumanHitZone>(out var zone)) return zone.Region;
            if (head && (head.position + Vector3.up * .08f - point).sqrMagnitude < .24f * .24f) return HumanHitRegion.Head;
            if (leftArm && (leftArm.position - point).sqrMagnitude < .17f * .17f) return HumanHitRegion.LeftArm;
            if (rightArm && (rightArm.position - point).sqrMagnitude < .17f * .17f) return HumanHitRegion.RightArm;
            return HumanHitRegion.Body;
        }

        internal static float Multiplier(HumanHitRegion region) => region == HumanHitRegion.Head ? 2.65f : 1f;

        internal void ShowHit(HumanHitRegion region, Vector3 point, Vector3 direction, bool fatal)
        {
            if (shattered) return;
            if (direction.sqrMagnitude < .001f) direction = -transform.forward;
            direction.Normalize();
            bool critical = fatal && region != HumanHitRegion.Body && (IsCorpse || !severeImpact) && detached.Add(region);
            EmitBlood(point, direction, critical ? 24 : region == HumanHitRegion.Head ? 13 : 6);
            if (!critical) return;
            severeImpact = true;
            if (!animator) return;
            Transform joint = region switch
            {
                HumanHitRegion.Head => head,
                HumanHitRegion.LeftArm => leftArm,
                HumanHitRegion.RightArm => rightArm,
                HumanHitRegion.LeftLeg => animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                _ => animator.GetBoneTransform(HumanBodyBones.RightLowerLeg)
            };
            if (!joint) return;
            foreach (var zone in GetComponentsInChildren<FAHHumanHitZone>())
                if (zone.Region == region) zone.GetComponent<Collider>().enabled = false;
            var body = joint.GetComponent<Rigidbody>();
            if (IsCorpse && !body) body = joint.gameObject.AddComponent<Rigidbody>();
            if (body)
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
            if (region == HumanHitRegion.Head)
            {
                bool separated = false;
                foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!skin.enabled || !skin.sharedMesh || !skin.name.Contains("Head", System.StringComparison.OrdinalIgnoreCase)) continue;
                    DetachMesh(skin, joint, direction, true);
                    skin.enabled = false;
                    separated = true;
                }
                if (separated)
                {
                    joint.localScale *= .025f;
                    return;
                }
            }

            var endpoint = region switch
            {
                HumanHitRegion.LeftArm => animator.GetBoneTransform(HumanBodyBones.LeftHand),
                HumanHitRegion.RightArm => animator.GetBoneTransform(HumanBodyBones.RightHand),
                HumanHitRegion.LeftLeg => animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                HumanHitRegion.RightLeg => animator.GetBoneTransform(HumanBodyBones.RightFoot),
                _ => null
            };
            foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (skin.enabled && skin.sharedMesh)
                    DetachMesh(skin, joint, direction, false, endpoint);
            joint.localScale *= .025f;
        }

        internal void BreakHostile(GameObject model, Vector3 forward)
        {
            if (shattered) return;
            shattered = true;
            Vector3 center = transform.position + Vector3.up * 1.05f;
            if (!breakupEffect) breakupEffect = Resources.Load<GameObject>("WorldAdditions/invasion-explosion");
            if (breakupEffect)
            {
                var burst = Instantiate(breakupEffect, center, Quaternion.identity);
                burst.transform.localScale *= .48f;
                foreach (var emitter in burst.GetComponentsInChildren<ParticleSystem>())
                    if (!emitter.isPlaying) emitter.Play(false);
                Destroy(burst, 2.6f);
            }
            EmitBlood(center, -forward, 24);
            if (!model) return;

            // Bake the authored helmet, torso, legs and weapon meshes in the last hit pose.
            int pieces = 0;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMesh || pieces >= 8) continue;
                Vector3 origin = skin.bounds.center;
                Vector3 outward = (origin - center + Random.insideUnitSphere * .56f).normalized;
                if (outward.sqrMagnitude < .01f) outward = -forward;
                var mesh = new Mesh();
                skin.BakeMesh(mesh);
                if (mesh.vertexCount == 0) { Destroy(mesh); continue; }
                SpawnFragment(skin, mesh, origin, outward, Random.Range(3.8f, 6.4f));
                pieces++;
            }

            model.SetActive(false);
        }

        void DetachMesh(SkinnedMeshRenderer source, Transform joint, Vector3 direction, bool whole, Transform endpoint = null)
        {
            var mesh = new Mesh();
            source.BakeMesh(mesh);
            if (!whole)
            {
                var vertices = mesh.vertices;
                var end = endpoint ? endpoint.position + (endpoint.position - joint.position) * .38f :
                    joint.position + Vector3.up * .24f;
                var segment = end - joint.position;
                Bounds bounds = new(source.transform.InverseTransformPoint(joint.position), Vector3.one * .08f);
                bool any = false;
                for (int slot = 0; slot < mesh.subMeshCount; slot++)
                {
                    var indices = mesh.GetTriangles(slot);
                    var cut = new List<int>();
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        Vector3 center = source.transform.TransformPoint(
                            (vertices[indices[i]] + vertices[indices[i+1]] + vertices[indices[i+2]]) / 3f);
                        float along = Mathf.Clamp01(Vector3.Dot(center - joint.position, segment) / Mathf.Max(.001f, segment.sqrMagnitude));
                        if ((center - (joint.position + segment * along)).sqrMagnitude > (endpoint ? .12f * .12f : .18f * .18f))
                            continue;
                        cut.Add(indices[i]); cut.Add(indices[i+1]); cut.Add(indices[i+2]);
                        bounds.Encapsulate(vertices[indices[i]]); bounds.Encapsulate(vertices[indices[i+1]]); bounds.Encapsulate(vertices[indices[i+2]]);
                    }
                    mesh.SetTriangles(cut, slot, false);
                    any |= cut.Count > 0;
                }
                if (!any) { Destroy(mesh); return; }
                mesh.bounds = bounds;
            }
            SpawnFragment(source, mesh, joint.position, direction, 3.3f);
        }

        static void SpawnFragment(SkinnedMeshRenderer source, Mesh mesh, Vector3 origin, Vector3 direction, float speed)
        {
            var fragment = new GameObject("Combat fragment");
            fragment.transform.SetPositionAndRotation(origin, source.transform.rotation);
            var geometry = new GameObject("Baked character skin");
            geometry.transform.SetParent(fragment.transform, false);
            geometry.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            geometry.transform.localScale = source.transform.lossyScale;
            geometry.AddComponent<MeshFilter>().sharedMesh = mesh;
            geometry.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
            var shape = fragment.AddComponent<SphereCollider>();
            shape.radius = .115f;
            var body = fragment.AddComponent<Rigidbody>();
            body.mass = .35f;
            body.linearVelocity = direction * speed + Vector3.up * 2.2f;
            body.angularVelocity = Random.insideUnitSphere * 9f;
            Destroy(fragment, 4f);
            Destroy(mesh, 4.1f);
        }

        internal static void EmitBlood(Vector3 point, Vector3 direction, int count)
        {
            if (!blood)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!shader) return;
                blood = new Material(shader) { name = "Invasion blood droplets" };
                blood.SetFloat("_Surface", 1);
                blood.SetFloat("_ZWrite", 0);
                blood.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                blood.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                blood.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                blood.renderQueue = 3000;
            }
            var emitter = new GameObject("Combat blood spray").AddComponent<ParticleSystem>();
            emitter.transform.position = point;
            emitter.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = emitter.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = .75f;
            main.maxParticles = count;
            var emission = emitter.emission;
            emission.enabled = false;
            var shape = emitter.shape;
            shape.enabled = false;
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = blood;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .12f;
            var color = new ParticleSystem.MinMaxGradient(new Color(.28f,.011f,.025f,.91f), new Color(.59f,.026f,.045f,.96f));
            emitter.Play();
            for (int i = 0; i < count; i++)
                emitter.Emit(new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = direction * Random.Range(1f,3.7f) + Random.insideUnitSphere * 1.8f + Vector3.up * .5f,
                    startLifetime = Random.Range(.20f,.52f), startSize = Random.Range(.028f,.078f),
                    startColor = color.Evaluate(0f, Random.value)
                }, 1);
            Destroy(emitter.gameObject, .7f);
        }
    }
}
