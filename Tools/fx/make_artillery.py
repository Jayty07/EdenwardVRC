"""Edenward - synthesises the two sounds of the starting battlefield's barrage.

Run:  python3 Tools/fx/make_artillery.py
      writes Assets/Edenward/Audio/Ambient/EwAmb_artillery_fire.wav and EwAmb_artillery_hit.wav

A gun's report is a low thump that falls in pitch with a short crack of noise on top. A far impact is a
longer rumble of low noise. Both are placeholders in the spirit of Tools/fx/make_sounds.py, for the owner
to replace, and both are plain 16-bit WAVs made with Python's standard library alone. The dice are seeded,
so the files come out the same every time.
"""
import math
import os
import random
import struct
import wave

RATE = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'Assets', 'Edenward', 'Audio', 'Ambient')


def low_noise(count, cutoff, rng):
    """White noise through a one-pole low-pass."""
    k = 1.0 - math.exp(-2 * math.pi * cutoff / RATE)
    y = 0.0
    out = []
    for _ in range(count):
        y += k * (rng.uniform(-1, 1) - y)
        out.append(y)
    return out


def write(name, samples):
    peak = max(abs(s) for s in samples) or 1.0
    fade = int(0.1 * RATE)
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name)
    with wave.open(path, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        frames = bytearray()
        for n, s in enumerate(samples):
            tail = min(1.0, (len(samples) - n) / fade)
            frames += struct.pack('<h', int(max(-1.0, min(1.0, s / peak * 0.89 * tail)) * 32767))
        w.writeframes(bytes(frames))
    print('%s: %.1f s' % (name, len(samples) / RATE))


def main():
    rng = random.Random(46)
    # the report
    n = int(1.1 * RATE)
    crack = low_noise(n, 1800, rng)
    body = low_noise(n, 220, rng)
    fire = []
    phase = 0.0
    for i in range(n):
        t = i / RATE
        hertz = 46 + 70 * math.exp(-t * 9)
        phase += 2 * math.pi * hertz / RATE
        fire.append(math.sin(phase) * math.exp(-t * 4.2) + 0.8 * crack[i] * math.exp(-t * 38) + 1.6 * body[i] * math.exp(-t * 7))
    write('EwAmb_artillery_fire.wav', fire)
    # the far impact
    n = int(1.8 * RATE)
    rumble = low_noise(n, 140, rng)
    grit = low_noise(n, 700, rng)
    hit = []
    phase = 0.0
    for i in range(n):
        t = i / RATE
        hertz = 38 + 30 * math.exp(-t * 5)
        phase += 2 * math.pi * hertz / RATE
        swell = min(1.0, t / 0.02)
        hit.append(swell * (0.8 * math.sin(phase) * math.exp(-t * 3) + 3.0 * rumble[i] * math.exp(-t * 2.4) + 0.5 * grit[i] * math.exp(-t * 9)))
    write('EwAmb_artillery_hit.wav', hit)


if __name__ == '__main__':
    main()
