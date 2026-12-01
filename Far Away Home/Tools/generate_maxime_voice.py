"""Run from the Unity project directory after Prepare Maxime Voice.
Install: py -3.11 -m pip install kokoro soundfile
Kokoro downloads model weights on first use; subsequent gameplay is offline.
"""
from pathlib import Path
import hashlib
import numpy as np
import soundfile as sf
from kokoro import KPipeline

root = Path(__file__).resolve().parents[1]
pipeline = None
for character, voice, speed in [("Maxime", "af_heart", 0.94), ("Maxim", "am_michael", 1.0)]:
    manifest = root / (character + "VoiceLines.txt")
    if not manifest.exists():
        print("Missing manifest:", manifest)
        continue
    out = root / "Assets/Resources" / ("MaximVoiceMichael" if character == "Maxim" else "MaximeVoice")
    out.mkdir(parents=True, exist_ok=True)
    for line in dict.fromkeys(s.strip() for s in manifest.read_text(encoding="utf-8-sig").splitlines() if s.strip()):
        dest = out / (hashlib.sha256(line.encode("utf-8")).hexdigest() + ".wav")
        if dest.exists():
            continue
        if pipeline is None:
            pipeline = KPipeline(lang_code="a")
        parts = [np.asarray(audio) for _, _, audio in pipeline(line, voice=voice, speed=speed) if audio is not None]
        if not parts:
            print("No audio:", line)
            continue
        sf.write(dest, np.concatenate(parts), 24000, subtype="PCM_16")
        print(character + " Generated:", line)
manifest = root / "CampfireVoiceLines.txt"
voices = {1: "am_fenrir", 2: "af_bella", 3: "am_puck", 4: "af_nicole"}
if manifest.exists():
    for row in manifest.read_text(encoding="utf-8-sig").splitlines():
        if not row.strip():
            continue
        slot, line = row.split("\t", 1)
        out = root / "Assets/Resources/CampfireVoiceV2" / slot
        out.mkdir(parents=True, exist_ok=True)
        dest = out / (hashlib.sha256(line.encode("utf-8")).hexdigest() + ".wav")
        if dest.exists():
            continue
        if pipeline is None:
            pipeline = KPipeline(lang_code="a")
        parts = [np.asarray(audio) for _, _, audio in pipeline(line, voice=voices[int(slot)], speed=0.96) if audio is not None]
        if parts:
            sf.write(dest, np.concatenate(parts), 24000, subtype="PCM_16")
            print("Campfire guest " + slot + " Generated:", line)
print("Done. Return to Unity to import the WAV files.")
