# Rosey 100-line expansion

Generated 100 original lines with the existing authorized Rosey voice in HeyGen. Total measured duration: 484.241 seconds. All 100 returned audio references are distinct.

Ten new topics each contain one opening and nine voiced replies. Five existing topics are preserved. Player dialogue remains text unless a separate player voice is provided. The script manifest and word timings are retained in manifest.json.

Checks: all 100 WAVs imported with matching durations and non-silent PCM; all 100 service timing texts match submitted scripts after punctuation normalization. The quietest clip had a measured peak RMS of 0.400. Runtime Rosey loaded 15 topics, nine replies in each expansion topic, and the configured jaw/lip rig. Representative opening/reply playback is tested in Unity. Not every full recording has been listened to; these are automated audio/content checks plus representative in-game checks.

Audio is mono 44.1 kHz, loaded on demand. Lip sync is the existing audio-driven jaw and lip animation, not phoneme-authored facial capture.

Dressed Rosey is available in normal and developer mode. Undressed Rosey remains developer-only. Both are playable companions.

To browse: talk to Rosey using Q / D-pad Up, select Talk, then use arrows/stick or the page buttons. To replace audio: edit Assets/Audio/Dialogue/Rosey/Rosey Dialogue.asset outside Play Mode.
