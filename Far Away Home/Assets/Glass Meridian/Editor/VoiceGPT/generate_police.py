"""Bake a small voice experiment with the imported VoiceGPT engine, outside Play Mode."""
import argparse
import json
import os
import time
import sys
from pathlib import Path
sys.stdout.reconfigure(encoding='utf-8', errors='replace')
sys.stderr.reconfigure(encoding='utf-8', errors='replace')

parser = argparse.ArgumentParser()
parser.add_argument('--project', required=True)
parser.add_argument('--output', required=True)
parser.add_argument('--lines', required=True)
parser.add_argument('--voice', default='Royce')
args = parser.parse_args()
project = Path(args.project)
output = Path(args.output)
output.mkdir(parents=True, exist_ok=True)
os.environ.setdefault('NLTK_DATA', str(output / 'nltk_data'))
os.environ.setdefault('HF_HOME', str(output / 'hf_cache'))
import nltk
_download = nltk.download
def project_download(resource, *positional, **options):
    if resource in ('punkt', 'punkt_tab'):
        try:
            nltk.data.find('tokenizers/' + resource)
            return True
        except LookupError:
            pass
    options.setdefault('download_dir', os.environ['NLTK_DATA'])
    return _download(resource, *positional, **options)
nltk.download = project_download
for resource in ('punkt', 'punkt_tab'):
    nltk.download(resource, download_dir=os.environ['NLTK_DATA'], quiet=True, raise_on_error=True)
import numpy as np
import scipy.io.wavfile
import torch
torch.set_num_threads(4)
from vgpt import tts

models = project / 'Assets/VoiceGPT/Models'
reference = project / 'Assets/VoiceGPT/Voices/Preview Voices' / (args.voice + '.wav')
engine = tts.VGPT(str(models/'Model.pth'), str(models/'ModelConfig.yml'), str(models/'ASRModel.pth'), str(models/'ASRConfig.yml'), str(models/'F0Model.t7'), str(models/'BERTModel.t7'), str(models/'BERTConfig.yml'))
style = engine.compute_style(str(reference))
lines = json.loads(Path(args.lines).read_text(encoding='utf8'))
manifest = {'engine':'VoiceGPT vgpt 0.1.6', 'voice':args.voice, 'device':engine.device, 'sampleRate':24000, 'alpha':0.3, 'beta':0.7, 'diffusionSteps':5, 'lines':[]}
for i, line in enumerate(lines):
    torch.manual_seed(17+i)
    start = time.perf_counter()
    wave = np.asarray(engine.inference(line['text'], target_voice_path=str(reference), ref_s=style, alpha=.3, beta=.7, diffusion_steps=5), dtype=np.float32)
    if len(wave)<2400 or not np.isfinite(wave).all() or np.max(np.abs(wave))<.001:
        raise RuntimeError('Invalid generated audio: '+line['id'])
    peak = float(np.max(np.abs(wave)))
    # Cap the peak without changing speed or pitch. Keep gains conservative.
    gain = min(1.4, .92 / peak)
    pcm = (np.clip(wave*gain, -1, 1)*32767).astype(np.int16)
    scipy.io.wavfile.write(str(output/(line['id']+'.wav')), 24000, pcm)
    entry = dict(line, duration=len(wave)/24000, generationSeconds=time.perf_counter()-start, peak=peak, gain=gain)
    manifest['lines'].append(entry)
    (output/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
    print('GENERATED', line['id'], round(entry['duration'],2), 'seconds', flush=True)
print('COMPLETE', len(lines), flush=True)
