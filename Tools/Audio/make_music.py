"""
Kain Na! background music: an original, cozy, seamlessly looping tune made from code.

Ukulele-style strums (Karplus-Strong), a marimba melody, soft bass and a shaker, in F major at 92 BPM.
32 bars (~83 s). Output: Assets/Carinderia/Resources/CarinderiaMusic/bgm_carinderia.ogg

    python3 Tools/Audio/make_music.py
Needs numpy and ffmpeg on PATH.
"""
import os
import subprocess
import wave

import numpy as np

SR = 44100
BPM = 92
BEAT = 60.0 / BPM
BAR = BEAT * 4
BARS = 32
LOOP = BARS * BAR
TAIL = 3.0                          # rendered past the loop end, then folded back onto the start
rng = np.random.default_rng(7)

OUT_DIR = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaMusic")


def midi_hz(n):
    return 440.0 * 2 ** ((n - 69) / 12.0)


# Chords as MIDI notes (F major). 16-bar A section, 16-bar B section (B varies the melody).
CHORDS = {
    "F":  [53, 57, 60, 65], "Dm": [50, 57, 62, 65], "Bb": [46, 53, 58, 62], "C":  [48, 55, 60, 64],
    "Am": [45, 52, 57, 60], "Gm": [43, 50, 55, 58], "C7": [48, 55, 58, 64],
}
PROG = ["F", "Dm", "Bb", "C", "F", "Am", "Bb", "C7",
        "Dm", "Bb", "F", "C", "Gm", "C7", "F", "F"] * 2
BASS = {"F": 41, "Dm": 38, "Bb": 34, "C": 36, "Am": 33, "Gm": 31, "C7": 36}

buf = np.zeros(int((LOOP + TAIL) * SR) + SR)


def add(sig, t, gain):
    i = int(t * SR)
    end = min(len(buf), i + len(sig))
    buf[i:end] += sig[:end - i] * gain


def pluck(freq, dur=1.6, bright=0.5):
    """Karplus-Strong string: soft ukulele-ish pluck."""
    n = int(dur * SR)
    period = max(2, int(SR / freq))
    ring = rng.uniform(-1, 1, period)
    out = np.empty(n)
    decay = 0.996 - 0.004 * (1 - bright)
    idx = 0
    for k in range(n):
        out[k] = ring[idx]
        nxt = (idx + 1) % period
        ring[idx] = decay * 0.5 * (ring[idx] + ring[nxt])
        idx = nxt
    env = np.minimum(1, np.arange(n) / (0.003 * SR))
    return out * env


def marimba(freq, dur=0.9):
    t = np.arange(int(dur * SR)) / SR
    env = np.exp(-t * 6.5)
    tone = np.sin(2 * np.pi * freq * t) + 0.35 * np.sin(2 * np.pi * freq * 4.0 * t) * np.exp(-t * 18)
    attack = np.minimum(1, t / 0.004)
    return tone * env * attack


def bass(freq, dur):
    t = np.arange(int(dur * SR)) / SR
    env = np.minimum(1, t / 0.01) * np.exp(-t * 2.2)
    return (np.sin(2 * np.pi * freq * t) + 0.2 * np.sin(2 * np.pi * freq * 2 * t)) * env


def shaker(dur=0.09):
    n = int(dur * SR)
    noise = rng.uniform(-1, 1, n)
    noise = np.diff(noise, prepend=0)                     # crude high-pass
    env = np.exp(-np.arange(n) / (0.02 * SR))
    return noise * env


# Pre-render plucks per note for speed
pluck_cache = {}


def get_pluck(note):
    if note not in pluck_cache:
        pluck_cache[note] = pluck(midi_hz(note + 12), 1.8, 0.6)
    return pluck_cache[note]


# ---- Accompaniment
STRUM = [(0.0, 1.0, False), (1.0, 0.55, True), (1.5, 0.75, False), (2.5, 0.55, True), (3.0, 0.8, False), (3.5, 0.5, True)]
for b, name in enumerate(PROG):
    t0 = b * BAR
    notes = CHORDS[name]
    for beat, vel, up in STRUM:
        order = notes[::-1] if up else notes
        for k, n in enumerate(order):
            add(get_pluck(n), t0 + beat * BEAT + k * 0.012, 0.11 * vel)
    root = BASS[name]
    add(bass(midi_hz(root), BEAT * 1.8), t0, 0.32)
    add(bass(midi_hz(root + 7), BEAT * 1.6), t0 + 2 * BEAT, 0.24)
    for e in range(8):                                    # shaker on eighths, accent on the off-beats
        add(shaker(), t0 + e * BEAT / 2, 0.045 if e % 2 else 0.025)

# ---- Melody: a motif on chord tones, F-major pentatonic, varied in the second half
PENTA = [65, 67, 69, 72, 74, 77, 79, 81]                 # F G A C D F G A


def nearest_penta(target):
    return min(PENTA, key=lambda n: abs(n - target))


RHYTHMS = [
    [(0, 1.0), (1, 0.5), (1.5, 0.5), (2, 1.5)],
    [(0, 0.5), (0.5, 0.5), (1, 1.0), (2.5, 0.5), (3, 1.0)],
    [(0, 1.5), (1.5, 0.5), (2, 0.5), (2.5, 1.5)],
    [(0.5, 0.5), (1, 0.5), (1.5, 1.0), (3, 1.0)],
]
prev = 72
for b, name in enumerate(PROG):
    t0 = b * BAR
    chord = CHORDS[name]
    rhythm = RHYTHMS[(b + (b // 16)) % len(RHYTHMS)]
    if b % 8 == 7:                                        # breathe at phrase ends
        rhythm = [(0, 2.0)]
    for k, (beat, length) in enumerate(rhythm):
        tone = chord[(k + b) % len(chord)] + 12 + (12 if b >= 16 and k == 0 else 0)
        step = int(rng.integers(-2, 3))
        n = nearest_penta(max(64, min(84, (tone + prev) // 2 + step)))
        prev = n
        add(marimba(midi_hz(n), min(1.2, length * BEAT + 0.4)), t0 + beat * BEAT, 0.16)

# ---- Fold the tail onto the start for a seamless loop, soften, normalise
loop = buf[:int(LOOP * SR)].copy()
tail = buf[int(LOOP * SR):int((LOOP + TAIL) * SR)]
loop[:len(tail)] += tail
kernel = np.ones(3) / 3                                   # tiny low-pass for warmth
loop = np.convolve(loop, kernel, mode="same")
loop /= np.max(np.abs(loop)) + 1e-9
loop *= 0.72

os.makedirs(OUT_DIR, exist_ok=True)
wav_path = os.path.join("/tmp", "bgm_carinderia.wav")
with wave.open(wav_path, "wb") as w:
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes((loop * 32767).astype(np.int16).tobytes())
ogg_path = os.path.join(OUT_DIR, "bgm_carinderia.ogg")
subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", wav_path, "-c:a", "libvorbis", "-q:a", "4", ogg_path], check=True)
print("wrote", os.path.abspath(ogg_path), round(LOOP, 1), "s")
