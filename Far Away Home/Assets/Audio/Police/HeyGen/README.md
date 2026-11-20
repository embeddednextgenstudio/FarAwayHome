# HeyGen police voice

The police now prefer a separate HeyGen voice profile. The original VoiceGPT audio and profile remain intact.

- Voice: **Trevin — Direct & Inspiring**, male, US English, public HeyGen catalog voice.
- Twelve recordings, using the same scripts as the VoiceGPT experiment.
- Total service duration: **27.30 seconds**.
- Original output preserved as mono, 44.1 kHz, 16-bit PCM WAV; no speed or pitch adjustment.
- Active profile: `Assets/Resources/PoliceVoiceHeyGen.asset`.
- Original backup profile: `Assets/Resources/PoliceVoiceGPT.asset`.
- Runtime police load the HeyGen profile first and fall back to VoiceGPT if it is absent. Explicitly assigned per-officer profiles remain respected.
- Reinstall menu: **Tools > Far Away Home > Audio > Install HeyGen Police Voices**.

`manifest.json` records the catalog voice ID, exact scripts, returned word timings, durations, and audio URLs. The model was selected by the service; no specific model was requested. This uses an existing public voice, not a clone or a newly designed voice.

## Verification

All twelve generations succeeded. Returned word transcripts match the scripts after punctuation normalization. The installer checks clip durations and non-silent, readable waveform data. All twelve active references point to the HeyGen folder; all twelve original references still point to the VoiceGPT folder. Unity compilation passed. In Main_Scene Play Mode, all ten spawned police loaded the HeyGen profile. A warning clip played successfully through PoliceOfficerVoice with matching subtitle text. No player teleport, health change, or hostility change was required for this playback check.

The full recordings have not received an exhaustive listening review. Compare the new clips with the preserved VoiceGPT originals before judging final delivery. Public catalog provenance is recorded for future licensing review; voice selection does not constitute a guarantee against rights claims.
