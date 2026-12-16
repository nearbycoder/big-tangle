"""BIG TANGLE music. Run: python audio/music.py [piece ...]

Every piece is written out as notes and played by the string models in synth.py.
PEARL'S TUNE is the heart of it: eight bars in 3/4, one octave, each leap answered by a step down.
"""
import sys
from multiprocessing import Pool

from synth import *
from synth import _level, _note

# ---------------------------------------------------------------- Pearl's Tune (key of G, 3/4)

PEARL = "G4:1 D5:2 | C5:1 B4:2 | A4:1 E5:2 | D5:3 | G4:1 D5:2 | E5:1 G5:2 | B4:1 A4:2 | G4:3"
PEARL_CH = "G | Cmaj7 | Am7 | D7 | Em7 | C | D7 | G"
# second strain: it only comes when the tune has room to open up
PEARL_B = "E5:2 D5:1 | B4:3 | C5:2 B4:1 | G4:3 | E5:1 G5:1 E5:1 | Eb5:2 C5:1 | D5:2 B4:1 | A4:3"
PEARL_B_CH = "C | G/B | Am7 | Em7 | C | Cm6 | G/D | D7"
# a high line that can float over the tune
DESCANT = "B5:3 | G5:3 | C6:3 | A5:2 F#5:1 | G5:1 B5:2 | C6:1 E6:2 | D6:2 C6:1 | B5:3"

# ---------------------------------------------------------------- chords

UKE_OPEN = (67, 60, 64, 69)
GTR_OPEN = (40, 45, 50, 55, 59, 64)
UKE = dict(G="0232", Cmaj7="0002", C="0003", Am7="0000", Am="2000", D7="2223", Em7="0202", Em="0432", B7="2322", A7="0100",
           Csdim="0101", E7="1202", D="2220", Bm="4222", Bm7="2222", Fsm="2120", Fsm7="2424", Gmaj7="0222", F="2010",
           Fm6="1213", Dm7="2213", G7="0212", G7sus="0213", Fmaj7="2413", Gm7="0211", C7="0001", C9="0201", Bbmaj7="3210",
           Bbm6="0111", F6="2213", Cm6="2333", A="2100", E="1402", Dmaj7="2224", Cadd9="0203", Dm="2210", Dsus="0230",
           Dm6="2212", E7sus="2202")
GTR = dict(G="320003", Cmaj7="x32000", C="x32010", Am7="x02010", Am="x02210", D7="xx0212", Em7="022030", Em="022000",
           B7="x21202", A7="x02020", E7="020100", D="xx0232", Bm="x24432", Bm7="x24232", Fsm="244222", Fsm7="242222",
           Gmaj7="320002", F="133211", Fm6="1x0111", Dm7="xx0211", G7="320001", G7sus="330011", Fmaj7="1x221x",
           Gm7="3x333x", C7="x32310", C9="x3233x", Bbmaj7="x1323x", Bbm6="x1302x", F6="1x021x", Cm6="x3x243",
           A="x02220", E="022100", Dmaj7="xx0222", Cadd9="x32030", Dm="xx0231", Dsus="xx0233", Csdim="x4535x",
           Dm6="xx0201", E7sus="020200")
BANJO = dict(G=(50, 55, 59, 62), C=(52, 55, 60, 64), Cmaj7=(52, 55, 59, 64), D7=(50, 57, 60, 66), Em=(52, 55, 59, 64),
             Em7=(50, 55, 59, 64), B7=(51, 57, 59, 66), A7=(52, 55, 61, 64), Am7=(52, 57, 60, 64), Csdim=(52, 58, 61, 64),
             E7=(52, 56, 59, 62), D=(50, 57, 62, 66), Bm=(50, 54, 59, 66), Bm7=(50, 57, 59, 66), Fsm=(49, 54, 61, 66),
             Gmaj7=(50, 55, 59, 66), A=(52, 57, 61, 64), Dmaj7=(50, 57, 61, 66), Fsm7=(52, 54, 61, 66), E7sus=(52, 57, 59, 62),
             Dm6=(50, 57, 59, 65), E=(52, 56, 59, 64))
ROOT = {"C": 36, "Cs": 37, "D": 38, "E": 28, "F": 29, "Fs": 30, "G": 31, "A": 33, "Bb": 34, "B": 35}


def split(name):
    """'G/B' -> chord shape, bass note"""
    sh, _, b = name.partition("/")
    root = re.match(r"(Bb|[A-G]s?)", b or sh)[0]
    return sh, ROOT[root]


def frets(shape, open_):
    return [o + int(f) for o, f in zip(open_, shape) if f != "x"]


def uke_ch(name, tr=0):
    return [m + tr for m in frets(UKE[split(name)[0]], UKE_OPEN)]


def gtr_ch(name, tr=0):
    return [m + tr for m in frets(GTR[split(name)[0]], GTR_OPEN)]


def low(m):
    """Keep a bass note on the lower strings (E1 to D#2)."""
    while m < 28:
        m += 12
    while m > 41:
        m -= 12
    return m


def mel(text, beats, start=0, tr=0, strict=True):
    """Melody text to notes. '~' grace note, '_' slide without a new pluck, '+' double stop, 'r' rest."""
    out = []
    t = 0.0
    for b, bar in enumerate(text.split("|")):
        n = 0.0
        for tok in bar.split():
            p, _, d = tok.partition(":")
            d = float(d)
            grace, tie = p[0] == "~", p[0] == "_"
            p = p.lstrip("~_")
            if p != "r":
                ms = [midi(q) + tr for q in p.split("+")]
                out.append(dict(b=start + t + n, d=d, m=ms[-1], low=ms[:-1], grace=grace, tie=tie, pos=n))
            n += d
        if strict:
            assert abs(n - beats) < 1e-6, "bar %d of %r has %g beats" % (b + 1, text[:40], n)
        t += beats
    return out


def chs(text, beats, start=0):
    """Chord text: one or more chords per bar, evenly spaced. -> [(beat, length, name)]"""
    out = []
    for b, bar in enumerate(text.split("|")):
        c = bar.split()
        for i, q in enumerate(c):
            out.append((start + b * beats + i * beats / len(c), beats / len(c), q))
    return out


def moved(notes, tr=0, beats=0):
    return [dict(q, m=q["m"] + tr, low=[x + tr for x in q["low"]], b=q["b"] + beats) for q in notes]


# ---------------------------------------------------------------- the band

class Song:
    PRE = 0.6

    def __init__(s, name, bpm, bars, beats, loop=True, swing=0.5, tail=6.0, space="porch", drift=0.005, human=0.006, tempo=None):
        s.name, s.bpm, s.bars, s.beats, s.loop, s.swing, s.space = name, bpm, bars, beats, loop, swing, space
        s.total = bars * beats
        s.r = rng("song", name)
        s.human, s.driftamt = human, drift
        s.dph = s.r.random(3) * 6.28
        if tempo:                                  # [(beat, bpm), ...]: glides between the points
            g = np.linspace(0, s.total + 24, (s.total + 24) * 32 + 1)
            bp_ = np.interp(g, [a for a, _ in tempo], [b for _, b in tempo])
            s.tg, s.tv = g, np.concatenate([[0], np.cumsum(60 / bp_[:-1] * np.diff(g))])
        else:
            s.tg = None
        s.dur = s.sec(s.total)
        s.L = n_of(s.dur)
        s.N = n_of(s.PRE) + s.L + n_of(tail)
        s.stems, s.conf, s.notes = {}, {}, {}

    def sec(s, beat):
        return float(np.interp(beat, s.tg, s.tv)) if s.tg is not None else beat * 60.0 / s.bpm

    def at(s, beat):
        """Score position to seconds: swing, and the slow breathing of people playing together."""
        w = np.floor(beat)
        f = beat - w
        sw = s.swing
        f = f * 2 * sw if f < 0.5 else sw + (f - 0.5) * 2 * (1 - sw)
        ph = 2 * np.pi * (beat % s.total) / s.total
        d = s.driftamt * (np.sin(3 * ph + s.dph[0]) + 0.7 * np.sin(7 * ph + s.dph[1]) + 0.4 * np.sin(13 * ph + s.dph[2]))
        return s.sec(w + f) + d

    def stem(s, name, lu, wet=0.2, pan=0.0, lead=False):
        """lu: loudness against the lead, when it plays."""
        s.stems[name] = np.zeros((s.N, 2))
        s.conf[name] = dict(lu=lu, wet=wet, pan=pan, lead=lead)
        s.notes[name] = []

    def put(s, name, x, t, pan=None, gain=1.0):
        p = s.conf[name]["pan"] if pan is None else pan
        a = (p + 1) * np.pi / 4
        i = int(round((t + s.PRE) * SR))
        if s.loop and i >= s.N:
            i -= s.L
        if i < 0:
            x, i = x[-i:], 0
        n = min(len(x), s.N - i)
        if n > 0:
            b = s.stems[name]
            b[i:i + n, 0] += gain * np.cos(a) * np.sqrt(2) * x[:n]
            b[i:i + n, 1] += gain * np.sin(a) * np.sqrt(2) * x[:n]

    def hit(s, name, inst, m, beat, dbeats, vel, pan=None, late=0.0, tight=1.0, log=True):
        """One note by a person: a little early or late, a little softer or louder."""
        v = float(np.clip(vel * (1 + 0.07 * s.r.standard_normal()), 0.08, 1.15))
        t = s.at(beat) + late + s.human * tight * float(np.clip(s.r.standard_normal(), -2, 2))
        d = max(0.05, s.sec(beat + dbeats) - s.sec(beat))
        s.put(name, inst(m, round(d, 2), v, int(s.r.integers(3))), t, pan)
        if log:
            s.notes[name].append((t, d, m))
        return t, d, v

    # -- lead voices

    def lead(s, name, inst, notes, vel=0.75, ring=1.15, late=0.004, double=None, dvel=0.5):
        for q in notes:
            v = vel * (1.12 if q["pos"] == 0 else 1.0 if q["pos"] == int(q["pos"]) else 0.86)
            v *= 1 + 0.010 * (q["m"] - 71)                       # sing a little more on the way up
            if q["grace"]:
                s.hit(name, inst, q["m"] - 2, q["b"] - 0.001, 0.12, v * 0.6, late=late - 0.058, log=False)
            for x in q["low"]:
                s.hit(name, inst, x, q["b"], q["d"] * ring, v * 0.72, late=late - 0.010, log=False)
            s.hit(name, inst, q["m"], q["b"], q["d"] * ring, v, late=late)
            if double is not None:
                s.hit(name, inst, q["m"] + double, q["b"], q["d"] * ring, v * dvel, late=late + 0.008, log=False)

    def slide(s, name, notes, vel=0.75, seed=0, late=0.012, **kw):
        """Slide guitar plays the whole list as one line; it leans into long notes from below."""
        ph, cur = [], []
        for q in notes:                                           # new line after a long rest
            if cur and q["b"] - (cur[-1]["b"] + cur[-1]["d"]) > 1.01:
                ph.append(cur)
                cur = []
            cur.append(q)
        ph.append(cur)
        for k, line in enumerate(ph):
            t0 = s.at(line[0]["b"]) - 0.15
            evs = []
            for i, q in enumerate(line):
                t = s.at(q["b"]) + late + s.human * float(np.clip(s.r.standard_normal(), -1.5, 1.5)) - t0
                d = s.sec(q["b"] + q["d"]) - s.sec(q["b"])
                v = vel * (1.1 if q["pos"] == 0 else 1.0) * (1 + 0.04 * s.r.standard_normal())
                e = dict(t=t, dur=d * 0.97, m=q["m"], vel=v, tie=q["tie"])
                big = i > 0 and abs(q["m"] - line[i - 1]["m"]) >= 5
                if not q["tie"] and (i == 0 or (q["d"] >= 1.5 and not big)):
                    e["src"] = -2 if (i == 0 or s.r.random() < 0.4) else -1
                    e["glide"] = 0.10 + 0.05 * s.r.random()
                elif big:
                    e["glide"] = 0.15
                evs.append(e)
                s.notes[name].append((t + t0, d, q["m"]))
            y = slide_line(evs, evs[-1]["t"] + evs[-1]["dur"] + 1.6, seed=(s.name, name, seed, k), **kw)
            s.put(name, y, t0)

    def sing(s, name, notes, seed=0, inst="saw", vib=26.0, atk=0.22, vel=0.8, porta=0.09):
        """Bowed line (musical saw or cello), legato, pitch glides between the notes."""
        t0 = s.at(notes[0]["b"]) - 0.4
        end = s.at(notes[-1]["b"] + notes[-1]["d"]) - t0 + 1.0
        n = n_of(end)
        fp, ap = [(0.0, notes[0]["m"] - 0.6)], [(0.0, 0.0)]
        for i, q in enumerate(notes):
            t = s.at(q["b"]) - t0
            d = s.sec(q["b"] + q["d"]) - s.sec(q["b"])
            fp += [(t - porta, fp[-1][1]), (t + porta * 0.8, q["m"])]
            gap = i == 0 or q["b"] - notes[i - 1]["b"] - notes[i - 1]["d"] > 0.3
            if gap:
                ap += [(max(ap[-1][0] + 0.01, t - 0.06), 0.0)]
            v = vel * (1 + 0.05 * s.r.standard_normal())
            ap += [(max(ap[-1][0] + 0.01, t + atk), v), (max(ap[-1][0] + 0.02, t + atk + 0.01, t + d * 0.72), v * 0.9)]
            last = i + 1 == len(notes) or notes[i + 1]["b"] - q["b"] - q["d"] > 0.3
            ap += [(max(ap[-1][0] + 0.03, t + d * (1.0 if last else 0.98)), v * (0.0 if last else 0.6))]
            if last:
                ap[-1] = (ap[-1][0] + 0.25, 0.0)
            s.notes[name].append((t + t0, d, q["m"]))
        f = mtof(curve(fp + [(end + 1, fp[-1][1])], n))
        a = curve(ap + [(max(end + 1, ap[-1][0] + 1), 0.0)], n)
        y = singing_saw(f, a, (s.name, seed), vib) if inst == "saw" else bowed(f * (1 + 0.004 * np.sin(2 * np.pi * 5.1 * np.arange(n) / SR)), a, (s.name, seed), 1.5)
        s.put(name, y, t0)

    def pad(s, name, ms, beat, dbeats, vel=0.6, seed=0, att=0.35, rel=0.45, bright=1.7):
        """Bowed chord that swells in and out; the swells overlap, so the harmony never stops."""
        t0, d = s.at(beat), s.sec(beat + dbeats) - s.sec(beat)
        n = n_of(d * (1 + rel) + 0.2)
        a = curve([(0, 0), (d * att, 1), (d * 0.85, 0.85), (d * (1 + rel), 0)], n)
        for i, m in enumerate(ms):
            det = 1 + 0.0007 * s.r.standard_normal()
            y = bowed(np.full(n, float(mtof(m)) * det), a * vel, (s.name, name, seed, i, beat), bright, noise_amt=0.03)
            s.put(name, y, t0 - 0.1, pan=-0.5 + i / max(1, len(ms) - 1))

    # -- accompaniment

    def strum(s, name, inst, ms, beat, dbeats, vel, down=True, gap=0.011):
        seq = ms if down else ms[::-1][:3]
        t = s.at(beat) + s.human * float(np.clip(s.r.standard_normal(), -2, 2))
        g = gap * s.r.uniform(0.8, 1.25)
        d = max(0.05, s.sec(beat + dbeats) - s.sec(beat))
        for i, m in enumerate(seq):
            v = vel * s.r.uniform(0.88, 1.08) * (0.9 + 0.1 * i / len(seq))
            s.put(name, inst(m, round(d, 2), min(v, 1.1), int(s.r.integers(3))), t + i * g)

    def uke_pattern(s, name, chords, pat, vel=0.5, tr=0, beats=4, inst=uke):
        """pat: one symbol per eighth: D down, U up, x muted chop, '.' let it ring, '-' silence."""
        for b0, ln, c in chords:
            ms = uke_ch(c, tr)
            for k in range(int(ln * 2)):
                p = pat[int(b0 * 2 + k) % len(pat)]
                b = b0 + k / 2
                acc = 1.1 if (b % beats) in (0, 2) else 0.9
                if p in "DU":
                    nx = 1
                    while k + nx < ln * 2 and pat[int(b0 * 2 + k + nx) % len(pat)] == ".":
                        nx += 1
                    s.strum(name, inst, ms, b, nx / 2 * 1.02, vel * acc * (1 if p == "D" else 0.75), p == "D")
                elif p == "x":
                    s.strum(name, lambda m, d, v, i: mute(m, 0.09, v, i), ms, b, 0.1, vel * 1.0, True, 0.006)

    def arp(s, name, inst, chords, pat, vel=0.5, tr=0, step=0.5, ring=None, get=gtr_ch):
        """pat: string numbers counted from the lowest note of the shape, None = rest."""
        for b0, ln, c in chords:
            ms = get(c, tr)
            if get is gtr_ch and "/" in c:
                b = split(c)[1] + 12 + tr
                ms = [b if b < ms[1] else b - 12] + ms[1:]
            k = int(round(ln / step))
            for i in range(k):
                p = pat[i % len(pat)]
                if p is None:
                    continue
                m = ms[min(p, len(ms) - 1)] if p >= 0 else ms[max(p, -len(ms))]
                s.hit(name, inst, m, b0 + i * step, ring or (ln - i * step) * 1.02, vel * (1.15 if i == 0 else 0.9 + 0.1 * (i % 2 == 0)), log=False)

    def roll(s, name, chords, pat, drone, vel=0.5, tr=0):
        for b0, ln, c in chords:
            ms = [m + tr for m in BANJO[split(c)[0]]]
            for i in range(int(ln * 2)):
                p = pat[int(b0 * 2 + i) % len(pat)]
                if p is None:
                    continue
                m = drone + tr if p == "d" else ms[p]
                s.hit(name, banjo, m, b0 + i / 2, 0.9, vel * (1.2 if i % 4 == 0 else 0.85), log=False)

    def claw(s, name, chords, drone, vel=0.5, tr=0):
        """Clawhammer: bum-ditty."""
        for b0, ln, c in chords:
            ms = [m + tr for m in BANJO[split(c)[0]]]
            for i in range(int(ln // 2)):
                b = b0 + 2 * i
                s.hit(name, banjo, ms[1 if i % 2 == 0 else 0], b, 0.95, vel * 1.15, log=False)
                s.strum(name, banjo, ms[1:], b + 1, 0.5, vel * 0.85, True, 0.008)
                s.hit(name, banjo, drone + tr, b + 1.5, 0.5, vel * 0.75, log=False)

    def bass_two(s, name, chords, vel=0.75, tr=0):
        for j, (b0, ln, c) in enumerate(chords):
            r0 = low(split(c)[1] + tr)
            fifth = r0 + 7 if r0 + 7 <= 41 and j % 2 else r0 - 5
            if fifth < 28:
                fifth += 12
            if "dim" in c:
                fifth = r0 + 3
            s.hit(name, upright, r0, b0, min(1.55, ln * 0.8), vel)
            if ln >= 4:
                s.hit(name, upright, fifth, b0 + 2, 1.25, vel * 0.9)
                if j % 2 == 1:                                    # step into the next bar
                    nx = low(split(chords[(j + 1) % len(chords)][2])[1] + tr)
                    s.hit(name, upright, nx + (-1 if nx > r0 else 2 if nx < r0 else -5 if nx - 5 >= 28 else 7), b0 + 3.5, 0.45, vel * 0.7)

    def bass_walk(s, name, chords, vel=0.72, tr=0):
        THIRD = lambda c: 3 if re.match(r"(Bb|[A-G]s?)(m(?!aj)|dim)", split(c)[0]) else 4
        for j, (b0, ln, c) in enumerate(chords):
            r0 = low(split(c)[1] + tr)
            nx = low(split(chords[(j + 1) % len(chords)][2])[1] + tr)
            th, fi = r0 + THIRD(c), r0 + (6 if "dim" in c else 7)
            if ln >= 4:
                if nx > r0:
                    line = [r0, r0 + (2 if j % 2 else 0) if j % 2 else th, fi if fi < nx + 4 else th, nx - 1 if j % 3 else nx - 2]
                elif nx < r0:
                    line = [r0, th, r0, nx + (1 if j % 2 else 2)]
                else:
                    line = [r0, th, fi, r0 + 9 if THIRD(c) == 4 else r0 + 10]
            else:
                line = [r0, fi if fi < 43 else r0][:int(ln)]
            for i, m in enumerate(line):
                s.hit(name, upright, m, b0 + i, 0.88, vel * (1.08 if i == 0 else 0.94))

    def bass_waltz(s, name, chords, vel=0.7, tr=0, pickups=True):
        for j, (b0, ln, c) in enumerate(chords):
            r0 = low(split(c)[1] + tr)
            s.hit(name, upright, r0, b0, ln * 0.82, vel)
            if pickups and j % 2 == 1 and ln >= 3:
                nx = low(split(chords[(j + 1) % len(chords)][2])[1] + tr)
                s.hit(name, upright, nx - 5 if nx - 5 >= 28 else nx + 7, b0 + 2, 0.85, vel * 0.72)

    def drum(s, name, x, beat, vel, pan=None):
        t = s.at(beat) + s.human * 0.8 * float(np.clip(s.r.standard_normal(), -2, 2))
        s.put(name, x, t, pan, vel * (1 + 0.1 * s.r.standard_normal()))

    def groove(s, name, b0, bars, parts, beats=4):
        """parts: instrument -> list of (beat in bar, level)"""
        FN = dict(tap=lambda v: brush_tap(v % 6), soft=lambda v: brush_tap(v % 6, True), swish=lambda v: brush_swish(v % 5, 0.5),
                  long=lambda v: brush_swish(v % 5, 0.9), shake=lambda v: shaker(v % 8), shakel=lambda v: shaker(v % 8, True),
                  stomp=lambda v: stomp(v % 4), clap=lambda v: clap(v % 6), wood=lambda v: woodblock(79, v % 3),
                  woodl=lambda v: woodblock(74, v % 3))
        PAN = dict(tap=0.12, soft=0.12, swish=-0.15, long=-0.15, shake=0.4, shakel=0.4, stomp=0.0, clap=-0.2, wood=0.3, woodl=-0.3)
        for bar in range(bars):
            for p, hits in parts.items():
                for b, v in hits:
                    s.drum(name, FN[p](int(s.r.integers(60))), b0 + bar * beats + b, v, PAN[p])

    # -- mixing

    def wrap(s, x):
        p = n_of(s.PRE)
        if not s.loop:
            return x[p:]
        y = x[p:p + s.L].copy()
        y[s.L - p:] += x[:p]
        rest = x[p + s.L:]
        while len(rest):
            k = min(len(rest), s.L)
            y[:k] += rest[:k]
            rest = rest[k:]
        return y

    def mix(s, lead_over=4.0, target=-18.0, report=None, swell=None):
        """Balance every part by loudness, then put the melody lead_over dB above everything else together."""
        dry, wets = {}, np.zeros((s.N, 2))
        for k, x in s.stems.items():
            c = s.conf[k]
            g = db(c["lu"] - loudness(x))
            dry[k] = x * g
        leads = [k for k in dry if s.conf[k]["lead"]]
        info = {}
        if leads:
            A = sum(dry[k] for k in leads)
            B = sum(dry[k] for k in dry if k not in leads)
            h = int(0.1 * SR)
            ka, kb = (np.add.reduceat(np.sum(kweight(z) ** 2, axis=1), np.arange(0, s.N, h)) for z in (A, B))
            act = ka > ka.max() * 10 ** -2.6
            diff = 10 * np.log10(ka[act].sum() / (kb[act].sum() + 1e-12))
            g = db(diff - lead_over)
            for k in dry:
                if k not in leads:
                    dry[k] = dry[k] * g
            info["lead over the rest before balancing"] = diff
        total = np.zeros((s.N, 2))
        for k, x in dry.items():
            total += x
            wets += x * s.conf[k]["wet"]
        w = room_stereo(wets, s.space)
        w[:s.N] += total
        if swell:                                  # [(beat, dB), ...]
            t = [s.sec(b) + s.PRE for b, _ in swell]
            w *= db(np.interp(np.arange(len(w)) / SR, t, [v for _, v in swell]))[:, None]
        y = s.wrap(w)

        def chain(z):
            z = hp(z, 30)
            z = z * db(-20 - loudness(z))
            z = compress(z, -20, 1.8, 0.02, 0.22)
            z = sat(z, 1.15)
            z = biquad(biquad(biquad(z, "peak", 800, -2.2, 0.6), "high", 2900, 2.5), "low", 190, 1.0)
            return hp(lp(z, 13500), 22, 1)

        y = circ(chain, y, 4.0) if s.loop else chain(y)
        for _ in range(2):
            y = y * db(target - loudness(y))
            y = circ(lambda z: limit(z, -1.8), y, 0.2) if s.loop else limit(y, -1.8)
        y = y - y.mean(axis=0)
        if report is not None:
            report.update(info, stems={k: dry[k] for k in dry}, notes=s.notes)
        return y


# ---------------------------------------------------------------- the pieces

def title(rep=None):
    """G major, 3/4, 92 bpm, 36 bars. Ukulele first, then the slide guitar answers."""
    s = Song("title", 92, 36, 3, space="barn", human=0.007)
    s.stem("uke", 0, 0.20, -0.08, lead=True)
    s.stem("slide", 0, 0.26, 0.10, lead=True)
    s.stem("box", -7, 0.35, 0.3)
    s.stem("nylon", -5, 0.18, -0.35)
    s.stem("chop", -8, 0.18, 0.38)
    s.stem("bass", -3, 0.06, 0.0)
    s.stem("bow", -10, 0.35, 0.0)
    s.stem("brush", -11.5, 0.20, 0.0)
    intro = chs("G | Cmaj7 | Am7 | D7", 3)
    a = [chs(PEARL_CH, 3, b) for b in (12, 36, 84)]
    b_ = chs(PEARL_B_CH, 3, 60)
    P = [0, 2, 3, 4, 3, 2]
    s.arp("nylon", nylon, intro, P, 0.50)
    s.arp("nylon", nylon, a[0], P, 0.42)
    s.arp("nylon", nylon, a[1], [0, 2, 3, 4, 3, 4], 0.48)
    s.arp("nylon", nylon, b_, [0, 3, 2, 4, 3, 2], 0.50)
    s.arp("nylon", nylon, a[2], P, 0.50)
    s.lead("box", musicbox, mel("r:3 | r:1 B5:2 | r:3 | r:1 F#5:1 A5:1", 3, 0), 0.5, 2.0)
    s.lead("uke", uke, mel(PEARL, 3, 12), 0.78, 1.25)
    for c, v in ((a[1], 0.42), (b_, 0.38), (a[2], 0.46)):
        s.uke_pattern("chop", c, "--D.DU", v, beats=3)
    s.slide("slide", mel(PEARL, 3, 36), 0.78, 1)
    s.lead("uke", uke, mel("r:3 | r:3 | r:3 | r:1 F#4:1 A4:1 | r:3 | r:3 | r:3 | r:1 B4:.5 D5:.5 B4:1", 3, 36), 0.5, 1.2)
    sb = mel(PEARL_B, 3, 60)
    s.lead("uke", uke, [q for q in sb if q["b"] < 72], 0.80, 1.2)
    s.slide("slide", [q for q in sb if q["b"] >= 72], 0.80, 2)
    s.slide("slide", mel("r:2 D5:1 | _B4:3", 3, 63), 0.45, 5)
    s.slide("slide", mel(PEARL, 3, 84), 0.85, 3)
    s.lead("uke", uke, mel("B3:1 B4:2 | A4:1 G4:2 | E4:1 C5:2 | A4:2 F#4:1 | E4:1 B4:2 | C5:1 E5:2 | G4:1 F#4:2 | D4:3", 3, 84), 0.55, 1.2, 0.012)
    s.lead("box", musicbox, mel(PEARL, 3, 84, 12), 0.45, 2.0)
    s.bass_waltz("bass", a[0][4:] + a[1], 0.66)
    s.bass_waltz("bass", b_ + a[2], 0.70)
    for j, (b0, ln, ms) in enumerate(((60, 6, (60, 64, 67)), (66, 6, (57, 60, 67)), (72, 3, (60, 64, 67)), (75, 3, (60, 63, 69)), (78, 6, (57, 62, 66)))):
        s.pad("bow", ms, b0, ln, 0.6, j)
    s.groove("brush", 36, 8, dict(long=[(0, .7)], soft=[(1, .55), (2, .45)]), 3)
    s.groove("brush", 60, 16, dict(long=[(0, .8)], soft=[(1, .65), (2, .55)], shake=[(1.5, .25), (2.5, .3)]), 3)
    return s.mix(4.0, -18.5, rep), s


DAY_A = ("G4:1 D5:1.5 C5:.5 B4:1 | A4:1 F#4:.5 A4:.5 B4:2 | C5:1 G5:1.5 E5:.5 D5:1 | B4:2.5 r:.5 G4:.5 A4:.5 | "
         "G4:1 E5:1.5 D5:.5 B4:1 | C#5:1 A4:.5 C#5:.5 ~E5:2 | D5:.5 C5:.5 A4:1 F#4:1 A4:1 | G4:3 r:1")
DAY_A2 = ("G4:1 ~D5:1 D5:.5 C5:.5 B4:1 | A4:.5 B4:.5 A4:.5 F#4:.5 D#4:1 F#4:1 | C5:1 ~G5:1 G5:.5 E5:.5 D5:1 | B4:1 D5:.5 B4:.5 G4:1 r:1 | "
          "G4:1 ~E5:1 E5:.5 D5:.5 B4:1 | C#5:.5 E5:.5 C#5:.5 A4:.5 G4:2 | F#4:.5 A4:.5 C5:1 B4:.5 A4:.5 F#4:1 | G4:2 r:2")
DAY_A_CH = "G | B7 | C | G | Em | A7 | D7 | G"
DAY_B = ("E5:1.5 D5:.5 C5:1 G4:1 | E5:1.5 D5:.5 C#5:1 G4:1 | D5:1.5 C5:.5 B4:1 G4:1 | B4:1.5 A4:.5 G#4:2 | "
         "A4:1 C#5:1 E5:1 G5:1 | F#5:1.5 E5:.5 D5:1 C5:1 | B4:1.5 D5:.5 B4:.5 A4:.5 G4:1 | A4:3 r:1")
DAY_B_CH = "C | Csdim | G/D | E7 | A7 | D7 | G | D7"
PEARL_44 = "G4:1 D5:3 | C5:1 B4:3 | A4:1 E5:3 | D5:3 r:1 | G4:1 D5:3 | E5:1 G5:3 | B4:1 A4:3 | G4:3 r:1"


def day_1(rep=None):
    """G major, 4/4, 96 bpm, lazy swing, 40 bars, exactly 100 s. A A' B (Pearl's Tune) A''."""
    s = Song("day_1", 96, 40, 4, swing=0.62, space="porch", human=0.007, drift=0.003)
    s.stem("banjo", 0, 0.14, 0.12, lead=True)
    s.stem("uke", 0, 0.16, -0.12, lead=True)
    s.stem("slide", 0, 0.24, 0.05, lead=True)
    s.stem("strum", -5, 0.16, -0.42)
    s.stem("roll", -7, 0.16, 0.45)
    s.stem("bass", -2.5, 0.05, 0.0)
    s.stem("drums", -7.5, 0.16, 0.0)
    A1, A2, B, C, A3 = (chs(t, 4, b) for t, b in ((DAY_A_CH, 0), (DAY_A_CH, 32), (DAY_B_CH, 64), (PEARL_CH, 96),
                                                  ("G | B7 | C | G | Em | A7 | D7 | G D7", 128)))
    s.lead("banjo", banjo, mel(DAY_A, 4, 0), 0.78, 1.2)
    s.lead("uke", uke, mel(DAY_A2, 4, 32), 0.82, 1.15)
    s.lead("banjo", banjo, mel("B4:1 B4:1 B4:.5 A4:.5 G4:1 | r:4 | r:4 | r:2 D4:.5 G4:.5 B4:.5 D5:.5 | r:4 | r:4 | r:4 | r:2 r:.5 D4:.5 E4:.5 F#4:.5", 4, 32), 0.42, 1.0)
    s.lead("uke", uke, mel(DAY_B, 4, 64), 0.85, 1.2, double=-12, dvel=0.45)
    s.slide("slide", mel(PEARL_44, 4, 96), 0.80, 1)
    s.lead("uke", uke, mel("r:4 | r:2 G4:.5 A4:.5 B4:1 | r:4 | r:2 A4:.5 B4:.5 C5:.5 A4:.5 | r:4 | r:4 | r:2 r:.5 F#4:.5 A4:.5 C5:.5 | B4:2 r:2", 4, 96), 0.5, 1.1)
    s.lead("banjo", banjo, mel(DAY_A, 4, 128), 0.80, 1.2)
    s.lead("uke", uke, mel("D4:1 B4:1.5 A4:.5 G4:1 | F#4:1 D#4:.5 F#4:.5 F#4:2 | E4:1 E5:1.5 C5:.5 B4:1 | G4:2.5 r:.5 D4:.5 F#4:.5 | "
                           "E4:1 B4:1.5 B4:.5 G4:1 | A4:1 E4:.5 A4:.5 C#5:2 | B4:.5 A4:.5 F#4:1 D4:1 F#4:1 | D4:3 r:1", 4, 128), 0.60, 1.15, 0.010)
    s.uke_pattern("strum", A1, "D...D.U.", 0.46)
    s.uke_pattern("strum", A2, "D.DU.UDU", 0.46)
    s.uke_pattern("strum", B, "D.xU.UxU", 0.46)
    s.uke_pattern("strum", C, "D...D.DU", 0.44)
    s.uke_pattern("strum", A3, "D.DU.UDU", 0.50)
    s.claw("roll", A2, 67, 0.42)
    s.claw("roll", B, 67, 0.42)
    s.roll("roll", C, [1, 2, 3, "d", 3, 2, 1, 3], 67, 0.42)
    s.arp("roll", nylon, A3, [0, None, 3, 4, None, 3, 2, None], 0.46)
    s.bass_two("bass", A1 + A2, 0.74)
    s.bass_walk("bass", B, 0.72)
    s.bass_two("bass", C, 0.74)
    s.bass_walk("bass", A3, 0.76)
    sh = [(0, .5), (.5, .3), (1, .7), (1.5, .35), (2, .5), (2.5, .3), (3, .7), (3.5, .38)]
    s.groove("drums", 0, 8, dict(stomp=[(0, .6), (2, .4)], soft=[(1, .55), (3, .6)]))
    s.groove("drums", 32, 8, dict(stomp=[(0, .65), (2, .45)], swish=[(0, .6), (2, .6)], tap=[(1, .55), (3, .62)], shake=sh))
    s.groove("drums", 64, 8, dict(stomp=[(0, .65), (2, .45)], swish=[(0, .7), (2, .7)], tap=[(1, .6), (2.5, .22), (3, .66)], wood=[(1.5, .16), (3.5, .2)]))
    s.groove("drums", 96, 8, dict(stomp=[(0, .55)], swish=[(0, .7), (2, .7)], soft=[(1, .5), (3, .55)], shakel=[(1, .5), (3, .5)]))
    s.groove("drums", 128, 8, dict(stomp=[(0, .7), (2, .5)], swish=[(0, .6), (2, .6)], tap=[(1, .62), (2.5, .22), (3, .7), (3.5, .2)], shake=sh))
    return s.mix(4.0, -18.0, rep), s


D2_A = ("A4:.5 D5:.5 D5:.5 E5:.5 F#5:1 D5:1 | A4:.5 D5:.5 F#5:.5 E5:.5 D5:2 | B4:.5 D5:.5 D5:.5 E5:.5 G5:1 E5:1 | F#5:1.5 E5:.5 D5:1 r:1 | "
        "F#5:.5 F#5:.5 E5:.5 D5:.5 B4:1 D5:1 | G5:.5 F#5:.5 E5:.5 D5:.5 B4:1 G4:1 | A4:.5 C#5:.5 E5:.5 G5:.5 F#5:1 E5:1 | D5:3 r:1")
D2_A2 = ("A4:.5 D5:.5 D5:.5 E5:.5 ~F#5:1 D5:1 | A5:1 F#5:.5 E5:.5 D5:2 | B4:.5 D5:.5 D5:.5 E5:.5 ~G5:1 E5:1 | F#5:.5 E5:.5 D5:.5 E5:.5 F#5:1 r:1 | "
         "F#5:.5 F#5:.5 E5:.5 D5:.5 B4:1 D5:1 | G5:.5 F#5:.5 E5:.5 D5:.5 B4:1 D5:1 | C#5:.5 E5:.5 G5:.5 E5:.5 C#5:1 E5:1 | D5:3 r:1")
D2_A_CH = "D | D | G | D | Bm | G | A7 | D"
D2_B = ("D5:1.5 C#5:.5 B4:1 F#4:1 | C#5:1.5 B4:.5 A4:2 | B4:1.5 A4:.5 G4:1 D4:1 | A4:3 r:1 | "
        "G4:1 B4:1 E5:1.5 D5:.5 | C#5:1 E5:1 G5:1.5 E5:.5 | F#5:1 D5:1 A4:1 D5:1 | E5:3 r:1")
D2_B_CH = "Bm | Fsm | G | D | Em | A7 | D | A7"


def day_2(rep=None):
    """D major, 4/4, 120 bpm, light swing, 48 bars, 96 s. A A' B A (Pearl's Tune with claps) A''."""
    s = Song("day_2", 120, 48, 4, swing=0.545, space="porch", human=0.0055, drift=0.003)
    s.stem("banjo", 0, 0.14, 0.12, lead=True)
    s.stem("uke", 0, 0.16, -0.12, lead=True)
    s.stem("slide", 0, 0.24, 0.05, lead=True)
    s.stem("nylon", 0, 0.18, 0.0, lead=True)
    s.stem("strum", -5, 0.15, -0.45)
    s.stem("roll", -6.5, 0.15, 0.45)
    s.stem("bass", -2.5, 0.05, 0.0)
    s.stem("drums", -7.5, 0.16, 0.0)
    sec = [chs(t, 4, 32 * i) for i, t in enumerate((D2_A_CH, D2_A_CH, D2_B_CH, D2_A_CH, "D | Gmaj7 | Em7 | A7 | Bm7 | G | A7 | D", "D | D | G | D | Bm | G | A7 | D A7"))]
    s.lead("banjo", banjo, mel(D2_A, 4, 0), 0.80, 1.15)
    s.lead("uke", uke, mel(D2_A2, 4, 32), 0.82, 1.1)
    s.slide("slide", mel(D2_B, 4, 64), 0.82, 1)
    s.lead("banjo", banjo, mel(D2_A2, 4, 96), 0.80, 1.15)
    s.lead("uke", uke, mel("F#4:.5 A4:.5 A4:.5 C#5:.5 D5:1 A4:1 | F#5:1 D5:.5 C#5:.5 A4:2 | G4:.5 B4:.5 B4:.5 C#5:.5 D5:1 B4:1 | D5:.5 C#5:.5 A4:.5 C#5:.5 D5:1 r:1 | "
                           "D5:.5 D5:.5 C#5:.5 B4:.5 F#4:1 B4:1 | D5:.5 D5:.5 C#5:.5 B4:.5 G4:1 B4:1 | A4:.5 C#5:.5 E5:.5 C#5:.5 A4:1 C#5:1 | A4:3 r:1", 4, 96), 0.55, 1.1, 0.010)
    pt = mel(PEARL_44, 4, 128, 7 - 12)
    s.lead("nylon", nylon, pt, 0.85, 1.1, double=12, dvel=0.75)
    s.lead("uke", uke, mel("r:2 F#4:.5 A4:.5 D5:1 | r:2 B4:.5 A4:.5 F#4:1 | r:2 G4:.5 B4:.5 E5:1 | r:2 C#5:.5 A4:.5 G4:1 | "
                           "r:2 F#4:.5 A4:.5 D5:1 | r:2 D5:.5 B4:.5 G4:1 | r:2 C#5:.5 E5:.5 G5:1 | F#5:1 r:3", 4, 128), 0.5, 1.0)
    s.lead("banjo", banjo, mel(D2_A, 4, 160), 0.82, 1.15)
    s.lead("uke", uke, mel(D2_A, 4, 160), 0.62, 1.1, 0.010)
    s.slide("slide", mel("r:4 | r:4 | r:4 | r:2 A4:1 F#5:1 | _D5:3 r:1 | r:4 | r:4 | r:1 A4:1 F#5:1 _D5:1", 4, 160), 0.40, 4)
    s.uke_pattern("strum", sec[0], "D.U.D.U.", 0.46)
    s.uke_pattern("strum", sec[1], "D.xU.UxU", 0.48)
    s.uke_pattern("strum", sec[2], "--D.--DU", 0.50)
    s.uke_pattern("strum", sec[3], "D.xU.UxU", 0.48)
    s.uke_pattern("strum", sec[4], "x.x.x.xU", 0.40)
    s.uke_pattern("strum", sec[5], "D.DU.UDU", 0.52)
    s.roll("roll", sec[1], [1, 2, "d", 3, 0, 2, "d", 3], 69, 0.45)
    s.arp("roll", nylon, sec[2], [0, 2, 3, 4, 3, 2, 3, 4], 0.46)
    s.claw("roll", sec[0], 69, 0.36)
    s.arp("roll", nylon, sec[3], [0, None, 3, None, 1, None, 4, 3], 0.46)
    s.roll("roll", sec[5], [1, 2, 3, "d", 1, 2, 3, "d"], 69, 0.45)
    s.bass_two("bass", sec[0], 0.76)
    s.bass_walk("bass", sec[1] + sec[2] + sec[3] + sec[4], 0.74)
    s.bass_walk("bass", sec[5], 0.78)
    sh = [(i / 2, [.6, .3, .45, .32][i % 4]) for i in range(8)]
    s.groove("drums", 0, 8, dict(stomp=[(0, .7), (2, .55)], tap=[(1, .45), (3, .5)], shake=sh))
    s.groove("drums", 32, 8, dict(stomp=[(0, .7), (2, .55)], clap=[(1, .5), (3, .55)], tap=[(1, .3), (3, .35)], shake=sh))
    s.groove("drums", 64, 8, dict(stomp=[(0, .6)], swish=[(0, .7), (2, .7)], tap=[(1, .5), (2.5, .2), (3, .55)], wood=[(1.5, .16), (3, .18), (3.5, .14)]))
    s.groove("drums", 96, 8, dict(stomp=[(0, .7), (2, .55)], clap=[(1, .5), (3, .55)], tap=[(1, .3), (3, .35)], shake=sh))
    s.groove("drums", 128, 8, dict(stomp=[(0, .85), (1.5, .5), (2, .7)], clap=[(1, .6), (2.5, .35), (3, .62)]))
    s.groove("drums", 160, 7, dict(stomp=[(0, .75), (2, .6)], clap=[(1, .55), (3, .6)], tap=[(1, .35), (2.5, .2), (3, .4)], shake=sh, wood=[(3.5, .16)]))
    s.groove("drums", 188, 1, dict(stomp=[(0, .8), (1.5, .5), (2, .6), (3, .6)], clap=[(1, .5), (2, .5), (2.5, .4), (3, .6)], shake=sh))
    return s.mix(4.0, -17.5, rep), s


def tremolo(s, x, t0, per_beat=6, depth=0.55):
    """Amp tremolo in time with the music."""
    t = t0 + np.arange(len(x)) / SR
    return x * (1 - depth * (0.5 + 0.5 * np.cos(2 * np.pi * per_beat * t * s.bpm / 60)))


DUSK_A = ("C5:1 G5:3 | F5:1 E5:3 | A4:1 C5:1 F5:1.5 _E5:.5 | D5:3 C5:1 | E5:1.5 _D5:.5 C5:2 | C5:1 E5:1 F#5:1.5 _E5:.5 | G5:1.5 _F5:.5 E5:1 D5:1 | C5:3 r:1")
DUSK_A_CH = "Cmaj7 | Em7 | F | Fm6 | C | Am7 D7 | G7sus G7 | C"
DUSK_B = ("E5:2 C5:1 A4:1 | B4:3 G4:1 | A4:1 C5:1 F5:1.5 _E5:.5 | E5:2 G4:2 | F5:2 D5:1 A4:1 | G#4:1 C5:1 F5:1 _D5:1 | E5:3 C5:1 | D5:2 B4:1 G4:1")
DUSK_B_CH = "Am | Em | F | C | Dm7 | Fm6 | C/G | G7"
DUSK_A2 = ("C5:1 G5:3 | F5:1 E5:2 G5:1 | A5:1.5 _G5:.5 F5:1 E5:1 | D5:2 F5:1 _D5:1 | E5:1.5 _D5:.5 C5:1 G4:1 | A4:1 C5:1 D5:1 F#5:1 | G5:1 E5:1 D5:1 B4:1 | C5:3 r:1")


def dusk(rep=None):
    """C major, 4/4, 64 bpm, 24 bars, exactly 90 s. Slide guitar over tremolo chords."""
    s = Song("dusk", 64, 24, 4, swing=0.5, space="lounge", human=0.009, drift=0.008)
    s.stem("slide", 0, 0.34, 0.05, lead=True)
    s.stem("trem", -6, 0.28, -0.35)
    s.stem("nylon", -8, 0.24, 0.38)
    s.stem("uke", -9, 0.28, -0.2)
    s.stem("bass", -3, 0.06, 0.0)
    s.stem("bow", -11, 0.40, 0.0)
    s.stem("drums", -12, 0.25, 0.0)
    A, B, A2 = chs(DUSK_A_CH, 4, 0), chs(DUSK_B_CH, 4, 32), chs(DUSK_A_CH, 4, 64)
    s.slide("slide", mel(DUSK_A, 4, 0), 0.75, 1, vib=24, glide=0.14)
    s.slide("slide", mel(DUSK_B, 4, 32), 0.78, 2, vib=24, glide=0.14)
    s.slide("slide", mel(DUSK_A2, 4, 64), 0.82, 3, vib=24, glide=0.14)
    for b0, ln, c in A + B + A2:
        ms = gtr_ch(c)[1:] if len(gtr_ch(c)) > 4 else gtr_ch(c)
        t = s.at(b0)
        d = s.sec(ln)
        x = np.zeros(n_of(d * 1.15 + 0.3))
        for i, m in enumerate(ms):
            place(x, nylon(m, round(d * 1.02, 2), 0.62 * s.r.uniform(0.9, 1.1), int(s.r.integers(3))), 0.02 * i)
        s.put("trem", tremolo(s, sat(x, 1.8), t), t)
    s.arp("nylon", nylon, A, [None, None, 2, 3, 4, None, 3, None], 0.40)
    s.arp("nylon", nylon, B, [None, 2, 3, 4, 3, 2, 4, 3], 0.46)
    s.arp("nylon", nylon, A2, [None, 2, 3, 4, None, 3, 4, None], 0.46)
    s.lead("uke", uke, mel("r:4 | r:2 r:.5 D5:.5 E5:.5 G5:.5 | r:4 | r:2 G4:.5 C5:.5 E5:1 | r:4 | r:4 | r:3 G4:.5 C5:.5 | r:4", 4, 32), 0.5, 1.3)
    s.lead("uke", uke, mel("r:1 E5:3 | r:1 B4:3 | r:4 | r:1 G#4:.5 C5:.5 D5:2 | r:4 | r:4 | r:4 | r:1 G4:.5 C5:.5 E5:1 G5:1", 4, 64), 0.45, 1.4)
    s.bass_waltz("bass", A, 0.62)
    for j, (b0, ln, c) in enumerate(B + A2):
        r0 = low(split(c)[1])
        s.hit("bass", upright, r0, b0, ln * 0.6, 0.68)
        if ln == 4:
            s.hit("bass", upright, r0 + 7 if r0 + 7 < 42 else r0 - 5, b0 + 2.5, 1.2, 0.52)
    for j, (b0, ms) in enumerate(((32, (57, 60, 64)), (36, (55, 59, 64)), (40, (57, 60, 65)), (44, (55, 60, 64)), (48, (57, 62, 65)), (52, (56, 62, 65)), (56, (55, 60, 64)), (60, (55, 59, 65)))):
        s.pad("bow", ms, b0, 4, 0.6, j)
    for j, (b0, ms) in enumerate(((72, (57, 60, 65)), (76, (56, 60, 62)), (80, (55, 60, 64)), (84, (57, 60, 64)), (88, (55, 59, 65)))):
        s.pad("bow", ms, b0, 4, 0.6, 20 + j)
    s.groove("drums", 0, 8, dict(long=[(0, .5), (2, .5)]))
    s.groove("drums", 32, 16, dict(long=[(0, .7), (2, .7)], soft=[(1, .45), (3, .5)], shakel=[(3.5, .25)]))
    return s.mix(4.5, -18.5, rep), s


def tension(rep=None):
    """G, 4/4, 96 bpm, same swing as day_1, 16 bars, exactly 40 s. Only G, D and A, so it fits any bar of day_1."""
    s = Song("tension", 96, 16, 4, swing=0.62, space="porch", human=0.004, drift=0.003)
    s.stem("mute", 0, 0.14, -0.22)
    s.stem("high", -5, 0.22, 0.35)
    s.stem("bass", -1, 0.04, 0.0)
    s.stem("drums", -6, 0.12, 0.0)
    s.stem("rope", -10, 0.35, 0.2)
    P1 = [43, None, 43, 50, 43, None, 45, 50]
    P2 = [43, 43, 50, 43, 45, 43, 50, 45]
    P3 = [43, 50, 43, 55, 43, 50, 45, 57]
    for bar in range(16):
        ph = bar % 8 / 8
        p = (P1, P1, P1, P2, P2, P2, P3, P3)[bar % 8] if bar < 8 else (P2, P1, P2, P2, P3, P2, P3, P3)[bar % 8]
        for i, m in enumerate(p):
            if m is not None:
                s.hit("mute", mute, m, bar * 4 + i / 2, 0.22, (0.55 + 0.3 * ph) * (1.2 if i in (0, 3, 6) else 0.85))
        for i in range(4):
            s.hit("bass", upright, 31 if i != 3 or bar % 4 != 3 else 33, bar * 4 + i, 0.42, 0.62 + 0.22 * ph + (0.08 if i == 0 else 0))
            if bar % 8 >= 4:
                s.hit("bass", upright, 31, bar * 4 + i + 0.5, 0.28, 0.45 + 0.2 * ph)
        s.drum("drums", stomp(bar % 4), bar * 4, 0.9)
        s.drum("drums", stomp((bar + 1) % 4), bar * 4 + 2, 0.6)
        for i in range(8):
            s.drum("drums", woodblock(67 if i % 2 else 72, i % 3), bar * 4 + i / 2, (0.10 + 0.14 * ph) * (1.3 if i % 2 else 1), 0.3)
        if bar % 8 >= 4:                                          # nervous high strings
            k = 16 if bar % 8 >= 6 else 8
            for i in range(k):
                s.hit("high", mute, (74, 79)[(i // 2) % 2] if bar % 8 < 6 else (74, 79, 81, 79)[i % 4], bar * 4 + i * 4 / k, 0.12, (0.35 + 0.3 * ph) * (1.2 if i % 4 == 0 else 0.8), log=False)
    for bar, d, f in ((3, 1.6, (30, 85)), (7, 2.2, (35, 130)), (11, 1.6, (60, 32)), (15, 2.2, (35, 140))):
        n = n_of(d)
        q = slip(d, expcurve([(0, f[0]), (d, f[1])], n), rng("tension", bar), fn=430, rough=0.3)
        s.put("rope", body(lp(q, 2400), "cello")[:n] * hump(n, 0.6), s.at(bar * 4 + 0.5))
    return s.mix(0, -20.0, rep), s


MOTEL = "E5:2 C5:1 | A4:3 | D5:2 Bb4:1 | G4:3 | C5:2 E5:1 | F#5:2 D5:1 | Bb4:1 D5:1 E5:1 | F5:3"
MOTEL2 = "E5:2 C5:1 | A4:2 G4:1 | D5:2 Bb4:1 | G4:1 A4:1 Bb4:1 | C5:2 E5:1 | F#5:1 A5:1 D5:1 | F5:1 D5:1 E5:1 | F5:3"
MOTEL_CH = "Fmaj7 | Dm7 | Gm7 | C7 | Am7 | D7 | Gm7 | F6"


def motel(rep=None):
    """F major, 3/4, 90 bpm, 32 bars, exactly 64 s. A waltz for the lounge of the Starlite."""
    s = Song("motel", 90, 32, 3, swing=0.56, space="lounge", human=0.010, drift=0.008)
    s.stem("vibes", 0, 0.28, -0.12, lead=True)
    s.stem("box", 0, 0.34, 0.18, lead=True)
    s.stem("nylon", -5, 0.18, 0.35)
    s.stem("bass", -3, 0.07, 0.0)
    s.stem("brush", -10, 0.18, -0.1)
    CH2 = "Fmaj7 | Dm7 | Gm7 | C7 | Am7 | D7 | Gm7 C7 | F6"
    c = [chs(CH2, 3, 0), chs(CH2, 3, 24), chs("Fmaj7 | Bbmaj7 | Gm7 | C9 | Dm7 | Bbm6 | C7 | F6", 3, 48), chs(CH2, 3, 72)]
    s.lead("vibes", vibes, mel(MOTEL, 3, 0), 0.70, 1.4, 0.012)
    s.lead("vibes", vibes, mel(MOTEL2, 3, 24), 0.74, 1.4, 0.012)
    s.lead("box", musicbox, mel("r:3 | r:1 C6:1 F6:1 | r:3 | r:1 E6:1 Bb5:1 | r:3 | r:3 | r:3 | r:1 A5:1 C6:1", 3, 24), 0.38, 2)
    s.lead("box", musicbox, mel(PEARL, 3, 48, 10), 0.66, 1.8, 0.010)
    s.lead("vibes", vibes, mel("C5:3 | D5:2 F5:1 | Bb4:3 | E5:2 D5:1 | A4:3 | C#5:2 F5:1 | E5:2 Bb4:1 | A4:3", 3, 48), 0.36, 1.2)
    s.lead("vibes", vibes, mel(MOTEL, 3, 72), 0.76, 1.4, 0.012, double=-12, dvel=0.4)
    s.lead("box", musicbox, mel("r:1 E6:2 | r:1 C6:2 | r:1 D6:2 | r:1 Bb5:2 | r:1 C6:2 | r:1 A5:2 | r:3 | r:1 C6:1 F6:1", 3, 72), 0.36, 2)
    for k, sec in enumerate(c):
        for b0, ln, q in sec:
            ms = gtr_ch(q)[1:]
            if ln < 3:
                s.strum("nylon", nylon, ms, b0 + (1 if b0 % 3 == 0 else 0.5), 0.9, 0.42, True, 0.016)
                continue
            s.strum("nylon", nylon, ms, b0 + 1, 0.95, 0.44, True, 0.016)
            s.strum("nylon", nylon, ms, b0 + 2, 0.80, 0.36, True, 0.014)
            if k in (1, 3):
                s.hit("nylon", nylon, ms[-1], b0 + 2.5, 0.5, 0.3, log=False)
        s.bass_waltz("bass", sec, 0.64)
    s.groove("brush", 0, 32, dict(long=[(0, .7)], soft=[(1, .5), (2, .42)]), 3)
    s.groove("brush", 24, 8, dict(shakel=[(2.5, .25)]), 3)
    s.groove("brush", 72, 8, dict(shakel=[(2.5, .28)]), 3)
    return s.mix(5.0, -20.0, rep), s


def core(rep=None):
    """G, 3/4, 54 bpm, 24 bars, exactly 80 s. The hollow: the tune in pieces, and something breathing."""
    s = Song("core", 54, 24, 3, space="cocoon", human=0.014, drift=0.012, tail=10)
    s.stem("box", 0, 0.55, -0.15, lead=True)
    s.stem("saw", -1, 0.60, 0.15, lead=True)
    s.stem("hum", -7, 0.20, 0.0)
    s.stem("bow", -8, 0.50, 0.0)
    s.stem("drop", -8, 0.75, 0.4)
    s.stem("heart", -10, 0.25, 0.0)
    s.lead("box", musicbox, mel("G5:1 D6:2 | C6:1 B5:2 | r:3 | r:3 | A5:1 E6:2 | D6:3 | r:3 | r:3", 3, 0), 0.62, 2.2)
    s.sing("saw", mel("G4:1 D5:2 | C5:1 B4:2", 3, 24), 1, atk=0.35)
    s.lead("box", musicbox, mel("r:3 | r:3 | r:1 B5:1 D6:1 | r:3 | G5:1 D6:2 | E6:1 G6:2 | r:3 | r:3", 3, 24), 0.58, 2.2)
    s.sing("saw", mel("E5:1 G5:2 | B4:1 A4:2", 3, 45), 2, atk=0.35)
    s.lead("box", musicbox, mel("r:3 | r:3 | r:3 | B5:1 A5:2 | r:3 | r:3 | r:2 D6:1 | G5:3", 3, 48), 0.5, 2.2)
    for j, b0 in enumerate(range(0, 72, 12)):
        s.pad("hum", (31, 38, 43), b0, 12, 0.7, j, 0.30, 0.45, 1.6)
        s.pad("hum", (31.06, 43.045), b0 + 6, 12, 0.5, 50 + j, 0.30, 0.45, 1.6)
    for j, (b0, ln, ms) in enumerate(((0, 12, (50, 57, 59)), (12, 12, (50, 54, 57)), (24, 12, (52, 59, 66)), (36, 9, (52, 55, 62)),
                                      (45, 6, (51, 57, 60)), (51, 9, (50, 57, 60)), (60, 12, (50, 55, 57)))):
        s.pad("bow", ms, b0, ln, 0.6, j, 0.45, 0.35, 1.8)
    r = rng("core", "drops")
    for j, b in enumerate((7.5, 10, 11, 18.5, 20, 22.5, 31, 33.5, 43, 44.5, 54.5, 57, 58, 62.5, 64, 70.5)):
        m = int(r.choice([79, 81, 83, 86, 88, 90, 91, 93]))
        s.hit("drop", musicbox, m, b, 4, 0.25 + 0.1 * r.random(), pan=float(r.uniform(-0.8, 0.8)), log=False)
    for bar in range(0, 24, 2):
        s.drum("heart", lp(stomp(bar % 4), 130), bar * 3, 0.8)
        s.drum("heart", lp(stomp((bar + 1) % 4), 130), bar * 3 + 0.42, 0.5)
    return s.mix(4.0, -21.0, rep), s


def ending_sold(rep=None):
    """G major, 3/4, slowing from 64 bpm, not a loop. The hum stops, and the tune never gets its last note."""
    T = [(0, 64), (30, 62), (36, 58), (42, 50), (48, 40), (72, 40)]
    s = Song("ending_sold", 64, 16, 3, loop=False, space="lounge", human=0.010, drift=0.010, tempo=T, tail=7.0)
    s.stem("uke", 0, 0.30, -0.05, lead=True)
    s.stem("box", -3, 0.40, 0.2, lead=True)
    s.stem("nylon", -5, 0.25, 0.25)
    s.stem("hum", -9, 0.20, 0.0)
    s.stem("bow", -10, 0.40, 0.0)
    ch = chs("G | Cmaj7 | Am7 | D7 | " + "G | Cmaj7 | Am7 | D7 | Em7 | C | Am7 | D7 | Em7 | Cm6 | D7 | ", 3)[:-1]
    s.arp("nylon", nylon, ch[:13], [0, 2, 3, 4, 3, 2], 0.48)
    s.arp("nylon", nylon, ch[13:14], [0, 1, 2, 3, None, None], 0.42)
    s.strum("nylon", nylon, gtr_ch("D7"), 42, 3.5, 0.40, True, 0.05)
    s.lead("box", musicbox, mel("r:1 B5:2 | r:3 | r:1 C6:2 | r:3", 3, 0), 0.4, 2)
    # bars 5 to 12: the tune, whole but for its ending, which turns away
    s.lead("uke", uke, mel("G4:1 D5:2 | C5:1 B4:2 | A4:1 E5:2 | D5:3 | G4:1 D5:2 | E5:1 G5:2 | B4:1 C5:2 | A4:3", 3, 12), 0.72, 1.3)
    # once more, slower: G D, E G, B A, and then nobody plays the G
    s.lead("uke", uke, mel("G4:1 D5:2 | Eb5:1 G5:2 | B4:1 A4:3", 3, 36, strict=False), 0.60, 1.5)
    s.lead("box", musicbox, mel("G5:1 D6:2 | Eb6:1 G6:2 | B5:1 A5:3", 3, 36, strict=False), 0.34, 1.6)
    for j, b0 in enumerate(range(0, 36, 12)):
        s.pad("hum", (31, 38, 43), b0, 12, 0.7, j, 0.25, 0.30, 1.6)
    s.pad("hum", (31, 38, 43), 35, 5, 0.6, 9, 0.2, 0.35, 1.7)
    for j, (b0, ms) in enumerate(((24, (55, 59, 62)), (27, (55, 60, 64)), (30, (57, 60, 64)), (33, (57, 60, 62)), (36, (55, 59, 62)), (39, (57, 60, 63)))):
        s.pad("bow", ms, b0, 3, 0.55, j)
    return s.mix(5.0, -19.5, rep), s


def ending_free(rep=None):
    """G major then A major, 3/4, 84 to 108 bpm, not a loop. From one music box to the whole town."""
    T = [(0, 84), (6, 90), (30, 94), (54, 98), (76, 100), (78, 106), (102, 108), (119, 106), (123, 92), (126, 76), (129, 60), (132, 52), (156, 52)]
    s = Song("ending_free", 100, 44, 3, loop=False, space="hall", human=0.008, drift=0.006, tempo=T, tail=7.5)
    s.stem("box", 0, 0.30, -0.1, lead=True)
    s.stem("uke", 0, 0.16, -0.12, lead=True)
    s.stem("slide", 0, 0.22, 0.08, lead=True)
    s.stem("saw", -5, 0.35, 0.22)
    s.stem("cello", -7, 0.28, -0.25)
    s.stem("nylon", -6, 0.14, 0.35)
    s.stem("strum", -7, 0.14, -0.42)
    s.stem("roll", -7, 0.14, 0.45)
    s.stem("bass", -3, 0.05, 0.0)
    s.stem("bow", -8, 0.30, 0.0)
    s.stem("hum", -10, 0.15, 0.0)
    s.stem("drums", -7, 0.14, 0.0)
    P = [0, 2, 3, 4, 3, 2]
    # one music box in the dark
    s.lead("box", musicbox, mel("r:1 D6:1 G6:1 | r:3", 3, 0), 0.35, 2.5)
    s.lead("box", musicbox, mel(PEARL, 3, 6, 12), 0.66, 2.0, 0.0)
    for j, b0 in enumerate((0, 9, 18)):
        s.pad("hum", (31, 38, 43), b0, 9, 0.6, j, 0.3, 0.5, 1.6)
    c1, c2, cb = chs(PEARL_CH, 3, 6), chs(PEARL_CH, 3, 30), chs(PEARL_B_CH, 3, 54)
    cb[-1] = (75, 3, "E7")
    c3, c4 = chs("G | Cmaj7 | Am7 | D7 | Em7 | C | D7 | G", 3, 78), chs("G | Cmaj7 | Am7 | D7 | Em7 | C | D7 | Em7", 3, 102)
    for j, (b0, ms) in enumerate(((18, (55, 59, 64)), (21, (55, 60, 64)), (24, (54, 57, 60)), (27, (55, 59, 62)))):
        s.pad("bow", ms, b0, 3, 0.5, j)
    # the ukulele joins, then the others sit down
    s.arp("nylon", nylon, c2, P, 0.48)
    s.lead("uke", uke, mel(PEARL, 3, 30), 0.80, 1.25)
    s.lead("box", musicbox, mel("r:3 | r:1 E6:1 G6:1 | r:3 | r:1 F#6:1 A6:1 | r:3 | r:3 | r:1 F#6:1 C6:1 | r:1 B5:1 D6:1", 3, 30), 0.34, 2.0)
    s.bass_waltz("bass", c2, 0.64)
    s.uke_pattern("strum", c2[4:], "--D.D.", 0.36, beats=3)
    s.groove("drums", 42, 4, dict(long=[(0, .5)], soft=[(1, .4), (2, .35)]), 3)
    # second strain: slide guitar, strings underneath
    s.slide("slide", mel("E5:2 D5:1 | B4:3 | C5:2 B4:1 | G4:3 | E5:1 G5:1 _E5:1 | Eb5:2 C5:1 | D5:2 B4:1 | B4:2 _E5:1", 3, 54), 0.82, 1)
    s.arp("nylon", nylon, cb, [0, 3, 2, 4, 3, 2], 0.50)
    s.uke_pattern("strum", cb, "--D.DU", 0.42, beats=3)
    s.bass_waltz("bass", cb, 0.70)
    for j, (b0, ln, ms) in enumerate(((54, 3, (60, 64, 67)), (57, 3, (59, 62, 67)), (60, 3, (57, 60, 64)), (63, 3, (59, 62, 64)), (66, 3, (60, 64, 67)), (69, 3, (60, 63, 69)), (72, 3, (59, 62, 67)), (75, 3, (56, 62, 64)))):
        s.pad("bow", ms, b0, ln, 0.5 + 0.04 * j, 10 + j)
    s.groove("drums", 54, 8, dict(long=[(0, .7)], soft=[(1, .6), (2, .5)], shake=[(.5, .2), (1.5, .3), (2.5, .35)]), 3)
    s.groove("drums", 75, 1, dict(stomp=[(1, .5), (2, .7)], tap=[(2, .5), (2.5, .5)]), 3)
    # everybody, a step higher (A major)
    for k, (c, b0) in enumerate(((c3, 78), (c4, 102))):
        s.slide("slide", mel(PEARL if k == 0 else PEARL.replace("B4:1 A4:2 | G4:3", "B4:1 A4:2 | G4:2 A4:1"), 3, b0, 2), 0.88, 2 + k)
        s.lead("uke", uke, mel(PEARL, 3, b0, 2), 0.70, 1.2, 0.006, double=12 if k else None, dvel=0.5)
        s.arp("nylon", nylon, c, P, 0.52, 2)
        s.uke_pattern("strum", c, "D.DUDU" if k else "D.D.DU", 0.46, 2, beats=3)
        s.roll("roll", c, [1, 2, 3, "d", 2, 3], 67, 0.46, 2)
        s.bass_waltz("bass", c, 0.78, 2)
        for j, (bb, ln, q) in enumerate(c):
            g = [m for m in gtr_ch(q, 2) if 54 <= m <= 69][-3:]
            s.pad("bow", g, bb, 3, 0.62, 30 + 10 * k + j)
        s.groove("drums", b0, 8, dict(stomp=[(0, .75)], tap=[(1, .5), (2, .5)], clap=[(1, .28 + .14 * k), (2, .26 + .14 * k)],
                                      long=[(0, .6)], shake=[(0, .4), (.5, .25), (1, .5), (1.5, .3), (2, .5), (2.5, .35)]), 3)
    s.sing("saw", mel(DESCANT, 3, 78, 2 - 12), 1, vel=0.7)
    s.sing("saw", mel("B5:3 | G5:3 | C6:3 | A5:2 F#5:1 | G5:1 B5:2 | C6:1 E6:2 | D6:2 C6:1 | B5:2 C6:1", 3, 102, 2), 2, vel=0.8)
    s.sing("cello", mel("D4:3 | E4:3 | E4:2 C4:1 | D4:1 F#4:2 | G4:2 B4:1 | G4:3 | F#4:2 C4:1 | D4:2 E4:1", 3, 78, 2), 3, inst="cello", vib=0)
    s.sing("cello", mel("B3:1 D4:2 | E4:3 | C4:1 E4:2 | F#4:2 A4:1 | B4:3 | G4:1 C5:2 | A4:2 F#4:1 | G4:2 F#4:1", 3, 102, 2), 4, inst="cello", vib=0)
    s.lead("box", musicbox, mel(PEARL, 3, 102, 14), 0.42, 2.0)
    # tag: the last line again, slower, all the way home
    s.slide("slide", mel("B4:1 A4:2", 3, 126, 2), 0.70, 6)
    s.lead("uke", uke, mel("B4:1 A4:2", 3, 126, 2), 0.6, 1.4)
    s.lead("box", musicbox, mel("B5:1 A5:2 | G5:2.6 D6:.2 G6:3", 3, 126, 2, strict=False), 0.55, 2.2)
    s.strum("nylon", nylon, gtr_ch("D7", 2), 126, 3.2, 0.5, True, 0.03)
    s.hit("bass", upright, 40, 126, 2.8, 0.66)
    s.sing("saw", mel("F#5:3 | G5:4", 3, 126, 2, strict=False), 5, vel=0.6)
    s.pad("bow", (56, 62, 64), 126, 3, 0.6, 70)
    s.strum("nylon", nylon, [45, 52, 57, 61, 64, 69], 129, 6, 0.62, True, 0.045)
    s.strum("strum", uke, [69, 61, 64, 69], 129, 5, 0.5, True, 0.045)
    s.hit("bass", upright, 33, 129, 5, 0.75)
    s.pad("bow", (57, 61, 64, 69), 129, 4, 0.6, 71, 0.2, 0.5)
    s.slide("slide", mel("A4:3", 3, 129), 0.6, 7)
    return s.mix(4.0, -17.5, rep, [(0, -6), (30, -5), (54, -3), (76, -1.5), (78, 0)]), s


@functools.lru_cache(maxsize=500)
def _chip(m, v):
    f = float(mtof(m))
    y = pluck(f, 1.0, 0.8, 0.40, bright=7000, hard=0.12, pos=0.5 if v < 2 else 0.25, detune=0.5, seed=("chip", v))
    k = 4                                                        # 11 kHz sample and hold, like an old cabinet
    y = np.repeat(lp(y, 4800)[::k], k)[:len(y)]
    q = 48.0 / np.max(np.abs(y))
    return _level(lp(np.round(y * q) / q, 7000))


def chip(m, dur=0.2, vel=0.7, v=0):
    """A string plucked exactly in the middle has only odd harmonics: nature's square wave."""
    return _note(_chip(m, 0), dur, 0.02, vel)


def chip2(m, dur=0.2, vel=0.7, v=0):
    return _note(_chip(m, 2), dur, 0.02, vel)


def arcade(rep=None):
    """A minor and C major, 4/4, 160 bpm, 20 bars, exactly 30 s."""
    s = Song("arcade", 160, 20, 4, space="near", human=0.0015, drift=0.0)
    s.stem("lead", 0, 0.15, 0.0, lead=True)
    s.stem("arp", -6, 0.15, 0.4)
    s.stem("echo", -9, 0.2, -0.45)
    s.stem("bass", -3, 0.03, 0.0)
    s.stem("drums", -6, 0.08, 0.0)
    R1 = ("A4:.5 C5:.25 E5:.25 A5:.5 E5:.25 C5:.25 D5:.5 C5:.25 B4:.25 A4:.5 r:.5 | F4:.5 A4:.25 C5:.25 F5:.5 C5:.25 A4:.25 G5:.5 F5:.25 E5:.25 C5:1 | "
          "G4:.5 C5:.25 E5:.25 G5:.5 E5:.25 C5:.25 D5:.5 E5:.25 G5:.25 E5:1 | B4:.5 D5:.25 G5:.25 B5:.5 G5:.25 D5:.25 E5:.5 D5:.25 B4:.25 ")
    A = R1 + "G4:.5 B4:.5 | " + R1 + "D5:.25 E5:.25 F5:.25 G5:.25"
    s.lead("lead", chip, mel(A, 4, 0), 0.8, 0.9, 0)
    s.lead("echo", chip2, mel(A, 4, 0.75), 0.5, 0.7, 0)
    # Pearl's Tune in C, running for its life
    for q in mel(PEARL_44, 4, 32, 5):
        k = int(q["d"] * 4)
        for i in range(k):
            s.hit("lead", chip, q["m"], q["b"] + i / 4, 0.22, (0.95 if i == 0 else 0.5 + 0.12 * (i % 4 == 0)) * (1 - 0.02 * i), log=i == 0)
    s.lead("lead", chip, mel("E5:.25 G#5:.25 B5:.25 G#5:.25 E5:.25 G#5:.25 B5:.25 G#5:.25 E5:.5 D5:.5 B4:1 | G#4:.25 B4:.25 D5:.25 B4:.25 G#4:.25 B4:.25 D5:.25 B4:.25 E5:.5 D5:.5 G#4:1 | "
                             "A4:.5 E5:.5 D5:.5 C5:.5 B4:.5 C5:.5 D5:.5 F5:.5 | E5:.5 G#4:.5 B4:.5 D5:.5 E5:.25 F5:.25 E5:.25 D5:.25 B4:.5 G#4:.5", 4, 64), 0.8, 0.9, 0)
    prog = [(45, (57, 60, 64)), (41, (57, 60, 65)), (36, (55, 60, 64)), (43, (55, 59, 62))] * 2
    prog += [(36, (55, 60, 64)), (41, (57, 60, 65)), (38, (57, 62, 65)), (43, (55, 59, 65)), (45, (57, 60, 64)), (41, (57, 60, 65)), (43, (55, 59, 65)), (36, (55, 60, 64))]
    prog += [(40, (56, 59, 62)), (40, (56, 59, 62)), (45, (57, 60, 64)), (40, (56, 59, 62))]
    for bar, (b, ch) in enumerate(prog):
        for i in range(8):
            s.hit("bass", chip, b + (12 if i % 2 else 0), bar * 4 + i / 2, 0.3, 0.85 if i % 2 == 0 else 0.6)
        for i in range(16):
            m = (ch[0], ch[1], ch[2], ch[1] + 12 if bar >= 8 else ch[1])[i % 4] + 12
            s.hit("arp", chip2, m, bar * 4 + i / 4, 0.16, 0.6 if i % 4 == 0 else 0.42, log=False)
        for b_, v in ((0, 1.0), (1.5, .6), (2, .9), (3.25, .4)):
            s.drum("drums", stomp(bar % 4), bar * 4 + b_, v)
        for b_ in (1, 3):
            s.drum("drums", brush_tap(bar % 6), bar * 4 + b_, 0.9)
        for i in range(8):
            s.drum("drums", shaker((bar + i) % 8), bar * 4 + i / 2, 0.5 if i % 2 else 0.3)
    return s.mix(3.5, -17.5, rep), s


PIECES = dict(title=title, day_1=day_1, day_2=day_2, dusk=dusk, tension=tension, motel=motel, core=core,
              ending_sold=ending_sold, ending_free=ending_free, arcade=arcade)
LOOPS = ["mus_" + n for n in PIECES if not n.startswith("ending")]


def in_tune(x, notes, sr=SR):
    """Compare the sound of a solo part with its score: cents off for each note long enough to measure."""
    out = []
    m = x.mean(axis=1)
    for t, d, k in notes:
        i0, i1 = n_of(t + Song.PRE + 0.06 + min(0.18, d * 0.25)), n_of(t + Song.PRE + min(d, 1.2) * 0.95)
        if i1 - i0 < 0.16 * SR or i1 > len(m):
            continue
        s = m[i0:i1] * np.hanning(i1 - i0)
        F = float(mtof(k))
        N = 1 << 18
        S = np.abs(np.fft.rfft(s, N))
        f = np.fft.rfftfreq(N, 1 / SR)
        w = (f > F * 0.944) & (f < F * 1.06)
        j = np.argmax(S[w])
        near = (f > F * 0.45) & (f < F * 4.2)
        out.append((1200 * np.log2(f[w][j] / F), 20 * np.log10(S[w][j] / S[near].max())))
    return np.array(out)


def render(name):
    rep = {}
    y, s = PIECES[name](rep)
    if not s.loop:
        y = fade(trim(y, -66, 2.2 if name == "ending_sold" else 0.6), 0.002, 1.2)
        y = np.concatenate([np.zeros((220, 2)), y])
    (write_loop if s.loop else write)("mus_" + name, y, 4)
    lines = ["%s: %d bars of %d, %.4g bpm, %.3f s" % (name, s.bars, s.beats, s.bpm, len(y) / SR)]
    for k, x in rep["stems"].items():
        c = in_tune(x, s.notes[k]) if s.notes[k] else np.zeros((0, 2))
        lines.append("   %-7s %6.1f LUFS%s" % (k, loudness(x), "   %3d notes, tuning median %+.1f, worst tenth %.1f cents" % (
            len(c), np.median(c[:, 0]), np.percentile(np.abs(c[:, 0]), 90)) if len(c) else ""))
    if "lead over the rest before balancing" in rep:
        lines.append("   melody was %+.1f dB over the rest before balancing" % rep["lead over the rest before balancing"])
    return "\n".join(lines)


if __name__ == "__main__":
    names = [n for n in PIECES if not sys.argv[1:] or n in sys.argv[1:]]
    with Pool(min(10, os.cpu_count())) as p:
        for t in p.imap(render, names, chunksize=1):
            print(t, flush=True)
