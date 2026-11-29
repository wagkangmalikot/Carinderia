"""Extra Kain Na! sounds (drinks, crowd ambience, fiesta, merienda fry). 22050 Hz mono 16-bit WAVs.

    python3 Tools/Audio/make_sfx2.py
"""
import os
import wave
import numpy as np

SR = 22050
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaAudio")
rng = np.random.default_rng(7)


def save(name, x, peak=0.8):
    x = np.asarray(x, dtype=np.float64)
    m = np.max(np.abs(x)) or 1.0
    x = x / m * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(data.tobytes())
    print("wrote", name, len(data) / SR, "s")


def t(sec):
    return np.arange(int(sec * SR)) / SR


def env(n, a=0.005, d=0.2):
    tt = np.arange(n) / SR
    return np.minimum(1, tt / a) * np.exp(-tt / d)


def lowpass(x, k):
    kern = np.ones(k) / k
    return np.convolve(x, kern, mode="same")


def bandnoise(n, lo_k, hi_k):
    w = rng.standard_normal(n)
    return lowpass(w, lo_k) - lowpass(w, hi_k)


# 1. bottle opening: cap "tsk" + fizz hiss + little glass clink
def bottle_open():
    n = int(0.55 * SR)
    x = np.zeros(n)
    k = int(0.03 * SR)
    x[:k] += bandnoise(k, 2, 9) * np.exp(-np.arange(k) / (0.008 * SR))          # pop of the cap
    hiss = bandnoise(n, 1, 4) * 0.35
    x += hiss * np.minimum(1, np.arange(n) / (0.02 * SR)) * np.exp(-np.arange(n) / (0.18 * SR))
    tt = t(0.25)
    clink = (np.sin(2 * np.pi * 2650 * tt) + 0.5 * np.sin(2 * np.pi * 4120 * tt)) * env(len(tt), 0.001, 0.05)
    s = int(0.22 * SR)
    x[s:s + len(clink)] += clink[: n - s] * 0.6
    return x


# 2. pouring a cup of gulaman: glug bubbles
def pour():
    n = int(0.7 * SR)
    x = bandnoise(n, 3, 30) * 0.25
    for k in range(9):
        s = int((0.05 + k * 0.065) * SR)
        f = 380 + rng.uniform(-60, 120)
        tt = t(0.06)
        g = np.sin(2 * np.pi * (f + 900 * tt) * tt) * env(len(tt), 0.003, 0.02)
        x[s:s + len(g)] += g[: max(0, min(len(g), n - s))]
    return x * np.minimum(1, (n - np.arange(n)) / (0.1 * SR))


# 3. crowd chatter loop (seamless, 6 s): murmuring voices = band-passed noise with syllable-rate wobble
def crowd():
    sec = 6.0
    n = int(sec * SR)
    x = np.zeros(n)
    for v in range(10):
        base = bandnoise(n, 4 + v % 3, 40)
        rate = rng.uniform(3.0, 5.5)                         # syllables per second
        phase = rng.uniform(0, 2 * np.pi)
        tt = np.arange(n) / SR
        k = max(1, round(rate * sec)) / sec                   # whole cycles per loop: seamless
        wob = np.clip(np.sin(2 * np.pi * k * tt + phase), 0, 1) ** 1.5
        slow = 0.6 + 0.4 * np.sin(2 * np.pi * (1 / sec) * tt * (1 + v % 2) + phase)
        x += base * wob * slow
    # occasional laughs / dish clinks
    for k in range(4):
        s = int(rng.uniform(0.2, sec - 0.4) * SR)
        tt = t(0.12)
        c = np.sin(2 * np.pi * rng.uniform(2200, 3400) * tt) * env(len(tt), 0.001, 0.03)
        x[s:s + len(c)] += c * 0.8
    return x


# 4. fiesta: little brass-ish fanfare + drum
def fiesta():
    notes = [523.25, 659.25, 783.99, 1046.5, 783.99, 1046.5]
    durs = [0.12, 0.12, 0.12, 0.28, 0.1, 0.4]
    out = []
    for f, d in zip(notes, durs):
        tt = t(d)
        tone = sum((1 / h) * np.sin(2 * np.pi * f * h * tt) for h in range(1, 6))
        out.append(tone * np.minimum(1, tt / 0.01) * np.exp(-tt / (d * 0.9)))
    x = np.concatenate(out)
    for s in [0.0, 0.24, 0.36, 0.5, 0.86]:
        i = int(s * SR)
        tt = t(0.18)
        drum = np.sin(2 * np.pi * (140 - 200 * tt) * tt) * env(len(tt), 0.002, 0.07)
        x[i:i + len(drum)] += drum[: max(0, len(x) - i)] * 1.4
    return x


# 5. frying: hot-oil crackle for merienda batches
def fry():
    n = int(1.4 * SR)
    x = bandnoise(n, 1, 3) * 0.3
    for k in range(70):
        s = int(rng.uniform(0, 1.35) * SR)
        m = int(0.006 * SR)
        x[s:s + m] += rng.standard_normal(m) * rng.uniform(0.4, 1.0) * np.exp(-np.arange(m) / (0.0015 * SR))
    fade = np.minimum(1, np.arange(n) / (0.05 * SR)) * np.minimum(1, (n - np.arange(n)) / (0.25 * SR))
    return x * fade


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    save("bottle_open", bottle_open())
    save("pour", pour())
    save("crowd_loop", crowd(), peak=0.6)
    save("fiesta", fiesta())
    save("fry", fry(), peak=0.7)
