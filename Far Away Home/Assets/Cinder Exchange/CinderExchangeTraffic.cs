using UnityEngine;

namespace FarAwayHome.World
{
    public sealed class CinderExchangeTraffic : MonoBehaviour
    {
        public GameObject[] Lamps;
        public bool SideStreet;
        int previous = -1;

        void Update()
        {
            float phase = (Time.time + (SideStreet ? 12 : 0)) % 24;
            int signal = phase < 8 ? 2 : phase < 10 ? 1 : 0;
            if (signal == previous) return;
            previous = signal;
            for (int i = 0; i < Lamps.Length; i++)
                Lamps[i].SetActive(i == signal);
        }
    }
}
