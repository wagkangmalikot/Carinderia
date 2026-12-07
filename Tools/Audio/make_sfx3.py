"""Street life and new-feature sounds for Kain Na! (all original, made from code). 22050 Hz mono 16-bit WAVs.

    python3 Tools/Audio/make_sfx3.py

rain_loop (seamless), thunder, jeep_horn, tricycle, taho_bell, radio_loop (seamless, tinny AM music),
phone_ring (takeout order calls), gcash (payment received ding), sniff.
"""
import os
import wave
import numpy as np

SR = 22050
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaAudio")
rng = np.random.default_rng(11)


def save(name, x, peak=0.8):
    x = np.asarray(x, dtype=np.float64)
    m = np.max(np.abs(x)) or 1.0
    x = x / m * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(data.tobytes())
    print("wrote", name, round(len(data) / SR, 2), "s")


def t(sec):
    return np.arange(int(sec * SR)) / SR


def env(n, a=0.005, d=0.2):
    tt = np.arange(n) / SR
    return np.minimum(1, tt / a) * np.exp(-tt / d)


def smooth(x, k):
    return np.convolve(x, np.ones(k) / k, mode="same")


def loopify(x, fade=0.4):
    """Crossfade the end into the start so it loops without a click."""
    f = int(fade * SR)
    head, body, tail = x[:f], x[f:-f], x[-f:]
    w = np.linspace(0, 1, f)
    return np.concatenate([tail * (1 - w) + head * w, body])


def rain_loop():
    n = int(6 * SR)
    hiss = smooth(rng.standard_normal(n), 3) - smooth(rng.standard_normal(n), 40) * 0.5
    drops = np.zeros(n)
    for _ in range(900):   # drops on the tin roof
        i = rng.integers(0, n - 400)
        f = rng.uniform(1800, 4200)
        d = np.sin(2 * np.pi * f * t(0.018)) * env(int(0.018 * SR), 0.0005, 0.004)
        drops[i:i + len(d)] += d * rng.uniform(0.2, 0.9)
    return loopify(hiss * 0.6 + drops * 0.5)


def thunder():
    n = int(3.5 * SR)
    x = smooth(rng.standard_normal(n), 220) * 6
    e = np.minimum(1, np.arange(n) / (0.08 * SR)) * np.exp(-np.arange(n) / (1.1 * SR))
    crack = smooth(rng.standard_normal(n), 8) * np.exp(-np.arange(n) / (0.12 * SR))
    return x * e + crack * 0.4


def jeep_horn():
    def honk(dur):
        x = t(dur)
        s = np.sign(np.sin(2 * np.pi * 370 * x)) * 0.5 + np.sign(np.sin(2 * np.pi * 466 * x)) * 0.5
        return smooth(s, 6) * np.minimum(1, x / 0.01) * np.minimum(1, (dur - x) / 0.02)
    gap = np.zeros(int(0.08 * SR))
    rumble = smooth(rng.standard_normal(int(1.0 * SR)), 120) * 3 * (0.6 + 0.4 * np.sin(2 * np.pi * 9 * t(1.0)))
    h = np.concatenate([honk(0.18), gap, honk(0.32)])
    out = rumble.copy()
    out[:len(h)] += h
    return out


def tricycle():
    x = t(2.2)
    rev = 22 + 10 * np.sin(np.pi * x / 2.2)
    phase = np.cumsum(rev) / SR
    putt = (np.sin(2 * np.pi * phase) > 0.7).astype(float)
    s = smooth(putt * rng.uniform(0.6, 1, len(x)), 30) + smooth(rng.standard_normal(len(x)), 15) * 0.15
    return s * np.sin(np.pi * x / 2.2)


def taho_bell():
    def ding(f):
        x = t(0.5)
        return (np.sin(2 * np.pi * f * x) + 0.5 * np.sin(2 * np.pi * f * 2.76 * x)) * env(len(x), 0.002, 0.15)
    parts = [ding(1500), np.zeros(int(0.12 * SR)), ding(1500), np.zeros(int(0.12 * SR)), ding(1500)]
    # a hummed "ta-hooo" call: two notes with a little vibrato
    x = t(1.1)
    f = np.where(x < 0.3, 330, 247) * (1 + 0.01 * np.sin(2 * np.pi * 5 * x))
    voice = np.sin(2 * np.pi * np.cumsum(f) / SR)
    voice = smooth(np.sign(voice) * 0.3 + voice, 12) * np.minimum(1, x / 0.05) * np.minimum(1, (1.1 - x) / 0.3)
    return np.concatenate(parts + [np.zeros(int(0.2 * SR)), voice * 0.8])


def radio_loop():
    dur = 8.0
    x = t(dur)
    notes = [392, 440, 494, 440, 392, 330, 294, 330, 392, 392, 440, 392, 330, 294, 262, 294]
    step = dur / len(notes)
    mel = np.zeros_like(x)
    for i, f in enumerate(notes):
        s = int(i * step * SR); e = int((i + 1) * step * SR)
        xx = x[s:e] - x[s]
        mel[s:e] = np.sign(np.sin(2 * np.pi * f * xx)) * np.exp(-xx / 0.35) * 0.5
    bass = np.sin(2 * np.pi * 98 * x) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 2 * x)))
    s = mel + bass * 0.3
    s = smooth(s, 6) - smooth(s, 60)                 # tinny AM band
    s += smooth(rng.standard_normal(len(x)), 2) * 0.05   # static
    return loopify(s, 0.3)


def phone_ring():
    x = t(0.4)
    r = np.sin(2 * np.pi * 1400 * x) * (np.sin(2 * np.pi * 20 * x) > 0)
    one = np.concatenate([r * np.minimum(1, x / 0.01), np.zeros(int(0.2 * SR))])
    return np.concatenate([one, one, np.zeros(int(0.5 * SR)), one, one])


def gcash():
    x = t(0.6)
    a = np.sin(2 * np.pi * 1047 * x) * env(len(x), 0.003, 0.2)
    b = np.sin(2 * np.pi * 1568 * x) * env(len(x), 0.003, 0.25)
    out = np.zeros(int(0.8 * SR))
    out[:len(a)] += a
    out[int(0.12 * SR):int(0.12 * SR) + len(b)] += b
    return out


def sniff():
    n = int(0.5 * SR)
    x = smooth(rng.standard_normal(n), 4) - smooth(rng.standard_normal(n), 30)
    e = np.zeros(n)
    for s in (0.0, 0.18):
        i = int(s * SR); m = int(0.14 * SR)
        e[i:i + m] = np.sin(np.linspace(0, np.pi, m))
    return x * e


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    save("rain_loop", rain_loop(), 0.6)
    save("thunder", thunder(), 0.8)
    save("jeep_horn", jeep_horn(), 0.5)
    save("tricycle", tricycle(), 0.45)
    save("taho_bell", taho_bell(), 0.5)
    save("radio_loop", radio_loop(), 0.5)
    save("phone_ring", phone_ring(), 0.55)
    save("gcash", gcash(), 0.6)
    save("sniff", sniff(), 0.5)
