using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Seated pilot pose, soldier markers and sci-fi hull texture for the helicopter segment.
    internal sealed partial class MarsInvasion
    {
        HeliPilotPose heliPose;

        // Bends a humanoid into a sitting position after the Animator has run each frame.
        sealed class HeliPilotPose : MonoBehaviour
        {
            Animator animator;

            void Start()
            {
                foreach (var candidate in GetComponentsInChildren<Animator>())
                    if (candidate.isHuman) { animator = candidate; break; }
                if (animator) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            void LateUpdate()
            {
                if (!animator || !animator.isActiveAndEnabled || Time.deltaTime <= 0f) return;
                Bend(HumanBodyBones.LeftUpperLeg, -88f);
                Bend(HumanBodyBones.RightUpperLeg, -88f);
                Bend(HumanBodyBones.LeftLowerLeg, 85f);
                Bend(HumanBodyBones.RightLowerLeg, 85f);
                Bend(HumanBodyBones.LeftUpperArm, -35f);
                Bend(HumanBodyBones.RightUpperArm, -35f);
                Bend(HumanBodyBones.LeftLowerArm, -40f);
                Bend(HumanBodyBones.RightLowerArm, -40f);
            }

            void Bend(HumanBodyBones id, float degrees)
            {
                var bone = animator.GetBoneTransform(id);
                if (bone) bone.rotation = Quaternion.AngleAxis(degrees, transform.right) * bone.rotation;
            }
        }

        void MarkSoldier(Combatant soldier)
        {
            var red = HeliMaterial(new Color(1f, .15f, .1f), 0f, .3f);
            red.EnableKeyword("_EMISSION");
            red.SetColor("_EmissionColor", new Color(3f, .2f, .1f));
            var marker = HeliShape(PrimitiveType.Cube, soldier.Body.transform, Vector3.up * 2.35f, Vector3.one * .28f, red);
            marker.name = "Target marker";
            marker.localRotation = Quaternion.Euler(45f, 0f, 45f);
        }

        void ApplyHullTexture(Material material)
        {
            const int size = 256;
            var colour = new Texture2D(size, size) { wrapMode = TextureWrapMode.Repeat };
            var light = new Texture2D(size, size) { wrapMode = TextureWrapMode.Repeat };
            var random = new System.Random(3);
            var shade = new float[16];
            for (int i = 0; i < shade.Length; i++) shade[i] = .85f + (float)random.NextDouble() * .3f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Offset every other row so the armour plates interlock.
                int row = y / 64, shifted = (x + row % 2 * 32) % size;
                bool seam = y % 64 < 2 || shifted % 64 < 2;
                bool rivet = (y % 64 is > 5 and < 9) && shifted % 16 < 3;
                Color plate = new Color(.27f, .32f, .37f) * shade[(row * 4 + shifted / 64) % 16];
                if (seam) plate *= .35f;
                else if (rivet) plate *= 1.6f;
                bool stripe = y > 150 && y < 162;
                if (stripe) plate = new Color(.9f, .38f, .08f);
                plate.a = 1f;
                colour.SetPixel(x, y, plate);
                bool lit = y > 100 && y < 104 && shifted % 64 > 8 && shifted % 64 < 40;
                light.SetPixel(x, y, lit ? new Color(.1f, .9f, 1f) : Color.black);
            }
            colour.Apply();
            light.Apply();
            heliAssets.Add(colour);
            heliAssets.Add(light);
            material.mainTexture = colour;
            material.EnableKeyword("_EMISSION");
            material.SetTexture("_EmissionMap", light);
            material.SetColor("_EmissionColor", Color.white * 1.8f);
        }
    }
}
