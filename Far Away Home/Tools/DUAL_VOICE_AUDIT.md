# Dual voice audit

Baseline main: 33c3115c92423e8b24c66a57d4589a9f9896e8aa. PRs 223 and 224 were already merged before this audit. No audio generated or changed.

## Remote inventory
- Assets/Resources/MaximeVoice: 17 hashed WAVs plus phoneme profile; preserve all.
- Assets/Resources/MaximVoice and InvasionDialogue: not found on remote main; local files may differ.
- Assets/Audio/Dialogue/Rosey: four Reply to MP3s (Is this place safe, Take some rest, do you have any advise, how are you), Rosey Clone Sample.wav, Rosey_JetSki_Invitation.wav. README identifies clone sample as combined 25.8-second sample, not a confirmed two-speaker dialogue. Preserve all. Four original clips assigned by filename, not transcribed.
- Rosey/Expansion100 and Gameplay100: 100 audio files each. Do not relabel these as Maxime without speaker verification.

Binary audio cannot be auditioned through the GitHub text connector. No two-speaker clip is confirmed by this inventory. In Unity, inspect each Maxime dialogue profile's OpeningVoice, PlayerVoice, CompanionVoice and mission fallback references; listen to each unique clip and record speaker(s), exact transcript, GUID and assigned slot. Flag mixed clips for separate replacements only after approval. Keep original GUIDs and files.

## Validation gates (not executed)
1. Compile latest main plus this branch in Unity; inspect Console for errors.
2. Export manifests only; verify exact text and hashes. Do not run generator until approved.
3. Test direct conversation: player then companion, mouth moves only on companion audio.
4. Test phone calls, mission dialogue and messenger; no overlapping audio, no playback after leaving chat, missing clips fall back safely.
5. Check existing Maxime WAVs and meta GUIDs unchanged. Confirm new Adam path is separate.
6. Review PR mergeability and test results before any merge.
