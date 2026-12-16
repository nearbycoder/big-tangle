#!/usr/bin/env python3
"""
Mixes the sound of filmed clips and cuts them together.

    uv run --with numpy python tools/film.py sound build/film/clip.mp4        clip.mp4 + clip.csv -> clip.wav (the game's sounds, in step with the picture)
    uv run --with numpy python tools/film.py cut art/trailer.json             the whole trailer, see that file

The csv is written by the film camera in the game (Pilot.Film.cs): time, clip, volume, pitch, distance, side. A ~ marks a loop that went on.
"""
import csv, json, os, subprocess, sys
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); AUDIO = os.path.join(ROOT, "game/Assets/Resources/Audio"); SR = 48000
cache = {}


def load(name):
    if name not in cache:
        raw = subprocess.run(["ffmpeg", "-v", "error", "-i", os.path.join(AUDIO, name + ".ogg"), "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"], capture_output=True, check=True).stdout
        cache[name] = np.frombuffer(raw, np.float32).reshape(-1, 2)
    return cache[name]


def speed(x, rate, loop_to=0):
    """Plays at another pitch. rate can be a number, or a curve with one value per sample for loops."""
    if np.isscalar(rate): at = np.arange(int(len(x) / rate)) * rate
    else: at = np.cumsum(rate) % (len(x) - 1)
    i = at.astype(int); f = (at - i)[:, None]; j = np.minimum(i + 1, len(x) - 1); return x[np.minimum(i, len(x) - 1)] * (1 - f) + x[j] * f


def pan(side, dist): s = side * min(1, dist / 3) * 0.6; return np.array([np.cos((s + 1) * np.pi / 4), np.sin((s + 1) * np.pi / 4)]) * 1.2


def sound(clip):
    base = clip[:-4]; seconds = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", clip], capture_output=True, text=True).stdout); out = np.zeros((int((seconds + 4) * SR), 2), np.float32); loops = {}
    with open(base + ".csv") as f:
        for t, name, vol, pitch, dist, side in csv.reader(f):
            t, vol, pitch, dist, side = float(t), float(vol), float(pitch), float(dist), float(side); near = max(0.0, 1 - max(0, dist - 3) / 42)
            if name[0] == "~": loops.setdefault(name[1:], []).append((t, vol * near, pitch)); continue
            x = speed(load(name), max(0.05, pitch)) * (vol * near) * pan(side, dist); a = int(t * SR); n = min(len(x), len(out) - a)
            if n > 0: out[a:a + n] += x[:n]
    for name, keys in loops.items():
        keys = np.array(keys); t = np.arange(len(out)) / SR; on = np.interp(t, keys[:, 0], keys[:, 1]); gap = np.abs(keys[np.clip(np.searchsorted(keys[:, 0], t), 0, len(keys) - 1), 0] - t) > 0.1; on[gap | (t < keys[0, 0]) | (t > keys[-1, 0])] = 0
        k = int(SR * 0.12); on = np.convolve(on, np.ones(k) / k, "same"); out += speed(load(name), np.interp(t, keys[:, 0], keys[:, 2])) * on[:, None]
    save(base + ".wav", out); return out


def save(path, x):
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "f32le", "-ac", "2", "-ar", str(SR), "-i", "-", "-c:a", "pcm_s16le", path], input=np.tanh(x * 0.9).astype(np.float32).tobytes(), check=True)


if __name__ == "__main__":
    if sys.argv[1] == "sound":
        for c in sys.argv[2:]: sound(c); print(c[:-4] + ".wav")
    else:
        import trailer  # tools/trailer.py
        trailer.cut(json.load(open(sys.argv[2])))
