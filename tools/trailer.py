"""Cuts the trailer: pictures from build/film, captions drawn here, the game's own sounds and music. Called by tools/film.py, described in art/trailer.json."""
import json, os, subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from film import ROOT, SR, load, sound, save

FILM = os.path.join(ROOT, "build/film"); FONTS = os.path.join(ROOT, "game/Assets/Resources/UI/Fonts"); INK, CREAM, TOMATO, MUSTARD, TEAL = "#2b1a33", "#fff0d2", "#e2482e", "#f2b134", "#1f8f8e"; W, H, FPS = 1920, 1080, 60


def font(name, size): return ImageFont.truetype(os.path.join(FONTS, name + ".ttf"), size)


def caption(text, path, style="sign"):
    """sign: a painted board at the bottom. hand: handwriting without a board. card: the end card's lines."""
    s = 2; img = Image.new("RGBA", (W * s, H * s), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    if style == "hand":
        f = font("Pacifico-Regular", 84 * s); box = d.textbbox((0, 0), text, font=f); x, y = (W * s - box[2]) / 2, 830 * s
        for r in range(0, 360, 15): d.text((x + np.cos(np.radians(r)) * 5 * s, y + np.sin(np.radians(r)) * 5 * s), text, font=f, fill=INK)
        d.text((x, y + 7 * s), text, font=f, fill=INK); d.text((x, y), text, font=f, fill=CREAM)
    else:
        f = font("Bungee-Regular", 58 * s); box = d.textbbox((0, 0), text.upper(), font=f); w, h = box[2] - box[0], box[3] - box[1]; px, py = 46 * s, 30 * s; x, y = (W * s - w) / 2, 868 * s
        d.rounded_rectangle((x - px, y - py + 10 * s, x + w + px, y + h + py + 10 * s), 24 * s, fill=INK); d.rounded_rectangle((x - px, y - py, x + w + px, y + h + py), 24 * s, fill=CREAM, outline=INK, width=7 * s); d.text((x - box[0], y - box[1]), text.upper(), font=f, fill=INK); img = img.rotate(-0.8 if len(text) % 2 else 0.8, Image.BICUBIC, center=(W * s / 2, y))
    img.resize((W, H), Image.LANCZOS).save(path)


def cut(plan):
    tmp = os.path.join(FILM, "cut"); os.makedirs(tmp, exist_ok=True); parts, at = [], 0.0; total = sum(c["for"] for c in plan["clips"]); mix = np.zeros((int((total + 0.5) * SR), 2), np.float32)
    for i, c in enumerate(plan["clips"]):
        out = os.path.join(tmp, f"{i:02d}.mp4"); n = c["for"]; src = os.path.join(FILM, c["clip"] + ".mp4"); rate = c.get("speed", 1); vf = f"trim=start={c.get('from', 0)}:duration={n * rate},setpts=(PTS-STARTPTS)/{rate},fps={FPS},scale={W}:{H}:flags=lanczos,setsar=1"; ins = ["-i", src] if c["clip"] != "black" else ["-f", "lavfi", "-i", f"color=c=0x140a1a:s={W}x{H}:r={FPS}:d={n}"]
        if c["clip"] == "black": vf = "setsar=1"
        if c.get("in"): vf += f",fade=t=in:st=0:d={c['in']}:color=0x140a1a"
        if c.get("out"): vf += f",fade=t=out:st={n - c['out']}:d={c['out']}:color=0x140a1a"
        graph = f"[0:v]{vf}[v]"
        if c.get("text"):
            png = os.path.join(tmp, f"{i:02d}.png"); caption(c["text"], png, c.get("style", "sign")); ins += ["-loop", "1", "-t", str(n), "-i", png]; a, z = c.get("text_at", 0.15), n - c.get("text_end", 0.1)
            graph = f"[0:v]{vf}[b];[1:v]format=rgba,fade=t=in:st={a}:d=0.18:alpha=1,fade=t=out:st={z - 0.2}:d=0.2:alpha=1[t];[b][t]overlay=x=0:y='40*pow(max(0\\,1-(t-{a})/0.25)\\,3)':shortest=1[v]"
        subprocess.run(["ffmpeg", "-y", "-v", "error", *ins, "-filter_complex", graph, "-map", "[v]", "-t", str(n), "-r", str(FPS), "-c:v", "libx264", "-preset", "medium", "-crf", "12", "-pix_fmt", "yuv420p", out], check=True); parts.append(out)
        if c["clip"] != "black" and c.get("gain", 1) > 0:
            x = sound(src); a = int(c.get("from", 0) * SR); tail = c.get("tail", 0.12); x = x[a:a + int((n * rate + tail) * SR)].copy()
            if rate != 1: idx = np.arange(int(len(x) / rate)) * rate; x = x[idx.astype(int)]
            k = min(len(x), int(0.03 * SR)); x[:k] *= np.linspace(0, 1, k)[:, None]; k = min(len(x), int(max(0.04, tail) * SR)); x[-k:] *= np.linspace(1, 0, k)[:, None]; p = int(at * SR); m = min(len(x), len(mix) - p); mix[p:p + m] += x[:m] * c.get("gain", 1) * plan.get("sounds", 1)
        at += n
    for s in plan.get("music", []):
        x = load(s["piece"])[int(s.get("from", 0) * SR):][:int(s["for"] * SR)].copy(); a, z = int(s.get("in", 0.01) * SR), int(s.get("out", 0.05) * SR); x[:a] *= np.linspace(0, 1, a)[:, None]; x[-z:] *= np.linspace(1, 0, z)[:, None] ** 1.5; p = int(s["at"] * SR); m = min(len(x), len(mix) - p); mix[p:p + m] += x[:m] * s.get("gain", 0.8)
    for s in plan.get("extra", []): x = load(s["sound"]) * s.get("gain", 1); p = int(s["at"] * SR); m = min(len(x), len(mix) - p); mix[p:p + m] += x[:m]
    end = int(0.6 * SR); mix[-end:] *= np.linspace(1, 0, end)[:, None]; wav = os.path.join(tmp, "mix.wav"); save(wav, mix); open(os.path.join(tmp, "list.txt"), "w").write("".join(f"file '{p}'\n" for p in parts)); big = os.path.join(FILM, "trailer-master.mp4")
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", os.path.join(tmp, "list.txt"), "-i", wav, "-c:v", "copy", "-af", "loudnorm=I=-15:TP=-1.5:LRA=11", "-ar", "48000", "-c:a", "aac", "-b:a", "256k", "-shortest", big], check=True)
    web = os.path.join(ROOT, "site/clips/trailer.mp4"); os.makedirs(os.path.dirname(web), exist_ok=True); subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", big, "-vf", "scale=1440:-2:flags=lanczos", "-r", "30", "-c:v", "libx264", "-preset", "slow", "-crf", "28", "-profile:v", "high", "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-c:a", "aac", "-b:a", "160k", web], check=True); print(big, web, f"{at:.1f} s", f"{os.path.getsize(web) / 1e6:.1f} MB")
