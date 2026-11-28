"""Generates the game's sound effects from code (all original, no samples).

    python Tools/Audio/make_sfx.py

Writes 16-bit mono WAVs to Assets/Carinderia/Resources/CarinderiaAudio/.
Change a recipe below and re-run to tweak a sound.
"""
import os
import wave

import numpy as np

SR = 22050
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaAudio")
rng = np.random.default_rng(7)


def t(dur):
    return np.arange(int(SR * dur)) / SR


def env(n, attack=0.005, decay=None, dur=None):
    """Fast attack, exponential decay."""
    x = np.arange(n) / SR
    a = np.clip(x / max(attack, 1e-4), 0, 1)
    d = np.exp(-x / decay) if decay else np.ones(n)
    return a * d


def tone(freq, dur, decay=0.15, partials=((1, 1.0),), attack=0.004):
    x = t(dur)
    s = sum(amp * np.sin(2 * np.pi * freq * mult * x) for mult, amp in partials)
    return s * env(len(x), attack, decay)


def noise(dur):
    return rng.uniform(-1, 1, int(SR * dur))


def lowpass(sig, cutoff):
    # one-pole low-pass, good enough for sizzles and swishes
    a = np.exp(-2 * np.pi * cutoff / SR)
    out = np.zeros_like(sig)
    y = 0.0
    for i, v in enumerate(sig):
        y = (1 - a) * v + a * y
        out[i] = y
    return out


def highpass(sig, cutoff):
    return sig - lowpass(sig, cutoff)


def seq(*parts, gap=0.0):
    """Concatenate parts with optional silence between."""
    g = np.zeros(int(SR * gap))
    out = []
    for p in parts:
        out += [p, g]
    return np.concatenate(out[:-1]) if out else np.zeros(1)


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[: len(p)] += p
    return out


def at(sig, offset):
    return np.concatenate([np.zeros(int(SR * offset)), sig])


BELL = ((1, 1.0), (2.76, 0.45), (5.4, 0.25), (8.9, 0.1))       # inharmonic = metallic
COIN = ((1, 1.0), (2.4, 0.6), (3.9, 0.3))
CHIME = ((1, 1.0), (2, 0.3), (3, 0.1))


def note(n):  # MIDI number -> Hz
    return 440.0 * 2 ** ((n - 69) / 12)


SOUNDS = {
    # UI
    "tap": lambda: tone(1100, 0.05, decay=0.012, partials=((1, 1), (2, 0.2))) * 0.5,
    "buy": lambda: seq(tone(660, 0.06, 0.03), tone(990, 0.09, 0.04)) * 0.5,

    # Money
    "coin": lambda: mix(tone(2100, 0.25, 0.07, COIN), at(tone(2700, 0.3, 0.09, COIN), 0.06)) * 0.45,
    "register": lambda: mix(
        tone(2100, 0.2, 0.05, COIN) * 0.5, at(tone(2700, 0.25, 0.07, COIN) * 0.5, 0.05),
        at(tone(1568, 0.9, 0.35, BELL), 0.12)) * 0.5,
    "wrong": lambda: seq(tone(220, 0.14, 0.2, ((1, 1), (3, 0.4), (5, 0.2))),
                         tone(175, 0.22, 0.25, ((1, 1), (3, 0.4), (5, 0.2)))) * 0.45,

    # Customers
    "bell": lambda: mix(tone(1320, 0.9, 0.3, BELL), at(tone(1320, 0.7, 0.25, BELL) * 0.6, 0.12)) * 0.4,
    "serve": lambda: mix(tone(3100, 0.18, 0.04, BELL), at(tone(2500, 0.2, 0.05, BELL) * 0.7, 0.03)) * 0.35,
    "leave": lambda: seq(tone(330, 0.12, 0.1, CHIME), tone(247, 0.25, 0.15, CHIME)) * 0.4,
    "clean": lambda: (highpass(noise(0.35), 1500) * env(int(SR * 0.35), 0.08, 0.1)) * 0.35,

    # Cooking
    "sizzle": lambda: (highpass(lowpass(noise(1.2), 6000), 2000)
                       * (0.6 + 0.4 * rng.uniform(0, 1, int(SR * 1.2)) ** 8)
                       * env(int(SR * 1.2), 0.05, 0.6)) * 0.35,
    "cook_good": lambda: seq(tone(note(72), 0.12, 0.08, CHIME), tone(note(76), 0.25, 0.15, CHIME)) * 0.4,
    "cook_perfect": lambda: mix(*[at(tone(note(n), 0.4, 0.18, CHIME), i * 0.07)
                                  for i, n in enumerate((72, 76, 79, 84))]) * 0.35,
    "cook_miss": lambda: tone(140, 0.2, 0.08, ((1, 1), (2, 0.3))) * 0.5,
    "food_ready": lambda: seq(tone(note(84), 0.15, 0.1, BELL), tone(note(84), 0.35, 0.2, BELL), gap=0.05) * 0.35,
    "burn": lambda: seq(*[tone(880, 0.12, 0.5, ((1, 1), (3, 0.3))) for _ in range(3)], gap=0.08) * 0.35,

    # Progress
    "day_end": lambda: mix(*[at(tone(note(n), 0.6, 0.3, CHIME), i * 0.14)
                             for i, n in enumerate((67, 72, 76, 79, 84))]) * 0.35,
    "unlock": lambda: mix(*[at(tone(note(n), 0.7, 0.3, BELL), i * 0.09)
                            for i, n in enumerate((72, 79, 84, 88, 91))]) * 0.3,

    # Delivery (added last so the earlier sounds come out identical)
    "moto": lambda: motor(1.8),
    "horn": lambda: seq(horn(0.16), horn(0.24), gap=0.07),
}


def motor(dur):
    """Scooter engine: putt-putt pulse with rising then falling revs."""
    x = t(dur)
    rev = 26 + 14 * np.sin(np.pi * x / dur)            # firing rate (Hz) swells then drops
    phase = 2 * np.pi * np.cumsum(rev) / SR
    putt = (np.sin(phase) > 0.6).astype(float)            # short pulses
    body = lowpass(putt - putt.mean(), 900) + 0.25 * np.sin(phase * 2)
    fade = np.minimum(1, np.minimum(x / 0.25, (dur - x) / 0.5))
    return body * fade


def horn(dur):
    x = t(dur)
    s = np.sign(np.sin(2 * np.pi * 420 * x)) * 0.6 + np.sign(np.sin(2 * np.pi * 525 * x)) * 0.4
    return lowpass(s, 2500) * env(len(x), 0.01, None)


# Peak level per sound after normalising (everything else 0.7).
LEVEL = {"moto": 0.45, "horn": 0.45, "tap": 0.35, "buy": 0.5, "clean": 0.45, "sizzle": 0.4, "serve": 0.55, "burn": 0.75}


def write(name, sig):
    sig = sig / max(np.abs(sig).max(), 1e-6) * LEVEL.get(name, 0.7)
    fade = min(len(sig), int(SR * 0.01))
    sig[-fade:] *= np.linspace(1, 0, fade)  # no click at the end
    data = (sig * 32767).astype("<i2").tobytes()
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name, make in SOUNDS.items():
        s = make()
        write(name, s)
        print(f"{name:14s} {len(s) / SR:.2f}s")
