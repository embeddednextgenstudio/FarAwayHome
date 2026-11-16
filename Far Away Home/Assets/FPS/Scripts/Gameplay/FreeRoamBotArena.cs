using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed class FreeRoamBotArena : MonoBehaviour
    {
        public PlayerCharacterController Player;
        public GameObject BotPrefab;
        public Transform Console, ArenaCenter;
        public Transform[] SpawnPoints;
        [Min(1f)] public float BoundaryRadius = 30f;
        readonly List<GameObject> bots = new();
        int wave;
        float nextWave;
        bool running;

        void Update()
        {
            if (!Player || !Console || !ArenaCenter || !BotPrefab || SpawnPoints == null || SpawnPoints.Length == 0) return;
            if (running)
            {
                if (Player.IsDead || (Player.transform.position-ArenaCenter.position).sqrMagnitude >
                    BoundaryRadius*BoundaryRadius) { End(); return; }
                bots.RemoveAll(bot=>!bot || bot.GetComponent<Health>().CurrentHealth<=0f);
                if (bots.Count>0) return;
                if (nextWave<0f) nextWave=Time.time+3f;
                if (Time.time>=nextWave) BeginWave();
                return;
            }
            if (PhotoMode.CapturesInput || PlayerCompanionActivities.IsActive || LeisureVenue.IsActive || !Player.isActiveAndEnabled ||
                (Player.transform.position-Console.position).sqrMagnitude>12f ||
                !Player.GetComponent<PlayerInputHandler>().CanProcessInput()) return;
            if ((Keyboard.current!=null&&Keyboard.current.eKey.wasPressedThisFrame)||
                (Gamepad.current!=null&&Gamepad.current.buttonWest.wasPressedThisFrame)) StartEncounter();
        }

        void StartEncounter()
        {
            if (running) return;
            running=true;
            wave=0;
            BeginWave();
        }

        void BeginWave()
        {
            wave++;
            int count=Mathf.Min(SpawnPoints.Length, 2 + (wave-1)/2);
            for(int i=0;i<count;i++)
            {
                int slot=(i+wave-1)%SpawnPoints.Length;
                Transform point=SpawnPoints[slot];
                if(point) bots.Add(Instantiate(BotPrefab,point.position,point.rotation));
            }
            nextWave=-1f;
        }

        void End()
        {
            foreach(var bot in bots) if(bot) Destroy(bot);
            bots.Clear();
            running=false;
        }

        void OnDisable() => End();
        void OnGUI()
        {
            if(!Player||!Console||PhotoMode.IsActive) return;
            string text=running?$"Bot arena · Wave {wave} · Leave the arena to stop" :
                ((Player.transform.position-Console.position).sqrMagnitude<=12f ? "E / X · Start optional bot practice" : null);
            if(text!=null) GUI.Box(new Rect((Screen.width-390f)*.5f,Screen.height-126f,390f,31f),text);
        }
    }
}
