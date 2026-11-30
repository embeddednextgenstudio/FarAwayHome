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
lines = (root / "MaximeVoiceLines.txt").read_text(encoding="utf-8-sig").splitlines()
out = root / "Assets/Resources/MaximeVoice"
out.mkdir(parents=True, exist_ok=True)
pipeline = KPipeline(lang_code="a")
for line in dict.fromkeys(s.strip() for s in lines if s.strip()):
    key = hashlib.sha256(line.encode("utf-8")).hexdigest()
    dest = out / (key + ".wav")
    if dest.exists():
        continue
    parts = [np.asarray(audio) for _, _, audio in pipeline(line, voice="af_heart", speed=0.94) if audio is not None]
    if not parts:
        print("No audio:", line)
        continue
    sf.write(dest, np.concatenate(parts), 24000, subtype="PCM_16")
    print("Generated:", line)
print("Done. Return to Unity to import the WAV files.")
