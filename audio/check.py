"""Checks every rendered file without ears: numbers, loop seams and contact sheets.

Run: python audio/check.py            table and sheets for everything
     python audio/check.py mus_ ...   only files that start with these names
"""
import glob
import sys
from multiprocessing import Pool

import soundfile as sf
from PIL import Image, ImageDraw

from synth import *


def loops():
    import music
    import sfx
    return set(sfx.LOOPS) | set(music.LOOPS)


def measure(path):
    x, sr = sf.read(path, always_2d=True)
    assert sr == SR, path
    m = x.mean(axis=1)
    X = np.abs(np.fft.rfft(m)) ** 2
    f = np.fft.rfftfreq(len(m), 1 / SR)
    tot = X.sum() + 1e-20
    js, jv = seam(x)
    return dict(name=os.path.basename(path)[:-4], dur=len(x) / SR, n=len(x), ch=x.shape[1],
                peak=20 * np.log10(np.abs(x).max() + 1e-9), rms=20 * np.log10(np.sqrt(np.mean(x ** 2)) + 1e-9),
                lufs=loudness(x if x.shape[1] == 2 else np.repeat(x, 2, axis=1) * 1.0), cent=float((X * f).sum() / tot),
                hi=100 * X[f > 9000].sum() / tot, lo=100 * X[f < 150].sum() / tot, dc=float(np.abs(x.mean(axis=0)).max()),
                seam=js, jump=jv, edge=float(max(np.abs(x[0]).max(), np.abs(x[-1]).max())), kb=os.path.getsize(path) / 1024)


def spectro(x, w, h, fmin=40, fmax=14000, span=75):
    """Log-frequency spectrogram as an RGB array."""
    nf = 4096 if len(x) > 8 * SR else 2048
    c = np.linspace(0, max(1, len(x) - 1), w).astype(int)
    xp = np.pad(x, nf // 2)
    fr = xp[c[:, None] + np.arange(nf)[None, :]] * np.hanning(nf)
    S = np.abs(np.fft.rfft(fr, axis=1))
    f = fmin * (fmax / fmin) ** (np.arange(h)[::-1] / (h - 1))
    k = f * nf / SR
    i = np.floor(k).astype(int)
    u = k - i
    M = S[:, i] * (1 - u) + S[:, i + 1] * u
    D = 20 * np.log10(M / (S.max() + 1e-12) + 1e-9)
    v = np.clip(1 + D / span, 0, 1).T
    r = np.clip(v * 2.2 - 0.5, 0, 1)
    g = np.clip(v * 2.0 - 0.95, 0, 1)
    b = np.clip(np.where(v < 0.5, v * 1.5, 1.35 - v * 1.3), 0, 1)
    return (np.stack([r, g, b], axis=2) * 255).astype(np.uint8)


def tile(args):
    path, w, h, hw = args
    x, _ = sf.read(path, always_2d=True)
    m = x.mean(axis=1)
    im = Image.new("RGB", (w, h + hw + 12), (18, 18, 22))
    im.paste(Image.fromarray(spectro(m, w, h)), (0, 12))
    d = ImageDraw.Draw(im)
    e = np.linspace(0, len(m), w + 1).astype(int)
    for k in range(w):
        s = m[e[k]:max(e[k] + 1, e[k + 1])]
        d.line([(k, 12 + h + hw / 2 * (1 - s.max())), (k, 12 + h + hw / 2 * (1 - s.min()))], fill=(240, 200, 90))
    d.text((2, 0), "%s  %.2fs" % (os.path.basename(path)[:-4], len(m) / SR), fill=(255, 255, 255))
    for fl in (100, 1000, 10000):
        yy = 12 + int((h - 1) * (1 - np.log(fl / 40) / np.log(14000 / 40)))
        d.line([(0, yy), (4, yy)], fill=(255, 255, 255))
    return im


def sheet(paths, out, cols, w, h, hw):
    with Pool(12) as p:
        ims = p.map(tile, [(q, w, h, hw) for q in paths])
    rows = int(np.ceil(len(ims) / cols))
    H = h + hw + 14
    im = Image.new("RGB", (cols * (w + 4), rows * H), (60, 60, 66))
    for k, t in enumerate(ims):
        im.paste(t, ((k % cols) * (w + 4), (k // cols) * H))
    im.save(out)


if __name__ == "__main__":
    pre = [a for a in sys.argv[1:] if not a.startswith("-")] or [""]
    paths = [p for p in sorted(glob.glob(os.path.join(OUT, "*.ogg"))) if os.path.basename(p).startswith(tuple(pre))]
    L = loops()
    with Pool(12) as p:
        rows = p.map(measure, paths)
    print("%-22s %7s %2s %6s %6s %6s %6s %6s %5s %8s %6s %6s" % ("file", "sec", "ch", "peak", "rms", "lufs", "centr", ">9k%", "<150%", "dc", "seam", "KB"))
    bad = []
    for r in rows:
        lo = r["name"] in L
        print("%-22s %7.2f %2d %6.1f %6.1f %6.1f %6.0f %6.2f %5.0f %8.5f %6s %6.0f" % (
            r["name"], r["dur"], r["ch"], r["peak"], r["rms"], r["lufs"], r["cent"], r["hi"], r["lo"], r["dc"],
            "%.2f" % r["seam"] if lo else "-", r["kb"]))
        if r["peak"] > -0.3 or r["hi"] > 4 or r["dc"] > 0.002 or (lo and r["seam"] > 1.5) or (not lo and r["edge"] > 0.004):
            bad.append((r["name"], "peak %.1f hi %.1f dc %.4f seam %.2f edge %.4f" % (r["peak"], r["hi"], r["dc"], r["seam"], r["edge"])))
    print("files %d, seconds %.0f, total %.2f MB" % (len(rows), sum(r["dur"] for r in rows), sum(r["kb"] for r in rows) / 1024))
    print("flags:", bad if bad else "none")
    os.makedirs(BUILD, exist_ok=True)
    if "--no-sheets" not in sys.argv:
        s = [q for q in paths if "sfx_" in q]
        for k in range(0, len(s), 48):
            sheet(s[k:k + 48], os.path.join(BUILD, "sfx_%d.png" % (k // 48 + 1)), 8, 230, 110, 40)
        m = [q for q in paths if "mus_" in q]
        if m:
            sheet(m, os.path.join(BUILD, "music.png"), 1, 1500, 170, 60)
