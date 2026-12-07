"""Time-of-day sounds for Kain Na! (all original, made from code). 22050 Hz mono 16-bit WAVs.

    python3 Tools/Audio/make_sfx4.py

rooster (morning crow, one-shot), birds_loop (seamless morning chirps), crickets_loop (seamless evening crickets),
sizzle_soft (quiet frying loop for pans on the stove).
"""
import os
import wave
import numpy as np

SR = 22050
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaAudio")
rng = np.random.default_rng(42)


def save(name, x, peak=0.8):
    x = np.asarray(x, dtype=np.float64)
    m = np.max(np.abs(x)) or 1.0
    x = x / m * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(data.tobytes())
    print("wrote", name, round(len(data) / SR, 2), "s")


def seamless(x, fade=0.3):
    """Cross-fade the end into the start so the loop has no click."""
    n = int(fade * SR)
    head, tail = x[:n].copy(), x[-n:].copy()
    w = np.linspace(0, 1, n)
    x = x[:-n].copy()
    x[:n] = head * w + tail * (1 - w)
    return x


def lowpass(x, k):
    return np.convolve(x, np.ones(k) / k, mode="same")


# ---- rooster: "kuk-kuk-kuk-kuuuuu": four notes, a bright buzzy voice with vibrato, the last one long and falling
def rooster():
    notes = [(0.13, 620, 640), (0.13, 700, 720), (0.16, 760, 780), (0.85, 820, 560)]
    parts = []
    for dur, f0, f1 in notes:
        n = int(dur * SR)
        tt = np.arange(n) / SR
        f = np.linspace(f0, f1, n) * (1 + 0.025 * np.sin(2 * np.pi * 7 * tt))
        ph = 2 * np.pi * np.cumsum(f) / SR
        voice = sum((0.9 ** k) * np.sin(k * ph) for k in range(1, 9))   # buzzy: many harmonics
        voice += 0.15 * rng.standard_normal(n)                          # breath
        e = np.minimum(1, tt / 0.02) * np.minimum(1, (dur - tt) / 0.05)
        parts.append(voice * e)
        parts.append(np.zeros(int(0.04 * SR)))
    x = np.concatenate(parts)
    x = lowpass(x, 3)
    return np.concatenate([x, np.zeros(int(0.2 * SR))])


# ---- morning birds: short rising/falling chirps scattered over 10 s
def birds():
    L = int(10 * SR)
    x = np.zeros(L)
    for _ in range(46):
        start = rng.integers(0, L - SR)
        for k in range(rng.integers(1, 4)):   # a little burst of 1-3 chirps
            dur = rng.uniform(0.05, 0.12)
            n = int(dur * SR)
            tt = np.arange(n) / SR
            f0 = rng.uniform(2600, 4200)
            f = f0 + rng.choice([-1, 1]) * rng.uniform(600, 1400) * tt / dur
            ph = 2 * np.pi * np.cumsum(f) / SR
            s = np.sin(ph) * np.sin(np.pi * tt / dur) ** 2 * rng.uniform(0.3, 1.0)
            i = start + int(k * 0.14 * SR)
            if i + n < L: x[i:i + n] += s
    x += 0.02 * lowpass(rng.standard_normal(L), 40)   # soft air
    return seamless(x)


# ---- evening crickets: pulsed 4.4 kHz trills in two "crickets" a little out of step
def crickets():
    L = int(8 * SR)
    tt = np.arange(L) / SR
    x = np.zeros(L)
    for f, rate, phase, amp in [(4400, 3.1, 0.0, 1.0), (4700, 2.7, 0.4, 0.7), (4150, 3.6, 0.9, 0.5)]:
        tone = np.sin(2 * np.pi * f * tt)
        pulses = (np.sin(2 * np.pi * 30 * tt) > 0.2).astype(float)          # the fast "rrr" of each chirp
        groups = (np.sin(2 * np.pi * rate * tt + phase * 6) > 0.35).astype(float)
        x += amp * tone * pulses * lowpass(groups, 200)
    x += 0.03 * lowpass(rng.standard_normal(L), 30)
    return seamless(x)


# ---- soft sizzle: filtered crackle with random pops, for a pan on the stove (loop)
def sizzle_soft():
    L = int(4 * SR)
    n = rng.standard_normal(L)
    hiss = n - lowpass(n, 6)                                  # bright hiss
    pops = np.zeros(L)
    for i in rng.integers(0, L - 400, 260):
        k = np.arange(300)
        pops[i:i + 300] += rng.uniform(0.3, 1) * np.exp(-k / 40) * rng.standard_normal(300)
    x = 0.35 * hiss * (0.7 + 0.3 * np.sin(2 * np.pi * 0.6 * np.arange(L) / SR)) + 0.6 * pops
    return seamless(x, 0.2)


if __name__ == "__main__":
    save("rooster", rooster(), 0.7)
    save("birds_loop", birds(), 0.6)
    save("crickets_loop", crickets(), 0.5)
    save("sizzle_soft", sizzle_soft(), 0.55)
