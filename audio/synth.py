"""BIG TANGLE sound kit: strings, bodies, rooms, percussion and mastering tools.

Everything is synthesised from scratch with numpy and scipy. No samples.
Every random choice comes from rng(key), so the same script always gives the same sound.
"""
import functools
import os
import re
import subprocess
import zlib

for _k in ("OPENBLAS_NUM_THREADS", "OMP_NUM_THREADS", "MKL_NUM_THREADS"):
    os.environ.setdefault(_k, "1")

import numpy as np
from scipy import signal

SR = 44100
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "game", "Assets", "Resources", "Audio")
BUILD = os.path.join(ROOT, "build", "audio")


# ---------------------------------------------------------------- small helpers

def rng(*key):
    return np.random.default_rng(zlib.crc32(repr(key).encode()))


def db(x):
    return 10.0 ** (x / 20.0)


def n_of(sec):
    return max(1, int(round(sec * SR)))


def tt(sec):
    return np.arange(n_of(sec)) / SR


def mtof(m):
    return 440.0 * 2.0 ** ((np.asarray(m, dtype=float) - 69.0) / 12.0)


_NOTE = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def midi(name):
    """'F#4' -> 66"""
    if isinstance(name, (int, float, np.integer)):
        return name
    m = re.fullmatch(r"([A-G])([#b]?)(-?\d)", name)
    return 12 * (int(m[3]) + 1) + _NOTE[m[1]] + {"#": 1, "b": -1, "": 0}[m[2]]


def place(buf, x, t, gain=1.0):
    """Add x into buf at t seconds. Anything past the end is cut."""
    i = int(round(t * SR))
    if i < 0:
        x = x[-i:]
        i = 0
    n = min(len(x), len(buf) - i)
    if n > 0:
        buf[i:i + n] += gain * x[:n]
    return buf


def place_loop(buf, x, t, gain=1.0):
    """Add x into buf at t seconds. Anything past the end wraps round to the start."""
    L = len(buf)
    i = int(round(t * SR)) % L
    idx = (i + np.arange(len(x))) % L
    np.add.at(buf, idx, gain * x)
    return buf


def curve(points, n):
    """Smooth breakpoint curve. points = [(sec, value), ...]"""
    p = np.array(points, dtype=float)
    t = np.arange(n) / SR
    k = np.clip(np.searchsorted(p[:, 0], t, side="right") - 1, 0, len(p) - 2)
    a, b = p[k], p[k + 1]
    u = np.clip((t - a[:, 0]) / np.maximum(b[:, 0] - a[:, 0], 1e-9), 0, 1)
    u = u * u * (3 - 2 * u)
    return a[:, 1] + (b[:, 1] - a[:, 1]) * u


def expcurve(points, n):
    return np.exp(curve([(t, np.log(v)) for t, v in points], n))


def env(dur, attack=0.002, t60=0.2):
    """Soft attack, exponential decay."""
    t = tt(dur)
    a = np.clip(t / max(attack, 1e-5), 0, 1)
    a = 0.5 - 0.5 * np.cos(np.pi * a)
    return a * np.exp(-6.91 * t / t60)


def hump(n, skew=0.5):
    """Smooth 0-1-0 hump with its top at skew."""
    u = np.linspace(0, 1, n)
    v = np.where(u < skew, u / skew * 0.5, 0.5 + (u - skew) / (1 - skew) * 0.5)
    return np.sin(np.pi * v) ** 2


def fade(x, fin=0.001, fout=0.01):
    x = np.array(x, dtype=float)
    a, b = min(n_of(fin), len(x) // 2), min(n_of(fout), len(x) // 2)
    wa = 0.5 - 0.5 * np.cos(np.pi * np.arange(a) / a) if a > 1 else np.ones(a)
    wb = 0.5 + 0.5 * np.cos(np.pi * np.arange(1, b + 1) / b)
    if x.ndim == 2:
        wa, wb = wa[:, None], wb[:, None]
    x[:a] *= wa
    x[len(x) - b:] *= wb
    return x


def pad(x, sec):
    return np.concatenate([x, np.zeros((n_of(sec),) + x.shape[1:])])


def smooth(x, sec):
    n = max(3, n_of(sec) | 1)
    w = np.hanning(n + 2)[1:-1]
    return signal.fftconvolve(np.pad(x, n, mode="edge"), w / w.sum(), mode="same")[n:-n]


# ---------------------------------------------------------------- filters

def _sos(kind, f, order):
    f = np.clip(np.asarray(f, dtype=float) / (SR / 2), 1e-5, 0.985)
    return signal.butter(order, f, kind, output="sos")


def lp(x, f, order=2):
    return signal.sosfilt(_sos("low", f, order), x, axis=0)


def hp(x, f, order=2):
    return signal.sosfilt(_sos("high", f, order), x, axis=0)


def bp(x, f1, f2, order=2):
    return signal.sosfilt(_sos("band", [f1, f2], order), x, axis=0)


def biquad(x, kind, f0, gain=0.0, q=0.707):
    A = 10 ** (gain / 40)
    w = 2 * np.pi * f0 / SR
    c, al = np.cos(w), np.sin(w) / (2 * q)
    if kind == "peak":
        b = [1 + al * A, -2 * c, 1 - al * A]
        a = [1 + al / A, -2 * c, 1 - al / A]
    elif kind == "high":
        r = 2 * np.sqrt(A) * al
        b = [A * ((A + 1) + (A - 1) * c + r), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - r)]
        a = [(A + 1) - (A - 1) * c + r, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - r]
    elif kind == "low":
        r = 2 * np.sqrt(A) * al
        b = [A * ((A + 1) - (A - 1) * c + r), 2 * A * ((A - 1) - (A + 1) * c), A * ((A + 1) - (A - 1) * c - r)]
        a = [(A + 1) + (A - 1) * c + r, -2 * ((A - 1) + (A + 1) * c), (A + 1) + (A - 1) * c - r]
    elif kind == "hp":
        b = [(1 + c) / 2, -(1 + c), (1 + c) / 2]
        a = [1 + al, -2 * c, 1 - al]
    b, a = np.array(b) / a[0], np.array(a) / a[0]
    return signal.lfilter(b, a, x, axis=0)


def circ(fn, x, pre=3.0):
    """Run an effect on a loop so that the loop stays seamless."""
    L = len(x)
    k = int(np.ceil(pre * SR / L)) + 1
    y = fn(np.concatenate([x] * (k + 1)))      # one copy before to settle, one after for filters that look ahead
    return y[(k - 1) * L:k * L]


def tvf(x, gain_fn, nfft=1024, hop=256, loop=False):
    """Time-varying filter: gain_fn(t[:, None], f[None, :]) -> gains."""
    L = len(x)
    if loop:
        r = int(np.ceil(nfft / L)) + 1
        big = np.concatenate([x] * (2 * r + 1))
        lead = r * L
    else:
        big = np.pad(x, nfft)
        lead = nfft
    nfr = 1 + (len(big) - nfft) // hop
    st = np.arange(nfr) * hop
    w = np.sqrt(np.hanning(nfft + 1)[:-1])
    fr = big[st[:, None] + np.arange(nfft)[None, :]] * w
    t = (st + nfft / 2 - lead) / SR
    if loop:
        t = np.mod(t, L / SR)
    f = np.fft.rfftfreq(nfft, 1 / SR)
    S = np.fft.rfft(fr, axis=1) * gain_fn(t[:, None], np.maximum(f, 1.0)[None, :])
    fr = np.fft.irfft(S, nfft, axis=1) * w
    out = np.zeros(len(big))
    np.add.at(out, (st[:, None] + np.arange(nfft)[None, :]).ravel(), fr.ravel())
    return out[lead:lead + L] * (hop / nfft * 2)


def bell(f, fc, octs):
    return np.exp(-0.5 * (np.log2(f / fc) / octs) ** 2)


def noise(sec, r):
    return r.standard_normal(n_of(sec))


def loop_noise(sec, r, shape):
    """Noise that repeats exactly after sec seconds. shape(f) -> gain."""
    n = n_of(sec)
    f = np.maximum(np.fft.rfftfreq(n, 1 / SR), 1e-3)
    S = shape(f) * np.exp(2j * np.pi * r.random(len(f)))
    S[0] = 0
    x = np.fft.irfft(S, n)
    return x / np.sqrt(np.mean(x ** 2))


def conv(x, ir):
    return signal.fftconvolve(x, ir)


# ---------------------------------------------------------------- dynamics

def sat(x, drive=1.5):
    """Gentle tape-like saturation, 2x oversampled, small even harmonics."""
    pk = np.max(np.abs(x)) + 1e-12
    u = signal.resample_poly(x / pk, 2, 1, axis=0)
    u = np.tanh(drive * u + 0.08) - np.tanh(0.08)
    y = signal.resample_poly(u, 1, 2, axis=0)[:len(x)]
    return y / np.tanh(drive) * pk


def compress(x, thr=-18.0, ratio=2.0, att=0.015, rel=0.18):
    m = np.abs(x).max(axis=1) if x.ndim == 2 else np.abs(x)
    e = signal.lfilter([1 - np.exp(-1 / (att * SR))], [1, -np.exp(-1 / (att * SR))], m ** 2)
    # release: max of a decaying follower, done on a 1 ms grid
    h = 44
    k = int(np.ceil(len(e) / h))
    g = np.pad(e, (0, k * h - len(e)), mode="edge").reshape(k, h).max(axis=1)
    c = np.exp(-h / (rel * SR))
    s = 0.0
    out = np.empty(k)
    for i, v in enumerate(g):
        s = max(v, s * c)
        out[i] = s
    lev = 10 * np.log10(np.interp(np.arange(len(e)), (np.arange(k) + 0.5) * h, out) + 1e-12)
    gain = db(-np.maximum(lev - thr, 0) * (1 - 1 / ratio))
    gain = smooth(gain, 0.004)
    return x * (gain[:, None] if x.ndim == 2 else gain)


def limit(x, ceil_db=-1.5, win=0.004):
    c = db(ceil_db)
    m = np.abs(x).max(axis=1) if x.ndim == 2 else np.abs(x)
    need = np.minimum(1.0, c / np.maximum(m, 1e-9))
    n = n_of(win) | 1
    from scipy.ndimage import minimum_filter1d
    g = minimum_filter1d(need, 2 * n + 1)
    w = np.hanning(2 * n + 1)
    g = np.convolve(np.pad(g, n, mode="edge"), w / w.sum(), mode="valid")
    return x * (g[:, None] if x.ndim == 2 else g)


def kweight(x):
    return biquad(biquad(x, "high", 1681.97, 4.0, 0.7072), "hp", 38.13, q=0.5003)


def loudness(x, gate=-10.0):
    """Integrated loudness in LUFS (BS.1770, 400 ms blocks, relative gate)."""
    if x.ndim == 1:
        x = x[:, None]
    y = kweight(x)
    b, h = int(0.4 * SR), int(0.1 * SR)
    if len(y) < b:
        y = np.pad(y, ((0, b - len(y)), (0, 0)))
    p = np.concatenate([[0], np.cumsum(np.sum(y ** 2, axis=1))])
    s = np.arange(0, len(y) - b + 1, h)
    z = (p[s + b] - p[s]) / b
    z = z[z > 1e-7]
    if len(z) == 0:
        return -70.0
    z2 = z[z > np.mean(z) * 10 ** (gate / 10)]
    return -0.691 + 10 * np.log10(np.mean(z2))


# ---------------------------------------------------------------- plucked strings

@functools.lru_cache(maxsize=4096)
def _loop_fir(f0, t60, t60hi, fhi, B):
    """Loop filter with the wanted decay at every frequency, exact tuning and string stiffness.

    Returns (integer delay M, fir taps h): y[n] = x[n] + sum h[k] y[n - M - k]
    """
    P = SR / f0
    K = int(min(24 if P > 60 else 14, P - 3))
    f = np.linspace(0, SR / 2, 1025)
    w = 2 * np.pi * f / SR
    a0, ah = 6.91 / t60, 6.91 / t60hi
    al = a0 + max(ah - a0, 0) * (np.maximum(f - f0, 0) / fhi) ** 1.4
    G = np.exp(-al / f0)
    if B > 0:
        f1 = f0 / np.sqrt(1 + B)
        nn = np.sqrt((-1 + np.sqrt(1 + 4 * B * (f / f1) ** 2)) / (2 * B))
    else:
        nn = f / f0
    M = int(np.floor(P - K))
    n = np.arange(2 * K + 1)
    w0 = 2 * np.pi * f0 / SR
    g0 = np.exp(-a0 / f0)
    corr = 0.0
    tr = np.full(len(w), w[1])
    tr[0] = tr[-1] = w[1] / 2
    for _ in range(6):
        ph = 2 * np.pi * nn - w * (M - corr)
        c = P - M + corr
        h = (np.cos(np.outer(n, w) - ph[None, :]) * (G * tr)[None, :]).sum(axis=1) / np.pi
        u = np.clip((n - c) / (K + 1.5), -1, 1)
        h *= 0.5 + 0.5 * np.cos(np.pi * u)
        H = np.sum(h * np.exp(-1j * w0 * n))
        h *= g0 / abs(H)
        # phase delay error at f0, in samples
        err = np.angle(H * np.exp(1j * (2 * np.pi - w0 * M))) / w0
        corr += err
        if abs(err) < 1e-5:
            break
    Hm = np.abs(np.exp(-1j * np.outer(w, n)) @ h).max()
    lim = np.exp(-a0 * 0.5 / f0)
    if Hm > lim:
        h *= lim / Hm
    return M, h


def string(x, f0, t60=2.0, t60hi=0.4, fhi=4000.0, B=0.0):
    """One string (Karplus-Strong loop) driven by x."""
    M, h = _loop_fir(round(float(f0), 4), round(t60, 4), round(t60hi, 4), fhi, B)
    a = np.zeros(M + len(h))
    a[0] = 1.0
    a[M:] -= h
    return signal.lfilter([1.0], a, x)


def fdelay(x, d):
    i = int(np.floor(d))
    fr = d - i
    y = np.zeros(len(x))
    y[i:] += (1 - fr) * x[:len(x) - i]
    y[i + 1:] += fr * x[:len(x) - i - 1]
    return y


def pick(P, n, r, bright=3500.0, hard=0.25, pos=0.18, warm=2.0):
    """Finger or pick leaving the string: a soft pulse, some noise, pick-position comb.

    warm: corner (in harmonics) above which the string falls off by 6 dB per octave, as a real plucked string does.
    """
    e = np.zeros(n)
    e[0] = 1.0
    k = min(int(P), n - 1)
    nb = r.standard_normal(k) * np.hanning(k + 2)[1:-1]
    e[:k] += hard * nb / np.sqrt(np.sum(nb ** 2) + 1e-12)
    a = np.exp(-2 * np.pi * bright / SR)
    e = signal.lfilter([1 - a], [1, -a], e)
    a2 = np.exp(-2 * np.pi * bright * 1.5 / SR)
    e = signal.lfilter([1 - a2], [1, -a2], e)
    if warm:
        a3 = np.exp(-2 * np.pi * warm / P)
        e = signal.lfilter([1 - a3], [1, -a3], e) * np.sqrt(1 + 1 / warm ** 2)
    return e - fdelay(e, max(1.0, pos * P))


def pluck(f0, dur, t60=2.0, t60hi=0.4, fhi=4000.0, bright=3500.0, hard=0.25, pos=0.18,
          B=0.0, detune=1.0, seed=0, warm=2.0):
    """Plucked string with two polarisations (gives the two-stage decay and a slow shimmer)."""
    f0 = float(f0)
    n = n_of(dur)
    P = SR / f0
    e = pick(P, n, rng("pick", seed, round(f0, 2)), bright, hard, pos, warm)
    d = 2 ** (detune / 2400)
    y = 0.66 * string(e, f0 * d, t60, t60hi, fhi, B)
    y += 0.34 * string(e, f0 / d, t60 * 0.65, t60hi * 0.8, fhi, B)
    return y


def string_tv(x, f, t60=3.0, t60hi=0.5, fhi=3500.0):
    """String whose pitch (and damping) may change at every sample: slides, bends, zips."""
    n = len(x)
    f = np.broadcast_to(np.asarray(f, dtype=float), (n,))
    t60 = np.broadcast_to(np.asarray(t60, dtype=float), (n,))
    t60hi = np.broadcast_to(np.asarray(t60hi, dtype=float), (n,))
    D = SR / f
    G0, Gh = np.exp(-6.91 / (t60 * f)), np.exp(-6.91 / (t60hi * f))
    c0, ch = 1 - np.cos(2 * np.pi * f / SR), 1 - np.cos(2 * np.pi * fhi / SR)
    q = Gh / G0
    b = np.clip((1 - q) / (2 * np.maximum(ch - q * c0, 1e-6)), 0, 0.25)
    rho = np.minimum(G0 / np.maximum(1 - 2 * b * c0, 0.5), 0.99999)
    lead = int(D.max()) + 8
    y = np.zeros(n + lead)
    blk = max(1, int(D.min()) - 4)
    pos = np.arange(n) + lead - D
    i0 = np.floor(pos).astype(int)
    u = pos - i0
    w = np.stack([-u * (u - 1) * (u - 2) / 6, (u + 1) * (u - 1) * (u - 2) / 2,
                  -(u + 1) * u * (u - 2) / 2, (u + 1) * u * (u - 1) / 6], axis=1)
    W = np.zeros((n, 6))
    W[:, 0:4] += b[:, None] * w
    W[:, 1:5] += (1 - 2 * b)[:, None] * w
    W[:, 2:6] += b[:, None] * w
    W *= rho[:, None]
    off = np.arange(-2, 4)
    for s in range(0, n, blk):
        e = min(n, s + blk)
        y[lead + s:lead + e] = x[s:e] + np.einsum("ij,ij->i", W[s:e], y[i0[s:e, None] + off])
    return y[lead:]


# ---------------------------------------------------------------- bodies

_BODIES = {
    # (frequency, peak gain against the direct sound, t60)
    "uke": [(212, 1.5, .10), (398, 2.3, .09), (455, 1.3, .08), (640, 1.6, .07), (835, 1.2, .06), (1080, 1.2, .05),
            (1460, 1.0, .04), (1980, .9, .035), (2650, .7, .03), (3400, .45, .025)],
    "guitar": [(101, 2.3, .20), (196, 2.5, .16), (238, 1.2, .13), (312, 1.1, .11), (404, 1.6, .10), (560, 1.1, .08),
               (745, 1.1, .07), (985, .9, .06), (1320, .8, .05), (1850, .7, .04), (2600, .5, .03)],
    "banjo": [(318, 2.2, .075), (505, 1.9, .06), (680, 2.1, .055), (731, 1.3, .05), (842, 1.8, .05), (928, 1.2, .045),
              (1110, 1.6, .04), (1290, 1.2, .035), (1620, 1.3, .03), (2080, 1.1, .03), (2750, 1.0, .025), (3500, .6, .02)],
    "bass": [(62, 1.5, .24), (97, 2.2, .20), (121, 1.3, .16), (168, 1.9, .14), (226, 1.3, .11), (312, 1.2, .10),
             (455, 1.1, .08), (640, .9, .06), (905, .8, .05), (1400, .5, .04)],
    "reso": [(132, 1.0, .16), (242, 1.5, .12), (418, 1.9, .10), (655, 1.5, .08), (905, 1.7, .07), (1260, 1.3, .055),
             (1730, 1.3, .05), (2380, .9, .04), (3150, .5, .03)],
    "box": [(236, 1.2, .10), (521, 1.4, .08), (884, 1.2, .06), (1490, 1.1, .05), (2280, .9, .04), (3300, .6, .03)],
    "cello": [(98, 1.6, .16), (176, 1.8, .13), (222, 1.3, .12), (305, 1.4, .10), (442, 1.4, .09), (615, 1.1, .07),
              (985, 1.0, .06), (1480, .9, .05), (2350, .7, .035)],
    "plank": [(148, 1.8, .10), (263, 1.6, .08), (415, 1.4, .07), (640, 1.1, .05), (980, .9, .04), (1600, .6, .03)],
    "barrel": [(88, 1.8, .22), (143, 1.9, .20), (231, 1.6, .16), (334, 1.3, .12), (520, 1.0, .09), (810, .7, .06)],
    "tin": [(620, 1.8, .06), (1040, 2.2, .07), (1510, 1.9, .05), (2230, 1.4, .05), (3060, .9, .04)],
}


@functools.lru_cache(maxsize=64)
def body_ir(name, direct=0.8):
    r = rng("body", name)
    n = n_of(0.3)
    t = np.arange(n) / SR
    ir = np.zeros(n)
    for i, (f, g, t60) in enumerate(_BODIES[name]):
        tau = t60 / 6.91 * 1.6
        ir += (-1) ** i * 2 * g ** 0.8 / (tau * SR) * np.sin(2 * np.pi * f * t + 0.3 * r.standard_normal()) * np.exp(-t / tau)
    diff = r.standard_normal(n_of(0.022)) * np.exp(-np.arange(n_of(0.022)) / SR / 0.005)
    diff = lp(diff, 4200)
    ir[:len(diff)] += 0.12 * diff / np.sqrt(np.sum(diff ** 2))
    ir[0] += direct
    return fade(ir, 1e-5, 0.02)


def body(x, name, direct=0.8):
    return conv(x, body_ir(name, direct))


# ---------------------------------------------------------------- rooms

_ROOMS = {
    # t60 low, t60 high, predelay, early spread, early/late mix, tone
    "near": (0.16, 0.08, .002, .012, .75, 5200),
    "porch": (0.38, 0.18, .004, .028, .6, 5200),
    "barn": (0.75, 0.32, .007, .045, .5, 4200),
    "lounge": (1.25, 0.55, .012, .050, .35, 4200),
    "hall": (2.4, 1.0, .020, .070, .25, 4600),
    "cocoon": (4.2, 1.7, .030, .090, .15, 3800),
    "yard": (0.9, 0.3, .045, .260, .85, 2600),
}


@functools.lru_cache(maxsize=16)
def room_ir(kind):
    tlo, thi, pre, spread, er, tone = _ROOMS[kind]
    r = rng("room", kind)
    n = n_of(tlo * 1.15 + pre + spread)
    out = np.zeros((n, 2))
    t = np.arange(n) / SR
    edges = [60, 250, 700, 1800, 4500, 9000]
    for ch in range(2):
        late = np.zeros(n)
        nz = r.standard_normal(n)
        for i in range(5):
            t6 = tlo * (thi / tlo) ** (i / 4)
            late += bp(nz, edges[i], edges[i + 1], 1) * np.exp(-6.91 * t / t6) * [1.0, 1.0, 0.95, 0.75, 0.45][i]
        on = np.clip((t - pre - spread * 0.25) / (spread * 0.6 + 1e-4), 0, 1) ** 1.5
        late *= on
        late /= np.sqrt(np.sum(late ** 2))
        early = np.zeros(n)
        for k in range(11):
            d = pre + spread * ((k + r.random()) / 11) ** 1.2
            early[n_of(d)] += (-1) ** r.integers(2) * (1 - 0.75 * k / 11)
        early = lp(early, tone, 1)
        early /= np.sqrt(np.sum(early ** 2))
        out[:, ch] = np.sqrt(er) * early + np.sqrt(1 - er) * late
    out = hp(lp(out, tone * 1.6, 1), 120, 1)
    return fade(out, 1e-5, 0.03)


def room(x, kind="porch", wet=0.2):
    """Mono in, mono out, tail kept."""
    ir = room_ir(kind).mean(axis=1) * np.sqrt(2)
    y = conv(x, ir) * wet
    y[:len(x)] += x
    return y


def room_stereo(x, kind):
    """Stereo in, stereo wet only."""
    ir = room_ir(kind)
    if x.ndim == 1:
        return np.stack([conv(x, ir[:, 0]), conv(x, ir[:, 1])], axis=1)
    m = x.mean(axis=1)
    s = (x[:, 0] - x[:, 1]) * 0.5
    L = conv(m + 0.6 * s, ir[:, 0])
    R = conv(m - 0.6 * s, ir[:, 1])
    return np.stack([L, R], axis=1)


# ---------------------------------------------------------------- struck things

def modal(freqs, amps, t60s, dur, r=None, attack=0.0004):
    t = tt(dur)
    y = np.zeros(len(t))
    for f, a, d in zip(freqs, amps, t60s):
        if f < SR * 0.42:
            ph = r.random() * 0.6 if r is not None else 0.0
            y += a * np.sin(2 * np.pi * f * t + ph) * np.exp(-6.91 * t / d)
    k = max(2, n_of(attack))
    y[:k] *= 0.5 - 0.5 * np.cos(np.pi * np.arange(k) / k)
    return y


def grains(n, times, freqs, amps, decays, r, tone=0.6, loop=False):
    """Cloud of tiny pops: each a decaying ring at its own frequency mixed with noise."""
    buf = np.zeros(n)
    for t0, f, a, d in zip(times, freqs, amps, decays):
        k = n_of(min(d * 7, 0.12))
        t = np.arange(k) / SR
        e = np.exp(-t / d)
        k2 = min(k, 14)
        e[:k2] *= 0.5 - 0.5 * np.cos(np.pi * np.arange(k2) / k2)
        g = tone * np.sin(2 * np.pi * f * t + 6.28 * r.random())
        nz = r.standard_normal(k + 8)
        c = np.exp(-2 * np.pi * min(f * 1.4, 15000) / SR)
        nz = signal.lfilter([1 - c], [1, -c], nz)[8:]
        g += (1 - tone) * 1.6 * (nz - nz.mean())
        (place_loop if loop else place)(buf, g * e, t0, a)
    return buf


def thump(f=70.0, dur=0.25, t60=0.16, drop=1.8, r=None, click=0.15):
    t = tt(dur)
    fr = f * (1 + (drop - 1) * np.exp(-t / 0.018))
    y = np.sin(2 * np.pi * np.cumsum(fr) / SR) * env(dur, 0.0015, t60)
    if r is not None and click:
        y += click * lp(r.standard_normal(len(t)), 1400) * 3 * env(dur, 0.0005, 0.03)
    return y


def slip(dur, rate, r, fn=420.0, mu_s=1.0, mu_k=0.5, load=1.0, rough=0.3, damp=0.10):
    """Stick-slip friction: a mass on a spring is dragged over a rough surface.

    The spring stretches, the mass sticks, then it lets go and jumps: that is a creak.
    rate: about how many slips per second (array or number). fn: natural frequency of the mass.
    Returns the acceleration of the mass, unit load.
    """
    n = n_of(dur)
    rate = np.broadcast_to(np.asarray(rate, dtype=float), (n,))
    load = np.broadcast_to(np.asarray(load, dtype=float), (n,))
    om = 2 * np.pi * fn
    k = om * om
    dz = 2 * (mu_s - mu_k) / k
    rr = signal.resample_poly(r.standard_normal(n // 100 + 8), 100, 1)[:n]
    fn_ = np.maximum(0.25, 1 + rough * rr) * np.maximum(load, 1e-3)
    sp, fl = (rate * dz).tolist(), fn_.tolist()
    dt = 1.0 / SR
    c = 2 * damp * om
    vs = 0.15 * dz * om
    z = mu_s / k * 0.5
    v = 0.0
    stuck = True
    out = [0.0] * n
    for i in range(n):
        s, N = sp[i], fl[i]
        if stuck:
            z += s * dt
            if k * z > mu_s * N:
                stuck = False
            continue
        q = v / vs
        a = k * z + c * (s - v) - N * (mu_k + (mu_s - mu_k) / (1 + q * q))
        nv = v + a * dt
        if nv <= 0.0:
            out[i] = -v / dt
            v = 0.0
            stuck = True
        else:
            out[i] = a
            v = nv
            z += (s - v) * dt
    return np.array(out)


# ---------------------------------------------------------------- sung things

def voice(f0, formants, amp, r, tilt=1.1, breath=0.04, jitter=0.006, fmax=7000.0):
    """Additive voice. f0, amp: arrays. formants: list of (freq curve, bandwidth, gain)."""
    n = len(f0)
    hop = 64
    k = n // hop + 2
    ci = np.minimum(np.arange(k) * hop, n - 1)
    j = np.interp(np.arange(n), np.arange(n // 300 + 2) * 300, r.standard_normal(n // 300 + 2))
    f = f0 * (1 + jitter * j)
    ph = 2 * np.pi * np.cumsum(f) / SR
    H = int(fmax / f.min())
    out = np.zeros(n)
    fm = [(np.broadcast_to(np.asarray(a, dtype=float), (n,))[ci], b, g) for a, b, g in formants]

    def mag(fr):
        s = np.zeros(k)
        for a, b, g in fm:
            s += g / np.sqrt(1 + ((fr - a) / (b / 2)) ** 2)
        return s

    tn = np.arange(n)
    for h in range(1, H + 1):
        fr = f[ci] * h
        a = mag(fr) * h ** -tilt * np.clip((fmax - fr) / 800, 0, 1)
        if a.max() > 1e-4:
            out += np.interp(tn, ci, a) * np.sin(h * ph)
    if breath:
        nz = r.standard_normal(n)

        def g(t, fr):
            i = np.clip((t[:, 0] * SR / hop).astype(int), 0, k - 1)
            s = np.zeros((len(i), fr.shape[1]))
            for a, b, gg in fm:
                s += gg / np.sqrt(1 + ((fr - a[i][:, None]) / (b * 0.9)) ** 2)
            return s * (fr / 1500) ** 0.4 * (fr < 9000)

        out += breath * tvf(nz, g, 512, 128)
    return out * amp


# ---------------------------------------------------------------- instruments
# Each returns a mono note at a steady reference loudness times vel ** 1.2.

def _level(x, amount=0.9, ref=0.1, ring=0.3):
    """Even loudness from note to note: mostly the attack, partly what rings on."""
    k = kweight(x[:n_of(0.45)])
    w = n_of(0.08)
    p = np.sqrt(np.max(signal.fftconvolve(k ** 2, np.ones(w) / w)[:len(k)]) + 1e-12)
    q = np.sqrt(np.mean(k[n_of(0.15):] ** 2) + 1e-12) * 5.0
    return x * (ref / (p ** (1 - ring) * q ** ring)) ** amount


def _vb(vel):
    """Velocity rounded for timbre, so notes can be cached."""
    return round(min(max(vel, 0.1), 1.2) / 0.15) * 0.15


def _note(x, dur, rel, vel):
    n, k = n_of(dur), n_of(rel)
    x = x[:n + k].copy()
    m = min(k, max(0, len(x) - n))
    if m > 0:
        g = np.exp(-4.0 * np.arange(m) / k) * (0.5 + 0.5 * np.cos(np.pi * np.arange(m) / k))
        x[n:n + m] *= g
    return fade(x * vel ** 1.2, 0.0006, 0.004)


@functools.lru_cache(maxsize=3000)
def _uke(m, bright, v):
    f = mtof(m)
    y = pluck(f, 2.6, t60=2.5 * (330 / f) ** 0.35, t60hi=0.40, bright=bright, hard=0.22, pos=0.21 + 0.02 * v, B=2e-5,
              detune=1.6, seed=("uke", v), warm=2.2)
    y = hp(body(y, "uke"), 140)
    return _level(biquad(y, "high", 5200, -3))


def uke(m, dur=1.2, vel=0.7, v=0):
    return _note(_uke(m, round(2300 + 3500 * _vb(vel), -1), v % 3), dur, 0.07, vel)


@functools.lru_cache(maxsize=3000)
def _nylon(m, bright, v):
    f = mtof(m)
    y = pluck(f, 4.5, t60=4.2 * (200 / f) ** 0.4, t60hi=0.38, bright=bright, hard=0.16, pos=0.24 + 0.02 * v, B=3e-5,
              detune=1.2, seed=("nylon", v), warm=1.8)
    y = hp(body(y, "guitar"), 65)
    return _level(biquad(y, "high", 4800, -3))


def nylon(m, dur=2.0, vel=0.7, v=0):
    return _note(_nylon(m, round(1600 + 2900 * _vb(vel), -1), v % 3), dur, 0.12, vel)


@functools.lru_cache(maxsize=3000)
def _banjo(m, bright, v):
    f = mtof(m)
    y = pluck(f, 2.0, t60=1.8 * (300 / f) ** 0.35, t60hi=0.46, bright=bright, hard=0.34, pos=0.115 + 0.012 * v, B=4e-5,
              detune=2.0, seed=("banjo", v), warm=4.5)
    y = hp(body(y, "banjo", 0.7), 170)
    return _level(biquad(y, "high", 6000, -3))


def banjo(m, dur=1.0, vel=0.7, v=0):
    return _note(_banjo(m, round(2800 + 3900 * _vb(vel), -1), v % 3), dur, 0.05, vel)


@functools.lru_cache(maxsize=1000)
def _upright(m, bright, v):
    f = mtof(m)
    y = pluck(f, 3.2, t60=2.4 * (70 / f) ** 0.3, t60hi=0.22, fhi=2000, bright=bright, hard=0.18, pos=0.27 + 0.02 * v,
              B=6e-5, detune=1.4, seed=("bass", v), warm=1.8)
    y = body(y, "bass", 0.7)
    r = rng("bassthump", m, v)
    y[:n_of(0.06)] += 0.10 * np.max(np.abs(y)) * bp(noise(0.06, r), 180, 900) * env(0.06, 0.002, 0.04)
    y = sat(hp(y, 32), 1.6)
    return _level(biquad(y, "peak", 750, 2.5, 0.7))


def upright(m, dur=0.8, vel=0.7, v=0):
    return _note(_upright(m, round(800 + 1200 * _vb(vel), -1), v % 3), dur, 0.09, vel)


@functools.lru_cache(maxsize=1000)
def _mute(m, bright, v):
    f = mtof(m)
    y = pluck(f, 0.7, t60=0.28 * (200 / f) ** 0.2, t60hi=0.06, bright=bright, hard=0.3, pos=0.16, detune=1.0,
              seed=("mute", v), warm=2.5)
    y = hp(body(y, "guitar", 0.6), 70)
    return _level(y, ring=0.0)


def mute(m, dur=0.4, vel=0.7, v=0):
    """Palm-muted string."""
    return _note(_mute(m, round(1200 + 2000 * _vb(vel), -1), v % 3), dur, 0.05, vel)


@functools.lru_cache(maxsize=1000)
def _musicbox(m, v):
    f = float(mtof(m))
    r = rng("box", m, v)
    k = (520 / f) ** 0.35
    y = modal([f, f * 2.0, f * 2.97, f * 6.1, f * 11.2], [1, .10, .05, .10, .03],
              [2.9 * k, 1.4 * k, .8 * k, .22 * k, .08], 3.6, r, 0.0008)
    y += 0.35 * modal([f * 1.0012], [1], [2.0 * k], 3.6)
    tick = bp(noise(0.02, r), 1500, 5000) * env(0.02, 0.0004, 0.012)
    y[:len(tick)] += 0.10 * tick
    y = conv(y, 0.55 * body_ir("box", 1.6))
    return _level(hp(y, 150))


def musicbox(m, dur=3.0, vel=0.7, v=0):
    return _note(_musicbox(m, v % 2), dur, 0.4, vel)


@functools.lru_cache(maxsize=1000)
def _vibes(m, v):
    f = float(mtof(m))
    r = rng("vib", m, v)
    k = (350 / f) ** 0.3
    y = modal([f, f * 3.98, f * 9.6], [1, .13, .03], [4.2 * k, 1.0 * k, .16], 5.0, r, 0.0035)
    mal = lp(noise(0.05, r), 700) * env(0.05, 0.003, 0.04)
    y[:len(mal)] += 0.10 * mal
    return _level(y)


def vibes(m, dur=3.0, vel=0.7, v=0, trem=5.2, ph=0.0):
    y = _note(_vibes(m, v % 2), dur, 0.35, vel)
    return y * (1 - 0.16 * (1 + np.sin(2 * np.pi * trem * np.arange(len(y)) / SR + ph)))


@functools.lru_cache(maxsize=1000)
def _marimba(m, v):
    f = float(mtof(m))
    r = rng("mar", m, v)
    k = (300 / f) ** 0.45
    y = modal([f, f * 3.93, f * 9.1], [1, .22, .05], [.62 * k, .16 * k, .05], 1.2, r, 0.0012)
    kn = bp(noise(0.02, r), 500, 3500) * env(0.02, 0.0005, 0.012)
    y[:len(kn)] += 0.16 * kn
    return _level(body(y, "plank", 1.2)[:len(y)], ring=0.0)


def marimba(m, dur=0.6, vel=0.7, v=0):
    return _note(_marimba(m, v % 3), dur, 0.1, vel)


def slide_line(notes, dur, seed=0, t60=3.4, vib=18.0, tone=3400.0, glide=0.11, amp_sat=1.7):
    """One slide-guitar string playing a whole phrase.

    notes: list of dicts t, dur, m, vel, and optional:
      src   pitch (in semitones against the note) the slide comes from; None = straight from the last note
      tie   True = do not pluck again, only move the slide
    """
    n = n_of(dur)
    r = rng("slide", seed)
    f_pts, x = [], np.zeros(n)
    damp = np.full(n, t60)
    cur = notes[0]["m"] + (notes[0].get("src") or 0)
    vibd = np.zeros(n)
    f_pts.append((0.0, cur))
    for i, nt in enumerate(notes):
        t0, m = nt["t"], nt["m"]
        tie = nt.get("tie", False)
        src = nt.get("src", None)
        g = nt.get("glide", glide)
        last = f_pts[-1][1]
        if src is not None:
            f_pts.append((max(f_pts[-1][0] + 1e-3, t0 - 0.045), last))
            f_pts.append((max(f_pts[-1][0] + 1e-3, t0 - 0.004), m + src))
            f_pts.append((max(f_pts[-1][0] + 1e-3, t0 + 0.02), m + src))
            f_pts.append((t0 + 0.02 + g, m))
        else:
            a = t0 - g * (0.75 if tie else 0.6)
            f_pts.append((max(f_pts[-1][0] + 1e-3, a), last))
            f_pts.append((max(f_pts[-1][0] + 2e-3, t0 + g * (0.35 if tie else 0.1)), m))
        end = t0 + nt["dur"]
        i0, i1 = int(t0 * SR), min(n, int(end * SR))
        if nt["dur"] > 0.45 and vib:
            tv = np.arange(i1 - i0) / SR
            vibd[i0:i1] += np.clip((tv - 0.28) / 0.35, 0, 1) * np.clip((nt["dur"] - tv) / 0.08, 0, 1) * vib
        if not tie:
            P = SR / float(mtof(m + (src or 0)))
            L = int(2 * P) + 600
            e = pick(P, L, rng("slidepick", seed, i), tone * (0.6 + 0.7 * nt["vel"]), 0.22, 0.17, 2.2)
            place(x, e, t0, nt["vel"] ** 1.2 * (float(mtof(m)) / 440) ** 0.15)
            j = max(0, i0 - n_of(0.030))
            damp[j:i0] = np.minimum(damp[j:i0], 0.10)
        nx = notes[i + 1]["t"] if i + 1 < len(notes) else dur
        if nx - end > 0.06:
            damp[i1:min(n, int(nx * SR))] = 0.22
    f_pts.append((dur + 1, f_pts[-1][1]))
    mcur = curve(f_pts, n)
    vr = 5.1 + 0.25 * lp(r.standard_normal(n), 1.0) * 60
    mcur = mcur + vibd / 100 * np.sin(2 * np.pi * np.cumsum(vr) / SR)
    mcur += 0.02 * np.interp(np.arange(n), np.arange(n // 9000 + 2) * 9000, r.standard_normal(n // 9000 + 2))
    y = string_tv(x, mtof(mcur), damp, np.minimum(damp, t60) * 0.17 + 0.01, 3500)
    # glass on wound string: faint noise that follows the hand
    mv = np.abs(np.gradient(mcur)) * SR
    hiss = bp(r.standard_normal(n), 900, 3800) * smooth(np.minimum(mv / 40, 1), 0.02)
    y = y + 0.004 * hiss * np.max(np.abs(y))
    y = hp(body(y, "reso")[:n], 110)
    y = y / (np.max(np.abs(y)) + 1e-9)
    y = compress(y, -24, 2.6, 0.012, 0.30)                        # a small warm amplifier that lets the notes sing
    y = sat(y, amp_sat)
    return biquad(y, "high", 4200, -4)


def bowed(f, amp, seed=0, bright=1.35, body_name="cello", noise_amt=0.05, fmax=5200.0):
    """Bowed string: Helmholtz motion (sawtooth) with a bow-point comb, jitter, rosin noise and a body."""
    n = len(f)
    r = rng("bow", seed)
    j = lp(r.standard_normal(n), 12) * 25
    f = f * (1 + 0.0012 * j)
    ph = 2 * np.pi * np.cumsum(f) / SR
    y = np.zeros(n)
    for h in range(1, int(fmax / f.min()) + 1):
        fh = f * h
        y += h ** -bright * np.abs(np.sin(np.pi * h * 0.127)) * np.sin(h * ph) * np.clip((fmax - fh) / 900, 0, 1) * 2.4
    nz = bp(r.standard_normal(n), 500, 4000) * (0.6 + 0.4 * np.sin(ph))
    y = (y + noise_amt * nz) * amp
    return body(y, body_name)[:n]


def singing_saw(f, amp, seed=0, vib=28.0):
    """Musical saw: nearly a sine, wide slow vibrato, a breath of bow noise."""
    n = len(f)
    r = rng("saw", seed)
    rate = 5.4 + 0.3 * lp(r.standard_normal(n), 1.5) * 60
    v = np.sin(2 * np.pi * np.cumsum(rate) / SR)
    d = np.clip(smooth(amp / (np.max(amp) + 1e-9), 0.25), 0, 1) ** 1.5
    f = f * 2 ** (vib / 1200 * v * d)
    ph = 2 * np.pi * np.cumsum(f) / SR
    y = np.sin(ph) + 0.10 * np.sin(2 * ph + 0.5) + 0.05 * np.sin(3 * ph) + 0.012 * np.sin(5 * ph)
    y *= 1 - 0.10 * d * np.sin(2 * np.pi * np.cumsum(rate) / SR + 1.0)
    nz = lp(r.standard_normal(n), 120) * 12
    y += 0.05 * nz * np.sin(ph) + 0.008 * bp(r.standard_normal(n), 1200, 4500)
    return y * amp


# ---------------------------------------------------------------- percussion (reference peak about 0.5)

@functools.lru_cache(maxsize=64)
def brush_tap(v=0, soft=False):
    r = rng("tap", v, soft)
    x = bp(noise(0.22, r), 700, 6200, 1) * env(0.22, 0.0015, 0.11 if soft else 0.15)
    ts = np.sort(r.random(26)) ** 2 * 0.06
    x += grains(len(x), ts, r.uniform(1500, 4500, 26), r.uniform(.2, 1, 26), np.full(26, .0015), r, 0.3)
    x = 0.5 * x + 0.5 * modal([188, 334, 480], [1, .5, .25], [.12, .08, .05], 0.22, r)
    x = lp(x, 7500, 1)
    return fade(0.4 * x / np.max(np.abs(x)), 0.0008, 0.03)


@functools.lru_cache(maxsize=64)
def brush_swish(v=0, dur=0.5):
    r = rng("swish", v, dur)
    x = noise(dur, r)
    fc = r.uniform(2100, 2900)
    x = tvf(x, lambda t, f: bell(f, fc * (1 + 0.5 * np.sin(np.pi * np.clip(t / dur, 0, 1))), 0.8) * (f < 8500))
    g = 1 + 0.35 * lp(r.standard_normal(len(x)), 40) * 12
    x *= hump(len(x), 0.38) * np.clip(g, 0.3, 1.8)
    return 0.22 * x / np.max(np.abs(x))


@functools.lru_cache(maxsize=64)
def shaker(v=0, long=False):
    r = rng("shaker", v, long)
    d = 0.13 if long else 0.085
    n = n_of(d)
    k = 70 if long else 40
    ts = np.clip(r.normal(0.022 if long else 0.014, 0.014 if long else 0.008, k), 0, d * 0.8)
    x = grains(n, ts, r.uniform(3400, 7000, k), r.uniform(.2, 1, k), np.full(k, .0022), r, 0.35)
    x = lp(hp(x, 2200), 7800, 2)
    return fade(0.3 * x / np.max(np.abs(x)), 0.002, 0.02)


@functools.lru_cache(maxsize=16)
def stomp(v=0):
    r = rng("stomp", v)
    x = thump(58, 0.4, 0.22, 1.9, r, 0.12)
    x += 0.35 * modal([121, 187, 292, 430], [1, .7, .5, .3], [.16, .12, .08, .05], 0.4, r)
    x = sat(lp(x, 1600), 1.6)
    return fade(0.5 * x / np.max(np.abs(x)), 0.001, 0.05)


@functools.lru_cache(maxsize=32)
def clap(v=0):
    r = rng("clap", v)
    x = np.zeros(n_of(0.22))
    for p in range(4):
        fc = r.uniform(850, 1500)
        t0 = abs(r.normal(0.006, 0.006))
        for k in range(2):
            b = noise(0.09, r)
            b = bp(b, fc * 0.7, fc * 1.8, 1) * env(0.09, 0.0006, 0.035 + 0.02 * r.random())
            place(x, b, t0 + k * r.uniform(0.006, 0.011), r.uniform(0.6, 1))
    x = lp(x, 6500, 1)
    x = room(x, "porch", 0.5)
    return fade(0.45 * x / np.max(np.abs(x)), 0.0006, 0.05)


@functools.lru_cache(maxsize=64)
def woodblock(m=79, v=0):
    f = float(mtof(m))
    r = rng("wb", m, v)
    x = modal([f, f * 2.43, f * 3.8], [1, .35, .12], [.11, .05, .03], 0.2, r, 0.0005)
    x += 0.10 * bp(noise(0.2, r), 800, 4000) * env(0.2, 0.0004, 0.015)
    return fade(0.4 * x / np.max(np.abs(x)), 0.0004, 0.04)


# ---------------------------------------------------------------- writing files

def tame(x, shelf=-5.0, top=11500.0):
    """Keep the top end soft."""
    return lp(biquad(x, "high", 7600, shelf), top, 2)


def finish(x, peak=-3.0, loop=False, fin=0.001, fout=0.02, low=32.0, drive=1.25, shelf=-5.0, level=None):
    """Last stage for effects: tame, warm, no DC, faded, normalised.

    level: wanted loudness in LUFS for sets that must be even (peak is then only the ceiling).
    """
    def chain(y):
        return tame(hp(y, low), shelf)
    if loop:
        y = circ(chain, x)
        if drive:
            y = circ(lambda z: hp(sat(z, drive), 20, 1), y, 0.5)
        y = y - y.mean()
        e = circ(lambda z: smooth(z ** 2, 0.004), y, 0.1)
        y = np.roll(y, -int(np.argmin(e)))      # start at the quietest moment, kindest to the codec
        return y * db(peak) / (np.max(np.abs(y)) + 1e-12)
    y = chain(x)
    if drive:
        y = hp(sat(y, drive), 20, 1)
    y = fade(trim(y), fin, fout)
    for _ in range(2):                          # last trace of DC, taken out under a window so the ends stay at zero
        w = np.sin(np.pi * np.linspace(0, 1, len(y))) ** 0.5
        y = y - w * y.sum() / w.sum()
    g = db(peak) / (np.max(np.abs(y)) + 1e-12)
    if level is not None:
        g = min(g * 2.2, db(level - loudness(y)))
    y = limit(y * g, peak) if level is not None else y * g
    return np.concatenate([np.zeros(132), y, np.zeros(220)])


def trim(y, floor=-62.0, keep=0.02):
    a = np.max(np.abs(y), axis=1) if y.ndim == 2 else np.abs(y)
    k = np.nonzero(a > a.max() * db(floor))[0]
    return y[:min(len(y), k[-1] + n_of(keep))] if len(k) else y


def write(name, x, q):
    """Encode to Ogg Vorbis. The same input always gives the same bytes."""
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".ogg")
    ch = 1 if x.ndim == 1 else x.shape[1]
    cmd = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", str(ch),
           "-i", "-", "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", str(q),
           "-fflags", "+bitexact", "-flags:a", "+bitexact", path]
    subprocess.run(cmd, input=np.asarray(x, dtype="<f4").tobytes(), check=True)
    return path


def seam(x):
    """How far the first sample is from where the last samples were heading, against the same thing inside the sound.

    Below 1 the join is as smooth as the sound itself. Also returns the plain step.
    """
    if x.ndim == 2:
        x = x.mean(axis=1)
    y = np.concatenate([x[-2048:], x[:2048]])
    e = np.abs(np.diff(y, 2))
    return float(e[2045:2050].max() / (np.percentile(e, 99) + 1e-9)), float(np.abs(x[0] - x[-1]))


def write_loop(name, x, q, worst=1.2):
    """The codec may bend the ends of a loop a little: raise the quality until the join is clean."""
    import soundfile as sf
    for k in range(q, 9):
        path = write(name, x, k)
        y, _ = sf.read(path)
        assert len(y) == len(x), name
        if seam(y)[0] < worst:
            break
    return path
