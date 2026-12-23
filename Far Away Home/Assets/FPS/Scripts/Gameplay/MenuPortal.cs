using System.Collections;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Portal Core transitions: the menu unfolds from a ring and is swallowed by a black hole on close.
    public sealed class MenuPortal : MonoBehaviour
    {
        const float OpenTime = 0.28f, CloseTime = 0.45f;
        static MenuPortal instance;
        static float openedAt = -9f, closedAt = -9f;
        static int drawnFrame = -10, capturedFrame = -10;
        static Rect area;
        RenderTexture snapshot;
        Texture2D dot, disc;
        AudioSource speaker;
        AudioClip hum, thump;
        const float SoundVolume = 0.55f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var host = new GameObject("Menu portal");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<MenuPortal>();
        }

        public static void Open()
        {
            openedAt = Time.unscaledTime;
            closedAt = -9f;
            if (instance) instance.Play(instance.hum);
        }

        public static void Close()
        {
            // Only swallow a picture that was taken a moment ago.
            if (Time.frameCount - capturedFrame <= 3) closedAt = Time.unscaledTime;
            if (instance) instance.Play(instance.thump);
        }

        // Called while the menu draws, with its rectangle in screen pixels.
        public static Matrix4x4 Unfold(Rect screenArea, Matrix4x4 matrix)
        {
            area = screenArea;
            drawnFrame = Time.frameCount;
            float t = (Time.unscaledTime - openedAt) / OpenTime;
            if (t >= 1f) return matrix;
            t = Mathf.Clamp01(t);
            float back = t - 1f;
            float size = 1f + 2.2f * back * back * back + 1.2f * back * back; // slight overshoot
            var centre = new Vector3(screenArea.center.x, screenArea.center.y, 0f);
            return Matrix4x4.Translate(centre) * Matrix4x4.Scale(Vector3.one * Mathf.Max(0.02f, size)) *
                   Matrix4x4.Translate(-centre) * matrix;
        }

        void Start()
        {
            dot = Circle(32, false);
            disc = Circle(128, true);
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0f;
            speaker.ignoreListenerPause = true; // menus can pause the game
            hum = Synth("Portal open", 0.45f, false);
            thump = Synth("Black hole close", 0.75f, true);
            StartCoroutine(Capture());
        }

        static Texture2D Circle(int size, bool solid)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - half, y - half).magnitude / half;
                    float alpha = solid ? Mathf.Clamp01((1f - d) * 8f) : Mathf.Pow(Mathf.Clamp01(1f - d), 1.5f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            texture.Apply();
            return texture;
        }

        void Play(AudioClip clip)
        {
            if (!speaker || !clip) return;
            speaker.Stop();
            speaker.PlayOneShot(clip, SoundVolume);
        }

        // Open: a rising, shimmering hum. Close: a falling suck into a deep thump.
        static AudioClip Synth(string name, float seconds, bool closing)
        {
            const int rate = 44100;
            var samples = new float[(int)(rate * seconds)];
            var noise = new System.Random(7);
            float phase = 0f, smooth = 0f, hit = CloseTime * 0.85f;
            for (int i = 0; i < samples.Length; i++)
            {
                float time = i / (float)rate, t = i / (float)samples.Length;
                smooth += ((float)(noise.NextDouble() * 2 - 1) - smooth) * 0.08f;
                float value;
                if (!closing)
                {
                    phase += Mathf.Lerp(140f, 720f, t * t) / rate * Mathf.PI * 2f;
                    float shimmer = 0.75f + 0.25f * Mathf.Sin(time * 190f);
                    value = (Mathf.Sin(phase) * 0.5f + Mathf.Sin(phase * 1.503f) * 0.2f + smooth * 0.6f) * shimmer;
                    value *= Mathf.Sin(t * Mathf.PI);
                }
                else if (time < hit)
                {
                    float k = time / hit;
                    phase += Mathf.Lerp(600f, 70f, k) / rate * Mathf.PI * 2f;
                    value = (Mathf.Sin(phase) * 0.35f + smooth * 1.2f) * k * k;
                }
                else
                {
                    float after = time - hit;
                    phase += Mathf.Lerp(85f, 38f, Mathf.Clamp01(after * 4f)) / rate * Mathf.PI * 2f;
                    value = (Mathf.Sin(phase) * 0.95f + smooth * 0.3f * Mathf.Exp(-after * 30f)) * Mathf.Exp(-after * 9f);
                }
                // Short fades at both ends prevent clicks.
                float edge = Mathf.Min(1f, Mathf.Min(time, seconds - time) / 0.008f);
                samples[i] = Mathf.Clamp(value, -1f, 1f) * edge;
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // Keeps the latest picture of the open menu.
        IEnumerator Capture()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                if (drawnFrame != Time.frameCount || Time.unscaledTime - openedAt < OpenTime) continue;
                if (!snapshot || snapshot.width != Screen.width || snapshot.height != Screen.height)
                {
                    if (snapshot) snapshot.Release();
                    snapshot = new RenderTexture(Screen.width, Screen.height, 0);
                }
                ScreenCapture.CaptureScreenshotIntoRenderTexture(snapshot);
                capturedFrame = Time.frameCount;
            }
        }

        void Paint(Texture2D texture, Vector2 centre, float size, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size), texture);
        }

        void Swirl(Vector2 centre, float radius, float strength, float spin)
        {
            var hot = new Color(1f, 0.55f, 0.15f);
            var cool = new Color(0.25f, 0.95f, 1f);
            for (int i = 0; i < 90; i++)
            {
                float arm = i % 3, along = i / 90f;
                float angle = arm * Mathf.PI * 2f / 3f + along * 5f + Time.unscaledTime * spin;
                float distance = radius * (0.75f + along * 0.55f);
                var point = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.82f) * distance;
                Color color = Color.Lerp(cool, hot, along);
                color.a = strength * (1f - along * 0.7f);
                Paint(dot, point, radius * 0.2f * (1f - along * 0.6f), color);
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float opening = (Time.unscaledTime - openedAt) / OpenTime;
            float closing = (Time.unscaledTime - closedAt) / CloseTime;
            bool showOpen = opening >= 0f && opening < 1f, showClose = closing >= 0f && closing < 1f;
            if (!showOpen && !showClose) return;

            GUI.depth = -200;
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            var centre = showClose || area.width > 0f ? area.center : new Vector2(Screen.width, Screen.height) * 0.5f;
            float unit = Screen.height;

            if (showOpen)
                Swirl(centre, unit * Mathf.Lerp(0.03f, 0.6f, opening), 1f - opening, 9f);
            else if (snapshot)
            {
                float hole = unit * 0.11f * Mathf.Sin(Mathf.Clamp01(closing * 1.1f) * Mathf.PI);
                Swirl(centre, hole * 1.7f, 1f - closing * closing, 14f);

                // The menu spirals in: it spins faster and stretches thin as it shrinks.
                float pull = closing * closing;
                float size = 1f - pull;
                GUIUtility.RotateAroundPivot(pull * 540f, centre);
                GUIUtility.ScaleAroundPivot(new Vector2(size, size * Mathf.Lerp(1f, 0.55f, closing)), centre);
                float u = area.x / Screen.width, w = area.width / Screen.width, h = area.height / Screen.height;
                var uv = SystemInfo.graphicsUVStartsAtTop
                    ? new Rect(u, area.yMax / Screen.height, w, -h)
                    : new Rect(u, 1f - area.yMax / Screen.height, w, h);
                GUI.color = new Color(1f, 1f, 1f, 1f - pull * 0.5f);
                GUI.DrawTextureWithTexCoords(area, snapshot, uv);
                GUI.matrix = Matrix4x4.identity;

                Paint(disc, centre, hole, Color.black);
                float flash = Mathf.Clamp01((closing - 0.82f) / 0.18f);
                if (flash > 0f) Paint(dot, centre, unit * 0.35f * flash, new Color(0.7f, 1f, 1f, 1f - flash));
            }

            GUI.matrix = matrix;
            GUI.color = color;
        }
    }
}
