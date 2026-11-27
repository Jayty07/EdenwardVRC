#!/usr/bin/env python3
"""Edenward - synthesises the first set of ability sounds (design document, section 20).

Run:  python3 Tools/fx/make_sounds.py            writes Assets/Edenward/Audio/Fx/EwSfx_<name>.ogg
      python3 Tools/fx/make_sounds.py --report   also prints each clip's length, level and brightness

Section 20: "Claude synthesises the first sound set as audio files ... These fix the timing, length
and loudness of each cue. The owner then replaces or layers them with recorded samples." So these
are built in code, from a small set of generators, and Tools/data/fx_lines.py says which generators
make each ability's sounds. Each class keeps to its own generators, so a class is recognisable by
ear: the Gunslinger's crack and ring, the Vanguard's chain and plasma, the Mender's tones and glass,
the Weaver's plucked strings, the Shade's swishes out of a low drone, the Tinkerer's servos and beeps.

What makes a sound feel good to fire, and how each clip is built for it:
  - a shot starts hard, at half its level inside 2 ms, so the sound begins when the trigger does
    (a volley starts as fast and peaks on a later shot); a swing swells instead, and peaks as the
    blade passes;
  - a low body under it (a sine that drops in pitch), so it has weight, but most of the power stays
    in the middle, where small speakers and headsets can carry it;
  - a bright, short tail that says what kind of thing it was;
  - nothing longer than it needs: a weapon attack is 0.1 to 0.55 s, less than the gap to the next;
  - every clip is levelled to the same loudness at its loudest moment, so the mix is set by the
    volumes in fx_lines.py and nowhere else.
The game adds a little random pitch to every play (EwFx), so a held trigger does not sound like a loop.

Mono, 44.1 kHz, written as Ogg Vorbis to keep the repository small. No file is larger than about 40 KB.
"""
import os
import subprocess
import sys
import tempfile
import wave
import zlib

import numpy as np
from scipy import signal

sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'data'))
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Edenward', 'Audio', 'Fx')
SR = 44100


# ---- the workbench --------------------------------------------------------------------------

def tt(dur):
    return np.arange(max(1, int(dur * SR))) / SR


def lp(x, fc, order=2):
    fc = min(fc, SR * 0.45)
    return signal.sosfilt(signal.butter(order, fc, 'low', fs=SR, output='sos'), x)


def hp(x, fc, order=2):
    return signal.sosfilt(signal.butter(order, fc, 'high', fs=SR, output='sos'), x)


def bp(x, lo, hi, order=2):
    hi = min(hi, SR * 0.45)
    lo = max(20.0, min(lo, hi * 0.9))
    return signal.sosfilt(signal.butter(order, [lo, hi], 'band', fs=SR, output='sos'), x)


def sweep_bp(x, f0, f1, q=2.0, curve=1.0):
    """A band-pass filter whose middle moves from f0 to f1: the heart of every whoosh and swish."""
    n = len(x)
    y = np.zeros(n)
    block = 96
    zi = np.zeros(2)
    for start in range(0, n, block):
        k = (start / max(1, n - 1)) ** curve
        f = min(f0 * (f1 / f0) ** k, SR * 0.45)
        w = 2.0 * np.pi * f / SR
        alpha = np.sin(w) / (2.0 * q)
        b = np.array([alpha, 0.0, -alpha])
        a = np.array([1.0 + alpha, -2.0 * np.cos(w), 1.0 - alpha])
        seg, zi = signal.lfilter(b / a[0], a / a[0], x[start:start + block], zi=zi)
        y[start:start + block] = seg
    return y


def osc(freq, wave_kind='sin', phase=0.0):
    """An oscillator. freq is one number or one a sample, so it can glide."""
    ph = phase + 2.0 * np.pi * np.cumsum(np.broadcast_to(freq, freq.shape if hasattr(freq, 'shape') else (1,))) / SR
    if wave_kind == 'sin':
        return np.sin(ph)
    frac = (ph / (2.0 * np.pi)) % 1.0
    if wave_kind == 'saw':
        return 2.0 * frac - 1.0
    if wave_kind == 'sqr':
        return np.where(frac < 0.5, 1.0, -1.0)
    return 4.0 * np.abs(frac - 0.5) - 1.0          # triangle


def glide(n, f0, f1, curve=1.0):
    k = (np.arange(n) / max(1, n - 1)) ** curve
    return f0 * (f1 / f0) ** k


def decay(n, seconds):
    return np.exp(-np.arange(n) / (max(1e-4, seconds) * SR))


def bell(n, sharp=1.0):
    return np.clip(np.sin(np.pi * np.arange(n) / max(1, n - 1)), 0.0, 1.0) ** sharp


def swell(n, attack=0.3, release=0.4):
    k = np.arange(n) / max(1, n - 1)
    up = np.clip(k / max(1e-4, attack), 0.0, 1.0)
    down = np.clip((1.0 - k) / max(1e-4, release), 0.0, 1.0)
    return np.minimum(up, down) ** 1.2


def fades(x, attack=0.001, release=0.012):
    y = x.copy()
    a = min(len(y), int(attack * SR))
    r = min(len(y), int(release * SR))
    if a > 1:
        y[:a] *= np.linspace(0.0, 1.0, a)
    if r > 1:
        y[-r:] *= np.linspace(1.0, 0.0, r)
    return y


def reverb(x, rng, seconds=0.3, mix=0.2, bright=3500.0):
    """A small room: the sound convolved with a burst of fading noise."""
    if seconds <= 0.02 or mix <= 0.0:
        return x
    n = int(seconds * SR)
    ir = rng.standard_normal(n) * decay(n, seconds * 0.28)
    ir = lp(ir, bright)
    ir[:int(0.004 * SR)] = 0.0
    wet = signal.fftconvolve(x, ir)
    wet /= (np.max(np.abs(wet)) + 1e-9)
    dry = np.concatenate([x, np.zeros(len(wet) - len(x))])
    return dry + wet * mix * np.max(np.abs(x))


def stack(parts):
    """Adds sounds that start at different times: (samples, gain, delay in seconds)."""
    length = max(int(d * SR) + len(s) for s, g, d in parts)
    y = np.zeros(length)
    for s, g, d in parts:
        at = int(d * SR)
        y[at:at + len(s)] += s * g
    return y


def drive(x, amount):
    return np.tanh(x * amount) / np.tanh(amount) if amount > 0.01 else x


# ---- the generators -------------------------------------------------------------------------

def g_thud(rng, weight=0.5, f=120.0):
    n = int((0.12 + 0.14 * weight) * SR)
    body = osc(glide(n, f, f * 0.45, 0.5)) * decay(n, 0.04 + 0.07 * weight)
    knock = bp(rng.standard_normal(n), 250.0, 1500.0) * decay(n, 0.016) * 1.6
    return drive(body * 0.6 + knock, 1.0 + weight)


def g_shot(rng, weight=0.5, crack=0.6, zing=0.0, tail=0.2, pitch=1.0):
    n = int((0.16 + 0.2 * weight) * SR)
    noise = rng.standard_normal(n)
    click = hp(noise, 2500.0) * decay(n, 0.0012)
    snap = bp(noise, 900.0 * pitch, 6500.0) * decay(n, 0.018 + 0.03 * weight) * crack * 2.2
    body = bp(rng.standard_normal(n), 260.0 * pitch, 1900.0 * pitch) * decay(n, 0.045 + 0.06 * weight) * (0.9 + 1.2 * weight)
    thump = osc(glide(n, 175.0 * pitch, 44.0 * pitch, 0.45)) * decay(n, 0.06 + 0.08 * weight) * (0.18 + 0.42 * weight)
    y = click * 0.9 + snap + body + thump
    if zing > 0.0:
        m = int(0.32 * SR)
        z = tt(0.32)
        index = 3.2 * np.exp(-z / 0.05)
        ring = np.sin(2 * np.pi * zing * pitch * z + index * np.sin(2 * np.pi * zing * pitch * 2.76 * z)) * decay(m, 0.085)
        ring += 0.4 * np.sin(2 * np.pi * zing * pitch * 1.503 * z) * decay(m, 0.06)
        y = stack([(y, 1.0, 0.0), (ring, 0.16 + 0.22 * crack, 0.0)])
    y = drive(y, 1.4 + weight)
    return reverb(y, rng, tail, 0.22, 4200.0)


def g_volley(rng, n=3, gap=0.05, **shot):
    parts = []
    for i in range(int(n)):
        one = dict(shot)
        one['pitch'] = shot.get('pitch', 1.0) * rng.uniform(0.93, 1.08)
        one['tail'] = shot.get('tail', 0.2) if i == int(n) - 1 else 0.0
        # the first shot starts with the trigger; the rest fall a little off the beat
        parts.append((g_shot(rng, **one), rng.uniform(0.82, 1.0), i * gap + (rng.uniform(0.0, gap * 0.25) if i > 0 else 0.0)))
    return stack(parts)


def g_riser(rng, dur=0.5, f0=200.0, f1=900.0, air=0.5, trem=0.0, wave='saw', grit=0.0):
    n = int(dur * SR)
    k = np.arange(n) / max(1, n - 1)
    f = glide(n, f0, f1, 1.4)
    tone = osc(f, wave) * 0.6 + osc(f * 1.5, 'sin') * 0.25 + osc(f * 0.5, 'sin') * 0.3
    tone = lp(tone, 5200.0)
    if trem > 0.0:
        rate = trem * (1.0 + 1.5 * k)
        tone *= 1.0 - 0.45 * (0.5 + 0.5 * osc(rate, 'sin'))
    hiss = sweep_bp(rng.standard_normal(n), max(400.0, f0 * 3.0), min(9000.0, f1 * 5.0), 1.6, 1.4) * air * 0.8
    y = (tone + hiss) * (0.12 + 0.88 * k ** 1.6)
    if grit > 0.0:
        y = drive(y, 1.0 + 4.0 * grit)
    return fades(y, 0.01, 0.02)


def g_whoosh(rng, dur=0.25, f0=400.0, f1=2500.0, q=2.0, body=0.0):
    n = int(dur * SR)
    y = sweep_bp(rng.standard_normal(n), f0, f1, q) * bell(n, 1.6) * 2.0
    if body > 0.0:
        y += lp(rng.standard_normal(n), 320.0) * bell(n, 1.2) * body * 1.5
    return y


def g_boom(rng, weight=0.7, dur=0.5, crunch=0.5):
    n = int(dur * SR)
    sub = osc(glide(n, 115.0, 30.0, 0.35)) * decay(n, dur * 0.3) * (0.34 + 0.42 * weight)
    blast = sweep_bp(rng.standard_normal(n), 3200.0, 140.0, 0.7, 0.5) * decay(n, dur * 0.2) * (1.2 + 1.4 * crunch)
    blast += bp(rng.standard_normal(n), 180.0, 1100.0) * decay(n, dur * 0.22) * 1.1
    first = hp(rng.standard_normal(n), 1800.0) * decay(n, 0.004) * 0.8
    debris = np.zeros(n)
    for _ in range(int(6 + 40 * crunch * dur)):
        at = int(rng.uniform(0.03, dur * 0.8) * SR)
        size = int(rng.uniform(0.002, 0.012) * SR)
        debris[at:at + size] += rng.standard_normal(len(debris[at:at + size])) * rng.uniform(0.1, 0.5) * (1.0 - at / n)
    debris = bp(debris, 500.0, 4500.0) * crunch * 0.6
    y = drive(sub + blast + first + debris, 1.2 + 1.8 * weight)
    return reverb(y, rng, 0.25 + 0.3 * weight, 0.2, 2200.0)


def g_blade(rng, weight=0.5, dur=0.22, ring=0.4, rev=0.0):
    n = int(dur * SR)
    half = n // 2
    air = np.concatenate([sweep_bp(rng.standard_normal(half), 500.0, 2800.0, 2.2), sweep_bp(rng.standard_normal(n - half), 2800.0, 800.0, 2.2)])
    y = air * bell(n, 1.8) * (1.4 + weight)
    if rev > 0.0:
        teeth = 55.0 + 60.0 * rev
        grind = bp(rng.standard_normal(n), 1400.0, 4200.0) * (0.5 + 0.5 * osc(np.full(n, teeth), 'sqr')) * bell(n, 1.0)
        buzz = lp(osc(np.full(n, teeth), 'saw'), 900.0) * bell(n, 1.0)
        y += (grind * 0.9 + buzz * 0.5) * rev
    y += lp(rng.standard_normal(n), 260.0) * bell(n, 1.3) * weight * 1.2
    if ring > 0.0:
        m = int((0.18 + 0.35 * ring) * SR)
        z = np.arange(m) / SR
        base = 2300.0 * (1.0 - 0.35 * weight)
        metal = np.zeros(m)
        for ratio, gain, fall in ((1.0, 1.0, 0.11), (1.48, 0.6, 0.08), (2.09, 0.45, 0.06), (2.74, 0.3, 0.05), (3.61, 0.2, 0.035)):
            metal += gain * np.sin(2 * np.pi * base * ratio * z + rng.uniform(0, 6.28)) * np.exp(-z / (fall * (0.5 + ring)))
        y = stack([(y, 1.0, 0.0), (metal, 0.22 * ring, dur * 0.35)])
    return drive(y, 1.3 + weight)


def g_rev(rng, dur=0.4, rpm0=30.0, rpm1=70.0):
    n = int(dur * SR)
    rate = glide(n, rpm0, rpm1, 1.0)
    buzz = lp(osc(rate, 'saw') + 0.5 * osc(rate * 2.0, 'sqr'), 1100.0)
    gate = 0.35 + 0.65 * (osc(rate, 'sqr') * 0.5 + 0.5)
    grind = bp(rng.standard_normal(n), 1100.0, 3800.0) * gate
    chain = np.zeros(n)
    for _ in range(int(dur * 60)):
        at = rng.randint(0, n - 40)
        chain[at:at + 30] += rng.standard_normal(30) * rng.uniform(0.2, 0.7)
    chain = hp(chain, 3000.0) * 0.5
    y = drive(buzz * 0.9 + grind * 0.8 + chain, 2.2)
    return fades(y * (0.4 + 0.6 * np.linspace(0.0, 1.0, n) ** 0.7), 0.012, 0.03)


def g_plasma(rng, weight=0.6, f0=900.0, f1=140.0, dur=0.3):
    n = int(dur * SR)
    f = glide(n, f0, f1, 0.6)
    tone = osc(f, 'sqr') * 0.5 + osc(f * 1.01, 'saw') * 0.5 + osc(f * 0.5, 'sin') * 0.6
    tone = sweep_bp(tone, min(6000.0, f0 * 4.0), max(300.0, f1 * 2.0), 0.9, 0.6) * 1.6
    tone *= 1.0 - 0.3 * (0.5 + 0.5 * np.sin(2 * np.pi * 34.0 * tt(dur)[:n]))
    fizz = hp(rng.standard_normal(n), 3500.0) * decay(n, 0.03) * 0.5
    thump = osc(glide(n, 150.0, 45.0, 0.5)) * decay(n, 0.08) * weight * 0.5
    y = (tone * decay(n, dur * 0.42) + fizz + thump)
    return reverb(drive(y, 1.5 + weight), rng, 0.2, 0.18, 3000.0)


def g_pulse(rng, f=660.0, dur=0.14, chirp=1.3, air=0.3):
    n = int(dur * SR)
    fr = glide(n, f, f * chirp, 0.7)
    y = osc(fr, 'sin') * 0.8 + osc(fr, 'tri') * 0.3 + osc(fr * 2.0, 'sin') * 0.22
    env = np.minimum(1.0, np.arange(n) / (0.004 * SR)) * decay(n, dur * 0.38)
    y = y * env
    if air > 0.0:
        y += hp(rng.standard_normal(n), 4200.0) * env * air * 0.35
    return y


def g_zap(rng, dur=0.25, f=180.0, harsh=0.5):
    n = int(dur * SR)
    steps = max(2, int(dur * 95))
    crackle = np.repeat(rng.uniform(0.1, 1.0, steps) ** 2, n // steps + 1)[:n]
    wobble = np.repeat(rng.uniform(0.85, 1.25, steps), n // steps + 1)[:n]
    carrier = osc(f * wobble, 'sqr') * 0.5 + osc(f * 1.5 * wobble, 'sqr') * 0.3
    hiss = bp(rng.standard_normal(n), 1500.0, 7500.0)
    y = hiss * carrier * crackle * 2.2 + lp(osc(f * wobble, 'saw'), 2200.0) * harsh * 0.45 * crackle
    env = np.minimum(1.0, np.arange(n) / (0.002 * SR)) * decay(n, dur * 0.45)
    return drive(y * env, 1.0 + 3.0 * harsh)


def g_chime(rng, root=523.0, notes=(0, 4, 7), step=0.05, dur=0.6, bright=0.5):
    parts = []
    m = int(dur * SR)
    z = np.arange(m) / SR
    for i, semitone in enumerate(notes):
        fc = root * 2.0 ** (semitone / 12.0)
        index = (1.0 + 4.0 * bright) * np.exp(-z / 0.07)
        note = np.sin(2 * np.pi * fc * z + index * np.sin(2 * np.pi * fc * 3.5 * z)) * np.exp(-z / (dur * 0.3))
        note += 0.25 * np.sin(2 * np.pi * fc * 2.0 * z) * np.exp(-z / (dur * 0.2))
        note[:int(0.002 * SR)] *= np.linspace(0.0, 1.0, int(0.002 * SR))
        parts.append((note, 1.0 - 0.06 * i, i * step))
    return reverb(stack(parts), rng, 0.35, 0.3, 6000.0)


def g_pad(rng, root=262.0, notes=(0, 7, 12), dur=1.0):
    n = int(dur * SR)
    y = np.zeros(n)
    for semitone in notes:
        fc = root * 2.0 ** (semitone / 12.0)
        for detune in (-0.004, 0.0, 0.004):
            y += osc(np.full(n, fc * (1.0 + detune)), 'sin', rng.uniform(0, 6.28)) * 0.33
        y += osc(np.full(n, fc * 2.0), 'tri', rng.uniform(0, 6.28)) * 0.08
    y *= 1.0 - 0.15 * (0.5 + 0.5 * np.sin(2 * np.pi * 4.5 * np.arange(n) / SR))
    return lp(y, 2600.0) * swell(n, 0.35, 0.45)


def _string(rng, freq, dur, damp):
    """A plucked string, after Karplus and Strong: a burst of noise goes round a short loop and dulls."""
    period = max(2, int(round(SR / freq)))
    n = int(dur * SR)
    loop = lp(rng.uniform(-1.0, 1.0, period), 2500.0 + 6000.0 * (1.0 - damp))
    keep = 0.9985 - 0.012 * damp
    out = np.zeros(n + period)
    for start in range(0, n, period):
        out[start:start + period] = loop
        loop = keep * 0.5 * (loop + np.roll(loop, 1))
    return out[:n]


def g_pluck(rng, root=392.0, notes=(0, 3, 7), step=0.04, dur=0.5, damp=0.5):
    parts = []
    for i, semitone in enumerate(notes):
        fc = root * 2.0 ** (semitone / 12.0)
        left = max(0.15, dur - i * step)
        parts.append((_string(rng, fc, left, damp), 1.0 - 0.04 * i, i * step))
    return reverb(fades(stack(parts), 0.0005, 0.03), rng, 0.3, 0.22, 5000.0)


def g_snap(rng, f=880.0):
    n = int(0.16 * SR)
    tone = osc(glide(n, f, f * 0.5, 0.4), 'tri') * decay(n, 0.035)
    tick = hp(rng.standard_normal(n), 3000.0) * decay(n, 0.0015)
    whip = bp(rng.standard_normal(n), 2000.0, 6500.0) * decay(n, 0.016) * 0.8
    return drive(tone + tick + whip, 1.6)


def g_swish(rng, dur=0.1, f=5000.0, n=1, gap=0.05):
    parts = []
    m = int(dur * SR)
    for i in range(int(n)):
        centre = f * (1.08 if i % 2 else 0.94)
        half = m // 2
        cut = np.concatenate([sweep_bp(rng.standard_normal(half), centre * 0.45, centre * 1.35, 2.6),
                              sweep_bp(rng.standard_normal(m - half), centre * 1.35, centre * 0.8, 2.6)])
        low = sweep_bp(rng.standard_normal(m), centre * 0.12, centre * 0.3, 1.8) * 1.2
        parts.append(((cut * 2.4 + low) * bell(m, 2.4), 1.0 - 0.05 * i, i * (dur * 0.5 + gap)))
    return stack(parts)


def g_stab(rng, weight=0.6):
    n = int(0.14 * SR)
    tear = lp(rng.standard_normal(n), 900.0) * (0.6 + 0.4 * np.sin(2 * np.pi * 62.0 * np.arange(n) / SR)) * decay(n, 0.05)
    return stack([(g_swish(rng, 0.07, 5200.0, 1, 0.0), 0.8, 0.0), (g_thud(rng, weight, 105.0), 1.0, 0.035), (tear, 0.5 * weight, 0.035)])


def g_dark(rng, dur=0.5, f=70.0):
    n = int(dur * SR)
    y = osc(np.full(n, f), 'saw') + osc(np.full(n, f * 1.007), 'saw') + 1.2 * osc(np.full(n, f * 0.5), 'sin')
    y = lp(y, 260.0, 3) * (1.0 - 0.3 * (0.5 + 0.5 * np.sin(2 * np.pi * 6.5 * np.arange(n) / SR)))
    breath = bp(rng.standard_normal(n), 300.0, 1200.0) * 0.12
    return (y * 0.6 + breath) * swell(n, 0.4, 0.55)


def g_laser(rng, f0=2400.0, f1=500.0, dur=0.09, weight=0.4):
    n = int((dur + 0.05) * SR)
    f = glide(n, f0, f1, 0.55)
    tone = lp(osc(f, 'sqr') * 0.6 + osc(f, 'sin') * 0.5, 7000.0)
    env = np.minimum(1.0, np.arange(n) / (0.001 * SR)) * decay(n, dur * 0.55)
    crack = hp(rng.standard_normal(n), 3000.0) * decay(n, 0.011) * 0.7
    thump = osc(glide(n, 150.0, 55.0, 0.5)) * decay(n, 0.06) * weight
    return drive(tone * env + crack + thump, 1.4 + weight)


def g_servo(rng, dur=0.25, f0=300.0, f1=700.0, steps=5):
    n = int(dur * SR)
    stairs = np.floor(np.arange(n) / n * steps) / max(1, steps - 1)
    f = f0 * (f1 / f0) ** np.clip(stairs, 0.0, 1.0)
    f = f * (1.0 + 0.012 * np.sin(2 * np.pi * 31.0 * np.arange(n) / SR))
    y = lp(osc(f, 'tri') * 0.7 + osc(f * 2.0, 'saw') * 0.25, 3200.0)
    ticks = np.zeros(n)
    for s in range(int(steps)):
        at = int(s * n / steps)
        ticks[at:at + 60] += rng.standard_normal(len(ticks[at:at + 60])) * 0.5
    return fades(y * 0.8 + hp(ticks, 2500.0), 0.004, 0.015)


def g_beep(rng, f=1200.0, n=2, gap=0.07, dur=0.05):
    parts = []
    m = int(dur * SR)
    z = np.arange(m) / SR
    for i in range(int(n)):
        blip = np.sin(2 * np.pi * f * z) + 0.2 * np.sin(2 * np.pi * f * 3.0 * z)
        parts.append((fades(blip, 0.003, 0.006), 0.8, i * (dur + gap)))
    return stack(parts)


def g_shield(rng, dur=0.5, root=880.0):
    n = int(dur * SR)
    k = np.arange(n) / max(1, n - 1)
    y = np.zeros(n)
    for i, ratio in enumerate((1.0, 2.0, 3.0, 4.2, 5.4)):
        f = root * ratio * (1.0 + 0.03 * k)
        start = np.clip((k - i * 0.06) / 0.25, 0.0, 1.0)
        y += osc(f, 'sin', rng.uniform(0, 6.28)) * start / (1.0 + i * 0.8)
    y *= 1.0 - 0.25 * (0.5 + 0.5 * np.sin(2 * np.pi * 11.0 * np.arange(n) / SR))
    glass = hp(rng.standard_normal(n), 6000.0) * 0.08
    return (y * 0.5 + glass) * swell(n, 0.25, 0.5)


def g_gate(rng, dur=0.3, up=True):
    n = int(dur * SR)
    lo, hi = (380.0, 5200.0) if up else (5200.0, 380.0)
    air = sweep_bp(rng.standard_normal(n), lo, hi, 4.0, 0.8) * bell(n, 1.3) * 2.6
    tone = osc(glide(n, lo * 0.5, hi * 0.5, 0.8), 'sin') * bell(n, 1.5) * 0.3
    pop = g_thud(rng, 0.4, 150.0)
    return stack([(air + tone, 1.0, 0.0), (pop, 0.7, 0.0 if up else max(0.0, dur - 0.1))])


CHORDS = {'major': (0, 4, 7, 12), 'minor': (0, 3, 7, 12), 'power': (0, 7, 12, 19), 'sus': (0, 5, 7, 12)}


def g_stinger(rng, root=220.0, kind='major', dur=0.8, weight=0.7):
    n = int(dur * SR)
    y = np.zeros(n)
    for semitone in CHORDS[kind]:
        fc = root * 2.0 ** (semitone / 12.0)
        voice = osc(np.full(n, fc), 'saw', rng.uniform(0, 6.28)) * 0.5 + osc(np.full(n, fc * 1.005), 'sqr', rng.uniform(0, 6.28)) * 0.3
        y += voice
    y = lp(y, 1500.0 * (1.0 + weight))
    env = np.minimum(1.0, np.arange(n) / (0.008 * SR)) * decay(n, dur * 0.33)
    sub = osc(glide(n, root * 0.5, root * 0.25, 0.5)) * decay(n, dur * 0.25) * (0.2 + 0.4 * weight)
    hit = lp(rng.standard_normal(n), 2500.0) * decay(n, 0.03) * weight
    return reverb(drive(y * env * 0.5 + sub + hit, 1.2 + weight), rng, 0.4, 0.28, 3200.0)


def g_hum(rng, dur=1.0, f=110.0, kind='warm'):
    """A sound that loops without a seam: every tone turns a whole number of times in the clip."""
    n = int(dur * SR)
    z = np.arange(n) / SR
    recipes = {
        'emitter': ((1.0, 1.0), (2.0, 0.5), (3.0, 0.35), (5.0, 0.15)),
        'heal': ((1.0, 1.0), (1.5, 0.5), (2.0, 0.45), (3.0, 0.2)),
        'warm': ((1.0, 1.0), (2.0, 0.4), (2.5, 0.25)),
        'cold': ((1.0, 0.8), (2.0, 0.5), (3.0, 0.4), (4.5, 0.3)),
        'buzz': tuple((float(h), 1.0 / h) for h in range(1, 9)),
        'thread': ((1.0, 1.0), (1.5, 0.6), (2.0, 0.4), (3.0, 0.3), (4.0, 0.15)),
    }[kind]
    y = np.zeros(n)
    for ratio, gain in recipes:
        whole = max(1.0, round(f * ratio * dur)) / dur
        y += gain * np.sin(2 * np.pi * whole * z + rng.uniform(0, 6.28))
    slow = {'emitter': 4.0, 'heal': 2.0, 'warm': 2.0, 'cold': 3.0, 'buzz': 6.0, 'thread': 3.0}[kind]
    y *= 1.0 - 0.3 * (0.5 + 0.5 * np.sin(2 * np.pi * round(slow * dur) / dur * z))
    air = bp(rng.standard_normal(n + SR // 10), 1800.0, 6000.0) * 0.06
    lap = SR // 10
    seam = np.linspace(0.0, 1.0, lap)
    air = np.concatenate([air[lap:n] , air[n:n + lap] * (1.0 - seam) + air[:lap] * seam])
    return y / len(recipes) * 1.6 + air



def g_rush(rng, dur=1.0, kind='wind'):
    """Air or friction that loops without a seam: filtered noise whose end is faded into its start,
    with any slow swell turning a whole number of times. wind for a glide, jet for jets, scrape for a slide."""
    n = int(dur * SR)
    lap = SR // 8
    z = np.arange(n) / SR
    raw = rng.standard_normal(n + lap)
    if kind == 'wind':
        y = bp(raw, 400.0, 2600.0) * 0.8 + bp(raw, 2600.0, 7000.0) * 0.25
        swell = 1.0 - 0.35 * (0.5 + 0.5 * np.sin(2 * np.pi * round(1.5 * dur) / dur * z))
    elif kind == 'jet':
        y = lp(raw, 300.0) * 1.6 + bp(raw, 300.0, 2200.0) * 0.7 + hp(raw, 4000.0) * 0.12
        swell = 1.0 - 0.12 * (0.5 + 0.5 * np.sin(2 * np.pi * round(9.0 * dur) / dur * z))
    else:
        grit = np.abs(lp(rng.standard_normal(n + lap), 40.0))
        y = bp(raw, 900.0, 5000.0) * (0.4 + 1.6 * grit / (np.max(grit) + 1e-9)) + lp(raw, 200.0) * 0.4
        swell = np.ones(n)
    seam = np.linspace(0.0, 1.0, lap)
    y = np.concatenate([y[lap:n], y[n:n + lap] * (1.0 - seam) + y[:lap] * seam])
    return y * swell


GEN = {k[2:]: v for k, v in dict(globals()).items() if k.startswith('g_')}


# ---- rendering ------------------------------------------------------------------------------

def render(name, clip):
    rng = np.random.RandomState(zlib.crc32(name.encode()) & 0x7fffffff)
    parts = []
    for gen, settings, gain, delay in clip['spec']:
        assert gen in GEN, (name, gen)
        parts.append((GEN[gen](rng, **settings), gain, delay))
    y = stack(parts)
    if clip['loop']:
        assert len(parts) == 1 and parts[0][2] == 0.0, name + ': a loop is one layer'
        y = y - np.mean(y)
        return y / (np.max(np.abs(y)) + 1e-9) * 0.6
    y = hp(np.concatenate([y, np.zeros(int(0.02 * SR))]), 28.0)
    y = level(y)
    # cut the silence off the end, then close it gently
    loud = np.nonzero(np.abs(y) > 0.0018)[0]
    y = y[:min(len(y), loud[-1] + int(0.02 * SR))]
    return fades(y, 0.0008, 0.015)


def loudest(y):
    """How loud a clip is at its loudest 50 ms, heard roughly as an ear hears it (lows count less, highs more)."""
    heard = hp(y, 120.0, 1)
    heard = heard + 0.6 * hp(heard, 2000.0, 1)
    win = int(0.05 * SR)
    power = np.convolve(heard * heard, np.ones(win) / win, mode='same')
    return float(np.sqrt(np.max(power)))


def level(y, target=0.26):
    """Every clip is as loud as every other at its loudest moment, so the cue's volume alone sets the mix.
    Peaks that would clip are rounded off, which also thickens the sound a little."""
    y = y * (target / (loudest(y) + 1e-9))
    peak = np.max(np.abs(y))
    if peak > 0.95:
        y = np.tanh(y / 0.95 * 1.2) / np.tanh(1.2) * 0.95 * min(1.0, 0.95 / peak * 1.6)
        y = y * (0.95 / (np.max(np.abs(y)) + 1e-9)) if np.max(np.abs(y)) > 0.95 else y
    return y


def bands(y):
    """The share of a clip's power below 200 Hz, to 2 kHz, to 8 kHz and above."""
    spectrum = np.abs(np.fft.rfft(y)) ** 2
    freqs = np.fft.rfftfreq(len(y), 1.0 / SR)
    total = np.sum(spectrum) + 1e-12
    return [float(np.sum(spectrum[(freqs >= lo) & (freqs < hi)]) / total) for lo, hi in ((0, 200), (200, 2000), (2000, 8000), (8000, 30000))]


def write_ogg(path, y):
    with tempfile.NamedTemporaryFile(suffix='.wav', delete=False) as f:
        tmp = f.name
    with wave.open(tmp, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(y, -1.0, 1.0) * 32767.0).astype('<i2').tobytes())
    # bitexact: the same sound always makes the same file, so a clip that did not change is not a change in git
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', tmp, '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact',
                    '-c:a', 'libvorbis', '-q:a', '6', '-ac', '1', path], check=True)
    os.remove(tmp)


def main():
    import fx_lines
    clips = fx_lines.all_clips()
    os.makedirs(OUT, exist_ok=True)
    report = '--report' in sys.argv
    total = 0.0
    size = 0
    wanted = set()
    for name, clip in clips.items():
        y = render(name, clip)
        assert np.all(np.isfinite(y)), name
        seconds = len(y) / SR
        peak = float(np.max(np.abs(y)))
        rms = float(np.sqrt(np.mean(y * y)))
        assert 0.03 < seconds <= 3.3, (name, seconds)
        assert 0.1 < peak <= 1.0 and rms > 0.01, (name, peak, rms)
        path = os.path.join(OUT, 'EwSfx_' + name + '.ogg')
        wanted.add(os.path.basename(path))
        write_ogg(path, y)
        total += seconds
        size += os.path.getsize(path)
        if report:
            low, mid, high, air = bands(y)
            attack = float(np.argmax(np.abs(y) > 0.5 * peak)) / SR * 1000.0
            print('%-28s %5.2f s  peak %4.2f  loudest %5.1f dB  low %2.0f mid %2.0f high %2.0f air %2.0f %%  half level after %6.1f ms%s' % (
                name, seconds, peak, 20 * np.log10(loudest(y)), low * 100, mid * 100, high * 100, air * 100, attack, '  loop' if clip['loop'] else ''))
    # a clip no ability uses any more is removed, so the folder is exactly the set
    for old in os.listdir(OUT):
        if old.startswith('EwSfx_') and old.endswith('.ogg') and old not in wanted:
            os.remove(os.path.join(OUT, old))
    print('wrote %d clips, %.0f s of sound, %.2f MB, to %s' % (len(clips), total, size / 1e6, os.path.normpath(OUT)))


if __name__ == '__main__':
    main()
