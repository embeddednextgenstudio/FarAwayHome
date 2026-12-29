using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public static class GameMusic
    {
        const string MusicPreference = "FAH.MusicEnabled";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(MusicPreference, 0) != 0;
            set
            {
                PlayerPrefs.SetInt(MusicPreference, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }

    [DisallowMultipleComponent]
    internal sealed class MarsScore : MonoBehaviour
    {
        internal static bool MusicEnabled => GameMusic.Enabled;

        internal enum Cue { Exploration, Meridian, Approach, Combat, Reinforcements, Transit, Dogfight,
            DogfightPressure, DogfightFinal, Victory, Defeat, Aftermath, Roadside }

        const float WorldVolume = .14f;
        const float CombatVolume = .24f;
        const float FadeSeconds = 1.35f;
        readonly AudioSource[] decks = new AudioSource[2];
        FreeRoamSession session;
        MarsInvasion invasion;
        GameObject library;
        Cue current;
        bool hasCue;
        int lead;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterSceneScore()
        {
            SceneManager.sceneLoaded -= ReplaceSceneScore;
            SceneManager.sceneLoaded += ReplaceSceneScore;
        }

        static void ReplaceSceneScore(Scene scene, LoadSceneMode mode)
        {
            // Orbital Prison manages its own score and music preference.
            if (scene.name == "OrbitalPrison") return;
            bool world = scene.name == "Main_Scene";
            bool arcade = scene.name == "Arcade_Level" || scene.name == "Space_Shooter_Arcade_Game";
            if (MusicEnabled && !world && !arcade) return;
            var library = MusicEnabled ? Resources.Load<GameObject>("WorldAdditions/mars-score-library") : null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
                {
                    if (!source.clip) continue;
                    Cue? cue = source.clip.name switch
                    {
                        "Far Away Home Tension" when world => Cue.Approach,
                        "SCIFI_Music_Awat" when world => Cue.Meridian,
                        "Safe_area_Loop" when world => Cue.Roadside,
                        "03_Neon_District_Full" when world && source.name == "Radio" => Cue.Meridian,
                        "Main_Level_Music_Made_By_Awat" when world || arcade => Cue.Combat,
                        "BeepBox-Song" when arcade => Cue.Dogfight,
                        _ => null
                    };
                    if (!MusicEnabled)
                    {
                        if (cue.HasValue || IsStandaloneMusic(source.clip.name))
                        {
                            source.playOnAwake = false;
                            source.mute = true;
                            source.Stop();
                        }
                        continue;
                    }
                    if (world && source.clip.name == "Reboot My Heart Song")
                    {
                        source.volume = Mathf.Min(source.volume, .20f);
                        continue;
                    }
                    if (!library || !cue.HasValue || IsMediaSource(source.transform)) continue;
                    // The runtime score owns non-positional music in the main world.
                    if (world && source.spatialBlend <= .01f)
                    {
                        source.playOnAwake = false;
                        source.Stop();
                        continue;
                    }
                    var replacement = library.transform.Find(cue.Value.ToString())?.GetComponent<AudioSource>()?.clip;
                    if (!replacement) continue;
                    bool playing = source.isPlaying;
                    if (playing) source.Stop();
                    source.clip = replacement;
                    if (playing) source.Play();
                }
        }

        static bool IsStandaloneMusic(string clipName) =>
            clipName is "Far Away Home Tension" or "SCIFI_Music_Awat" or "Safe_area_Loop" or
                "03_Neon_District_Full" or "Main_Level_Music_Made_By_Awat" or "BeepBox-Song" or
                "Reboot My Heart Song" or "Happy_Beat_Awat" or "Universe Music" or "Battle Music" or
                "Royalty Free Sci-Fi Synth - The Visitor Copyright Safe Music - White Bat Audio (128k)";

        static bool IsMediaSource(Transform source)
        {
            for (Transform node = source; node; node = node.parent)
            {
                string name = node.name.ToLowerInvariant();
                if (name.Contains("disco") || name.Contains("dance") || name.Contains("nightclub") ||
                    name.Contains("neondisco") || name.Contains("ion veil") || name.Contains("red shift") ||
                    name.Contains("television") || name.Contains("cinema") || name.Contains("concert") ||
                    name == "tv" || name.StartsWith("tv ") || name.EndsWith(" tv"))
                    return true;
            }
            return false;
        }


        internal static void Install(FreeRoamSession session)
        {
            var library = Resources.Load<GameObject>("WorldAdditions/mars-score-library");
            if (!library || session.TryGetComponent<MarsScore>(out _)) return;
            var score = session.gameObject.AddComponent<MarsScore>();
            score.session = session;
            score.invasion = session.GetComponent<MarsInvasion>();
            score.library = library;
            for (int i = 0; i < score.decks.Length; i++)
                score.GetOrCreateDeck(i);
        }

        AudioSource GetOrCreateDeck(int index)
        {
            if (decks[index]) return decks[index];
            var channel = new GameObject("Score playback " + (index + 1));
            channel.transform.SetParent(transform, false);
            var deck = channel.AddComponent<AudioSource>();
            deck.playOnAwake = false;
            deck.spatialBlend = 0f;
            deck.volume = 0f;
            return decks[index] = deck;
        }

        void Update()
        {
            if (!session || !session.Player || !library) return;
            if (!MusicEnabled || MarsSandboard.Riding || CarrierViewport.Active || OrbitalPrisonWalkthrough.CampaignTransportActive)
            {
                if (hasCue)
                {
                    foreach (var deck in decks)
                        if (deck) { deck.Stop(); deck.volume = 0f; }
                    hasCue = false;
                }
                return;
            }
            var cue = DecideCue();
            if (!hasCue || cue != current || !decks[lead]) Switch(cue);

            float baseVolume = current == Cue.Meridian || current == Cue.Exploration || current == Cue.Roadside
                ? WorldVolume : CombatVolume;
            if (invasion && invasion.HasScoreDialogue) baseVolume *= .45f;
            if (Time.timeScale <= 0f) baseVolume *= .56f;
            float speed = Time.unscaledDeltaTime / FadeSeconds;
            for (int i = 0; i < decks.Length; i++)
            {
                var deck = decks[i];
                if (!deck) continue;
                bool dominant = hasCue && i == lead;
                deck.volume = Mathf.MoveTowards(deck.volume, dominant ? baseVolume : 0f, speed * CombatVolume);
                if (!dominant && deck.volume <= .001f && deck.isPlaying) deck.Stop();
            }
        }

        Cue DecideCue()
        {
            if (invasion && invasion.TryGetScoreCue(out var cue)) return cue;
            if (MoonMission.AirCombat) return Cue.Dogfight;
            if (session.Player.InCombat && !MoonMission.InFlight) return Cue.Combat;
            if (session.Campaign && session.Campaign.InPrison) return Cue.Approach;
            var center = session.Player.gameObject.activeInHierarchy || !Camera.main
                ? session.Player.transform.position : Camera.main.transform.position;
            var city = new Vector2(center.x - 1040f, center.z);
            return city.sqrMagnitude < 345f * 345f ? Cue.Meridian : Cue.Exploration;
        }

        void Switch(Cue cue)
        {
            var entry = library.transform.Find(cue.ToString());
            var source = entry ? entry.GetComponent<AudioSource>() : null;
            if (!source || !source.clip)
            {
                current = cue;
                hasCue = true;
                return;
            }

            int next = hasCue ? 1 - lead : lead;
            var target = GetOrCreateDeck(next);
            target.Stop();
            target.clip = source.clip;
            target.loop = source.loop;
            target.outputAudioMixerGroup = source.outputAudioMixerGroup;
            target.volume = 0;
            target.Play();
            lead = next;
            current = cue;
            hasCue = true;
        }
    }
}
