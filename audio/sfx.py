"""BIG TANGLE sound effects. Run: python audio/sfx.py [name ...]

Each effect is a function. @fx sets the number of variants, the peak level and whether it loops.
"""
import sys
from multiprocessing import Pool

from synth import *

FX = {}
PENTA = [55, 57, 59, 62, 64, 67, 69, 71, 74, 76, 79, 81, 83, 86, 88, 91]  # G major pentatonic from G3
PEARL = [67, 74, 72, 71, 69, 76, 74, 67, 74, 76, 79, 71, 69, 67]          # Pearl's Tune


def fx(name, variants=0, peak=-3.0, loop=False, **kw):
    def deco(fn):
        FX[name] = (fn, variants, peak, loop, kw)
        return fn
    return deco


def rmsn(x):
    return x / (np.sqrt(np.mean(x ** 2)) + 1e-12)


def zeros(sec):
    return np.zeros(n_of(sec))


def unit(x):
    return x / (np.max(np.abs(x)) + 1e-12)


def poisson(rate, dur, r):
    """Random times with a changing rate (events per second, array or number)."""
    n = n_of(dur)
    c = np.cumsum(np.broadcast_to(np.asarray(rate, dtype=float), (n,))) / SR
    k = r.poisson(c[-1])
    return np.interp(np.sort(r.random(k)) * c[-1], c, np.arange(n) / SR)


def strum(notes, inst, dur, vel=0.8, gap=0.014, v=0, down=True, mul=1.0):
    out = zeros(dur + gap * len(notes) + 0.3)
    seq = notes if down else notes[::-1]
    for i, m in enumerate(seq):
        place(out, inst(m, dur, vel * (0.86 + 0.14 * i / max(1, len(seq) - 1)), v + i), i * gap, mul)
    return out


def fibre(dur, rate, f1, f2, r, size=0.0018, tone=0.35):
    """Strands giving way: a cloud of pops between f1 and f2."""
    ts = poisson(rate, dur, r)
    k = len(ts)
    fs = f1 * (f2 / f1) ** r.random(k)
    return grains(n_of(dur + 0.03), ts, fs, r.random(k) ** 1.8 + 0.12, size * r.uniform(0.5, 1.8, k), r, tone)


# ---------------------------------------------------------------- shears, straps, the combo ladder

STRIKE = 0.128                                                            # seconds from the press to the bite (Hands: 0.36 of a swing of 0.36 s)


def steel(k, r, d=0.12):
    """Two blades slide into each other: a short ring, no bell."""
    return unit(modal(np.array([1480, 2310, 3340, 4700]) * k, [1, .75, .35, .12], [.060, .042, .030, .018], d, r))


@fx("snip", 3, peak=-5)
def snip(i, r):
    """The shears alone, at every press: they open with a breath and meet. What they bite is in bite_xx."""
    x = zeros(0.45)
    k = [1.0, 1.07, 0.94][i]
    op = noise(0.075, r)                                                   # opening: steel over steel, upwards
    op = tvf(op, lambda t, f: bell(f, 1250 * k * (1 + 0.9 * t / 0.075), 0.40), 256, 64)
    place(x, unit(op) * hump(len(op), 0.6), 0.0, 0.22)
    place(x, steel(k * 0.82, r, 0.06), 0.006, 0.10)
    n = n_of(0.040)                                                       # closing: quicker, and it ends in the kiss
    cl = tvf(noise(0.040, r), lambda t, f: bell(f, 2000 * k * (1 + 0.7 * t / 0.040), 0.42), 256, 64)
    place(x, unit(cl) * np.linspace(0.1, 1, n) ** 1.6, STRIKE - 0.038, 0.30)
    place(x, steel(k, r), STRIKE, 0.42)
    place(x, unit(thump(172 * k, 0.1, 0.06, 1.5, r, 0.25)), STRIKE, 0.55)     # the handles, in a leather glove
    place(x, unit(mute([50, 52, 47][i], 0.2, 0.6, i)), STRIKE + 0.002, 0.30)
    return room(x, "near", 0.3)


def _bite(step):
    m = [55, 59, 62][step]                                                # G, B, D: the strap gets tighter with every bite, and wants to go home to G

    def make(i, r):
        x = zeros(0.6)
        q = [1.0, 1.04, 0.97][step]
        crunch = fibre(0.075, np.linspace(900, 250, n_of(0.075)), 420, 2100 + 200 * step, r, 0.0024, 0.5)
        place(x, unit(crunch) * np.linspace(1, 0.35, len(crunch)), 0.0, 0.62)
        bed = tvf(noise(0.06, r), lambda t, f: bell(f, 900 - 5000 * t, 0.55))                # the blades go through something soft
        place(x, unit(bed) * env(0.06, 0.001, 0.05), 0.0, 0.34)
        place(x, unit(thump(148 + 10 * step, 0.14, 0.08, 1.9, r, 0.4)), 0.0, 0.85)
        place(x, steel(q, r), 0.004, 0.14)
        n = n_of(0.46)                                                    # the strap itself answers, and creeps upwards
        f = mtof(m) * 2 ** (curve([(0, -0.9), (0.035, 0.25), (0.10, 0.0), (0.46, 0.35)], n) / 12)
        e = np.zeros(n)
        e[:3000] = pick(SR / mtof(m), 3000, r, 2400 + 300 * step, 0.35, 0.22)
        s = string_tv(e, f, 0.34 + 0.06 * step, 0.09, 2600)
        place(x, unit(body(s, "guitar")[:n]), 0.006, 0.62)
        for t in [[0.052], [0.045, 0.088], [0.036, 0.066, 0.104]][step]:                     # strands that let go by themselves
            place(x, pop(r, 1.0 + 0.12 * step), t + 0.006 * r.random(), 0.34)
        return room(x, "near", 0.32)
    return make


def pop(r, k=1.0, d=0.07):
    """One strand of twine parts: a dry tick and a very short note."""
    f = k * r.uniform(300, 520)
    p = pluck(f, d, 0.05, 0.015, bright=2600, hard=0.6, pos=0.3, seed=("pop", float(r.random())))
    y = unit(body(p, "plank")[:n_of(d)]) * env(d, 0.0004, 0.06)
    tick = bp(noise(0.012, r), 900, 3200) * env(0.012, 0.0003, 0.008)
    y[:len(tick)] += 0.35 * unit(tick)
    return unit(y)


for _k in range(3):
    fx("bite_%02d" % (_k + 1), peak=-4)(_bite(_k))


@fx("snip_cut")
def snip_cut(i, r):
    """The last strands part one after the other (0.12 s), then the strap goes slack: a low flop and a thin string left over."""
    x = zeros(1.6)
    ts = 0.118 * np.linspace(0, 1, 8) ** 0.72                              # slow at first, then faster and faster
    for j, t in enumerate(ts):
        place(x, pop(r, 1.35 - 0.07 * j), t + 0.003 * r.random(), 0.42 + 0.055 * j)
    place(x, unit(fibre(0.12, np.linspace(250, 900, n_of(0.12)), 700, 2600, r)), 0.0, 0.16)
    t0 = 0.122
    place(x, unit(lp(thump(88, 0.30, 0.17, 2.3, r, 0.4), 900)), t0, 0.80)
    flop = bp(noise(0.2, r), 170, 620, 1) * env(0.2, 0.006, 0.15)                       # half a metre of rope falls back on rope
    place(x, unit(flop), t0 + 0.004, 0.55)
    place(x, unit(lp(thump(96, 0.2, 0.1, 1.5, r, 0.2), 500)), t0 + 0.105, 0.28)
    n = n_of(1.3)
    f = mtof(43) * 2 ** (curve([(0, 3.4), (0.10, -0.7), (0.22, 0.25), (0.42, 0), (1.3, -0.12)], n) / 12)
    e = np.zeros(n)
    e[:3000] = pick(SR / 98, 3000, r, 2100, 0.3, 0.22)
    lo = body(string_tv(e, f, 1.0, 0.16, 2200), "guitar")[:n]
    place(x, unit(sat(hp(lo, 85), 1.8)), t0, 0.66)
    n = n_of(0.8)                                                          # the thin twang on top
    f = mtof(67) * 2 ** (curve([(0, 4.5), (0.06, -1.2), (0.13, 0.5), (0.22, -0.1), (0.8, 0)], n) / 12)
    e = np.zeros(n)
    e[:2500] = pick(SR / mtof(67), 2500, r, 3000, 0.25, 0.16)
    place(x, unit(body(string_tv(e, f, 0.7, 0.14, 2600), "uke")[:n]), t0 + 0.008, 0.36)
    fr = fibre(0.3, np.linspace(120, 5, n_of(0.3)), 800, 2400, r)
    place(x, unit(fr) * np.linspace(1, 0, len(fr)), t0 + 0.04, 0.10)
    return room(x, "porch", 0.25)


def whirr(d, r, k=1.0):
    """Twine runs onto a ball that spins faster and faster: turn after turn brushes past, the turns grow into a low hum that rises."""
    n = n_of(d)
    u = np.linspace(0, 1, n)
    f = 24 * 4.2 ** u                                                      # turns per second, two strands each
    ph = np.cumsum(f) / SR
    brush = (0.5 + 0.5 * np.cos(2 * np.pi * ph)) ** 2.5
    soft = tvf(r.standard_normal(n), lambda t, q: bell(q, k * 480 * 3.0 ** np.clip(t / d, 0, 1), 0.5))
    hum = np.sin(2 * np.pi * np.cumsum(k * 98 * 2.6 ** (u ** 1.2)) / SR)
    hum += 0.35 * np.sin(4 * np.pi * np.cumsum(k * 98 * 2.6 ** (u ** 1.2)) / SR)
    swell = np.sin(np.pi * np.clip(u * 1.02, 0, 1) ** 1.7) ** 0.8
    return (unit(soft) * (0.25 + 0.75 * brush) + 0.42 * hum * (0.6 + 0.4 * brush)) * swell


@fx("burst", 2, peak=-6.5)
def burst(i, r):
    """The ball of twine from a pulled strap pops: a round, soft plop like a cork in wool, a breath of fluff, and the little balls hop away."""
    x = zeros(0.55)
    k = [1.0, 1.09][i]
    n = n_of(0.13)
    u = np.linspace(0, 1, n)
    f = k * (150 + 330 * u ** 0.6)                                         # a plop goes up
    place(x, np.sin(2 * np.pi * np.cumsum(f) / SR) * env(0.13, 0.002, 0.10), 0, 0.80)
    place(x, unit(lp(thump(104 * k, 0.16, 0.08, 1.7, r, 0.2), 900)), 0, 0.42)
    puff = tvf(noise(0.17, r), lambda t, q: bell(q, 1300 * k - 4200 * t, 0.6)) * env(0.17, 0.004, 0.12)
    place(x, unit(puff), 0.002, 0.30)
    place(x, unit(fibre(0.06, 420, 600, 1900, r)), 0.0, 0.18)
    for j, t in enumerate([0.036, 0.061, 0.083, 0.112, 0.149]):
        m = PENTA[[4, 6, 5, 7, 8][j]]
        p = pluck(mtof(m) * k ** 0.2, 0.09, 0.07, 0.02, bright=1800, hard=0.4, pos=0.4, seed=("burst", i, j))
        place(x, unit(body(p, "plank")[:n_of(0.09)]) * env(0.09, 0.001, 0.08), t + 0.005 * r.random(), 0.30 - 0.03 * j)
    return room(x, "near", 0.28)


@fx("zip", 3, peak=-4.3)
def zip_(i, r):
    """A strap whips off the ball: strand after strand lets go, the loose end beats the air, and the tip flicks past. As long as the pull (0.42 s).
    In the last 0.2 s it winds itself up: a soft whirr, rounder and faster with every turn. What comes after that is burst."""
    d = 0.43
    n = n_of(d)
    u = np.linspace(0, 1, n)
    k = [1.0, 1.1, 0.91][i]
    ts = poisson(110 + 480 * u ** 1.3, d, r)
    w = ts / d
    g = grains(n_of(d + 0.04), ts, k * 420 * 6.5 ** (w ** 0.9) * np.exp(0.22 * r.standard_normal(len(ts))),
               (0.35 + 0.65 * w) * r.uniform(0.4, 1, len(ts)), 0.0034 - 0.002 * w, r, 0.6)
    # the strand itself sings as it gets shorter
    nz = r.standard_normal(n) * (0.2 + 0.8 * u)
    whizz = string_tv(nz, k * 140 * 5.5 ** (u ** 1.15), 0.10, 0.03, 2600)
    air = tvf(r.standard_normal(n), lambda t, f: bell(f, k * 420 * 5.5 ** np.clip(t / d, 0, 1), 0.45))
    x = zeros(0.95)
    amp = 0.25 + 0.75 * u ** 0.8
    place(x, unit(g), 0, 0.70)
    place(x, unit(whizz) * amp, 0, 0.40)
    place(x, unit(air) * amp, 0, 0.18)
    t, gap = 0.0, 0.098                                                   # the rope beats: wup, wup, wup-wup-wup
    while t < d - 0.02:
        b = lp(noise(0.07, r), 620 * k) * hump(n_of(0.07), 0.3)
        place(x, unit(hp(b, 160)) + 0.25 * np.sin(2 * np.pi * 125 * k * np.arange(len(b)) / SR) * hump(len(b), 0.3), t, 0.22 + 0.34 * t / d)
        t += gap
        gap *= 0.80
    x[n:n + 400] *= np.linspace(1, 0.4, 400)
    place(x, unit(whirr(0.215, r, k)), d - 0.215, 0.75)
    tip = tvf(noise(0.05, r), lambda t, f: bell(f, k * 1500 * 1.7 ** (t / 0.05), 0.5))
    place(x, unit(tip) * hump(len(tip), 0.35), d - 0.022, 0.16)
    m = [74, 76, 71][i]
    ni = n_of(0.35)
    e = np.zeros(ni)
    e[:2500] = pick(SR / mtof(m), 2500, r, 3200, 0.3)
    fl = string_tv(e, mtof(m) * 2 ** (curve([(0, -5), (0.05, 1.0), (0.12, 0), (0.35, 0)], ni) / 12), 0.35, 0.10)
    place(x, unit(body(fl, "uke")), d - 0.015, 0.50)
    place(x, unit(thump(112, 0.14, 0.08, 1.8, r, 0.4)), d - 0.01, 0.45)
    return room(x, "near", 0.35)


def warm_note(m, dur=1.25, vel=0.75, v=0):
    w = (m - 55) / 36
    x = zeros(dur + 0.4)
    place(x, nylon(m, dur, vel, v), 0.0, 1.0 - 0.55 * w)
    place(x, uke(m, dur, vel, v), 0.002, 0.45 + 0.45 * w)
    place(x, musicbox(m + (12 if m < 79 else 0), dur, vel * 0.8, v), 0.001, 0.16)
    return x


def _ladder(k):
    def make(i, r):
        return room(warm_note(PENTA[k], v=k), "porch", 0.28)
    return make


for _k in range(16):
    fx("pluck_%02d" % (_k + 1), fout=0.12, level=-18.5)(_ladder(_k))


@fx("chord_10", fout=0.2)
def chord_10(i, r):
    x = zeros(2.2)
    place(x, strum([55, 59, 62, 67], nylon, 1.7, 0.75, 0.016), 0)
    place(x, strum([67, 62, 67, 71], uke, 1.5, 0.8, 0.013), 0.012)
    place(x, upright(43, 1.2, 0.8), 0.0, 0.8)
    place(x, musicbox(83, 1.6, 0.6), 0.07, 0.45)
    return room(x, "porch", 0.35)


@fx("chord_20", fout=0.25)
def chord_20(i, r):
    x = zeros(2.8)
    place(x, strum([62, 66, 69, 72], uke, 0.16, 0.7, 0.010), 0)
    place(x, strum([50, 57, 60, 66], nylon, 0.17, 0.7, 0.010), 0)
    place(x, upright(38, 0.16, 0.8), 0, 0.8)
    t = 0.19
    place(x, strum([43, 50, 55, 59, 62, 67], nylon, 2.0, 0.85, 0.015), t)
    place(x, strum([67, 62, 67, 71, 74], uke, 1.8, 0.9, 0.014), t + 0.01)
    place(x, upright(43, 1.5, 0.9), t, 0.9)
    for j, m in enumerate([79, 83, 86]):
        place(x, musicbox(m, 1.6, 0.6, j), t + 0.08 + 0.075 * j, 0.45)
    return room(x, "porch", 0.4)


@fx("chord_30", fout=0.3)
def chord_30(i, r):
    x = zeros(3.8)
    for t, gc, uc, b in ((0, [48, 55, 60, 64], [67, 60, 64, 72], 36), (0.20, [50, 57, 62, 66], [69, 62, 66, 74], 38)):
        place(x, strum(gc, nylon, 0.17, 0.75, 0.010), t)
        place(x, strum(uc, uke, 0.16, 0.8, 0.009), t)
        place(x, upright(b, 0.18, 0.85), t, 0.8)
    t = 0.40
    place(x, strum([43, 50, 55, 59, 62, 67], nylon, 2.8, 0.95, 0.016), t)
    place(x, strum([67, 67, 71, 74, 79], uke, 2.4, 0.95, 0.015), t + 0.01)
    place(x, upright(31, 2.2, 1.0), t, 0.9)
    place(x, clap(1), t, 0.35)
    for j, m in enumerate([67, 71, 74, 76, 79, 83, 86, 91]):
        place(x, banjo(m, 0.9, 0.62, j), t + 0.05 + 0.062 * j, 0.55)
        place(x, musicbox(m + 12 if m < 84 else m, 1.6, 0.6, j), t + 0.08 + 0.062 * j, 0.30)
    return room(x, "barn", 0.35)


# ---------------------------------------------------------------- rakes and engines

@fx("rake", 4)
def rake(i, r):
    d = [0.30, 0.34, 0.27, 0.32][i]
    n = n_of(d)
    u = np.linspace(0, 1, n)
    a = hump(n, 0.32)
    x = zeros(0.6)
    g = fibre(d, 260 + 700 * a, 420, 2600, r, 0.0022, 0.45)[:n] * a
    # four tines catching strands one after another
    tine = np.zeros(n)
    for k in range(4):
        rate = r.uniform(55, 95)
        ts = np.cumsum(r.uniform(0.6, 1.4, 40) / rate) + 0.008 * k
        ts = ts[ts < d - 0.01]
        tine += grains(n, ts, r.uniform(320, 900, len(ts)), r.uniform(0.4, 1, len(ts)), np.full(len(ts), 0.004), r, 0.65)
    bed = tvf(r.standard_normal(n), lambda t, f: bell(f, 700 + 1300 * np.sin(np.pi * np.clip(t / d, 0, 1)), 0.6))
    place(x, unit(g), 0, 0.6)
    place(x, unit(tine * a), 0, 0.45)
    place(x, unit(bed * a), 0, 0.28)
    place(x, unit(lp(thump([82, 74, 90, 78][i], 0.24, 0.14, 1.5, r, 0.25), 600)), 0.01, 0.75)
    for k in range(3):
        place(x, unit(mute(int(r.choice([43, 45, 47, 50, 52])), 0.16, 0.5, k)), 0.04 + 0.07 * k + 0.02 * r.random(), 0.22)
    return room(x, "near", 0.3)


@fx("rake_hose", 2)
def rake_hose(i, r):
    d = 0.36
    n = n_of(d)
    u = np.linspace(0, 1, n)
    k = [1.0, 0.86][i]
    s = slip(d, k * (70 + 90 * np.sin(np.pi * u ** 0.7)), r, fn=260, rough=0.35)
    rub = string_tv(lp(s, 1500), k * 2 ** (curve([(0, 2), (0.09, 8), (0.36, -5)], n) / 12) * 130, 0.16, 0.05, 1500)
    rub = tvf(rub, lambda t, f: 0.3 + 2.2 * bell(f, k * (420 + 700 * np.sin(np.pi * np.clip(t / d, 0, 1))), 0.35))
    x = zeros(0.65)
    place(x, unit(rub) * hump(n, 0.3) ** 0.6, 0, 0.8)
    place(x, unit(thump(105 * k, 0.2, 0.12, 1.5, r, 0.2)), 0.0, 0.7)
    # the tube pops back
    po = modal(np.array([210, 395, 610]) * k, [1, .6, .3], [.09, .06, .04], 0.16, r)
    place(x, unit(po * (1 + 0.0 * tt(0.16))), 0.23, 0.5)
    place(x, unit(fibre(d, 120, 700, 2000, r)), 0.02, 0.12)
    return room(x, "near", 0.3)


@fx("rake_cable", 2)
def rake_cable(i, r):
    k = [1.0, 1.19][i]
    nn = np.arange(1, 17)
    fr = 196 * k * nn * np.sqrt(1 + 0.012 * nn ** 2)
    am = nn ** -0.55 * np.abs(np.sin(nn * 0.9)) + 0.05
    ping = modal(fr, am, 1.5 / (1 + 0.16 * nn), 1.1, r)
    # steel sends its high notes first
    chirp_t = tt(0.10)
    cf = 350 + 4200 * np.exp(-chirp_t / 0.018)
    ch = np.sin(2 * np.pi * np.cumsum(cf) / SR) * np.exp(-chirp_t / 0.03) * np.clip(chirp_t / 0.002, 0, 1)
    x = zeros(1.2)
    place(x, unit(fibre(0.12, 500, 1500, 4200, r, 0.0016, 0.6)), 0, 0.30)
    place(x, unit(ping), 0.03, 0.60)
    place(x, unit(ch), 0.03, 0.20)
    place(x, unit(ping[:n_of(0.6)]) * np.linspace(1, 0, n_of(0.6)), 0.145, 0.25)
    place(x, unit(thump(92, 0.18, 0.1, 1.6, r, 0.3)), 0.0, 0.6)
    return room(lp(x, 6500, 1), "near", 0.4)


def harmonics_loop(sec, base, amps, r, fm=0.0):
    """Periodic sum of harmonics: base is rounded to a whole number of turns per loop."""
    n = n_of(sec)
    c = round(base * sec)
    ph = 2 * np.pi * c * np.arange(n) / n
    if fm:
        ph = ph + fm * smooth_loop(r, sec, 9)
    return sum(a * np.sin(k * ph + 6.28 * r.random()) for k, a in enumerate(amps, 1) if k * base < 9000)


def smooth_loop(r, sec, top):
    """Slow periodic random curve with unit deviation."""
    return loop_noise(sec, r, lambda f: (f < top) * 1.0)


@fx("grind_loop", loop=True, peak=-7, shelf=-8)
def grind_loop(i, r):
    s = 1.5
    motor = harmonics_loop(s, 146, [.5, .6, .8, .5, .6, .4, .4, .4, .3, .25, .2, .15], r, 0.25)
    gear = harmonics_loop(s, 1012, [.5, .25, .12], r, 0.9)
    grit = loop_noise(s, r, lambda f: bell(f, 2700, 0.6) + 0.5 * bell(f, 900, 0.5))
    n = len(grit)
    am = 1 + 0.35 * np.sin(2 * np.pi * 54 * np.arange(n) / n) + 0.30 * smooth_loop(r, s, 25)
    ts = np.sort(r.random(150)) * s
    sp = grains(n, ts, r.uniform(1800, 4800, 150), r.random(150) ** 2, np.full(150, .003), r, 0.6, loop=True)
    cable = loop_noise(s, r, lambda f: sum(bell(f, q, 0.03) for q in (415, 980, 1710, 2460)))
    x = 0.55 * rmsn(motor) + 0.30 * rmsn(gear) + 0.60 * rmsn(grit * np.clip(am, 0.2, 2)) + 0.25 * rmsn(sp)
    x += 0.75 * rmsn(cable * np.clip(am, 0.3, 2))
    return circ(lambda y: hp(body(y, "tin", 1.2)[:len(y)], 90), x, 0.5)


@fx("motor_loop", loop=True, peak=-6)
def motor_loop(i, r):
    s = 2.0
    x = zeros(s)
    k = 46
    for j in range(k):
        g = (1.0 if j % 2 == 0 else 0.72) * r.uniform(0.85, 1.1)
        p = thump(64, 0.12, 0.07, 2.2, r, 0.5)
        p += 0.5 * modal([128, 243, 415, 730], [1, .7, .45, .2], [.06, .045, .03, .02], 0.12, r)
        place_loop(x, p, s * (j + 0.035 * r.standard_normal()) / k, g)
    for j in range(k // 2):
        place_loop(x, woodblock(86, j % 3) * 0.12, s * (j + 0.5) / (k // 2), r.uniform(0.6, 1))
    air = loop_noise(s, r, lambda f: bell(f, 420, 0.7) + 0.25 * bell(f, 1500, 0.5))
    x = 0.55 * rmsn(x) + 0.55 * rmsn(hp_loop(x, 260))
    x += 0.30 * rmsn(air * (1 + 0.6 * np.sin(2 * np.pi * k * np.arange(len(x)) / len(x))))
    x += 0.28 * rmsn(harmonics_loop(s, 184, [1, .7, .5, .4, .2], r, 0.2))
    return circ(lambda y: body(y, "barrel", 0.8)[:len(y)], x, 0.5)


@fx("spark", peak=-8)
def spark(i, r):
    x = zeros(0.45)
    ts = np.r_[0.0, 0.012, 0.03, poisson(np.linspace(120, 8, n_of(0.3)), 0.3, r)]
    k = len(ts)
    place(x, grains(n_of(0.4), ts, r.uniform(1600, 5200, k), r.random(k) ** 1.5 * np.exp(-ts * 6) + 0.1, np.full(k, .0025), r, 0.5), 0)
    bz = np.sign(np.sin(2 * np.pi * 120 * tt(0.14))) * env(0.14, 0.001, 0.12)
    place(x, lp(hp(bz, 300), 2400), 0.0, 0.25)
    place(x, modal([2150, 3480], [1, .5], [.12, .07], 0.2, r), 0.0, 0.22)
    return room(x, "near", 0.3)


# ---------------------------------------------------------------- boots, feet, body

def velcro(d, r, rate0, rate1, f1=700, f2=3600):
    n = n_of(d)
    ts = poisson(np.linspace(rate0, rate1, n), d, r)
    k = len(ts)
    w = ts / d
    g = grains(n_of(d + 0.02), ts, f1 * (f2 / f1) ** np.clip(0.25 + 0.5 * w + 0.22 * r.standard_normal(k), 0, 1),
               r.uniform(0.3, 1, k), np.full(k, .0016), r, 0.3)
    bed = tvf(r.standard_normal(len(g)), lambda t, f: bell(f, 1300 + 1200 * np.clip(t / d, 0, 1), 0.7))
    flut = 1 + 0.6 * signal.resample_poly(r.standard_normal(len(g) // 400 + 2), 400, 1)[:len(g)]
    return unit(g) + 0.30 * unit(bed * np.clip(flut, 0.1, 2.2))


@fx("boots_on")
def boots_on(i, r):
    x = zeros(0.95)
    for t, m in ((0.0, 47), (0.26, 54)):
        place(x, unit(velcro(0.09, r, 700, 200)) * np.linspace(1, 0.2, n_of(0.09 + 0.02)), t, 0.32)
        place(x, unit(thump(95 if t == 0 else 108, 0.2, 0.12, 1.7, r, 0.35)), t + 0.045, 0.8)
    place(x, unit(uke(62, 0.25, 0.7)), 0.36, 0.30)
    place(x, unit(uke(69, 0.45, 0.7, 1)), 0.44, 0.36)
    return room(x, "near", 0.35)


@fx("boots_off")
def boots_off(i, r):
    x = zeros(0.75)
    v = velcro(0.40, r, 220, 900)
    v *= np.r_[np.linspace(0.35, 1, len(v) - 300), np.linspace(1, 0, 300)]
    place(x, unit(v), 0, 0.85)
    place(x, unit(thump(120, 0.15, 0.08, 1.8, r, 0.4)), 0.40, 0.6)
    place(x, unit(mute(45, 0.2, 0.6)), 0.40, 0.3)
    return room(x, "near", 0.3)


@fx("step_dirt", 4, peak=-11)
def step_dirt(i, r):
    x = zeros(0.26)
    place(x, unit(lp(thump(r.uniform(72, 92), 0.14, 0.08, 1.5, r, 0.4), 500)), 0.0, 0.6)
    for t, d, a in ((0.0, 0.07, 0.7), (0.055, 0.10, 0.5)):
        g = fibre(d, 900, 500, 2600, r, 0.0014, 0.15)
        place(x, unit(g) * hump(len(g), 0.3), t, a)
    return room(lp(x, 5200, 1), "near", 0.15)


@fx("step_velcro", 4, peak=-10)
def step_velcro(i, r):
    x = zeros(0.26)
    place(x, unit(thump(r.uniform(95, 120), 0.12, 0.07, 1.5, r, 0.3)), 0.0, 0.55)
    v = velcro(0.10, r, 500, 1000, 800, 3400)
    place(x, unit(v) * np.linspace(0.4, 1, len(v)) * np.r_[np.ones(len(v) - 200), np.linspace(1, 0, 200)], 0.035, 0.65)
    return room(x, "near", 0.2)


@fx("step_wood", 3, peak=-9)
def step_wood(i, r):
    k = [1.0, 1.1, 0.93][i]
    x = thump(88 * k, 0.28, 0.1, 1.4, r, 0.5)
    x = body(x + 0.1 * lp(noise(0.28, r), 2000) * env(0.28, 0.0008, 0.04), "plank", 0.8)
    return room(lp(x, 3800), "near", 0.3)


@fx("jump", peak=-9)
def jump(i, r):
    x = zeros(0.4)
    n = n_of(0.32)
    e = np.zeros(n)
    e[:2500] = pick(SR / 196, 2500, r, 1800, 0.3)
    b = string_tv(e, 175 * 2 ** (curve([(0, 0), (0.16, 9), (0.32, 11)], n) / 12), 0.25, 0.06)
    place(x, unit(body(b, "guitar")), 0, 0.6)
    cl = tvf(r.standard_normal(n), lambda t, f: bell(f, 500 + 2600 * t, 0.6)) * hump(n, 0.35)
    place(x, unit(cl), 0, 0.30)
    place(x, unit(fibre(0.05, 500, 500, 1800, r)), 0, 0.25)
    return room(x, "near", 0.2)


@fx("land", peak=-6)
def land(i, r):
    x = zeros(0.45)
    place(x, unit(thump(66, 0.3, 0.17, 1.9, r, 0.35)), 0, 1.0)
    g = fibre(0.14, np.linspace(1400, 100, n_of(0.14)), 450, 2300, r, 0.0016, 0.2)
    place(x, unit(g) * np.linspace(1, 0, len(g)), 0.004, 0.45)
    place(x, unit(mute(38, 0.25, 0.5)), 0.0, 0.3)
    return room(x, "near", 0.25)


# ---------------------------------------------------------------- gathering and selling

def _plink(k):
    def make(i, r):
        m = PENTA[k] + 12
        x = zeros(0.42)
        place(x, marimba(m, 0.35, 0.5, 1), 0)
        place(x, mute(m, 0.12, 0.4, 1), 0, 0.25)
        return room(lp(x, 6000, 1), "near", 0.3)
    return make


for _k in range(16):
    fx("plink_%02d" % (_k + 1), peak=-9, fout=0.05, level=-23)(_plink(_k))


def wicker(d, r, f=(60, 110)):
    s = slip(d, np.linspace(f[0], f[1], n_of(d)), r, fn=520, rough=0.5)
    return unit(body(lp(s, 3000), "plank"))[:n_of(d)] * hump(n_of(d), 0.4)


@fx("basket_full", peak=-6)
def basket_full(i, r):
    x = zeros(1.1)
    place(x, wicker(0.3, r), 0.0, 0.30)
    place(x, unit(lp(thump(105, 0.2, 0.12, 1.5, r, 0.3), 900)), 0.10, 0.6)
    for t, m in ((0.12, 79), (0.21, 83), (0.30, 86)):
        place(x, marimba(m, 0.5, 0.7), t, 2.4)
        place(x, uke(m - 12, 0.6, 0.7), t, 2.0)
    return room(x, "porch", 0.3)


@fx("pour")
def pour(i, r):
    x = zeros(1.7)
    rate = curve([(0, 12), (0.25, 48), (0.8, 40), (1.2, 4)], n_of(1.2))
    for j, t in enumerate(poisson(rate, 1.2, r)):
        f = r.uniform(120, 330) * (1 + 0.25 * t)
        b = thump(f, 0.13, r.uniform(0.04, 0.08), 1.35, r, 0.35)
        place(x, b, t, r.uniform(0.35, 1))
        if r.random() < 0.35:
            place(x, marimba(int(r.choice(PENTA[2:9])), 0.2, 0.4, j), t, 1.2)
    nz = lp(hp(noise(1.2, r), 300), 1800) * hump(n_of(1.2), 0.35)
    place(x, unit(nz), 0, 0.28)
    x = 0.55 * unit(x) + unit(body(x, "barrel", 0.6)[:len(x)])
    return room(x, "barn", 0.22)


@fx("knit_loop", loop=True, peak=-8)
def knit_loop(i, r):
    s = 2.0
    x = zeros(s)
    for j in range(16):
        t = s * j / 16
        a = [1.0, 0.55, 0.8, 0.5][j % 4]
        place_loop(x, woodblock([84, 88, 84, 91][j % 4], j % 4), t + 0.003 * r.standard_normal(), a)
        tk = modal([1850, 2790, 4100], [1, .5, .2], [.05, .035, .02], 0.08, r)
        place_loop(x, tk, t + 0.014, 0.13 * a)
        place_loop(x, unit(fibre(0.05, 500, 900, 2600, r)), t + 0.05, 0.07)
    for j in range(4):
        place_loop(x, stomp(j), s * j / 4, 0.75)
        place_loop(x, mute(43 if j % 2 == 0 else 50, 0.2, 0.6, j), s * (j + 0.5) / 4, 1.4)
    wh = loop_noise(s, r, lambda f: bell(f, 480, 0.6))
    x += 0.022 * wh * (1 + 0.6 * np.sin(2 * np.pi * 4 * np.arange(len(x)) / len(x)))
    ir = room_ir("near").mean(axis=1)
    return circ(lambda y: y + 0.4 * conv(y, ir)[:len(y)], x, 0.5)


def coin_ring(f, r, d=0.5):
    return modal([f, f * 1.52, f * 2.31, f * 2.9], [1, .55, .25, .1], [.34, .22, .12, .07], d, r, 0.0005)


@fx("coin", 3, peak=-7)
def coin(i, r):
    m = [86, 88, 91][i]
    x = zeros(0.7)
    place(x, coin_ring(mtof(m), r), 0, 0.5)
    place(x, coin_ring(mtof(m + 5), r), 0.065, 0.7)
    place(x, uke(m - 12, 0.4, 0.7), 0.065, 2.2)
    place(x, woodblock(77, i), 0, 0.35)
    return room(x, "near", 0.35)


@fx("cash_big", fout=0.2)
def cash_big(i, r):
    x = zeros(2.4)
    place(x, unit(thump(90, 0.25, 0.14, 1.6, r, 0.5)), 0, 0.7)
    for j in range(5):
        place(x, woodblock(74 + j, j), 0.03 * j, 0.35)
    for a, f in ((1, 1568), (0.6, 2349)):
        place(x, modal([f, f * 2.76], [1, .2], [1.1, .3], 1.4, r), 0.17, 0.30 * a)
    place(x, strum([55, 59, 62, 67], nylon, 1.6, 0.85, 0.013), 0.18, 1.6)
    place(x, strum([67, 71, 74, 79], uke, 1.4, 0.85, 0.013), 0.19, 1.6)
    place(x, upright(43, 1.0, 0.9), 0.18, 1.4)
    ts = poisson(curve([(0, 34), (0.5, 16), (0.9, 3)], n_of(0.9)), 0.9, r)
    for t in ts:
        place(x, coin_ring(r.uniform(1300, 2600), r, 0.3), 0.22 + t, r.uniform(0.04, 0.13))
    return room(x, "porch", 0.3)


@fx("buy", peak=-5)
def buy(i, r):
    x = zeros(1.0)
    place(x, unit(thump(120, 0.16, 0.08, 1.5, r, 0.4)), 0, 0.45)
    place(x, woodblock(79), 0, 0.6)
    place(x, uke(67, 0.22, 0.75), 0.05, 2.4)
    place(x, uke(74, 0.8, 0.85, 1), 0.15, 2.8)
    place(x, nylon(59, 0.7, 0.7), 0.15, 2.0)
    place(x, coin_ring(1760, r), 0.155, 0.16)
    return room(x, "porch", 0.25)


@fx("deny", peak=-8)
def deny(i, r):
    x = zeros(0.65)
    for t, m in ((0, 52), (0.13, 51)):
        place(x, mute(m, 0.22, 0.75), t, 3.0)
        place(x, mute(m - 12, 0.22, 0.75), t, 2.4)
        place(x, woodblock(62), t, 0.4)
    return room(lp(x, 2600), "near", 0.25)


# ---------------------------------------------------------------- interface

@fx("ui_tick", peak=-15)
def ui_tick(i, r):
    x = zeros(0.14)
    place(x, woodblock(84), 0, 0.8)
    place(x, mute(79, 0.08, 0.4), 0, 0.8)
    return lp(x, 4500)


@fx("ui_open", peak=-12)
def ui_open(i, r):
    x = zeros(0.75)
    for j, m in enumerate((67, 71, 74)):
        place(x, uke(m, 0.45, 0.6, j), 0.045 * j, 1.0)
    cl = tvf(noise(0.16, r), lambda t, f: bell(f, 900 + 9000 * t, 0.5)) * hump(n_of(0.16), 0.4)
    place(x, unit(cl), 0, 0.035)
    return room(x, "near", 0.35)


@fx("ui_close", peak=-13)
def ui_close(i, r):
    x = zeros(0.6)
    for j, m in enumerate((74, 71, 67)):
        place(x, uke(m, 0.12 if j < 2 else 0.35, 0.55, j), 0.042 * j, 1.0)
    place(x, woodblock(72), 0.084, 0.06)
    return room(x, "near", 0.3)


def paper(d, r, up=True):
    n = n_of(d)
    fc = (lambda t: 1500 + 2200 * np.clip(t / d, 0, 1)) if up else (lambda t: 3400 - 1800 * np.clip(t / d, 0, 1))
    x = tvf(r.standard_normal(n), lambda t, f: bell(f, fc(t), 0.65))
    g = 1 + 0.7 * signal.resample_poly(r.standard_normal(n // 260 + 2), 260, 1)[:n]
    return unit(x * np.clip(g, 0.15, 2.3) * hump(n, 0.45))


@fx("page", peak=-12)
def page(i, r):
    x = zeros(0.42)
    place(x, paper(0.24, r), 0, 0.8)
    place(x, unit(fibre(0.2, 120, 1200, 3600, r)), 0.02, 0.22)
    place(x, unit(thump(170, 0.09, 0.05, 1.3, r, 0.5)), 0.23, 0.35)
    return room(lp(x, 6500), "near", 0.2)


@fx("haggle_hit", peak=-5)
def haggle_hit(i, r):
    x = zeros(0.8)
    place(x, woodblock(84), 0, 0.9)
    place(x, uke(79, 0.5, 0.9), 0.0, 3.0)
    place(x, uke(74, 0.5, 0.8, 1), 0.012, 2.2)
    place(x, banjo(67, 0.4, 0.8), 0.0, 1.8)
    return room(x, "near", 0.35)


@fx("haggle_miss", peak=-8)
def haggle_miss(i, r):
    x = zeros(0.7)
    n = n_of(0.55)
    e = np.zeros(n)
    e[:2500] = pick(SR / 147, 2500, r, 1500, 0.35)
    b = string_tv(e, 147 * 2 ** (curve([(0, 0.4), (0.12, 0), (0.5, -5)], n) / 12), 0.5, 0.07)
    place(x, unit(body(b, "guitar")), 0, 0.9)
    place(x, unit(thump(110, 0.14, 0.07, 1.4, r, 0.4)), 0, 0.5)
    return room(x, "near", 0.25)


def lick(x, notes, inst, mul=2.0):
    for j, (t, m, d, v) in enumerate(notes):
        place(x, inst(m, d, v, j), t, mul)


@fx("haggle_win", fout=0.2)
def haggle_win(i, r):
    x = zeros(1.9)
    lick(x, [(0, 62, .1, .7), (.085, 64, .1, .7), (.17, 67, .1, .8), (.255, 71, .1, .8), (.34, 74, .12, .85), (.46, 71, .1, .7), (.545, 79, 1.0, .95)], banjo, 2.0)
    place(x, strum([55, 59, 62, 67], nylon, 1.1, 0.8, 0.012), 0.545, 1.6)
    place(x, strum([67, 62, 67, 71], uke, 1.0, 0.8, 0.012), 0.55, 1.4)
    place(x, upright(43, 0.9, 0.9), 0.545, 1.5)
    place(x, clap(0), 0.545, 0.4)
    return room(x, "porch", 0.3)


# ---------------------------------------------------------------- slack shack

@fx("crank", 3, peak=-6)
def crank(i, r):
    x = zeros(0.6)
    d = 0.34
    k = [4, 5, 4][i]
    for j in range(k):
        t = d * j / k + 0.004 * r.standard_normal() + 0.004
        place(x, unit(body(modal([880, 1430, 2210], [1, .6, .3], [.05, .035, .02], 0.1, r), "plank")), t, 0.42)
        place(x, unit(thump(130, 0.08, 0.05, 1.4, r, 0.4)), t, 0.4)
    s = slip(d, np.linspace(45, 80, n_of(d)) * [1, 1.15, .9][i], r, fn=380, rough=0.35)
    place(x, unit(body(lp(s, 2200), "plank"))[:n_of(d)] * hump(n_of(d), 0.5), 0, 0.22)
    return room(x, "near", 0.35)


def slide_fx(points, d, r, t60=1.6, m0=55, tone=2200, bd="reso", re=None):
    """A string whose pitch follows points (sec, midi)."""
    n = n_of(d)
    mc = curve(points, n)
    e = np.zeros(n)
    for t, a in (re or [(0.0, 1.0)]):
        place(e, pick(SR / float(mtof(mc[int(t * SR)])), 3000, r, tone, 0.25), t, a)
    v = 0.12 * np.sin(2 * np.pi * 5.3 * np.arange(n) / SR) * np.clip(np.arange(n) / SR - 0.35, 0, 0.5) * 2
    y = string_tv(e, mtof(mc + v), t60, t60 * 0.16, 3500)
    return unit(sat(body(y, bd)[:n], 1.6))


@fx("slack_good", peak=-5)
def slack_good(i, r):
    x = zeros(1.2)
    place(x, slide_fx([(0, 71.5), (0.07, 71.5), (0.30, 67), (1.0, 67)], 1.0, r, 1.4), 0, 0.8)
    place(x, uke(74, 0.7, 0.6), 0.20, 1.8)
    place(x, nylon(55, 0.8, 0.6), 0.20, 1.6)
    return room(x, "porch", 0.3)


@fx("slack_bad", peak=-6)
def slack_bad(i, r):
    x = zeros(0.95)
    d = 0.5
    s = slip(d, np.linspace(70, 190, n_of(d)), r, fn=600, rough=0.25)
    place(x, unit(body(lp(s, 2800), "cello"))[:n_of(d)] * np.linspace(0.5, 1, n_of(d)), 0, 0.42)
    place(x, slide_fx([(0, 50), (0.45, 56.5), (0.8, 57)], 0.8, r, 0.8), 0.0, 0.5)
    place(x, mute(44, 0.3, 0.8), 0.48, 3.0)
    place(x, mute(45, 0.3, 0.8), 0.49, 3.0)
    place(x, unit(thump(95, 0.16, 0.1, 1.5, r, 0.3)), 0.48, 0.5)
    return room(x, "near", 0.3)


@fx("slack_done", fout=0.3)
def slack_done(i, r):
    x = zeros(3.0)
    place(x, slide_fx([(0, 79), (0.16, 79), (1.35, 55), (2.6, 55)], 2.6, r, 2.6), 0, 0.8)
    place(x, slide_fx([(0, 74), (0.16, 74), (1.35, 50), (2.6, 50)], 2.6, r, 2.6), 0.02, 0.45)
    n = n_of(1.5)
    sigh = tvf(r.standard_normal(n), lambda t, f: bell(f, 1500 * np.exp(-t * 1.0) + 250, 0.5)) * hump(n, 0.3)
    place(x, unit(sigh), 0.1, 0.14)
    place(x, strum([43, 50, 55, 59, 62, 67], nylon, 1.5, 0.6, 0.035), 1.32, 1.8)
    place(x, upright(31, 1.4, 0.7), 1.32, 1.3)
    return room(x, "barn", 0.3)


# ---------------------------------------------------------------- rewards

@fx("chore_done", fout=0.2)
def chore_done(i, r):
    x = zeros(2.3)
    s = 0.105
    seq = [62, 67, 71, 74, 71, 67, 69, 71, 74, 76]
    lick(x, [(s * j + (0.012 if j % 2 else 0), m, 0.16, 0.95 if j % 4 == 0 else 0.7) for j, m in enumerate(seq)], banjo, 1.9)
    t = s * 10
    place(x, banjo(79, 1.0, 0.95), t, 2.0)
    place(x, banjo(71, 1.0, 0.8, 1), t + 0.012, 1.6)
    place(x, strum([55, 59, 62, 67], nylon, 0.95, 0.85, 0.012), t, 1.6)
    place(x, upright(43, 0.8, 0.9), t, 1.5)
    for k, m in ((0, 43), (4, 38), (8, 40)):
        place(x, upright(m, 0.22, 0.7), s * k, 1.2)
    place(x, clap(0), t, 0.4)
    place(x, stomp(0), 0, 0.5)
    return room(x, "porch", 0.28)


@fx("unlock", fout=0.25)
def unlock(i, r):
    x = zeros(3.0)
    for j, t in enumerate((0.0, 0.11, 0.20)):
        place(x, unit(thump(170 - 25 * j, 0.14, 0.07, 2.3, r, 0.6)), t, 0.6)
        place(x, unit(fibre(0.05, 700, 900, 3000, r)), t, 0.28)
        place(x, unit(mute(50 - 3 * j, 0.25, 0.8, j)), t + 0.004, 0.5)
    for j, t in enumerate((0.36, 0.41, 0.50, 0.53, 0.62, 0.68, 0.75, 0.80)):
        f = r.uniform(2300, 3300)
        place(x, modal([f, f * 1.48], [1, .4], [.08, .05], 0.12, r), t, 0.07)
        bz = np.sign(np.sin(2 * np.pi * 120 * tt(0.045)))
        place(x, lp(hp(bz, 350), 2200) * hump(n_of(0.045), 0.2), t, 0.10)
    n = n_of(1.9)
    hum = sum(np.sin(2 * np.pi * 120 * k * tt(1.9)) / k for k in (1, 2, 3, 5))
    place(x, hum * curve([(0, 0), (0.1, 1), (0.5, 0.6), (1.8, 0)], n), 0.80, 0.028)
    for j, m in enumerate((62, 67, 71)):
        place(x, banjo(m, 0.14, 0.8, j), 0.86 + 0.10 * j, 1.8)
        place(x, uke(m + 12, 0.14, 0.6, j), 0.86 + 0.10 * j, 1.0)
    t = 1.16
    place(x, strum([43, 50, 55, 59, 62, 67], nylon, 1.4, 0.9, 0.014), t, 1.5)
    place(x, strum([67, 67, 71, 74, 79], uke, 1.3, 0.9, 0.014), t, 1.4)
    place(x, banjo(74, 1.0, 0.9), t, 1.7)
    place(x, upright(43, 1.1, 0.9), t, 1.3)
    place(x, musicbox(91, 1.2, 0.6), t + 0.08, 0.7)
    return room(x, "porch", 0.32)


@fx("ribbon", fout=0.25)
def ribbon(i, r):
    x = zeros(2.6)
    for j, m in enumerate((67, 71, 74, 79, 83)):
        place(x, musicbox(m + 12, 1.6, 0.65, j), 0.075 * j, 1.1)
        place(x, uke(m, 0.9, 0.75, j), 0.075 * j, 1.7)
    place(x, strum([48, 55, 60, 64], nylon, 0.4, 0.7, 0.012), 0.45, 1.2)
    place(x, strum([72, 76, 79], uke, 0.36, 0.75, 0.012), 0.45, 1.2)
    place(x, strum([43, 50, 55, 59, 62, 67], nylon, 1.3, 0.8, 0.014), 0.80, 1.4)
    place(x, strum([71, 74, 79, 83], uke, 1.2, 0.85, 0.014), 0.80, 1.5)
    place(x, musicbox(91, 1.4, 0.7), 0.82, 1.1)
    place(x, upright(43, 1.0, 0.7), 0.80, 1.0)
    return room(x, "porch", 0.35)


@fx("postcard", peak=-6, fout=0.3)
def postcard(i, r):
    x = zeros(3.6)
    place(x, paper(0.22, r), 0, 0.10)
    for t, m in ((0.22, 67), (0.52, 74), (1.14, 72), (1.44, 71)):
        place(x, musicbox(m + 12, 2.0, 0.62), t, 1.6)
    place(x, nylon(55, 1.6, 0.5), 0.52, 1.0)
    place(x, nylon(52, 1.6, 0.5), 1.44, 1.0)
    place(x, nylon(60, 1.5, 0.4, 1), 1.45, 0.8)
    return room(x, "lounge", 0.35)


@fx("curio_found", peak=-4, fout=0.35)
def curio_found(i, r):
    x = zeros(3.4)
    for j, m in enumerate((67, 73, 74, 78, 81, 85, 90)):
        place(x, musicbox(m + (0 if m > 80 else 12), 1.8, 0.45 + 0.03 * j, j), 0.10 * j + 0.012 * r.standard_normal() + 0.02, 1.2)
    n = n_of(2.3)
    f = mtof(curve([(0, 74), (0.5, 78), (0.9, 81), (2.3, 81)], n))
    place(x, singing_saw(f, curve([(0, 0), (0.7, 1), (1.3, .8), (2.25, 0), (2.3, 0)], n), 3), 0.15, 0.075)
    b = bowed(np.full(n, float(mtof(50))), curve([(0, 0), (0.8, 1), (2.2, 0), (2.3, 0)], n), 4, 1.7)
    place(x, b, 0.0, 0.05)
    return room(x, "lounge", 0.45)


@fx("curio_sold", fout=0.2)
def curio_sold(i, r):
    x = zeros(1.8)
    place(x, unit(thump(112, 0.2, 0.1, 1.6, r, 0.7)), 0, 0.8)      # the rubber stamp
    place(x, woodblock(67), 0.004, 0.6)
    place(x, coin_ring(1568, r), 0.20, 0.20)
    place(x, coin_ring(2093, r), 0.27, 0.22)
    place(x, strum([60, 64, 67, 72], uke, 0.25, 0.75, 0.012), 0.24, 1.8)
    place(x, strum([55, 62, 67, 71], nylon, 1.1, 0.8, 0.013), 0.46, 1.8)
    place(x, strum([67, 71, 74, 79], uke, 1.0, 0.85, 0.013), 0.46, 1.8)
    place(x, upright(43, 0.8, 0.8), 0.46, 1.3)
    return room(x, "porch", 0.28)


def button_tick(r, f=None, d=0.06):
    f = f or r.uniform(1100, 2900)
    return modal([f, f * 1.72, f * 2.6], [1, .5, .2], [d, d * .6, d * .4], 0.12, r, 0.0003)


@fx("button_burst")
def button_burst(i, r):
    x = zeros(2.0)
    place(x, unit(modal([410, 655, 1040, 1530], [1, .7, .5, .3], [.22, .16, .1, .07], 0.4, r)), 0, 0.35)
    place(x, unit(thump(105, 0.25, 0.14, 2.6, r, 0.6)), 0.0, 0.9)
    place(x, slide_fx([(0, 55), (0.18, 67), (0.5, 69)], 0.5, r, 0.5), 0.01, 0.30)
    for j in range(40):
        t, f, a = 0.05 + abs(r.normal(0.10, 0.16)), r.uniform(1000, 2700), r.uniform(0.3, 1)
        gap = r.uniform(0.12, 0.30)
        for b in range(6):
            if t < 1.6:
                place(x, button_tick(r, f * r.uniform(0.98, 1.02)), t, 0.22 * a)
            t += gap
            gap *= 0.70
            a *= 0.72
    return room(x, "near", 0.35)


@fx("button_get", 3, peak=-8)
def button_get(i, r):
    m = [79, 83, 86][i]
    x = zeros(0.45)
    place(x, button_tick(r, 1650 + 180 * i, 0.05), 0, 0.4)
    place(x, uke(m, 0.32, 0.75, i), 0.018, 2.6)
    place(x, marimba(m, 0.3, 0.6, i), 0.018, 1.4)
    return room(x, "near", 0.3)


# ---------------------------------------------------------------- The Reverend (a firework)

@fx("firework_fuse", loop=True, peak=-12, shelf=-7)
def firework_fuse(i, r):
    s = 1.0
    h = loop_noise(s, r, lambda f: bell(f, 3300, 0.6) + 0.4 * bell(f, 1200, 0.6))
    n = len(h)
    h *= np.clip(1 + 0.45 * smooth_loop(r, s, 30), 0.2, 2.2)
    k = 130
    g = grains(n, np.sort(r.random(k)), r.uniform(1300, 5200, k), r.random(k) ** 2.2, np.full(k, .0018), r, 0.4, loop=True)
    return 0.5 * unit(h) + 0.8 * unit(g) + 0.2 * unit(loop_noise(s, r, lambda f: bell(f, 260, 0.6)))


def _boom(size, r):
    d = [1.9, 2.7, 3.8][size]
    f = [72, 56, 43][size]
    x = zeros(d + 0.4)
    t = tt(d)
    fr = f * (1 + 2.6 * np.exp(-t / 0.028)) * np.exp(-t * 0.35)
    body_ = np.sin(2 * np.pi * np.cumsum(fr) / SR) * env(d, 0.002, [0.65, 1.0, 1.5][size])
    place(x, sat(body_, 3.0), 0, 0.85)
    nz = tvf(noise(d, r), lambda tt_, f_: 1 / np.sqrt(1 + (f_ / (180 + 5200 * np.exp(-tt_ / [.05, .07, .10][size]))) ** 4))
    place(x, unit(unit(nz) * env(d, 0.001, [0.5, 0.85, 1.3][size])), 0, 0.95)
    place(x, unit(fibre(0.05, 900, 900, 3600, r)), 0, 0.25)
    # crackle falling back down
    t0, dens = [0.22, 0.28, 0.35][size], [90, 150, 230][size]
    cd = d - t0 - 0.35
    ts = poisson(dens * hump(n_of(cd), 0.22) + 2, cd, r)
    k = len(ts)
    cr = grains(n_of(cd + 0.1), ts, r.uniform(900, 4300, k), r.random(k) ** 2 * (1 - 0.7 * ts / cd) + 0.05, r.uniform(.0015, .004, k), r, 0.35)
    place(x, unit(sat(unit(cr), 3)), t0, [0.34, 0.42, 0.50][size])
    # the loose strings it sets ringing
    for j, m in enumerate([43, 50, 55, 38, 31][:2 + size + (size == 2)]):
        place(x, unit(upright(m, d * 0.6, 0.9, j)), 0.015 + 0.02 * j, 0.16)
    return room(x, "yard", [0.35, 0.45, 0.55][size])


for _k in range(3):
    fx("firework_%d" % (_k + 1), peak=[-4.5, -3.5, -2.5][_k], drive=2.2, fout=0.3, low=26)(lambda i, r, k=_k: _boom(k, r))


# ---------------------------------------------------------------- tension

@fx("twang_warning", peak=-5, fout=0.15)
def twang_warning(i, r):
    d = 1.35
    n = n_of(d)
    s = slip(d, expcurve([(0, 26), (0.6, 60), (1.35, 135)], n), r, fn=520, rough=0.30)
    s = body(lp(s, 3200), "cello")[:n]
    ring = string_tv(s * 0.2, mtof(curve([(0, 50), (1.1, 55.5), (1.35, 56)], n)), 0.7, 0.12)
    x = zeros(1.8)
    a = curve([(0, 0.25), (0.9, 1), (1.2, 0.8), (1.35, 0)], n)
    place(x, unit(s) * a, 0, 0.50)
    place(x, unit(body(ring, "reso"))[:n] * a, 0, 0.65)
    place(x, mute(56, 0.4, 0.8), 1.25, 2.2)
    return room(x, "barn", 0.3)


@fx("snapback", peak=-1.5, drive=2.0, fout=0.4, low=24)
def snapback(i, r):
    d = 4.0
    n = n_of(d)
    x = zeros(4.6)
    place(x, unit(fibre(0.04, 900, 900, 3600, r)), 0, 0.35)
    place(x, unit(thump(62, 0.6, 0.35, 3.0, r, 0.6)), 0, 0.8)
    for j, (m, a) in enumerate(((31, 1.0), (38, 0.6), (43, 0.5))):
        e = np.zeros(n)
        e[:6000] = pick(SR / float(mtof(m)), 6000, rng("snap", j), 3800, 0.4, 0.13)
        wob = curve([(0, 5), (0.07, -1.2), (0.16, 0.8), (0.28, -0.4), (0.45, 0.1), (0.7, 0), (4, -0.6)], n)
        f = mtof(m + wob + 0.35 * np.sin(2 * np.pi * 6.5 * np.arange(n) / SR) * np.exp(-np.arange(n) / SR / 0.6))
        y = sat(body(string_tv(e, f, 3.0, 0.6, 2500), "bass", 1.0)[:n], 3.0)
        place(x, unit(y), 0.004 * j, 0.62 * a)
    # everything rushes back in
    w = n_of(2.85)
    u = np.linspace(0, 1, w)
    spin = np.cumsum(2 + 11 * u ** 1.5) / SR
    wh = tvf(r.standard_normal(w), lambda t, f: bell(f, 260 + 2300 * np.clip(t / 2.85, 0, 1) ** 1.6, 0.55))
    wh *= (0.08 + u ** 1.7) * (1 + 0.55 * np.sin(2 * np.pi * spin))
    place(x, unit(wh), 0.50, 0.62)
    ts = poisson(20 + 420 * u ** 1.8, 2.85, r)
    q = ts / 2.85
    g = grains(w, ts, 420 * 6 ** q * np.exp(0.25 * r.standard_normal(len(ts))), (0.1 + q ** 1.5) * r.uniform(.3, 1, len(ts)), np.full(len(ts), .0022), r, 0.5)
    place(x, unit(g), 0.50, 0.38)
    zz = string_tv(r.standard_normal(w) * u ** 1.5, 70 * 6.0 ** (u ** 1.4), 0.2, 0.05, 2500)
    place(x, unit(zz), 0.50, 0.36)
    place(x, unit(thump(52, 0.8, 0.45, 2.2, r, 0.5)), 3.34, 1.0)
    place(x, unit(body(thump(90, 0.3, 0.12, 1.5, r, 0.8), "barrel")), 3.34, 0.5)
    place(x, unit(upright(31, 0.8, 0.9)), 3.35, 0.35)
    return room(x, "barn", 0.28)


@fx("hum_loop", loop=True, peak=-6, drive=1.3)
def hum_loop(i, r):
    """The ball hums: low bowed strings, beats of 2.7 to 8 seconds. Base note G2 (98 Hz)."""
    s = 8.0
    n = n_of(s)
    t = np.arange(n) / n
    x = np.zeros(n)

    def q(f):
        return round(f * s)          # whole turns in the loop

    for f, a, br in ((49.0, .30, 1.3), (98.0, 1.0, 1.25), (98.25, .34, 1.25), (97.875, .22, 1.25),
                     (147.0, .60, 1.4), (147.25, .24, 1.4), (196.125, .42, 1.6), (246.5, .06, 1.9), (294.25, .14, 1.9)):
        c = q(f)
        wob = 0.35 * np.sin(2 * np.pi * (t * r.integers(1, 4) + r.random()))
        am = 1 + 0.18 * np.sin(2 * np.pi * (t * r.integers(1, 5) + r.random()))
        for h in range(1, int(2600 / f) + 1):
            x += am * a * h ** -br * np.abs(np.sin(np.pi * h * 0.137)) * 2.2 * np.sin(2 * np.pi * c * h * t + h * 0.12 * wob + 6.28 * r.random())
    nz = loop_noise(s, r, lambda f: bell(f, 420, 0.7) + 0.3 * bell(f, 1100, 0.4))
    x += 0.035 * nz * (1 + 0.5 * np.sin(2 * np.pi * 3 * t))
    ir = room_ir("barn").mean(axis=1)
    return circ(lambda y: body(y, "cello", 0.8)[:len(y)] + 0.35 * conv(body(y, "cello", 0.8)[:len(y)], ir)[:len(y)], x, 3)


@fx("creak", 3, peak=-7)
def creak(i, r):
    d = [0.75, 0.95, 0.6][i]
    n = n_of(d)
    c = [[(0, 24), (0.3, 70), (0.75, 34)], [(0, 60), (0.45, 30), (0.95, 95)], [(0, 90), (0.6, 40)]][i]
    s = slip(d, expcurve(c, n), r, fn=[420, 340, 560][i], rough=0.38)
    x = body(lp(s, 3000), ["plank", "cello", "plank"][i])[:n] * hump(n, 0.45) ** 0.5
    return room(x, "near", 0.4)


# ---------------------------------------------------------------- moths, cats, armadillos, weather

def wingbeat(r, f=12.0, lowf=62.0):
    d = 0.9 / f
    n = n_of(d)
    p = lp(r.standard_normal(n + 400), 900)[400:]
    p = hp(np.r_[np.zeros(10), p], 130)[10:] * hump(n, 0.3)
    return unit(p) + 0.7 * np.sin(2 * np.pi * lowf * np.arange(n) / SR) * hump(n, 0.3)


@fx("moth_loop", loop=True, peak=-9)
def moth_loop(i, r):
    s = 1.0
    x = zeros(s)
    for j in range(13):
        place_loop(x, wingbeat(r, 13), (j + 0.05 * r.standard_normal()) / 13, (1.0 if j % 2 == 0 else 0.7) * r.uniform(.85, 1.1))
    d = loop_noise(s, r, lambda f: bell(f, 2300, 0.5))
    return x + 0.05 * d * (1 + 0.8 * np.sin(2 * np.pi * 13 * np.arange(len(x)) / len(x)))


@fx("moth_hit", peak=-6)
def moth_hit(i, r):
    x = zeros(0.65)
    n = n_of(0.22)
    pf = lp(r.standard_normal(n), 1300) * env(0.22, 0.002, 0.12)
    place(x, unit(pf), 0, 0.6)
    place(x, unit(thump(130, 0.14, 0.08, 1.8, r, 0.1)), 0, 0.6)
    k = n_of(0.32)
    f = 900 * 2 ** (curve([(0, 6), (0.32, -4)], k) / 12) * (1 + 0.05 * np.sign(np.sin(2 * np.pi * 27 * tt(0.32)[:k])))
    sq = np.sin(2 * np.pi * np.cumsum(smooth(f, 0.004)) / SR) * hump(k, 0.2) * (0.6 + 0.4 * np.sin(2 * np.pi * 27 * np.arange(k) / SR))
    place(x, sq, 0.03, 0.16)
    return room(x, "near", 0.35)


@fx("moth_away", peak=-9, fout=0.15)
def moth_away(i, r):
    x = zeros(1.6)
    t, j = 0.0, 0
    while t < 1.3:
        f = 13 + 8 * t
        place(x, wingbeat(r, f, 62 + 25 * t), t, (1 - t / 1.4) ** 1.3 * (1.0 if j % 2 == 0 else 0.75))
        t += 1 / f
        j += 1
    return room(x, "yard", 0.3)


@fx("cat_meow", 4, peak=-6)
def cat_meow(i, r):
    d = [0.52, 0.40, 0.62, 0.30][i]
    n = n_of(d)
    u = np.linspace(0, d, n)
    k = [1.0, 1.12, 0.92, 1.2][i]
    p = [[(0, 560), (.14, 790), (.30, 740), (.52, 500)], [(0, 620), (.15, 860), (.40, 700)],
         [(0, 520), (.12, 700), (.3, 800), (.5, 620), (.62, 520)], [(0, 640), (.12, 820), (.30, 900)]][i]
    f0 = expcurve(p, n) * k
    a, b = d * 0.22, d * 0.55
    f1 = expcurve([(0, 420), (a, 620), (b, 1050), (d, 620)], n)
    f2 = expcurve([(0, 1500), (a, 2650), (b, 1900), (d, 1150)], n)
    f3 = expcurve([(0, 3100), (a, 3700), (b, 3400), (d, 3100)], n)
    amp = curve([(0, 0), (0.05, 0.35), (a, 0.85), (b, 1.0), (d * 0.85, 0.45), (d, 0)], n)
    vib = 1 + 0.012 * np.sin(2 * np.pi * 6.5 * u) * np.clip(u / d - 0.4, 0, 1) * 2
    x = voice(f0 * vib, [(f1, 260, 1.0), (f2, 380, 0.55), (f3, 600, 0.20)], amp, r, 0.75, 0.05, 0.008)
    return room(lp(x, 6000), "near", 0.3)


@fx("cat_purr", loop=True, peak=-8)
def cat_purr(i, r):
    s = 2.0
    x = zeros(s)
    for part, k, a in ((0, 27, 1.0), (1, 25, 0.75)):
        for j in range(k):
            t = part * 1.0 + (j + 0.04 * r.standard_normal()) / k
            e = 0.35 + 0.65 * np.sin(np.pi * (j + 0.5) / k) ** 0.7
            p = modal([78, 152, 285, 440], [1, .9, .5, .25], [.05, .04, .03, .02], 0.07, r, 0.002)
            p = unit(p) + 0.45 * unit(lp(r.standard_normal(len(p)), 700) * hump(len(p), 0.15))
            place_loop(x, p, t, a * e * r.uniform(0.85, 1.1))
    t = np.arange(len(x)) / len(x)
    br = loop_noise(s, r, lambda f: bell(f, 1400, 0.6))
    return x + 0.05 * br * (0.5 - 0.5 * np.cos(4 * np.pi * t))


@fx("cat_scratch", 3, peak=-6)
def cat_scratch(i, r):
    x = zeros(0.75)
    for j in range([3, 4, 3][i]):
        d = r.uniform(0.065, 0.085)
        g = fibre(d, 1300, 700, 3000, r, 0.0016, 0.4)
        bed = tvf(r.standard_normal(len(g)), lambda t, f: bell(f, (1100 if j % 2 else 1700) + 6000 * t, 0.55))
        y = (unit(g) + 0.5 * unit(bed)) * hump(len(g), 0.35)
        place(x, unit(y), 0.115 * j + 0.006 * r.standard_normal() + 0.01, 0.8 if j % 2 else 1.0)
        place(x, unit(mute(int(r.choice([55, 57, 59, 62])), 0.1, 0.5, j)), 0.115 * j + 0.03, 0.22)
    return room(x, "near", 0.25)


@fx("armadillo_roll", loop=True, peak=-9)
def armadillo_roll(i, r):
    s = 1.0
    n = n_of(s)
    t = np.arange(n) / n
    ru = loop_noise(s, r, lambda f: bell(f, 130, 0.8)) * (1 + 0.5 * np.sin(2 * np.pi * 5 * t))
    x = 0.16 * ru
    dirt = loop_noise(s, r, lambda f: bell(f, 900, 0.8)) * np.clip(0.6 + 0.6 * np.sin(2 * np.pi * 5 * t + 1), 0, 2)
    x += 0.06 * dirt
    for j in range(40):
        a = 0.6 + 0.4 * np.sin(2 * np.pi * 5 * j / 40)
        place_loop(x, woodblock(int(r.choice([69, 71, 74])), j % 4), (j + 0.12 * r.standard_normal()) / 40, 0.16 * a)
    return lp_loop(x, 3500)


def hp_loop(x, f):
    return circ(lambda y: hp(y, f), x, 0.2)


def lp_loop(x, f):
    return circ(lambda y: lp(y, f), x, 0.2)


@fx("armadillo_pop", peak=-6)
def armadillo_pop(i, r):
    x = zeros(0.6)
    n = n_of(0.14)
    f = 150 * 2 ** (curve([(0, 0), (0.07, 17), (0.14, 21)], n) / 12)
    place(x, np.sin(2 * np.pi * np.cumsum(f) / SR) * env(0.14, 0.003, 0.12), 0, 0.8)
    for j in range(6):
        place(x, woodblock([74, 76, 79, 81, 83, 86][j], j), 0.06 + 0.026 * j, 0.5 - 0.05 * j)
    place(x, unit(mute(55, 0.2, 0.7)), 0.05, 0.4)
    return room(x, "near", 0.3)


@fx("dust_devil_loop", loop=True, peak=-8)
def dust_devil_loop(i, r):
    s = 4.0
    n = n_of(s)
    nz = loop_noise(s, r, lambda f: f ** -0.15)
    sw = lambda t: 520 * 2 ** (0.85 * np.sin(2 * np.pi * t * 0.75) + 0.35 * np.sin(2 * np.pi * t * 1.75 + 1))
    x = tvf(nz, lambda t, f: bell(f, sw(t), 0.5) + 0.35 * bell(f, sw(t) * 2.9, 0.22), loop=True)
    t = np.arange(n) / SR
    x = unit(x) * (1 + 0.35 * np.sin(2 * np.pi * 1.5 * t))
    k = 700
    g = grains(n, np.sort(r.random(k)) * s, r.uniform(1500, 4600, k), r.random(k) ** 2, np.full(k, .0012), r, 0.1, loop=True)
    g *= 1 + 0.7 * np.sin(2 * np.pi * 1.5 * t + 1.0)
    return x + 0.22 * unit(g) + 0.35 * unit(loop_noise(s, r, lambda f: bell(f, 130, 0.6)))


# ---------------------------------------------------------------- town

def horn(d, r, f=(311.1, 392.0)):
    n = n_of(d)
    x = np.zeros(n)
    b = 2 ** (curve([(0, -0.7), (0.05, 0), (d - 0.06, 0), (d, -0.5)], n) / 12)
    for j, f0 in enumerate(f):
        ph = 2 * np.pi * np.cumsum(f0 * b) / SR
        for h in range(1, 15):
            if f0 * h < 5500:
                x += h ** -0.75 * bell(f0 * h, 900, 1.3) * np.sin(h * ph + 0.4 * h)
    return unit(sat(x, 1.8)) * curve([(0, 0), (0.025, 1), (0.10, 0.85), (d - 0.05, 0.85), (d, 0)], n)


@fx("bus_horn", peak=-5, fout=0.2)
def bus_horn(i, r):
    x = zeros(1.7)
    place(x, horn(0.16, r), 0, 0.8)
    place(x, horn(0.62, r), 0.25, 0.9)
    return room(lp(x, 4500, 1), "yard", 0.4)


def engine(d, rate, r, low=58.0):
    """Pulses with a changing rate: a diesel heard from the yard."""
    n = n_of(d)
    c = np.cumsum(np.broadcast_to(rate, (n,))) / SR
    x = np.zeros(n + SR)
    for j in range(int(c[-1])):
        t = np.searchsorted(c, j + 0.05 * r.standard_normal() + 0.1) / SR
        p = thump(low, 0.14, 0.09, 1.8, r, 0.45)
        p = 0.6 * p + 0.55 * modal([128, 222, 372, 610], [.8, 1, .8, .5], [.07, .055, .04, .03], 0.14, r)
        place(x, p, t, (1 if j % 2 == 0 else 0.75) * r.uniform(0.85, 1.1))
    return unit(x[:n])


@fx("bus_arrive", peak=-4, fout=0.2)
def bus_arrive(i, r):
    x = zeros(3.4)
    d = 2.3
    n = n_of(d)
    e = engine(d, curve([(0, 46), (1.5, 20), (2.0, 13), (2.3, 13)], n), r)
    place(x, e * curve([(0, 0), (0.5, 0.8), (1.6, 1), (2.1, 0.7), (2.3, 0)], n), 0, 0.75)
    b = n_of(0.75)
    sq = voice(expcurve([(0, 820), (0.5, 700), (0.75, 560)], b), [(1400, 500, 1), (2500, 600, .4)], hump(b, 0.6), r, 1.2, 0.2, 0.02)
    place(x, unit(sq), 1.05, 0.13)
    h = n_of(0.75)
    ps = tvf(r.standard_normal(h), lambda t, f: bell(f, 2600 * np.exp(-t * 1.4) + 500, 0.6)) * curve([(0, 0), (0.02, 1), (0.25, .6), (0.75, 0)], h)
    place(x, unit(ps), 1.98, 0.42)
    place(x, unit(body(thump(95, 0.2, 0.1, 1.5, r, 0.6), "barrel")), 2.62, 0.55)
    place(x, unit(slide_fx([(0, 60), (0.2, 64), (0.3, 64)], 0.3, r, 0.2)), 2.50, 0.10)
    return room(x, "yard", 0.3)


def bell_tone(f, d, r, bright=1.0):
    p = np.array([0.5, 1.0, 1.183, 1.506, 2.0, 2.514, 2.662, 3.011, 4.166, 5.433])
    a = np.array([.35, .7, .45, .25, .8, .3, .22, .25, .16, .08]) * np.array([1, 1, 1, 1, 1] + [bright] * 5)
    q = np.array([1.5, 1.0, .75, .6, .55, .35, .3, .28, .18, .12]) * d
    x = modal(f * p, a, q, d * 1.2, r, 0.0012)
    x += 0.5 * modal(f * p * 1.0017, a, q, d * 1.2, r, 0.0012)
    return unit(x)


@fx("bell_morning", peak=-5, fout=0.3)
def bell_morning(i, r):
    x = zeros(3.2)
    for j, t in enumerate((0, 0.20, 0.40, 0.60)):
        place(x, bell_tone(784, 2.0, r, 0.9), t, [0.8, 0.65, 0.75, 1.0][j])
        place(x, woodblock(91, j), t, 0.10)
    return room(lp(x, 7000), "yard", 0.35)


@fx("bell_night", peak=-4, fout=0.5)
def bell_night(i, r):
    x = zeros(6.0)
    for t, a in ((0, 0.85), (1.15, 0.95), (2.30, 1.0)):
        place(x, bell_tone(392, 3.3, r, 0.5), t, a)
        place(x, unit(thump(150, 0.1, 0.06, 1.3, r, 0.4)), t, 0.10)
    return room(lp(x, 4800), "yard", 0.40)


@fx("striker_hit")
def striker_hit(i, r):
    x = zeros(1.0)
    place(x, unit(body(thump(68, 0.35, 0.2, 2.0, r, 0.6), "plank")), 0, 1.0)
    place(x, woodblock(60), 0, 0.5)
    d = 0.6
    n = n_of(d)
    u = np.linspace(0, 1, n)
    z = string_tv(r.standard_normal(n) * 0.3, 160 * 5 ** (1 - (1 - u) ** 2), 0.12, 0.04)
    place(x, unit(z) * hump(n, 0.2), 0.04, 0.30)
    t = 0.05
    for j in range(13):
        place(x, woodblock(72 + j, j), t, 0.22)
        t += 0.026 + 0.0022 * j
    return room(x, "near", 0.3)


@fx("striker_bell", peak=-4, fout=0.4)
def striker_bell(i, r):
    x = zeros(2.8)
    place(x, bell_tone(1175, 2.0, r, 1.0), 0, 0.9)
    place(x, bell_tone(1568, 1.6, r, 0.7), 0.003, 0.35)
    place(x, woodblock(86), 0, 0.3)
    return room(lp(x, 7500), "yard", 0.35)


@fx("pin", peak=-5)
def pin(i, r):
    x = zeros(0.9)
    place(x, unit(fibre(0.05, 900, 600, 2400, r)), 0, 0.35)
    place(x, unit(thump(120, 0.14, 0.08, 1.8, r, 0.4)), 0.02, 0.7)
    place(x, modal([1190, 1876, 2940, 4310], [.8, 1, .5, .2], [.45, .34, .2, .1], 0.7, r), 0.035, 0.22)
    place(x, modal([1560, 2510, 3890], [1, .6, .3], [.12, .08, .05], 0.25, r), 0.17, 0.26)
    place(x, mute(57, 0.2, 0.7), 0.03, 1.5)
    return room(x, "near", 0.4)


def tin_can(x):
    y = bp(conv(x, body_ir("tin", 0.5)), 420, 3200, 2)
    return unit(sat(y, 1.8))


@fx("listen_ping", peak=-7, fout=0.3)
def listen_ping(i, r):
    p = tin_can(pluck(mtof(74), 0.7, 0.6, 0.15, bright=3000, seed="ping"))
    x = zeros(2.3)
    for k in range(6):
        place(x, lp(p, 3200 * 0.78 ** k, 1), 0.21 * k, 0.55 ** k)
    return room(x, "yard", 0.35)


@fx("listen_found", peak=-5, fout=0.3)
def listen_found(i, r):
    x = zeros(2.5)
    for j, (t, m) in enumerate(((0, 74), (0.13, 79), (0.26, 83))):
        p = tin_can(pluck(mtof(m), 0.9, 0.8, 0.2, bright=3200, seed=("found", j)))
        for k in range(4):
            place(x, lp(p, 3600 * 0.75 ** k, 1), t + 0.39 * k, 0.8 * 0.42 ** k)
        place(x, nylon(m - 12, 1.0, 0.6, j), t, 1.8)
    return room(x, "yard", 0.35)


@fx("boom_lift_loop", loop=True, peak=-9)
def boom_lift_loop(i, r):
    s = 1.0
    n = n_of(s)
    t = np.arange(n) / n
    p = harmonics_loop(s, 94, [.5, .8, .7, .6, .4, .3, .2, .15], r, 0.15)
    w = harmonics_loop(s, 517, [1, .35, .15], r, 0.35)
    fl = loop_noise(s, r, lambda f: bell(f, 620, 0.5) + 0.3 * bell(f, 1700, 0.4)) * (1 + 0.4 * np.sin(2 * np.pi * 12 * t))
    x = 0.55 * rmsn(p) + 0.28 * rmsn(w) + 0.60 * rmsn(fl)
    return circ(lambda y: lp(body(y, "barrel", 0.9)[:len(y)], 3600), x, 0.5)


@fx("door", peak=-6)
def door(i, r):
    x = zeros(1.25)
    place(x, woodblock(79), 0, 0.25)
    place(x, modal([1340, 2180], [1, .6], [.06, .04], 0.1, r), 0.0, 0.18)
    d = 0.55
    n = n_of(d)
    s = slip(d, expcurve([(0, 34), (0.3, 75), (0.55, 48)], n), r, fn=470, rough=0.35)
    place(x, unit(body(lp(s, 2600), "plank"))[:n] * hump(n, 0.5), 0.08, 0.34)
    place(x, unit(body(thump(84, 0.25, 0.12, 1.6, r, 0.5), "plank")), 0.72, 0.9)
    place(x, modal([1180, 1990], [1, .6], [.07, .05], 0.1, r), 0.74, 0.14)
    return room(x, "porch", 0.3)


@fx("eat", peak=-7)
def eat(i, r):
    x = zeros(1.7)
    for j, t in enumerate((0.0, 0.29, 0.56, 0.82)):
        d = 0.13
        g = fibre(d, 950 - 170 * j, 450, 2400, r, 0.0024, 0.25)
        g = tvf(g, lambda t_, f: bell(f, 1250 - 170 * j, 0.6) + 0.5 * bell(f, 480, 0.5))
        place(x, unit(g) * hump(len(g), 0.25), t, 0.9 - 0.12 * j)
        place(x, unit(thump(140, 0.08, 0.05, 1.3, r, 0.3)), t + 0.01, 0.35)
    k = n_of(0.40)
    mm = voice(expcurve([(0, 210), (0.16, 262), (0.4, 205)], k), [(270, 120, 1), (1050, 250, .10), (2200, 300, .03)], hump(k, 0.4), r, 1.1, 0.01)
    place(x, unit(mm), 1.12, 0.5)
    return room(x, "near", 0.25)


@fx("sleep", peak=-6, fout=0.5)
def sleep(i, r):
    x = zeros(4.6)
    place(x, slide_fx([(0, 67), (0.2, 67), (1.3, 55), (1.9, 55)], 1.9, r, 1.8, tone=1300), 0, 0.35)
    for t, m in ((0.5, 83), (0.95, 81), (1.85, 79)):
        place(x, musicbox(m, 2.2, 0.6), t, 2.6)
    place(x, strum([43, 50, 55, 59, 64], nylon, 2.2, 0.5, 0.06), 1.80, 1.8)
    k = n_of(1.2)
    sn = tvf(r.standard_normal(k), lambda t, f: bell(f, 420 + 300 * np.sin(np.pi * np.clip(t / 1.2, 0, 1)), 0.5)) * hump(k, 0.55)
    place(x, unit(sn), 2.5, 0.07)
    return room(x, "lounge", 0.4)


@fx("engine_car", peak=-6, fout=0.2)
def engine_car(i, r):
    d = 2.9
    n = n_of(d)
    rate = curve([(0, 62), (1.2, 40), (2.0, 27), (2.75, 25), (2.9, 8)], n)
    e = lp(engine(d, rate, r, 56), 700)
    x = zeros(3.5)
    place(x, unit(e) * curve([(0, 0), (0.8, 0.8), (1.8, 1), (2.6, 0.85), (2.9, 0)], n), 0, 0.8)
    g = fibre(2.1, curve([(0, 150), (1.0, 420), (1.9, 60), (2.1, 5)], n_of(2.1)), 450, 2600, r, 0.0018, 0.2)
    place(x, unit(g), 0.05, 0.28)
    place(x, unit(body(thump(110, 0.18, 0.09, 1.4, r, 0.5), "barrel")), 3.05, 0.5)
    return room(x, "yard", 0.22)


# ---------------------------------------------------------------- Pearl

@fx("pearl_coo", 3, peak=-7, fout=0.2)
def pearl_coo(i, r):
    d = [0.55, 0.48, 0.70][i]
    n = n_of(d)
    c = [[(0, 79), (.18, 84), (.4, 83), (.55, 86)], [(0, 83), (.2, 88), (.48, 84)], [(0, 79), (.2, 83), (.42, 81), (.7, 88)]][i]
    t = np.arange(n) / SR
    rate = [25, 28, 23][i]
    tr = np.sin(2 * np.pi * rate * t) * np.clip(t / 0.06, 0, 1)
    f = mtof(curve(c, n) + 0.75 * tr)
    ph = 2 * np.pi * np.cumsum(f) / SR
    a = hump(n, 0.4) ** 0.7 * (0.72 + 0.28 * np.sin(2 * np.pi * rate * t + 1.2))
    x = np.sin(ph) + 0.16 * np.sin(2 * ph) + 0.05 * np.sin(3 * ph) + 0.28 * np.sin(ph / 2)
    x += 0.05 * bp(r.standard_normal(n), 900, 3200)
    y = zeros(d + 0.5)
    place(y, x * a, 0, 0.7)
    place(y, musicbox(int(round(c[-1][1])), 0.5, 0.4), d * 0.8, 0.8)
    return room(y, "lounge", 0.35)


@fx("pearl_wing", peak=-9, fout=0.15)
def pearl_wing(i, r):
    x = zeros(1.1)
    t, j = 0.0, 0
    while t < 0.75:
        place(x, wingbeat(r, 21, 85), t, np.sin(np.pi * (t + 0.05) / 0.82) * (1 if j % 2 == 0 else 0.7))
        t += 1 / 21
        j += 1
    for j in range(7):
        place(x, musicbox(int(r.choice([91, 93, 95, 98])), 0.6, 0.3, j), 0.08 + 0.09 * j, 0.5)
    return room(x, "lounge", 0.35)


@fx("pearl_grow", peak=-4, fout=0.6)
def pearl_grow(i, r):
    x = zeros(4.8)
    d = 3.0
    n = n_of(d)
    for j, m in enumerate((43, 50, 59, 62, 69)):
        b = bowed(np.full(n, float(mtof(m)) * (1 + 0.0008 * (j % 3 - 1))), curve([(0, 0), (2.3, 1), (2.6, 0.9), (3.0, 0)], n), ("grow", j), 1.6)
        place(x, b, 0, 0.055)
    f = mtof(curve([(0, 67), (0.9, 71), (1.7, 74), (2.4, 79), (3.0, 79)], n))
    place(x, singing_saw(f, curve([(0, 0), (1.0, .4), (2.4, 1), (3.0, 0)], n), "grow"), 0, 0.10)
    t, j = 0.1, 0
    seq = [67, 71, 74, 79, 81, 83, 86, 91, 86, 91, 93, 95, 98, 95, 98, 103]
    while t < 2.45 and j < len(seq):
        place(x, musicbox(seq[j], 1.8, 0.35 + 0.025 * j, j), t, 0.9)
        t += 0.26 - 0.012 * j
        j += 1
    place(x, strum([55, 62, 67, 71, 74, 79, 83], musicbox, 2.0, 0.6, 0.03), 2.45, 0.9)
    place(x, strum([43, 50, 55, 59, 62, 67], nylon, 1.9, 0.6, 0.03), 2.45, 1.3)
    return room(x, "hall", 0.4)


# ---------------------------------------------------------------- ambience

@fx("ambience_day", loop=True, peak=-12, drive=0)
def ambience_day(i, r):
    s = 20.0
    n = n_of(s)
    t = np.arange(n) / n
    w = loop_noise(s, r, lambda f: f ** -0.4)
    g1, g2 = smooth_loop(r, s, 0.25), smooth_loop(r, s, 0.3)
    c = lambda tt_: 330 * 2 ** (0.55 * np.interp(tt_, t * s, g1))
    wind = tvf(w, lambda tt_, f: bell(f, c(tt_), 0.75) + 0.10 * bell(f, 1500, 0.5), 2048, 512, loop=True)
    x = 0.50 * unit(wind) * np.clip(1 + 0.4 * g2, 0.35, 2)
    # insects far away
    for f0, am, a in ((3650, 43, .011), (4230, 57, .008), (4870, 36, .005)):
        ins = loop_noise(s, r, lambda f: np.exp(-0.5 * ((f - f0) / 110) ** 2))
        sw = np.clip(0.55 + 0.5 * smooth_loop(r, s, 0.3), 0.05, 1.5)
        x += a * ins * (1 + 0.8 * np.sin(2 * np.pi * am * s * t)) * sw
    # the windmill turns slowly
    for j, t0 in enumerate((1.6, 4.9, 8.3, 11.5, 14.9, 18.2)):
        d = r.uniform(0.5, 0.8)
        k = n_of(d)
        q = slip(d, expcurve([(0, 28), (d * 0.5, r.uniform(48, 70)), (d, 34)], k), r, fn=430, rough=0.35)
        q = room(lp(unit(body(lp(q, 2200), "plank"))[:k] * hump(k, 0.5), 1500), "yard", 0.8)
        place_loop(x, q, t0, 0.045 * r.uniform(0.7, 1))
    # one bird, a long way off
    bird = zeros(1.4)
    for t0, f1, f2, d in ((0, 2350, 2650, .16), (.24, 2650, 2050, .20), (.52, 2100, 1900, .34)):
        k = n_of(d)
        place(bird, np.sin(2 * np.pi * np.cumsum(expcurve([(0, f1), (d, f2)], k)) / SR) * hump(k, 0.4), t0)
    bird = room(bird, "yard", 1.2)
    place_loop(x, bird, 6.4, 0.030)
    place_loop(x, bird, 9.1, 0.018)
    return x


@fx("ambience_night", loop=True, peak=-12, drive=0)
def ambience_night(i, r):
    s = 20.0
    n = n_of(s)
    t = np.arange(n) / n
    g1 = smooth_loop(r, s, 0.22)
    wind = tvf(loop_noise(s, r, lambda f: f ** -0.5), lambda tt_, f: bell(f, 240 * 2 ** (0.5 * np.interp(tt_, t * s, g1)), 0.7), 2048, 512, loop=True)
    x = 0.24 * unit(wind) * np.clip(1 + 0.35 * smooth_loop(r, s, 0.3), 0.4, 2)
    ir = room_ir("yard").mean(axis=1)
    cr = np.zeros(n)
    for f0, per, pulses, a, off in ((3980, 40, 3, 1.0, 0.0), (4370, 34, 4, 0.55, 0.21), (3620, 25, 3, 0.45, 0.4), (4150, 52, 2, 0.25, 0.1)):
        gain = np.clip(0.8 + 0.4 * smooth_loop(r, s, 0.2), 0.15, 1.4)
        for c in range(per):
            tc = (c + off) * s / per + 0.012 * r.standard_normal()
            for p in range(pulses):
                k = n_of(0.019)
                ff = f0 * (1 + 0.004 * r.standard_normal())
                place_loop(cr, np.sin(2 * np.pi * ff * np.arange(k) / SR) * hump(k, 0.4), tc + 0.034 * p, a * gain[int(tc % s * SR) % n] * (0.7 + 0.15 * p))
    cr = circ(lambda y: 0.6 * y + 0.5 * conv(y, ir)[:len(y)], cr, 1)
    x += 0.050 * cr
    # the neon sign of the Starlite Motel
    nb = sum(a * np.sin(2 * np.pi * 120 * k * s * t + p) for k, a, p in ((1, 1, 0), (2, .8, 1), (3, .5, 2), (4, .45, .5), (6, .25, 1.5), (8, .16, .3), (11, .08, 2)))
    fl = np.ones(n)
    for t0 in (3.2, 3.31, 11.7, 16.05, 16.2):
        i0 = n_of(t0)
        fl[i0:i0 + n_of(0.05)] = 0.35
    x += 0.016 * nb * smooth(fl, 0.004) * (1 + 0.1 * smooth_loop(r, s, 3))
    return x


# ---------------------------------------------------------------- talking

VOWELS = {"a": (760, 1250, 2600), "e": (540, 1850, 2550), "i": (330, 2250, 2950), "o": (500, 900, 2500),
          "u": (350, 800, 2350), "uh": (620, 1180, 2450), "ae": (700, 1700, 2500), "er": (490, 1350, 1700)}


def syllable(f0, v1, v2, d, r, scale=1.0, cons="b", bw=1.0, tilt=1.1, breath=0.04, bend=0.0):
    n = n_of(d)
    a, b = np.array(VOWELS[v1]) * scale, np.array(VOWELS[v2]) * scale
    g = [0.55, 0.75, 0.95] if cons == "b" else [0.6, 1.15, 1.05] if cons == "d" else [0.5, 1.4, 0.8] if cons == "g" else [0.7, 0.6, 1.0]
    fm = []
    for j in range(3):
        c = expcurve([(0, a[j] * g[j]), (d * 0.28, a[j]), (d, (a[j] + b[j]) / 2 if v1 == v2 else b[j])], n)
        fm.append((c, [90, 130, 190][j] * bw, [1, .55, .28][j]))
    p = f0 * 2 ** (curve([(0, -0.8), (d * 0.3, 0.3), (d, bend)], n) / 12)
    at = 0.006 if cons != "w" else 0.03
    amp = curve([(0, 0), (at, 0.8), (d * 0.35, 1), (d * 0.75, 0.6), (d, 0)], n)
    x = voice(p, fm, amp, r, tilt, breath, 0.006)
    if cons in "dg":
        k = n_of(0.008)
        x[:k] += 0.25 * np.max(np.abs(x)) * bp(r.standard_normal(k), 1200, 4000) * hump(k, 0.3)
    return x


@fx("dot_blip", 6, peak=-9, drive=0, fout=0.03)
def dot_blip(i, r):
    v = [("a", "a", "d"), ("e", "e", "b"), ("o", "o", "d"), ("uh", "uh", "g"), ("ae", "e", "b"), ("i", "i", "d")][i]
    f = [196, 208, 185, 202, 220, 212][i]
    x = syllable(f, v[0], v[1], 0.095, r, 1.08, v[2], tilt=0.9, bend=[-1, 0.5, -1.5, -0.5, 1, 0][i])
    # through a megaphone
    x = bp(unit(x), 520, 3300, 2)
    x = np.tanh(2.6 * unit(x) + 0.15) - np.tanh(0.15)
    x = biquad(biquad(x, "peak", 1150, 5, 1.6), "peak", 2100, 3, 2)
    y = zeros(0.20)
    place(y, x, 0, 1)
    place(y, lp(x, 2000), 0.045, 0.16)
    return bp(y, 450, 3800, 1)


@fx("hank_blip", 4, peak=-8, drive=1.4, fout=0.03)
def hank_blip(i, r):
    v = [("uh", "uh", "d"), ("o", "o", "b"), ("a", "uh", "g"), ("er", "er", "w")][i]
    x = syllable([98, 92, 104, 95][i], v[0], v[1], 0.125, r, 0.92, v[2], tilt=0.55, bend=[-1, -1.5, 0, -0.5][i])
    x = hp(lp(unit(x), 3600), 150, 1)
    return body(biquad(x, "peak", 480, 3, 0.8), "box", 1.6)[:n_of(0.18)]


@fx("worsted_blip", 4, peak=-11, drive=0, fout=0.03)
def worsted_blip(i, r):
    v = [("i", "i", "w"), ("e", "i", "d"), ("u", "u", "w"), ("er", "er", "d")][i]
    x = syllable([158, 166, 150, 162][i], v[0], v[1], 0.115, r, 1.02, v[2], bw=0.7, tilt=0.95, breath=0.02, bend=-0.4)
    return hp(lp(unit(x), 4200), 260)


# ---------------------------------------------------------------- the arcade cabinet

def crush(x, rate=11025, bits=6):
    k = SR // rate
    y = np.repeat(lp(x, rate * 0.42)[::k], k)[:len(x)]
    q = 2 ** (bits - 1)
    return lp(np.round(unit(y) * q) / q, 6000)


@fx("arcade_shoot", peak=-9)
def arcade_shoot(i, r):
    n = n_of(0.24)
    e = np.zeros(n)
    e[:900] = pick(SR / 1400, 900, r, 6000, 0.2, 0.5)
    y = string_tv(e, 1500 * 2 ** (-np.arange(n) / SR * 13), 0.8, 0.35)
    return crush(y)


@fx("arcade_hit", peak=-7)
def arcade_hit(i, r):
    d = 0.34
    n = n_of(d)
    k = np.cumsum(curve([(0, 5200), (d, 700)], n)) / SR
    h = r.choice([-1.0, 1.0], int(k[-1]) + 2)[k.astype(int)]
    x = h * env(d, 0.001, 0.5)
    place(x, unit(thump(120, 0.2, 0.1, 2.5, r, 0)), 0, 0.8)
    return crush(x, 11025, 5)


@fx("arcade_over", peak=-6, fout=0.1)
def arcade_over(i, r):
    x = zeros(1.5)
    for j, m in enumerate((76, 72, 69, 65, 64)):
        for o in (0, -12):
            place(x, pluck(mtof(m + o), 0.5 if j == 4 else 0.16, 0.7, 0.3, bright=6000, pos=0.5, seed=("over", j)), 0.15 * j, 1)
    place(x, slide_fx([(0, 52), (0.1, 52), (0.6, 40)], 0.6, r, 0.6), 0.78, 0.4 * np.max(np.abs(x)))
    return crush(x, 14700, 7)


@fx("arcade_start", peak=-6, fout=0.1)
def arcade_start(i, r):
    x = zeros(1.1)
    for j, m in enumerate((60, 64, 67, 72, 76, 79, 84)):
        for o, a in ((0, 1), (7, .4)):
            place(x, pluck(mtof(m + o), 0.6 if j == 6 else 0.09, 0.6, 0.3, bright=6000, pos=0.5, seed=("start", j)), 0.07 * j, a)
    return crush(x, 14700, 7)


# ---------------------------------------------------------------- render

def jobs(names=None):
    out = []
    for name, (fn, variants, peak, loop, kw) in FX.items():
        if names and not any(name.startswith(q) for q in names):
            continue
        for i in range(max(1, variants)):
            out.append((name, i, "sfx_" + name + ("_%d" % (i + 1) if variants else "")))
    return out


def render(job):
    name, i, file = job
    fn, variants, peak, loop, kw = FX[name]
    x = fn(i, rng("sfx", name, i))
    if loop:
        assert abs(len(x) / SR * 2 - round(len(x) / SR * 2)) < 1e-9, file
    x = finish(x, peak, loop, **kw)
    if loop:
        write_loop(file, x, 7 if len(x) < 9 * SR else 5)
    else:
        write(file, x, 5)
    return file, len(x) / SR


LOOPS = ["sfx_" + n for n, v in FX.items() if v[3]]


if __name__ == "__main__":
    js = jobs(sys.argv[1:])
    with Pool(min(16, os.cpu_count())) as p:
        done = p.map(render, js, chunksize=1)
    print("%d effects, %.1f s of sound" % (len(done), sum(d for _, d in done)))
