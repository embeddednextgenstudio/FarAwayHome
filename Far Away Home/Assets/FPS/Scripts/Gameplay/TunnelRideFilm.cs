using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

namespace FarAwayHome.Gameplay
{
    // Geometry belongs to the streamed world, so inactive roofs are cached as well.
    public sealed class TunnelRideFilm : MonoBehaviour
    {
        readonly List<Renderer> roofs = new();
        VideoPlayer film;
        bool inside, attempted;
        float nextSurvey, deadline;
        public bool Showing => film;

        public void BeginRide()
        {
            if (roofs.Count == 0)
            {
                foreach (var root in gameObject.scene.GetRootGameObjects())
                {
                    if (root.name != "Meridional Ridge Tunnel" && root.name != "Glass Meridian Integration" &&
                        root.name != "Cinder Exchange District") continue;
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        string parent = r.transform.parent ? r.transform.parent.name : "";
                        if ((parent == "Meridional Ridge Tunnel" && r.name == "Tunnel ceiling") ||
                            (parent == "Kiln Service Tunnel" && r.name == "Active utility deck") ||
                            (parent == "Sinter Freight Tunnel" && r.name == "Utility deck roof"))
                            roofs.Add(r);
                    }
                }
            }
            inside = UnderRoof();
            attempted = false;
            nextSurvey = 0;
        }

        bool UnderRoof()
        {
            Vector3 p = transform.position;
            foreach (var roof in roofs)
            {
                if (!roof || !roof.gameObject.activeInHierarchy) continue;
                var b = roof.bounds;
                if (p.y < b.min.y && p.y >= b.min.y - 7f && p.x >= b.min.x && p.x <= b.max.x &&
                    p.z >= b.min.z && p.z <= b.max.z) return true;
            }
            return false;
        }

        public bool HoldBike(Transform passenger)
        {
            if (film) return true;
            if (attempted || Time.time < nextSurvey) return false;
            nextSurvey = Time.time + .09f;
            bool now = UnderRoof();
            bool entered = now && !inside;
            inside = now;
            if (!entered || !passenger) return false;
            var main = CompanionBedSleep.CommandOwner;
            if (main && main.transform != passenger) return false;
            attempted = true;
            film = gameObject.AddComponent<VideoPlayer>();
            film.playOnAwake = false;
            film.isLooping = false;
            film.renderMode = VideoRenderMode.APIOnly;
            film.audioOutputMode = VideoAudioOutputMode.Direct;
            film.url = Application.streamingAssetsPath + "/Homecoming/TunnelRide.mp4";
            film.prepareCompleted += Ready;
            film.loopPointReached += Complete;
            film.errorReceived += Failed;
            deadline = Time.realtimeSinceStartup + 6f;
            film.Prepare();
            return true;
        }

        void Ready(VideoPlayer player)
        {
            deadline = Time.realtimeSinceStartup + (float)player.length + 4f;
            player.Play();
        }

        void Complete(VideoPlayer player) => EndRide();
        void Failed(VideoPlayer player,string error) => EndRide();

        void Update()
        {
            if (film && (Time.realtimeSinceStartup > deadline || Keyboard.current?.enterKey.wasPressedThisFrame == true ||
                Gamepad.current?.startButton.wasPressedThisFrame == true)) EndRide();
        }

        void OnGUI()
        {
            if (!film || !film.texture) return;
            GUI.depth = -10000;
            var screen = new Rect(0,0,Screen.width,Screen.height);
            GUI.DrawTexture(screen,Texture2D.blackTexture);
            GUI.DrawTexture(screen,film.texture,ScaleMode.ScaleToFit);
        }

        public void EndRide()
        {
            if (!film) return;
            film.prepareCompleted -= Ready;
            film.loopPointReached -= Complete;
            film.errorReceived -= Failed;
            film.Stop();
            Destroy(film);
            film = null;
        }

        void OnDisable() => EndRide();
    }
}
