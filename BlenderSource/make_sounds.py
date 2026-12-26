"""Makes the game's music and sounds from maths alone, so there are no licences to worry about.
Run: blender --background --factory-startup --python BlenderSource/make_sounds.py   (Blender brings numpy)"""
import numpy as np, wave, os
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Assets", "Audio")
SR = 32000; rng = np.random.default_rng(11); BEAT = 0.5; BARS = 16; N = int(SR * BEAT * 4 * BARS)

def T(d): return np.arange(int(d * SR)) / SR
def band(x, lo, hi):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(X / (1 + (f / hi) ** 4) * (1 - 1 / (1 + (f / max(lo, 1)) ** 4)), len(x))
def note(m): return 440 * 2 ** ((m - 69) / 12)
def fade(x, a, r):
    n = len(x); q = np.arange(n) / SR; return x * np.clip(q / a, 0, 1) * np.clip((n / SR - q) / r, 0, 1)
def put(track, x, at, vol):
    # Wraps round the end, so the loop has no seam.
    np.add.at(track, (int(at * SR) + np.arange(len(x))) % N, x * vol)
def save(name, x, peak):
    x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype("<i2").tobytes())
    print(name, len(x) / SR)

# Music: slow dark chords, a deep pulse and a few drops of melody. 120 BPM, 32 seconds.
music = np.zeros(N)
chords = [(38, 45, 53, 57), (34, 41, 50, 58), (36, 43, 52, 55), (33, 45, 52, 60)]
for bar in range(0, BARS, 2):
    ms = chords[bar // 2 % 4]; q = T(5.2)
    pad = sum(np.sin(2 * np.pi * note(m) * k * q * (1 + c) + k) / k ** 1.7 for m in ms for k in range(1, 5) for c in (-.0014, .0014))
    put(music, fade(band(pad, 40, 900), 1.0, 1.4), bar * 2, .11)
    for s in range(16):
        q = T(.34); b = sum(np.sin(2 * np.pi * note(ms[0]) * k * q) / k for k in range(1, 6))
        put(music, fade(band(b, 30, 420), .01, .2) * np.exp(-q * 5), bar * 2 + s * .25, .5 if s % 4 == 0 else .26)
for i, m in enumerate([69, 72, 76, 74, 69, 77, 76, 72, 67, 72, 74, 76, 69, 76, 72, 71]):
    q = T(1.6); d = (np.sin(2 * np.pi * note(m) * q) + .3 * np.sin(4 * np.pi * note(m) * q)) * np.exp(-q * 4)
    for e in range(3): put(music, d, i * 2 + 1 + e * .375, .16 * .45 ** e)
save("Music", music, .8)

drums = np.zeros(N)
for b in range(BARS * 4):
    q = T(.4); put(drums, np.sin(2 * np.pi * (46 * q + 8 * (1 - np.exp(-q * 28)))) * np.exp(-q * 9), b * BEAT, .9)
    if b % 2:
        q = T(.2); put(drums, band(rng.standard_normal(len(q)), 900, 5000) * np.exp(-q * 22), b * BEAT, .35)
    for h in (0, .125, .25, .375):
        q = T(.05); put(drums, band(rng.standard_normal(len(q)), 6000, 15000) * np.exp(-q * 80), b * BEAT + h, .26 if h == .25 else .13)
save("Drums", drums, .8)

# Engine: whole numbers of waves in two seconds, so it loops cleanly.
q = T(2); hum = sum(np.sin(2 * np.pi * 55 * k * q + k * k) / k ** 1.2 for k in range(1, 9)) * (1 + .15 * np.sin(2 * np.pi * 11 * q))
save("Engine", hum + 2.2 * band(rng.standard_normal(len(q)), 120, 900), .7)

# Near miss: air rushing past, rising then falling.
q = T(.45); air = rng.standard_normal(len(q)); low = band(air, 300, 1200); high = band(air, 1200, 5000); s = np.exp(-((q - .13) / .08) ** 2)
save("Whoosh", fade(low * np.exp(-((q - .18) / .12) ** 2) * 1.4 + high * s, .01, .1), .8)

q = T(1.8); n = rng.standard_normal(len(q))
boom = np.sin(2 * np.pi * (38 * q + 7 * (1 - np.exp(-q * 14)))) * np.exp(-q * 3.2) * 1.3
save("Crash", fade(np.tanh(1.6 * (boom + band(n, 60, 1400) * np.exp(-q * 4) + band(n, 1500, 9000) * np.exp(-q * 16) * .9)), .002, .4), .9)
open(os.path.join(OUT, "done.tmp"), "w").write("ok")
