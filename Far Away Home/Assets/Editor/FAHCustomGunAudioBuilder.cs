#if UNITY_EDITOR
using System;
using System.IO;
using Unity.FPS.Game;
using UnityEditor;
using UnityEngine;

/// <summary>Produces original deterministic synthesized WAV gunshots and assigns them to generated weapon prefabs.</summary>
public sealed class FAHCustomGunAudioBuilder : EditorWindow
{
    const string Folder = "Assets/FAHGeneratedWeaponAudio";
    const string PrefabFolder = "Assets/FPS/Prefabs/Weapons/";
    static readonly string[] Names = { "AK74", "NeonHexaBlaster", "PulseRifle", "ViperSMG", "Thunderforge", "Railstorm", "OverdriveLMG", "NovaSidearm" };
    static readonly string[] Labels = { "AK74 Neon Rifle", "Hexa Plasma Cannon", "Pulse Rifle", "Viper SMG", "Thunderforge Shotgun", "Railstorm Sniper", "Overdrive LMG", "Nova Sidearm" };
    bool[] enabled = { true, true, true, true, true, true, true, true };
    bool assignToPrefabs = true;

    [MenuItem("Tools/Far Away Home/Weapons/Generate Original Gun Sounds")]
    static void Open() => GetWindow<FAHCustomGunAudioBuilder>("Original Gun Sounds");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Synthesizes eight original weapon shot WAVs using deterministic procedural audio. Preview each clip in the Project window. Existing imported sound files are not touched. Assigning updates only ShootSfx on selected generated weapon prefabs.", MessageType.Info);
        for (int i = 0; i < Names.Length; i++)
            enabled[i] = EditorGUILayout.ToggleLeft(Labels[i], enabled[i]);
        assignToPrefabs = EditorGUILayout.Toggle("Assign to Weapon Prefabs", assignToPrefabs);
        if (GUILayout.Button("Generate Selected WAV Sounds", GUILayout.Height(36))) Generate();
    }

    static float Envelope(float t, float attack, float decay)
    {
        return (1f - Mathf.Exp(-t / attack)) * Mathf.Exp(-t / decay);
    }

    static float HashNoise(int n, int seed)
    {
        unchecked
        {
            uint x = (uint)(n * 374761393 + seed * 668265263);
            x = (x ^ (x >> 13)) * 1274126177u;
            x ^= x >> 16;
            return (x / 4294967295f) * 2f - 1f;
        }
    }

    static float[] Synthesize(int index, int rate)
    {
        float[] durations = { .27f, .38f, .25f, .17f, .62f, .78f, .24f, .20f };
        float[] bass = { 115f, 72f, 185f, 240f, 65f, 52f, 90f, 300f };
        float[] pitchSweep = { 90f, 130f, 440f, 330f, 75f, 120f, 100f, 620f };
        float[] noiseAmount = { .72f, .38f, .32f, .55f, .92f, .85f, .78f, .24f };
        float[] decay = { .09f, .18f, .12f, .065f, .27f, .36f, .08f, .09f };
        int length = Mathf.CeilToInt(durations[index] * rate);
        float[] data = new float[length];
        float phase = 0f;
        float filteredNoise = 0f;
        for (int n = 0; n < length; n++)
        {
            float t = n / (float)rate;
            float freq = bass[index] + pitchSweep[index] * Mathf.Exp(-t * (index == 5 ? 13f : 30f));
            phase += 2f * Mathf.PI * freq / rate;
            float transient = Mathf.Exp(-t * 140f);
            float env = Envelope(t, .0012f, decay[index]);
            float white = HashNoise(n, index + 41);
            filteredNoise = filteredNoise * .68f + white * .32f;
            float grit = white * .55f + filteredNoise * .45f;
            float tone = Mathf.Sin(phase) + .22f * Mathf.Sin(phase * 2.03f);
            float value = env * (tone * (1f - noiseAmount[index]) + grit * noiseAmount[index]);
            value += transient * white * .3f;
            if (index == 1 || index == 6)
                value += .15f * Mathf.Sin(phase * 3f) * Mathf.Exp(-t * 18f);
            if (index == 5)
                value += .16f * Mathf.Sin(2f * Mathf.PI * 36f * t) * Mathf.Exp(-t * 5f);
            // Fade the end to avoid clicks, then soft-limit the signal.
            float fade = Mathf.Clamp01((durations[index] - t) / .025f);
            data[n] = (float)Math.Tanh(value * 1.5f) * fade * .68f;
        }
        return data;
    }

    static void WriteWav(string path, float[] samples, int sampleRate)
    {
        using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var writer = new BinaryWriter(stream))
        {
            int bytes = samples.Length * 2;
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + bytes);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(bytes);
            foreach (float sample in samples)
                writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * 32767f));
        }
    }

    void Generate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Gun Sounds", "Exit Play Mode first.", "OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "FAHGeneratedWeaponAudio");
        int created = 0, assigned = 0;
        string skipped = "";
        for (int i = 0; i < Names.Length; i++)
        {
            if (!enabled[i]) continue;
            try
            {
                string path = Folder + "/FAH_" + Names[i] + "_Shot.wav";
                // Explicitly regenerate only files created by this tool.
                WriteWav(path, Synthesize(i, 44100), 44100);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (!clip) throw new InvalidOperationException("WAV import failed: " + path);
                created++;
                if (!assignToPrefabs) continue;
                string prefabPath = PrefabFolder + "Weapon_" + Names[i] + ".prefab";
                if (!AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath))
                {
                    skipped += Names[i] + " prefab missing; ";
                    continue;
                }
                var root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    var weapon = root.GetComponent<WeaponController>();
                    if (!weapon) { skipped += Names[i] + " controller missing; "; continue; }
                    weapon.ShootSfx = clip;
                    weapon.UseContinuousShootSound = false;
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    assigned++;
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                skipped += Names[i] + ": " + ex.Message + "; ";
            }
        }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Original Gun Sounds",
            "Generated " + created + " original WAV files and assigned " + assigned +
            " weapon prefabs. " + skipped +
            "\nTest loudness and timing in Play Mode. Existing Realistic_Gun_Sound_FX assets were not modified.", "OK");
    }
}
#endif
