using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed class DinosaurReserveSigns : MonoBehaviour
    {
        [Min(1f)] public float ReadDistance = 42f;
        Renderer[] signs;
        float nextRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterReserveRemoval()
        {
            SceneManager.sceneLoaded -= RemoveReserve;
            SceneManager.sceneLoaded += RemoveReserve;
        }

        static void RemoveReserve(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main_Scene") return;
            foreach (var root in scene.GetRootGameObjects())
            {
                switch (root.name)
                {
                    case "FAH Mars Dinosaur Wildlife":
                    case "Cretaceous Reserve - Dinosaur Theme Park":
                        root.SetActive(false);
                        break;
                    case "Cretaceous Reserve Access":
                        HideChild(root.transform, "CRETACEOUS RESERVE");
                        HideChild(root.transform, "RESERVE GATE");
                        break;
                }

                foreach (var actor in root.GetComponentsInChildren<FarAwayHomeDinosaurRoamer>(true))
                    if (actor.gameObject.activeSelf) actor.gameObject.SetActive(false);
                foreach (var part in root.GetComponentsInChildren<Transform>(true))
                    if (part.name == "STATIC Rooftop Dinosaur" && part.parent &&
                        part.parent.name == "FAH_DinoClub_Facade")
                        part.gameObject.SetActive(false);

                foreach (var terminal in root.GetComponentsInChildren<FieldTerminal>(true))
                    if (terminal.Locations != null)
                        terminal.Locations = Array.FindAll(terminal.Locations, point =>
                            !string.Equals(point.Name, "Dinosaur reserve", StringComparison.OrdinalIgnoreCase));
            }
        }

        static void HideChild(Transform root, string name)
        {
            var child = root.Find(name);
            if (child) child.gameObject.SetActive(false);
        }

        void Awake()
        {
            var labels = GetComponentsInChildren<TextMesh>(true);
            signs = new Renderer[labels.Length];
            for (int i=0;i<labels.Length;i++)
            {
                signs[i] = labels[i].GetComponent<Renderer>();
                if (signs[i]) signs[i].enabled = false;
            }
        }

        void LateUpdate()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .16f;
            var camera = Camera.main;
            foreach (var label in signs)
            {
                if (!label) continue;
                Vector3 direction = camera ? camera.transform.position - label.transform.position : Vector3.zero;
                label.enabled = camera && direction.sqrMagnitude <= ReadDistance * ReadDistance &&
                    Vector3.Dot(direction,-label.transform.forward) > 0f;
            }
        }
    }
}
