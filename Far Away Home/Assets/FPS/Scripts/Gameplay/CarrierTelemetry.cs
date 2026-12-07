using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierTelemetry : MonoBehaviour
    {
        TextMesh[] labels;
        Transform hologram;
        float nextUpdate;
        int crew;

        internal void Install(int aboard)
        {
            crew = aboard;
            labels = System.Array.FindAll(GetComponentsInChildren<TextMesh>(), label => label.name == "Live status");
            hologram = transform.Find("Hall desk hologram");
            if (hologram)
                foreach (var collider in hologram.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        void Update()
        {
            if (hologram) hologram.Rotate(Vector3.up, 16f * Time.deltaTime, Space.World);
            if (labels == null || Time.time < nextUpdate) return;
            nextUpdate = Time.time + .45f;
            foreach (var label in labels)
                if (label)
                    label.text = "CARRIER SYSTEMS    /    CREW " + crew.ToString("00") +
                        "\nHANGAR SECURED    •    " + System.TimeSpan.FromSeconds(Time.timeSinceLevelLoad).ToString(@"hh\:mm\:ss");
        }
    }
}
