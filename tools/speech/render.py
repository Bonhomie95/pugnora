"""Build offline Unity dialogue assets using local Kokoro-82M weights and English voices.
Use Python 3.12 with kokoro, soundfile, torch and en_core_web_sm installed.
"""
import os
from pathlib import Path
import numpy as np
import soundfile as sf
import torch
from kokoro import KPipeline

root = Path(__file__).resolve().parents[2] / 'game/Assets/Resources/Commentary'
root.mkdir(exist_ok=True)
torch.set_num_threads(4)
torch.manual_seed(42)
pipeline = KPipeline(lang_code='a', repo_id='hexgrad/Kokoro-82M', device='cpu')
voices = {'pa': ('am_onyx', .96), 'mic': ('am_michael', 1.04),
          'ref': ('am_fenrir', 1.12), 'coach': ('bm_george', 1.04)}
for filename, text in (s.split('|') for s in (root.parent / 'Broadcast.txt').read_text().splitlines() if s):
    path = root / (filename + '.wav')
    if path.exists() and not os.getenv('REBUILD'):
        continue
    voice, speed = voices[filename.split('_')[0]]
    samples = np.concatenate([r.audio.numpy() for r in pipeline(text,voice=voice,speed=speed)])
    # Leave a short pad. Counts should land on the referee's gesture.
    i = np.where(abs(samples) > .007)[0]
    samples = samples[max(0,i[0]-900):i[-1]+1800]
    samples *= min(.88 / np.max(abs(samples)), .125 / np.sqrt(np.mean(samples**2)))
    sf.write(path,samples,24000)
    print(filename, round(len(samples)/24000,2), flush=True)
