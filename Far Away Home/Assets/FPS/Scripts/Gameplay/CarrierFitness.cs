using System;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal static class HelixFitnessEquipment
    {
        internal static void Strength(Vector3 at, Material fabric, Material metal, Material stone,
            Action<string, Vector3, Vector3, Material> part)
        {
            part("Exercise mat", at + new Vector3(0, .06f, 0), new Vector3(2f, .08f, 3f), fabric);
            foreach (int side in new[] { -1, 1 })
            {
                part("Dumbbell grip", at + new Vector3(side * .7f, .22f, 1f), new Vector3(.48f, .09f, .09f), metal);
                foreach (int end in new[] { -1, 1 })
                    part("Dumbbell weight", at + new Vector3(side * .7f + end * .23f, .22f, 1f),
                        new Vector3(.09f, .26f, .26f), stone);
            }
        }

        internal static void Cardio(Vector3 at, Material metal, Material fabric,
            Action<string, Vector3, Vector3, Material> part)
        {
            part("Treadmill belt", at + Vector3.up * .2f, new Vector3(1.4f, .3f, 3f), metal);
            part("Treadmill console", at + new Vector3(0f, 1.3f, -1f), new Vector3(1.35f, .2f, .4f), fabric);
        }
    }

    internal sealed class CarrierFitness : MonoBehaviour
    {
        Transform mat;
        MainHubFemaleSoldierCompanion companion;
        ResortHumanMotion exercise;
        MainHubCompanionAnimatorDriver driver;
        Unity.FPS.Gameplay.PlayerCharacterController player;
        float nextCheck, endAt;
        bool driverEnabled;

        internal void Install(Unity.FPS.Gameplay.PlayerCharacterController traveler)
        {
            player = traveler;
            mat = transform.Find("Companion exercise point");
            nextCheck = Time.time + 15f;
            if (!mat) return;

            var fabric = mat.GetComponentInChildren<Renderer>()?.sharedMaterial;
            var metal = transform.Find("Ceiling diffuser/Surface")?.GetComponent<Renderer>()?.sharedMaterial;
            if (!fabric || !metal) return;
            foreach (Transform child in transform)
                if (child.name.StartsWith("Treadmill") || child.name is "Weight" or "Weight bench" or "Weight shelf")
                    child.gameObject.SetActive(false);

            HelixFitnessEquipment.Strength(mat.localPosition, fabric, metal, fabric, BuildPart);
            HelixFitnessEquipment.Cardio(new Vector3(2.7f, 0f, -2.35f), metal, fabric, BuildPart);
        }

        void BuildPart(string label, Vector3 at, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            part.transform.SetParent(transform, false);
            part.transform.localPosition = at;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            if (label != "Treadmill belt") part.GetComponent<Collider>().enabled = false;
        }

        void Update()
        {
            if (!mat || !player) return;
            float distance = (player.transform.position - mat.position).sqrMagnitude;
            if (exercise)
            {
                if (Time.time >= endAt || distance > 196f || !companion || player.IsDead)
                {
                    if (companion && Time.time >= endAt) companion.RestoreStamina(12f);
                    EndExercise();
                }
                return;
            }
            if (Time.time < nextCheck || distance > 81f || PhotoMode.IsActive || DialogueCloseUp.IsActive) return;
            nextCheck = Time.time + 13f;
            foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                if (!ally || !ally.isActiveAndEnabled || !MaximeVoice.IsMaxime(ally) ||
                    (ally.transform.position - mat.position).sqrMagnitude > 23f ||
                    !ally.GetComponentInChildren<Animator>()) continue;

                companion = ally;
                driver = ally.GetComponent<MainHubCompanionAnimatorDriver>();
                driverEnabled = driver && driver.enabled;
                if (driverEnabled) driver.enabled = false;
                ally.ArriveWithPlayer(mat.position + Vector3.up * .1f, mat.rotation);
                ally.enabled = false;
                exercise = ally.gameObject.AddComponent<ResortHumanMotion>();
                exercise.Exercise = true;
                exercise.HandWeights = true;
                exercise.Phase = .7f;
                endAt = Time.time + 20f;
                return;
            }
        }

        void EndExercise()
        {
            if (exercise)
            {
                exercise.Restore();
                exercise.enabled = false;
                Destroy(exercise);
            }
            if (driver) driver.enabled = driverEnabled;
            if (companion) companion.enabled = true;
            exercise = null;
            companion = null;
            nextCheck = Time.time + 95f;
        }

        internal void Release() => EndExercise();
        void OnDisable() => EndExercise();
    }
}
