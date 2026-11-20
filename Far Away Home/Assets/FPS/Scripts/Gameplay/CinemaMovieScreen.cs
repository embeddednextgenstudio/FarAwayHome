using UnityEngine;
using UnityEngine.Video;

namespace FarAwayHome.Gameplay
{
    // A real world-space projection: the existing room, seating and photo mode remain active.
    public sealed class CinemaMovieScreen : MonoBehaviour
    {
        CinemaProgramme programme;
        VideoPlayer player;
        AudioSource speaker;
        RenderTexture texture;
        Material material;
        GameObject projection;
        Renderer placeholder;
        string originalText;
        TextMesh titleText;
        bool visiting, paused, failed;
        static CinemaMovieScreen screening;
        public static bool IsScreening => screening;
        bool labelActive;
        Canvas[] hud;
        bool[] hudStates;
        Renderer backdrop;
        MaterialPropertyBlock originalBackdrop;

        public bool HasScreen => projection;
        public Vector3 ScreenCenter => projection ? projection.transform.position : transform.position;
        public string Caption => failed ? "Cinema · Film unavailable" :
            "Cinema · " + (programme ? programme.Title : "No film scheduled") +
            (visiting && player && !player.isPrepared ? " · Preparing" : "");

        public void Configure(LeisureVenue venue)
        {
            if (player) return;
            programme = Resources.Load<CinemaProgramme>("CinemaProgramme");
            if (!programme || !programme.Movie || !venue.transform.parent) return;
            var screen = venue.transform.parent.Find("Projection screen");
            if (!screen || !screen.TryGetComponent<Renderer>(out var surface)) return;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Unlit/Texture");
            if (!shader) return;
            backdrop = surface;
            originalBackdrop = new MaterialPropertyBlock();
            backdrop.GetPropertyBlock(originalBackdrop);
            var black = new MaterialPropertyBlock();
            backdrop.GetPropertyBlock(black);
            black.SetColor("_BaseColor", Color.black);
            black.SetColor("_Color", Color.black);
            black.SetColor("_EmissionColor", Color.black);
            backdrop.SetPropertyBlock(black);

            texture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32)
                { name = "Cinema movie projection", filterMode = FilterMode.Bilinear };
            texture.Create();
            material = new Material(shader) { name = "Cinema movie — runtime", mainTexture = texture };
            projection = GameObject.CreatePrimitive(PrimitiveType.Quad);
            projection.name = "Snack Attack — cinema projection";
            projection.transform.SetParent(screen, false);
            // Existing screen is a shallow cube. Put a correctly proportioned image on its front.
            projection.transform.localPosition = new Vector3(0, 0, -.51f);
            projection.transform.localRotation = Quaternion.identity;
            var scale = screen.lossyScale;
            float height = surface.bounds.size.y * .985f;
            float width = Mathf.Min(surface.bounds.size.x * .985f, height * 16f / 9f);
            projection.transform.localScale = new Vector3(width / Mathf.Abs(scale.x),
                width * 9f / 16f / Mathf.Abs(scale.y), 1f);
            Destroy(projection.GetComponent<Collider>());
            var renderer = projection.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;

            var label = venue.transform.parent.Find("NO FILM SCHEDULED");
            if (label)
            {
                placeholder = label.GetComponent<Renderer>();
                titleText = label.GetComponent<TextMesh>();
                if (titleText) { originalText = titleText.text; titleText.text = programme.Title.ToUpperInvariant(); }
            }
            speaker = projection.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1f;
            speaker.rolloffMode = AudioRolloffMode.Linear;
            speaker.minDistance = 8f;
            speaker.maxDistance = 18f;
            speaker.volume = .75f;
            player = projection.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = true;
            player.waitForFirstFrame = true;
            player.skipOnDrop = true;
            player.source = VideoSource.VideoClip;
            player.clip = programme.Movie;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = texture;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, speaker);
            player.prepareCompleted += Prepared;
            player.errorReceived += Error;
        }

        public void BeginScreening()
        {
            if (!player) return;
            visiting = true; paused = failed = false;
            screening = this;
            if (placeholder) { labelActive = placeholder.gameObject.activeSelf; placeholder.gameObject.SetActive(false); }
            hud = FindObjectsByType<Canvas>(); hudStates = new bool[hud.Length];
            for (int i = 0; i < hud.Length; i++)
            {
                hudStates[i] = hud[i].enabled;
                if (hud[i].renderMode != RenderMode.WorldSpace) hud[i].enabled = false;
            }
            projection.GetComponent<Renderer>().enabled = false;
            player.Prepare();
        }

        void Prepared(VideoPlayer source)
        {
            if (!visiting) return;
            projection.GetComponent<Renderer>().enabled = true;
            source.Play();
        }

        void Error(VideoPlayer source, string message)
        {
            failed = true;
            Debug.LogWarning("Cinema could not play " + programme.Title + ": " + message, this);
            EndScreening();
        }

        void Update()
        {
            if (!visiting || !player || !player.isPrepared) return;
            if (Time.timeScale <= 0f && player.isPlaying) { player.Pause(); paused = true; }
            else if (Time.timeScale > 0f && paused) { paused = false; player.Play(); }
        }

        public void EndScreening()
        {
            if (!visiting) return;
            visiting = paused = false;
            if (screening == this) screening = null;
            if (player) player.Stop();
            if (speaker) speaker.Stop();
            if (projection) projection.GetComponent<Renderer>().enabled = false;
            if (placeholder) placeholder.gameObject.SetActive(labelActive);
            if (hud != null) for (int i = 0; i < hud.Length; i++) if (hud[i]) hud[i].enabled = hudStates[i];
            hud = null;
        }

        void OnDisable() => EndScreening();
        void OnDestroy()
        {
            if (player) { player.prepareCompleted -= Prepared; player.errorReceived -= Error; }
            if (titleText) titleText.text = originalText;
            if (backdrop && originalBackdrop != null) backdrop.SetPropertyBlock(originalBackdrop);
            if (projection) Destroy(projection);
            if (material) Destroy(material);
            if (texture) { texture.Release(); Destroy(texture); }
        }
    }
}
