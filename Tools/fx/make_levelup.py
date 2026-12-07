"""Edenward - synthesises the level-up stinger (design document, sections 11 and 20).

Run:  python3 Tools/fx/make_levelup.py     writes Assets/Edenward/Audio/Ui/EwUi_levelup.wav

Section 11 calls the level-up stinger the biggest reward cue in the game. This is a first one to hear the
moment with: four bell notes that climb a major chord, then the chord itself with an octave on top. It is
a placeholder in the same spirit as Tools/fx/make_sounds.py, for the owner to replace with a recorded one.
It needs nothing but Python's standard library, so it is a plain 16-bit WAV, which Unity imports as it is.
"""
import math
import os
import struct
import wave

RATE = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'Assets', 'Edenward', 'Audio', 'Ui', 'EwUi_levelup.wav')


def bell(samples, start, hertz, seconds, gain):
    """A struck tone: the note, a quiet octave and a quieter twelfth, each dying away at its own rate."""
    first = int(start * RATE)
    for n in range(int(seconds * RATE)):
        if first + n >= len(samples):
            break
        t = n / RATE
        attack = min(1.0, t / 0.004)
        value = (math.sin(2 * math.pi * hertz * t) * math.exp(-t * 3.2)
                 + 0.35 * math.sin(2 * math.pi * hertz * 2 * t) * math.exp(-t * 5.0)
                 + 0.15 * math.sin(2 * math.pi * hertz * 3 * t) * math.exp(-t * 8.0))
        samples[first + n] += value * attack * gain


def main():
    length = 2.2
    samples = [0.0] * int(length * RATE)
    c5, e5, g5, c6 = 523.25, 659.25, 783.99, 1046.5
    # the climb
    for k, note in enumerate((c5, e5, g5, c6)):
        bell(samples, 0.11 * k, note, 1.2, 0.5)
    # the chord it lands on
    for note in (c5, e5, g5, c6, c6 * 2):
        bell(samples, 0.5, note, 1.7, 0.34)
    peak = max(abs(s) for s in samples) or 1.0
    fade = int(0.15 * RATE)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with wave.open(OUT, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        frames = bytearray()
        for n, s in enumerate(samples):
            tail = min(1.0, (len(samples) - n) / fade)
            frames += struct.pack('<h', int(max(-1.0, min(1.0, s / peak * 0.89 * tail)) * 32767))
        w.writeframes(bytes(frames))
    print('level-up stinger: %.1f s -> %s' % (length, os.path.relpath(OUT)))


if __name__ == '__main__':
    main()
