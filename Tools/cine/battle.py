"""Cutscene 01, Acts III and IV: the battle for Feronia, after the owner's fight choreography.

The owner sent "EDENWARD - Cinematic Fight Choreography, screenplay expansion, version 5.1, Acts III
and IV" on 19 November 2026. It replaces the old battle (sequences F to L) with one continuous fight
in which every attack has a reaction: Scenes 12 to 20, from the shell marked DIPLOMATIC SOLUTION to
the artifact's shockwave and the voice in the dark. Every line of dialogue is the owner's, word for
word, and every beat is staged in order. The hand-drawn prologue stays as it is.

The fights show Edenward's own combat: telegraphs that fill and then land, Quick Draw and Line Shot,
Quickstep, Overdrive, the Mender's two emission cones, the Tinkerer's Heat and bots, the Weaver's
drawn shapes, the Shade's stealth and claw combination, interrupt armor, Exposed and party roles.

Sequence letters: Q for Act III, R for Act IV. Shot names carry the scene number, so Q13d is a
shot of Scene 13.
"""
import math
import random

from cinelib import still, track, push, lerp3

SKY = (182, 184, 190)
SMOKE_SKY = (196, 196, 200)
BLACK, WHITE, PALE = (0, 0, 0), (255, 255, 255), (246, 244, 236)
L_GROUND, L_OVER, L_DECAL, L_TERRAIN, L_TDECAL, L_OBJ = 1, 1.5, 2, 2.5, 2.7, 3
SET = 'brawl'


# =====================================================================================
# the people and machines
# =====================================================================================
def fwd(yaw):
    a = math.radians(yaw)
    return (math.sin(a), 0.0, math.cos(a))


def at(p, yaw, ahead, side=0.0, up=0.0):
    """A point ahead of p along yaw (and to its right by side)."""
    f = fwd(yaw)
    return (p[0] + f[0] * ahead + f[2] * side, p[1] + up, p[2] + f[2] * ahead - f[0] * side)


class Hero:
    """A fighter with two arms that can be posed. An arm hangs down at rot (0, 0, 0) and points
    forward at (-90, 0, 0); its hand is 0.72 m from the shoulder."""

    def __init__(self, S, name, pos, yaw, cloth, h=1.8, kneel=False):
        self.S, self.pos, self.yaw = S, pos, yaw
        with S.group(name, pos, (0, yaw, 0)) as g:
            self.g = g
            with S.group('body', (0, -0.45 if kneel else 0.0, 0)) as b:
                self.body = b
                S.cap('torso', (0, h * 0.46, 0), 0.56, h * 0.92, cloth)
                with S.group('head', (0, h * 0.99, 0)) as hd:
                    self.head = hd
                    S.sph('skull', (0, 0, 0), 0.36, 'skin')
                    S.box('brow', (0, 0.05, 0.16), (0.3, 0.06, 0.06), 'hulla')
                with S.group('armR', (0.36, h * 0.8, 0)) as ar:
                    self.armR = ar
                    S.box('arm', (0, -0.34, 0), (0.15, 0.7, 0.15), cloth)
                with S.group('armL', (-0.36, h * 0.8, 0)) as al:
                    self.armL = al
                    S.box('arm', (0, -0.34, 0), (0.15, 0.7, 0.15), cloth)

    def hand(self, arm):
        return self.armR if arm == 'R' else self.armL


def vanguard(S, pos, yaw):
    v = Hero(S, 'vanguard', pos, yaw, 'hulla', h=2.05)
    with S.under(v.body):
        S.box('pauldron', (0.36, 1.72, 0), (0.5, 0.2, 0.6), 'crimson')
        S.box('shield', (-0.5, 1.5, 0.05), (0.12, 0.7, 0.6), 'crimson')
        S.box('tabard', (0, 0.9, 0.29), (0.42, 0.9, 0.04), 'crimson')
    with S.under(v.armR):
        with S.group('sword', (0, -0.72, 0.0)) as sw:
            v.sword = sw
            S.box('grip', (0, -0.1, 0), (0.08, 0.4, 0.08), 'plate')
            S.box('guard', (0, -0.32, 0), (0.5, 0.08, 0.14), 'plate')
            S.box('blade', (0, -1.85, 0), (0.16, 3.0, 0.42), 'steel')
            S.box('chain', (0, -1.85, 0.23), (0.05, 2.8, 0.05), 'crimson2')
    return v


def gunslinger(S, pos, yaw):
    g = Hero(S, 'gunslinger', pos, yaw, 'indigo')
    with S.under(g.body):
        S.box('hat', (0, 1.97, 0), (0.72, 0.07, 0.72), 'patch')
        S.box('crown', (0, 2.06, 0), (0.36, 0.16, 0.36), 'patch')
        S.box('coat', (0, 0.75, -0.25), (0.6, 0.9, 0.08), 'indigo')
    g.guns = {}
    for arm in 'RL':
        with S.under(g.hand(arm)):
            with S.group('pistol', (0, -0.74, 0.06)) as p:
                S.box('frame', (0, -0.12, 0), (0.1, 0.36, 0.15), 'steel')
                S.box('chamber', (0, -0.05, 0.08), (0.08, 0.12, 0.05), 'indigo2')
            g.guns[arm] = p
    return g


def mender(S, pos, yaw, kneel=False):
    m = Hero(S, 'mender', pos, yaw, 'indigo', kneel=kneel)
    with S.under(m.body):
        S.box('pack', (0, 1.2, -0.32), (0.5, 0.6, 0.2), 'patch')
        S.box('cross', (0, 1.25, -0.43), (0.24, 0.08, 0.02), 'heal')
    for arm in 'RL':
        with S.under(m.hand(arm)):
            S.box('emitter', (0, -0.76, 0.02), (0.16, 0.22, 0.2), 'heal')
    return m


def tinkerer(S, pos, yaw):
    k = Hero(S, 'tinkerer', pos, yaw, 'hulla')
    with S.under(k.body):
        S.box('goggles', (0, 1.8, 0.16), (0.36, 0.1, 0.1), 'crimson2')
        S.box('shield', (0.5, 1.5, 0.05), (0.12, 0.6, 0.5), 'crimson')
        with S.group('rifle', (0.05, 1.35, 0.45)) as r:
            k.rifle = r
            S.box('stock', (0, 0, -0.3), (0.14, 0.18, 0.5), 'plate')
            S.box('barrel', (0, 0.04, 0.55), (0.1, 0.1, 1.2), 'plate')
            S.box('vents', (0, 0.13, 0.15), (0.12, 0.05, 0.4), 'tele')
        # the two passive drones that always fly with a Tinkerer (drop 28)
        k.drones = []
        for side, glow in ((1, 'tele'), (-1, 'holo')):
            with S.group('drone', (0.6 * side, 2.15, -0.25)) as d:
                S.sph('shell', (0, 0, 0), 0.24, 'plate')
                S.box('band', (0, 0, 0), (0.28, 0.05, 0.28), glow)
            k.drones.append(d)
    return k


def weaver(S, pos, yaw):
    w = Hero(S, 'weaver', pos, yaw, 'indigo')
    with S.under(w.body):
        S.box('robe', (0, 0.5, 0), (0.8, 1.0, 0.8), 'indigo')
        S.box('sash', (0, 1.0, 0.3), (0.5, 0.1, 0.04), 'weave')
    w.foci = []
    for arm in 'RL':
        with S.under(w.hand(arm)):
            w.foci.append(S.sph('focus', (0, -0.76, 0.04), 0.18, 'weave'))
    return w


def shade(S, pos, yaw):
    s = Hero(S, 'shade', pos, yaw, 'shadow', h=1.9)
    with S.under(s.body):
        S.box('hood', (0, 1.92, -0.05), (0.42, 0.3, 0.42), 'hulla')
        S.box('eyes', (0, 1.88, 0.2), (0.24, 0.05, 0.03), 'crimson2')
    for arm in 'RL':
        with S.under(s.hand(arm)):
            for dx in (-0.05, 0.0, 0.05):
                S.box('claw', (dx, -0.95, 0.06), (0.03, 0.4, 0.05), 'steel')
    return s


def soldier(S, name, pos, yaw, side):
    """A cinematic NPC: Outlaw (side -1) or Ashcloak (side 1)."""
    h = Hero(S, name, pos, yaw, 'indigo' if side < 0 else 'hulla', h=1.8)
    with S.under(h.body):
        if side > 0:
            S.box('helm', (0, 1.85, 0), (0.42, 0.28, 0.42), 'hulla')
            S.box('visor', (0, 1.83, 0.21), (0.3, 0.06, 0.02), 'crimson2')
            S.box('sash', (0, 1.0, 0.29), (0.14, 0.9, 0.03), 'crimson2')
        else:
            S.box('scarf', (0, 1.55, 0.2), (0.4, 0.12, 0.08), 'patch')
    with S.under(h.armR):
        S.box('carbine', (0, -0.74, 0.2), (0.09, 0.14, 0.6), 'plate' if side > 0 else 'wood')
    return h


def mower(S, name, pos, yaw):
    d = {}
    with S.group(name, pos, (0, yaw, 0)) as g:
        d['g'] = g
        with S.group('chassis', (0, 0, 0)) as c:
            d['chassis'] = c
            S.box('body', (0, 0.9, 0), (2.0, 1.0, 2.6), 'warden')
            S.box('skirt', (0, 0.35, 0), (2.3, 0.3, 2.9), 'warden2')
            S.cyl('drum', (0, 0.45, 1.6), 0.7, 2.3, 'steel', rot=(0, 0, 90))
            d['eye'] = S.box('eye', (0, 1.25, 1.31), (0.9, 0.16, 0.06), 'eye')
    return d


def pruner(S, name, pos, yaw):
    d = {}
    with S.group(name, pos, (0, yaw, 0), 1.25) as g:
        d['g'] = g
        with S.group('frame', (0, 0, 0)) as fr:
            d['frame'] = fr
            S.box('legs', (0, 0.65, 0), (0.9, 1.3, 0.7), 'warden2')
            S.box('body', (0, 2.0, 0), (1.5, 1.5, 1.0), 'warden')
            d['plate'] = S.box('plate', (0.79, 2.0, 0), (0.1, 1.2, 0.8), 'warden')
            with S.group('head', (0, 3.05, 0)) as hd:
                d['head'] = hd
                S.box('skull', (0, 0, 0.05), (0.8, 0.6, 0.8), 'warden')
                d['eye'] = S.box('eye', (0, 0.02, 0.46), (0.5, 0.14, 0.06), 'eye')
            with S.group('armL', (-0.95, 2.6, 0)) as al:
                d['armL'] = al
                S.box('arm', (0, -0.8, 0), (0.28, 1.6, 0.28), 'warden2')
            with S.group('blade', (0.95, 2.6, 0)) as ar:
                d['blade'] = ar
                S.box('arm', (0, -0.8, 0), (0.28, 1.6, 0.28), 'warden2')
                S.box('edge', (0, -2.4, 0.1), (0.12, 2.2, 0.8), 'steel')
    return d


def sprinkler(S, name, pos):
    d = {}
    with S.group(name, pos) as g:
        d['g'] = g
        for k in range(3):
            a = 2 * math.pi * k / 3
            S.box('leg', (0.7 * math.cos(a), 0.5, 0.7 * math.sin(a)), (0.16, 1.0, 0.16), 'warden2')
        S.sph('dome', (0, 1.3, 0), (1.6, 1.1, 1.6), 'warden')
        S.cyl('nozzle', (0, 2.0, 0), 0.3, 0.6, 'steel')
        d['eye'] = S.box('eye', (0, 1.4, 0.78), (0.5, 0.12, 0.05), 'eye')
    return d


def groundskeeper(S, name, pos, yaw):
    d = pruner(S, name, pos, yaw)
    S.nodes[d['g']].scl = (2.0, 2.0, 2.0)
    with S.under(d['frame']):
        with S.group('repair', (0, 2.4, 0.5), (170, 0, 0)) as rp:      # folded down against the chest
            d['repair'] = rp
            S.box('boom', (0, 0.6, 0), (0.18, 1.2, 0.18), 'warden2')
            S.box('nozzle', (0, 1.3, 0), (0.3, 0.3, 0.3), 'heal')
    return d


def bot(S, name, pos, yaw):
    d = {}
    with S.group(name, pos, (0, yaw, 0)) as g:
        d['g'] = g
        with S.group('shell', (0, 0, 0)) as sh:
            d['shell'] = sh
            S.box('body', (0, 0.55, 0), (0.8, 0.45, 1.0), 'plate')
            d['eye'] = S.box('eye', (0, 0.62, 0.51), (0.34, 0.1, 0.04), 'crimson2')
            d['vent'] = S.box('vent', (0, 0.8, -0.3), (0.5, 0.06, 0.3), 'warden2')
            d['hot'] = S.box('hot', (0, 0.81, -0.3), (0.5, 0.06, 0.3), 'tele')
            with S.group('gun', (0, 0.78, 0.1)) as gn:
                d['gun'] = gn
                S.box('barrel', (0, 0.0, 0.3), (0.12, 0.12, 0.6), 'steel')
        d['legs'] = []
        for k, (x, z) in enumerate(((-0.45, 0.4), (0.45, 0.4), (-0.45, -0.4), (0.45, -0.4))):
            with S.group('leg', (x, 0.55, z), (0, 0, 30 if x > 0 else -30)) as lg:
                S.box('limb', (0, -0.3, 0), (0.08, 0.6, 0.08), 'steel')
            d['legs'].append(lg)
    S.hide(d['hot'])
    return d


def wpos(S, n, t, local=(0.0, 0.0, 0.0)):
    """Where a point in node n's space is in the world at time t, from the keys made so far (render.py's maths)."""
    p = (local[0], local[1], local[2])
    while n >= 0:
        node = S.nodes[n]
        q, r, sc = node.local_at(t)
        x, y, z = math.radians(r[0]), math.radians(r[1]), math.radians(r[2])
        v = (p[0] * sc[0], p[1] * sc[1], p[2] * sc[2])
        v = (v[0] * math.cos(z) - v[1] * math.sin(z), v[0] * math.sin(z) + v[1] * math.cos(z), v[2])
        v = (v[0], v[1] * math.cos(x) - v[2] * math.sin(x), v[1] * math.sin(x) + v[2] * math.cos(x))
        v = (v[0] * math.cos(y) + v[2] * math.sin(y), v[1], -v[0] * math.sin(y) + v[2] * math.cos(y))
        p = (v[0] + q[0], v[1] + q[1], v[2] + q[2])
        n = node.parent
    return p


def near(S, n, t, local, offset):
    """A close-up: (camera, look) with the camera at a world offset from a point on a node."""
    p = wpos(S, n, t, local)
    return ((p[0] + offset[0], p[1] + offset[1], p[2] + offset[2]), p)


# =====================================================================================
# effects and telegraphs, made where and when they are needed
# =====================================================================================
class Fx:
    def __init__(self, S, seed=7):
        self.S, self.r = S, random.Random(seed)

    def _flight(self, n, t, life, p0, p1, size, spin=(0, 0, 0), fade=0.35, ez='out'):
        S = self.S
        s = size if isinstance(size, tuple) else (size, size, size)
        S.nodes[n].keys.append((0.0, p0, (0, 0, 0), (0, 0, 0), 0))
        S.key(n, t, pos=p0, scl=(0, 0, 0), ease='lin')
        S.key(n, t + 0.001, scl=s, ease='lin')
        mid = t + life * (1 - fade)
        S.key(n, mid, pos=lerp3(p0, p1, 0.85), rot=tuple(x * 0.8 for x in spin), scl=s, ease=ez)
        S.key(n, t + life, pos=p1, rot=spin, scl=(0, 0, 0), ease='lin')
        return n

    def sparks(self, p, t, n=10, reach=2.5, mats=('boom', 'tele', 'white'), size=0.16, life=0.5, up=0.5):
        r = self.r
        for k in range(max(3, n // 2)):                       # half the count asked: the timing reads the same, and every key is Udon data
            a, b = r.uniform(0, 2 * math.pi), r.uniform(-0.4, 1.0)
            d = reach * r.uniform(0.5, 1.1)
            p1 = (p[0] + d * math.cos(a) * math.cos(b), p[1] + d * math.sin(b) + up, p[2] + d * math.sin(a) * math.cos(b))
            self._flight(self.S.sph('spark', p, size, r.choice(mats)), t + r.uniform(0, 0.05), life * r.uniform(0.7, 1.2), p, p1,
                         size * r.uniform(0.6, 1.3))

    def debris(self, p, t, n=8, reach=4.0, mats=('wood', 'plate', 'dirt'), size=0.4, life=1.1, floor=0.15):
        r = self.r
        for k in range(n):
            a = r.uniform(0, 2 * math.pi)
            d = reach * r.uniform(0.4, 1.0)
            top = (p[0] + d * 0.6 * math.cos(a), p[1] + r.uniform(1.0, 3.0), p[2] + d * 0.6 * math.sin(a))
            end = (p[0] + d * math.cos(a), floor, p[2] + d * math.sin(a))
            s = (size * r.uniform(0.5, 1.4), size * r.uniform(0.3, 0.9), size * r.uniform(0.5, 1.2))
            n_ = self.S.box('debris', p, s, r.choice(mats))
            S = self.S
            S.nodes[n_].keys.append((0.0, p, (0, 0, 0), (0, 0, 0), 0))
            t0 = t + r.uniform(0, 0.05)
            S.key(n_, t0, pos=p, scl=(0, 0, 0), ease='lin')
            S.key(n_, t0 + 0.001, scl=s, ease='lin')
            sp = (r.uniform(-400, 400), r.uniform(-400, 400), r.uniform(-400, 400))
            S.key(n_, t0 + life * 0.45, pos=top, rot=tuple(x * 0.45 for x in sp), ease='out')
            S.key(n_, t0 + life, pos=end, rot=sp, ease='in')
            S.key(n_, t0 + life + 1.2, scl=s, ease='lin')
            S.key(n_, t0 + life + 1.5, scl=(0, 0, 0), ease='in')

    def smoke(self, p, t, n=4, size=2.4, rise=2.5, life=2.0, mats=('smoke', 'pgrey', 'psmoke')):
        r = self.r
        for k in range(n):
            o = (r.uniform(-1, 1) * size * 0.4, r.uniform(0, 0.5), r.uniform(-1, 1) * size * 0.4)
            p0 = (p[0] + o[0], p[1] + o[1], p[2] + o[2])
            p1 = (p0[0] + o[0], p0[1] + rise * r.uniform(0.6, 1.2), p0[2] + o[2])
            n_ = self.S.sph('smoke', p0, size, r.choice(mats))
            S = self.S
            S.nodes[n_].keys.append((0.0, p0, (0, 0, 0), (0, 0, 0), 0))
            t0 = t + 0.06 * k
            S.key(n_, t0, scl=(0, 0, 0), ease='lin')
            S.key(n_, t0 + 0.001, scl=size * 0.3, ease='lin')
            S.key(n_, t0 + life * 0.7, pos=lerp3(p0, p1, 0.8), scl=size * r.uniform(0.9, 1.3), ease='out')
            S.key(n_, t0 + life, pos=p1, scl=(0, 0, 0), ease='in')

    def blast(self, p, t, d=4.0, smoke=True, debris=('wood', 'plate', 'dirt'), sparks=14):
        """A fireball with a ring, sparks, debris and smoke."""
        S = self.S
        for k, (m, f) in enumerate((('white', 0.45), ('boom', 0.8), ('tele', 1.0))):
            n = S.sph('fire', p, d * f, m)
            S.hide(n)
            S.pop(n, t + 0.02 * k, 0.12 + 0.04 * k, 0.12, 0.45 + 0.1 * k)
        ring = S.cyl('shock', (p[0], 0.12, p[2]), d * 0.4, 0.06, 'boom', layer=L_DECAL)
        S.hide(ring)
        S.move(ring, t, t + 0.001, scl=(d * 0.4, 0.03, d * 0.4), ease='lin')
        S.key(ring, t + 0.35, scl=(d * 2.4, 0.03, d * 2.4), ease='out')
        S.key(ring, t + 0.5, scl=(0, 0, 0), ease='in')
        self.sparks(p, t, n=sparks, reach=d * 0.9, size=0.18)
        if debris:
            self.debris(p, t, n=8, reach=d * 1.3, mats=debris)
        if smoke:
            self.smoke((p[0], max(p[1] - 0.5, 0.5), p[2]), t + 0.25, n=5, size=d * 0.7, rise=d * 0.6)

    def bolt(self, a, b, t, mat='indigo2', life=0.16, size=0.22, hit=True, hit_mats=('indigo2', 'white')):
        n = self.S.sph('bolt', a, size, mat)
        S = self.S
        S.nodes[n].keys.append((0.0, a, (0, 0, 0), (0, 0, 0), 0))
        S.key(n, t, scl=(0, 0, 0), ease='lin')
        S.key(n, t + 0.001, scl=(size, size, size * 2.4), ease='lin')
        S.key(n, t + life, pos=b, ease='lin')
        S.key(n, t + life + 0.001, scl=(0, 0, 0), ease='lin')
        if hit:
            self.sparks(b, t + life, n=5, reach=0.9, mats=hit_mats, size=0.1, life=0.3, up=0.2)

    def beam(self, a, b, t, mat='indigo2', grow=0.08, stay=0.18, fade=0.25, thick=0.3):
        """A Line Shot: a bright bar from a to b that shoots out, holds and thins away."""
        S = self.S
        dx, dy, dz = b[0] - a[0], b[1] - a[1], b[2] - a[2]
        ln = math.sqrt(dx * dx + dy * dy + dz * dz)
        yaw = math.degrees(math.atan2(dx, dz))
        pitch = -math.degrees(math.asin(dy / ln))
        with S.group('lineshot', a, (pitch, yaw, 0)) as g:
            S.box('core', (0, 0, ln / 2), (thick * 0.45, thick * 0.45, ln), 'white')
            S.box('glow', (0, 0, ln / 2), (thick, thick, ln), mat)
        S.nodes[g].keys.append((0.0, a, (pitch, yaw, 0), (0, 0, 0), 0))
        S.key(g, t, scl=(0, 0, 0), ease='lin')
        S.key(g, t + 0.001, scl=(1, 1, 0.02), ease='lin')
        S.key(g, t + grow, scl=(1, 1, 1), ease='out')
        S.key(g, t + grow + stay, scl=(1, 1, 1), ease='lin')
        S.key(g, t + grow + stay + fade, scl=(0, 0, 1), ease='in')
        self.sparks(b, t + grow, n=12, reach=2.0, mats=(mat, 'white', 'boom'), size=0.16)

    def dust(self, p, t, n=6, size=1.2, reach=2.4, life=0.9):
        r = self.r
        for k in range(n):
            a = 2 * math.pi * k / n + r.random() * 0.5
            p1 = (p[0] + reach * math.cos(a), 0.6, p[2] + reach * math.sin(a))
            self._flight(self.S.sph('dust', (p[0], 0.3, p[2]), size, r.choice(('dirt', 'stone', 'smoke'))), t, life * r.uniform(0.8, 1.2),
                         (p[0], 0.3, p[2]), p1, size * r.uniform(0.7, 1.3), fade=0.4)

    def motes(self, a, b, t0, t1, n=10, mat='heal', size=0.12):
        """Particles that stream from a to b over a span of time."""
        r = self.r
        for k in range(n):
            t = t0 + (t1 - t0) * k / n
            p0 = (a[0] + r.uniform(-0.3, 0.3), a[1] + r.uniform(-0.2, 0.2), a[2] + r.uniform(-0.3, 0.3))
            p1 = (b[0] + r.uniform(-0.6, 0.6), b[1] + r.uniform(0.0, 0.8), b[2] + r.uniform(-0.6, 0.6))
            self._flight(self.S.sph('mote', p0, size, mat), t, 0.7, p0, p1, size, fade=0.3, ez='lin')

    def glow_on(self, parent_local, t0, t1, size, mat):
        """A glow that swells on a part of a fighter (made inside its group) from t0, held to t1."""
        S = self.S
        n = S.sph('glow', parent_local, size, mat)
        S.hide(n)
        S.move(n, t0, t1 if t1 - t0 < 0.6 else t0 + 0.6, scl=size, ease='io')
        S.hold(n, t1)
        S.key(n, t1 + 0.12, scl=(0, 0, 0), ease='in')
        return n


class Tele:
    """Ground telegraphs: an edge that shows at once and a fill that grows until the attack lands."""

    def __init__(self, S):
        self.S = S

    def _show_fill(self, edge, fill, full, t0, cast, linger):
        S = self.S
        S.appear(edge, t0, 0.12, scl=S.nodes[edge].scl)
        S.move(fill, t0, t0 + 0.001, scl=tuple(x * 0.02 if i != 1 else x for i, x in enumerate(full)), ease='lin')
        S.key(fill, t0 + cast, scl=full, ease='lin')
        S.key(fill, t0 + cast + linger, scl=full, ease='lin')
        S.key(fill, t0 + cast + linger + 0.15, scl=(0, 0, 0), ease='in')
        S.vanish(edge, t0 + cast + linger, 0.15)

    def circle(self, c, radius, t0, cast, fill='tele', edge='beam', linger=0.1):
        S = self.S
        e = S.cyl('teleEdge', (c[0], 0.05, c[2]), radius * 2 + 0.3, 0.04, edge, layer=L_DECAL)
        f = S.cyl('teleFill', (c[0], 0.07, c[2]), radius * 2, 0.04, fill, layer=L_TDECAL)
        full = S.nodes[f].scl
        S.hide(e)
        S.hide(f)
        self._show_fill(e, f, full, t0, cast, linger)
        return t0 + cast

    def _fan(self, name, radius, angle, mat, y, n=9):
        S = self.S
        half = math.radians(angle / 2)
        w = radius * math.tan(half / n * 2.2) * 1.2
        for k in range(n):
            a = -angle / 2 + angle * (k + 0.5) / n
            S.box(name, (math.sin(math.radians(a)) * radius / 2, y, math.cos(math.radians(a)) * radius / 2),
                  (w, 0.03, radius), mat, rot=(0, a, 0), layer=L_TDECAL if y > 0.06 else L_DECAL)

    def cone(self, apex, yaw, radius, angle, t0, cast, fill='tele', edge='beam', linger=0.1):
        S = self.S
        with S.group('coneEdge', (apex[0], 0, apex[2]), (0, yaw, 0)) as e:
            self._fan('edge', radius * 1.04, angle + 4, edge, 0.05)
        with S.group('coneFill', (apex[0], 0, apex[2]), (0, yaw, 0)) as f:
            self._fan('fill', radius, angle, fill, 0.07)
        S.hide(e)
        S.hide(f)
        S.appear(e, t0, 0.12, scl=(1, 1, 1))
        S.move(f, t0, t0 + 0.001, scl=(0.02, 1, 0.02), ease='lin')
        S.key(f, t0 + cast, scl=(1, 1, 1), ease='lin')
        S.key(f, t0 + cast + linger, scl=(1, 1, 1), ease='lin')
        S.key(f, t0 + cast + linger + 0.15, scl=(0, 0, 0), ease='in')
        S.vanish(e, t0 + cast + linger, 0.15)
        return t0 + cast

    def rect(self, start, yaw, length, width, t0, cast, fill='tele', edge='beam', linger=0.1):
        S = self.S
        with S.group('rectEdge', (start[0], 0, start[2]), (0, yaw, 0)) as e:
            S.box('edge', (0, 0.05, length / 2), (width + 0.3, 0.03, length + 0.3), edge, layer=L_DECAL)
        with S.group('rectFill', (start[0], 0, start[2]), (0, yaw, 0)) as f:
            S.box('fill', (0, 0.07, length / 2), (width, 0.03, length), fill, layer=L_TDECAL)
        S.hide(e)
        S.hide(f)
        S.appear(e, t0, 0.12, scl=(1, 1, 1))
        S.move(f, t0, t0 + 0.001, scl=(1, 1, 0.02), ease='lin')
        S.key(f, t0 + cast, scl=(1, 1, 1), ease='lin')
        S.key(f, t0 + cast + linger, scl=(1, 1, 1), ease='lin')
        S.key(f, t0 + cast + linger + 0.15, scl=(0, 0, 0), ease='in')
        S.vanish(e, t0 + cast + linger, 0.15)
        return t0 + cast


# =====================================================================================
# the set
# =====================================================================================
def set_brawl(S, R):
    rng = random.Random(61)
    B = R['br'] = {}
    with S.in_set(SET):
        S.box('ground', (0, -0.5, 0), (1600, 1, 1600), 'dirt', layer=L_GROUND)
        S.box('west', (-131, -0.02, 0), (250, 0.1, 620), 'slate', layer=L_OVER)
        S.box('east', (131, -0.02, 0), (250, 0.1, 620), 'rust', layer=L_OVER)
        S.cyl('crater', (0, 0.03, 0), 50, 0.1, 'pit', layer=L_DECAL)
        S.box('ridge', (-84, 5, 0), (48, 10, 320), 'slate2', layer=L_TERRAIN)
        S.box('ridgeback', (-130, 9, 0), (44, 18, 340), 'slate', layer=L_TERRAIN)
        for i in range(9):
            hgt = rng.uniform(14, 36)
            S.box('mesa', (rng.uniform(90, 230), hgt * 0.5, rng.uniform(-200, 200)), (rng.uniform(30, 64), hgt, rng.uniform(30, 70)),
                  'rust2', rot=(0, rng.uniform(0, 40), 0), layer=L_TERRAIN)
        for z in (-90, -50, -10, 30, 70):
            S.cyl('pole', (-58, 5, z), 0.22, 8.0, 'wood')
            S.box('flag', (-58, 7.6, z + 1.2), (0.08, 2.4, 2.2), 'indigo')
            S.cyl('pole', (56, 4.2, z), 0.22, 8.4, 'plate')
            S.box('flag', (56, 7.0, z - 1.2), (0.08, 2.6, 2.2), 'crimson')
        # the artifact: the Old-Eden relic, its three rings and its core
        S.box('relic', (0, 7, 0), (10, 26, 10), 'relic', rot=(0, 20, 14))
        B['lift'], B['spin'] = [], []
        for k, (rad, y) in enumerate(((12, 8), (15.5, 12), (19, 16))):
            with S.group('lift', (0, y, 0), (0, 0, (10, -7, 5)[k])) as lf:
                B['lift'].append(lf)
                with S.group('spin', (0, 0, 0)) as sp:
                    B['spin'].append(sp)
                    for i in range(18):
                        a = 2 * math.pi * i / 18
                        S.box('band', (rad * math.cos(a), 0, rad * math.sin(a)), (rad * 0.2, 0.5, 0.5), 'reliclight',
                              rot=(0, -math.degrees(a) + 90, 0))
        B['core'] = S.sph('core', (0, 23, 0), 4, 'reliclight')       # above the relic's top, where the rings lock
        S.hide(B['core'])
        B['lines'] = []
        for k in range(10):                                   # the geometric lines that light across the valley
            a = 2 * math.pi * k / 10 + 0.2
            n = S.box('leyline', (60 * math.cos(a), 0.09, 60 * math.sin(a)), (0.6, 0.04, 92), 'reliclight',
                      rot=(0, -math.degrees(a) + 90, 0), layer=L_TDECAL)
            S.hide(n)
            B['lines'].append(n)
        # Scene 12 and 13: the Outlaw barricade line and the duel ground west of the basin
        B['barricade'] = [S.box('plank', (-33.2, 0.8, -31.4 + i * 1.3), (0.5, 1.6, 1.2), 'wood') for i in range(4)]
        S.box('barricade2', (-40.5, 0.7, -24.6), (0.6, 1.4, 4.2), 'wood', rot=(0, 18, 4))
        S.box('ammo', (-36.6, 0.3, -27.8), (0.8, 0.6, 0.6), 'patch')
        B['post'] = S.box('post', (-37.2, 1.3, -34.6), (0.35, 2.6, 0.35), 'wood')
        for x, z in ((-50, -39), (-44, -20), (-28, -42), (-24, -18)):
            S.box('rubble', (x, 0.5, z), (2.2, 1.0, 1.6), 'stone2', rot=(0, rng.uniform(0, 90), 0))
        # Scene 14: the Outlaw medical position
        S.box('cover', (-50.5, 0.8, -12.4), (3.2, 1.6, 1.2), 'slate2', rot=(0, 10, 0))
        S.box('cot', (-53.2, 0.2, -16.4), (2.2, 0.15, 1.0), 'canvas')
        S.box('medcrate', (-55.4, 0.5, -14.0), (1.0, 1.0, 1.0), 'patch')
        # Scene 15: the Ashcloak forward position and the ancient pillars the Outlaws hold
        S.cyl('column', (33.4, 1.2, 14.0), 2.0, 2.4, 'stone')
        S.box('rubble', (38.4, 0.4, 12.0), (1.6, 0.8, 1.4), 'stone2', rot=(0, 30, 0))
        S.box('rubble', (35.0, 0.4, 18.4), (1.4, 0.8, 1.6), 'stone2', rot=(0, 60, 0))
        for z in (17.6, 21.6):
            S.cyl('pillar', (9.0, 3.0, z), 1.6, 6.0, 'stone')
        # Scene 16: the Weaver's ground and the pillar the Shade circles
        B['pillar'] = S.cyl('pillar16', (0.0, 3.0, 44.0), 1.8, 6.0, 'stone')
        B['pillarBits'] = [S.box('pillarbit', (0.0, 0.8 + i * 1.4, 44.0), (1.6, 1.3, 1.6), 'stone') for i in range(4)]
        for n in B['pillarBits']:
            S.hide(n)
        # Scene 18 and 19: the shattered line, its column, and the Old-Eden arch
        S.cyl('column18', (-17.4, 2.5, 6.0), 1.6, 5.0, 'stone')
        S.box('archL', (-3.4, 3.5, 20.0), (1.4, 7.0, 1.4), 'stone2')
        S.box('archR', (5.4, 3.5, 20.0), (1.4, 7.0, 1.4), 'stone2')
        S.box('lintel', (1.0, 7.4, 20.0), (10.4, 1.2, 1.6), 'stone2')
        S.cyl('bigpillar', (-30.0, 4.0, -2.0), 3.2, 8.0, 'stone')
        for i in range(8):
            S.box('supply', (24 + (i % 4) * 1.1, 0.5, -25.4 - (i // 4) * 1.1), (1.0, 1.0, 1.0), 'patch', rot=(0, i * 17, 0))
        # the two command positions
        B['rook'] = Hero(S, 'rook', (-62, 10, -40), 90, 'indigo')
        with S.under(B['rook'].body):
            S.box('coat', (0, 0.7, -0.26), (0.62, 1.0, 0.1), 'indigo')
        with S.under(B['rook'].armR):
            B['comms'] = S.box('comms', (0, -0.76, 0.08), (0.12, 0.22, 0.08), 'plate')
        B['engineer'] = Hero(S, 'engineer', (-63.4, 10, -38.4), 110, 'patch')
        with S.under(B['engineer'].armR):
            B['scanner'] = S.box('scanner', (0, -0.76, 0.12), (0.34, 0.24, 0.08), 'holo')
            B['warn'] = S.box('warning', (0, -0.76, 0.17), (0.3, 0.2, 0.02), 'beam')
        S.hide(B['warn'])
        B['voss'] = Hero(S, 'voss', (48, 0, -30), -90, 'hulla', h=1.9)
        with S.under(B['voss'].body):
            S.box('cloak', (0, 0.9, -0.3), (0.86, 1.5, 0.12), 'ashcloth')
            S.box('lining', (0, 0.9, -0.23), (0.7, 1.4, 0.04), 'crimson')
        B['officer'] = soldier(S, 'officer', (51.0, 0, -28.4), -120, 1)
        for i in range(6):
            soldier(S, 'guard', (51 + rng.uniform(0, 5), 0, -34 + rng.uniform(-6, 6)), -90 + rng.uniform(-15, 15), 1)
        # the fighters
        B['van'] = vanguard(S, (-26.0, 0, -30.0), -90)
        B['gun'] = gunslinger(S, (-46.0, 0, -29.0), 90)
        B['med'] = mender(S, (-52.0, 0, -14.6), 20, kneel=True)
        B['wounded'] = [soldier(S, 'wounded', (-53.6, 0.25, -16.2), 0, -1), soldier(S, 'wounded', (-51.4, 0.25, -16.8), 0, -1)]
        for w in B['wounded']:
            S.nodes[w.g].rot = (0.0, 0.0, 90.0)
        B['tink'] = tinkerer(S, (36.0, 0, 14.0), -90)
        S.nodes[B['tink'].body].pos = (0.0, -0.45, 0.0)       # kneeling behind the column
        B['bot'] = bot(S, 'combatbot', (36.4, 0, 11.2), -90)
        S.nodes[B['bot']['g']].scl = (0.05, 0.05, 0.05)       # folded
        B['bot2'] = bot(S, 'sparebot', (38.4, 0, 16.6), -100)
        B['weav'] = weaver(S, (-6.0, 0, 34.0), 80)
        B['shade'] = shade(S, (-9.0, 0, 33.0), 80)
        S.hide(B['shade'].g)
        # the cinematic NPCs
        B['outlaws12'] = [soldier(S, 'outlaw', (-34.6, 0, -30.2 + i * 1.3), 90, -1) for i in range(3)]
        B['squad12'] = [soldier(S, 'ashsquad', (-10 - (i % 2) * 1.6, 0, -31 + i * 0.9), -90, 1) for i in range(4)]
        B['sniper14'] = soldier(S, 'ashsniper', (-38.0, 0, -9.0), -110, 1)
        B['outlaws15'] = [soldier(S, 'outlawpost', (11.0, 0, 18.0 + i * 1.6), 90, -1) for i in range(3)]
        B['trio16'] = [soldier(S, 'ashtrio', (14.0 + (i % 2) * 1.2, 0, 34.0 + i * 1.3), -90, 1) for i in range(3)]
        B['formation17'] = [soldier(S, 'ashrank', (26.0 + (i // 4) * 1.6, 0, -21.0 + (i % 4) * 2.2), -90, 1) for i in range(8)]
        B['outlaws17'] = [soldier(S, 'outlawrun', (-24.0 + (i % 3) * 2, 0, 24.0 + i * 1.8), 90, -1) for i in range(5)]
        B['injured20'] = soldier(S, 'ashinjured', (20.0, 0, 6.0), -90, 1)
        # the machines, waiting under the soil
        B['mowers'] = [mower(S, 'mower', (-6.0, -3.0, -22.0 + i * 2.8), 90) for i in range(4)]
        B['pruners'] = [pruner(S, 'pruner', (x, -5.0, z), yaw) for x, z, yaw in ((8.0, 50.0, -100), (-4.0, 6.0, -90), (16.0, -2.0, -60), (-16.0, 30.0, 120))]
        B['sprinklers'] = [sprinkler(S, 'sprinkler', (x, -3.0, z)) for x, z in ((12.0, -24.0), (-20.0, -8.0), (4.0, 26.0), (22.0, 12.0))]
        B['keeper'] = groundskeeper(S, 'groundskeeper', (1.0, -9.0, 26.0), 180)
        for g_ in [m['g'] for m in B['mowers'] + B['pruners'] + B['sprinklers']] + [B['keeper']['g']]:
            S.hide(g_)
        B['panels'] = [S.box('panel', (x, 0.08, z), (4.0, 0.12, 3.0), 'stone2', layer=L_TDECAL)
                       for x, z in ((-6, -20), (-6, -15), (8, 50), (12, -24), (-20, -8), (4, 26), (22, 12), (16, -2), (-16, 30), (-4, 6))]
    return B


# =====================================================================================
# the timeline
# =====================================================================================
def tidy(S, t0):
    """The player shows one subtitle, one note and one card at a time: a cue that runs into the next of its kind ends just before it."""
    for name in ('lines', 'notes', 'cards'):
        cues = getattr(S, name)
        head = [c for c in cues if c[0] < t0 - 1e-6]
        mine = sorted((c for c in cues if c[0] >= t0 - 1e-6), key=lambda c: c[0])
        if name == 'notes':                                   # notes that start together are read as one
            merged = []
            for c in mine:
                if merged and c[0] - merged[-1][0] <= 0.6:
                    p = merged[-1]
                    merged[-1] = (p[0], max(p[0] + p[1], c[0] + c[1]) - p[0], p[2] + '. ' + c[2])
                else:
                    merged.append(c)
            mine = merged
        for i in range(len(mine) - 1):
            a, b = mine[i], mine[i + 1]
            if a[0] + a[1] > b[0] - 0.02:
                assert b[0] - a[0] > 0.6, '%s too close at %.2f: %s' % (name, b[0], b)
                mine[i] = (a[0], b[0] - a[0] - 0.02) + tuple(a[2:])
        cues[:] = head + mine


def timeline(S, R):
    B = R['br']
    t0 = S.now
    with S.in_set(SET):
        F, T = Fx(S), Tele(S)
        scene12(S, B, F, T)
        scene13(S, B, F, T)
        scene14(S, B, F, T)
        scene15(S, B, F, T)
        scene16(S, B, F, T)
        scene17(S, B, F, T)
        scene18(S, B, F, T)
        scene19(S, B, F, T)
        scene20(S, B, F, T)
    tidy(S, t0)


def say(S, who, text, t, d=None):
    return S.say(who, text, at=t, dur=d)


def freeze(S, sid, slate, who, tagline, cam, fov=40, dur=2.4, splash=None):
    """A freeze frame: the fight holds still while the fighter's name and line come up, as Borderlands introduces its characters.

    With splash (a dict: subject, the world point the fighter's chest is at, and the panel's colours), the background
    behind the fighter turns into a hand-drawn comic splash panel with the name lettered on it, as the art style
    guide's cinematics part asks, and the name card is left off.
    """
    t = S.begin(sid, SET, slate, SKY, core=True)
    pos, look = cam
    fx, fz = look[0] - pos[0], look[2] - pos[2]
    d = math.hypot(fx, fz)
    k = 0.36                                    # the fighter sits on the left third, clear of the centred name card
    look = (look[0] + fz * k, look[1], look[2] - fx * k)
    if splash:
        splash_panel(S, t, dur, pos, look, fov, who, tagline, **splash)
        S.note('FREEZE FRAME: the picture holds; the background turns into a hand-drawn splash panel', dur - 0.2, at=t + 0.1)
    else:
        S.card(who, tagline, dur - 0.2, at=t + 0.1)
        S.note('FREEZE FRAME: the picture holds, desaturated, with a hand-lettered name card', dur - 0.2, at=t + 0.1)
    S.wait(dur)
    S.end(still(pos, look), fov=fov)


def splash_panel(S, t, dur, cam, look, fov, who, tagline, subject, keep=(), field='crimson', streak='crimson2', burst='parch2', depth=1.6):
    """A comic splash panel set up square to the camera just behind the fighter, filling the picture: cream paper at
    the edges, a thick ink border, a field of the faction's colour, speed streaks bursting from behind the fighter,
    halftone dots, a jagged burst and two lettered caption boxes. It snaps in at t, built in a quarter of a second
    (paper, streaks, burst, then the name slammed on), and snaps away at t + dur. Every part is still except six groups."""
    f = (look[0] - cam[0], look[1] - cam[1], look[2] - cam[2])
    n = math.sqrt(f[0] ** 2 + f[1] ** 2 + f[2] ** 2)
    f = (f[0] / n, f[1] / n, f[2] / n)
    yaw, pitch = math.degrees(math.atan2(f[0], f[2])), -math.degrees(math.asin(f[1]))
    rn = math.hypot(f[0], f[2])
    right = (f[2] / rn, 0.0, -f[0] / rn)
    up = (f[1] * right[2] - f[2] * right[1], f[2] * right[0] - f[0] * right[2], f[0] * right[1] - f[1] * right[0])
    rel = (subject[0] - cam[0], subject[1] - cam[1], subject[2] - cam[2])
    D = rel[0] * f[0] + rel[1] * f[1] + rel[2] * f[2] + depth          # the panel stands this far behind the fighter
    centre = (cam[0] + f[0] * D, cam[1] + f[1] * D, cam[2] + f[2] * D)
    hh = D * math.tan(math.radians(fov) / 2)                           # half the picture's height at the panel
    hw = hh * 16 / 9
    p = (cam[0] + rel[0] * D / (D - depth), cam[1] + rel[1] * D / (D - depth), cam[2] + rel[2] * D / (D - depth))
    q = (p[0] - centre[0], p[1] - centre[1], p[2] - centre[2])
    fxl = q[0] * right[0] + q[1] * right[1] + q[2] * right[2]          # the fighter's chest, on the panel
    fyl = q[0] * up[0] + q[1] * up[1] + q[2] * up[2]
    rng = random.Random(13)
    parts = []
    with S.group('splash', centre, (pitch, yaw, 0)) as G:
        # paper and border: a cream sheet larger than the picture, an ink frame inset from its edges, the field inside
        with S.group('sheet', (0, 0, 0)) as sheet:
            S.box('paper', (0, 0, 0.06), (hw * 2.6, hh * 2.6, 0.02), 'parch')
            bw, bh, th = hw * 0.93, hh * 0.9, hh * 0.035
            S.box('field', (0, 0, 0.04), (bw * 2, bh * 2, 0.02), field)
            for x, y, w, h in ((0, bh, bw * 2 + th, th), (0, -bh, bw * 2 + th, th), (bw, 0, th, bh * 2 + th), (-bw, 0, th, bh * 2 + th)):
                S.box('border', (x, y, 0.0), (w, h, 0.02), 'ink')
            # halftone dots, shrinking toward the fighter, in the top corner away from him
            for i in range(9):
                for j in range(6):
                    x, y = bw - 0.18 - i * 0.2, bh - 0.18 - j * 0.2
                    r = 0.13 * (1.0 - (i + j) / 14.0)
                    if r > 0.025:
                        S.cyl('dot', (x, y, 0.02), r, 0.02, streak, rot=(90, 0, 0))
        parts.append(sheet)
        # speed streaks: thin wedges round the fighter, long and dark, short and light, between them
        with S.group('streaks', (fxl, fyl, 0.0)) as st:
            for i in range(30):
                a = 2 * math.pi * i / 30 + rng.uniform(-0.05, 0.05)
                ink = i % 2 == 0
                r0 = hh * (0.55 if ink else 0.8) + rng.uniform(0, 0.25)
                ln = hh * (2.6 if ink else 1.2)
                w = (0.07 if ink else 0.04) * hh
                mid = r0 + ln / 2
                S.box('streak', (mid * math.cos(a), mid * math.sin(a), 0.01), (ln, w, 0.01), 'ink' if ink else streak,
                      rot=(0, 0, math.degrees(a)))
        parts.append(st)
        # the jagged burst right behind the fighter
        with S.group('burst', (fxl, fyl, -0.01)) as bu:
            for i in range(12):
                a = 2 * math.pi * i / 12
                ln = hh * (0.95 if i % 2 == 0 else 0.62)
                S.box('spike', (ln * 0.5 * math.cos(a), ln * 0.5 * math.sin(a), 0), (ln, hh * 0.22, 0.01), burst,
                      rot=(0, 0, math.degrees(a)))
            S.cyl('core', (0, 0, 0), hh * 0.7, 0.01, burst, rot=(90, 0, 0))
        parts.append(bu)
        # the name, slammed on in a tilted caption box
        tx, ty = hw * 0.3, -hh * 0.4                                     # low on the right, clear of the blade
        with S.group('title', (tx, ty, -0.05), (0, 0, 4)) as ti:
            S.box('box', (0, 0, 0.01), (hw * 0.98, hh * 0.34, 0.01), 'ink')
            S.box('inner', (0, 0, 0.0), (hw * 0.92, hh * 0.26, 0.01), 'parch2')
            S.label('name', (0, -hh * 0.02, -0.02), who, hh * 0.15, (40, 34, 30), rot=(0, 0, 0))
        parts.append(ti)
        with S.group('tagline', (tx + hw * 0.08, ty - hh * 0.3, -0.06), (0, 0, -2)) as tg:
            S.box('box', (0, 0, 0.01), (hw * 0.8, hh * 0.15, 0.01), 'ink')
            S.label('line', (0, -hh * 0.018, -0.02), tagline.upper(), hh * 0.065, (246, 238, 214), rot=(0, 0, 0))
        parts.append(tg)
    S.hide(G)
    S.appear(G, t, 0.001, scl=(1, 1, 1))
    # anything of the battlefield standing between the camera and the panel, other than the fighter, steps out for the freeze
    for nd in list(S.nodes):
        if nd.set != S.nodes[G].set or nd.prim is None or nd.parent >= 0 or nd.ix == G or nd.ix in keep:
            continue
        sc = nd.local_at(t)[2]
        if abs(sc[0]) + abs(sc[1]) + abs(sc[2]) < 1e-6 or (nd.keys and nd.keys[-1][0] > t):
            continue
        w = wpos(S, nd.ix, t)
        r = (w[0] - cam[0], w[1] - cam[1], w[2] - cam[2])
        dd = r[0] * f[0] + r[1] * f[1] + r[2] * f[2]
        if 0.2 < dd < D + 1.2:                                       # a long piece just behind the panel can poke through it
            x = r[0] * right[0] + r[1] * right[1] + r[2] * right[2]
            y = r[0] * up[0] + r[1] * up[1] + r[2] * up[2]
            if abs(x) < dd * hw / D * 1.8 and abs(y) < dd * hh / D * 1.8:
                S.move(nd.ix, t, t + 0.001, scl=(0, 0, 0), ease='lin')
                S.move(nd.ix, t + dur - 0.001, t + dur, scl=sc, ease='lin')
    S.vanish(G, t + dur - 0.02, 0.02)
    sheet, st, bu, ti, tg = parts
    S.hide(sheet)
    S.move(sheet, t, t + 0.001, scl=(1, 0.02, 1), ease='lin')               # the paper wipes open top and bottom
    S.key(sheet, t + 0.12, scl=(1, 1, 1), ease='out')
    S.hide(st)
    S.move(st, t + 0.05, t + 0.051, scl=(0.05, 0.05, 1), ease='lin')         # the streaks shoot out from behind him
    S.key(st, t + 0.3, scl=(1, 1, 1), ease='out')
    S.hide(bu)
    S.move(bu, t + 0.1, t + 0.101, scl=(0.1, 0.1, 1), ease='lin')            # the burst pops, overshoots and settles
    S.key(bu, t + 0.24, scl=(1.15, 1.15, 1), ease='out')
    S.key(bu, t + 0.34, scl=(1, 1, 1), ease='io')
    S.hide(ti)
    S.move(ti, t + 0.3, t + 0.301, scl=(1.7, 1.7, 1), ease='lin')            # the name slams down
    S.key(ti, t + 0.42, scl=(1, 1, 1), ease='in')
    S.hide(tg)
    S.move(tg, t + 0.55, t + 0.551, scl=(0.4, 1, 1), ease='lin')             # and the line slides out under it
    S.key(tg, t + 0.7, scl=(1, 1, 1), ease='out')


# ---- Scene 12: Breaking the Front Line ---------------------------------------------
def scene12(S, B, F, T):
    # the shell: DIPLOMATIC SOLUTION - MK. IV, from the Ashcloak guns to the Outlaw barricade
    a, top, hit = (70.0, 24.0, -24.0), (20.0, 30.0, -28.0), (-33.2, 1.2, -30.0)
    with S.group('shell', a, (0, -90, 0)) as sh:
        S.cap('casing', (0, 0, 0), 0.5, 1.8, 'plate', rot=(90, 0, 0))
        S.sph('tip', (0, 0, 0.95), 0.48, 'crimson')
        S.box('band', (0, 0, -0.3), (0.56, 0.56, 0.12), 'crimson2')
        S.label('stencil', (0.27, 0, 0.0), 'DIPLOMATIC SOLUTION - MK. IV', 0.075, (240, 228, 200), rot=(0, -90, 0))
    t = S.begin('Q12a', SET, 'Extreme close-up: an Ashcloak artillery shell rotates through the air. DIPLOMATIC SOLUTION - MK. IV.', SKY)
    S.fade(t, BLACK, 1.0)
    S.fade(t + 0.5, BLACK, 0.0)
    S.note('ACT III: THE BATTLE FOR FERONIA. SCENE 12: BREAKING THE FRONT LINE. SOUND: a shell whistles; distant guns', 2.8, at=t)
    S.move(sh, t, t + 2.4, pos=lerp3(a, top, 0.55), rot=(0, -90, 24), ease='lin')
    S.wait(2.4)
    p0, p1 = a, lerp3(a, top, 0.55)
    S.end(track((p0[0] - 1.3, p0[1] + 0.25, p0[2] + 1.6), p0, (p1[0] + 0.5, p1[1] + 0.2, p1[2] + 1.5), p1),
          fov=34, ease='lin', roll=(-6, 4))
    t = S.begin('Q12b', SET, 'High-speed tracking: the shell flies over the basin through drifting smoke. The camera overtakes it and turns to the Outlaw line.', SKY)
    S.key(sh, t + 1.0, pos=top, rot=(0, -90, 300), ease='lin')
    S.key(sh, t + 3.6, pos=(-20.0, 10.0, -29.5), rot=(20, -90, 560), ease='in')
    for k in range(4):
        F.smoke((16 - 12 * k, 13 - 2 * k, -16), t + 0.1 + 0.3 * k, n=2, size=3.0, rise=1.0, life=2.5)
    S.wait(2.4)
    S.end(track((26, 31, -24), top, (-8, 18, -24), (-33, 1.5, -30)), fov=(40, 46), ease='in')
    t = S.begin('Q12c', SET, 'An Outlaw soldier peers over the barricade.', SKY)
    o = B['outlaws12'][1]
    say(S, 'OUTLAW SOLDIER', 'Oh, that looks expensive.', t + 0.3)
    S.key(sh, t + 2.2, pos=hit, rot=(30, -90, 700), ease='lin')
    S.move(o.g, t + 1.5, t + 1.9, pos=(-37.2, 0, -28.8), rot=(0, 90, 70), ease='out')     # dives
    S.wait(2.2)
    S.end(still((-30.4, 1.6, -31.6), (-34.6, 1.3, -30.0)), fov=40)
    t = S.begin('Q12d', SET, 'IMPACT. The barricade explodes into wood and metal.', SKY)
    S.vanish(sh, t, 0.02)
    F.blast(hit, t, d=5.0)
    for i, pl in enumerate(B['barricade']):
        S.move(pl, t, t + 0.6, pos=(-36.0 - i * 1.4, 2.6 + i % 2, -33 + i * 2.0), rot=(70 + 40 * i, 30 * i, 80), ease='out')
        S.key(pl, t + 1.3, pos=(-37.4 - i * 1.6, 0.25, -34 + i * 2.6), rot=(90, 30 * i, 90), ease='in')
    S.fade(t, WHITE, 0.0)
    S.fade(t + 0.04, WHITE, 0.35)
    S.fade(t + 0.4, WHITE, 0.0)
    S.note('SOUND: the impact, then ringing', 1.2, at=t)
    S.wait(1.2)
    S.end(still((-25, 3.0, -38), (-33, 1.5, -30)), fov=44, shake=0.35)
    t = S.begin('Q12e', SET, 'Low tracking: three Outlaws scramble back as an Ashcloak squad advances through the opening. One fires back, one trips on a crate, one drags them.', SKY)
    O = B['outlaws12']
    S.move(O[0].g, t, t + 3.4, pos=(-43.0, 0, -31.0), ease='out')
    S.move(O[0].armR, t + 0.4, t + 0.7, rot=(-150, 0, 0))
    for k in range(3):
        F.bolt((-38.6 + 0.3 * k, 1.6, -31.0), (-20.0, 1.4, -30.0 + k * 0.4), t + 0.6 + 0.4 * k, mat='holo', hit=False)
    S.move(O[1].g, t + 0.1, t + 1.2, pos=(-40.0, 0, -28.6), rot=(0, 90, 0))
    S.move(O[1].g, t + 1.3, t + 1.7, pos=(-40.6, 0.2, -28.4), rot=(0, 90, 85), ease='in')      # trips over the ammunition crate
    S.move(O[2].g, t + 0.2, t + 1.6, pos=(-41.2, 0, -28.0))
    S.move(O[2].g, t + 1.8, t + 3.6, pos=(-44.6, 0, -28.6), ease='io')
    S.move(O[1].g, t + 1.9, t + 3.6, pos=(-43.6, 0.2, -28.4), ease='io')
    for k, s in enumerate(B['squad12']):
        S.move(s.g, t + 0.1 * k, t + 4.0, pos=(-24.0 - (k % 2) * 1.6, 0, -31.4 + k * 0.9), ease='lin')
        S.move(s.armR, t + 0.4, t + 0.8, rot=(-90, 0, 0))
    S.wait(4.0)
    S.end(track((-33, 0.4, -36), (-38, 0.9, -29.5), (-38, 0.4, -36), (-42, 0.9, -29)), fov=50)
    t = S.begin('Q12f', SET, 'A huge greatsword strikes the ground in front of them. The soldiers stop. The camera tilts up: an Ashcloak Vanguard.', SKY)
    v = B['van']
    S.move(v.g, t - 4.0, t + 0.2, pos=(-37.0, 0, -29.8), ease='io')
    S.move(v.armR, t, t + 0.3, rot=(-40, 0, 0), ease='in')
    F.dust((-38.6, 0, -29.6), t + 0.3, n=6, size=0.9)
    F.sparks((-38.8, 0.2, -29.6), t + 0.3, n=8, reach=1.4)
    S.note('MUSIC: drops out for one beat', 1.0, at=t + 0.3)
    S.wait(3.0)
    S.end(track((-42.5, 0.35, -30.6), (-38.8, 0.3, -29.6), (-42.5, 0.35, -30.6), (-37.0, 2.3, -29.8)), fov=(44, 50), ease='io')


# ---- Scene 13: Vanguard vs. Gunslinger ----------------------------------------------
def scene13(S, B, F, T):
    v, g = B['van'], B['gun']
    t = S.begin('Q13a', SET, 'Low-angle hero shot: the Vanguard lifts the greatsword onto one shoulder. An Outlaw Gunslinger steps into the opening and draws both spell pistols.', SKY)
    S.note('SCENE 13: VANGUARD VS. GUNSLINGER', 2.4, at=t)
    S.move(v.armR, t + 0.2, t + 1.0, rot=(-120, 0, 0), ease='io')                  # onto the shoulder:
    S.move(v.sword, t + 0.2, t + 1.0, rot=(-155, 0, 0), ease='io')                 # the blade lies back over it
    S.move(g.g, t - 2.0, t + 1.6, pos=(-45.0, 0, -29.6), ease='out')
    S.move(g.armR, t + 1.8, t + 2.1, rot=(-90, 0, 0), ease='out')
    S.move(g.armL, t + 1.9, t + 2.2, rot=(-90, 0, 0), ease='out')
    say(S, 'ASHCLOAK VANGUARD', 'Stand and face me!', t + 2.4)
    say(S, 'OUTLAW GUNSLINGER', 'I feel like distance is really important to our relationship.', t + 4.5)
    for o in B['outlaws12']:
        S.move(o.g, t, t + 2.0, pos=lerp3(S.nodes[o.g].local_at(t)[0], (-50.0, 0, -27.0), 0.6), rot=(0, 90, 0))
    S.wait(8.8)
    S.end(track((-38.6, 0.5, -26.6), (-37.0, 2.3, -29.8), (-41.0, 2.4, -20.8), (-41.0, 1.1, -29.7)), fov=(40, 46))

    # beat 1: the opening volley
    t = S.begin('Q13b', SET, 'Beat 1: three Quick Draw shots. Two burst on the raised greatsword; the third strikes the shoulder shield in crimson sparks. The Vanguard keeps coming.', SKY)
    S.move(v.armR, t, t + 0.3, rot=(-100, 0, 0), ease='out')                         # the blade raised upright as a guard
    S.move(v.sword, t, t + 0.3, rot=(-80, 0, 0), ease='out')
    guard = (-38.0, 2.1, -29.8)
    for k in range(3):
        ts = t + 0.35 + k * 0.28
        dst = guard if k < 2 else (-37.2, 1.7, -30.4)
        F.bolt((-44.2, 1.5, -29.2), dst, ts, mat='indigo2', hit_mats=('indigo2', 'white') if k < 2 else ('crimson2', 'boom'))
    F.sparks((-37.2, 1.7, -30.4), t + 1.1, n=10, reach=1.6, mats=('crimson2', 'boom', 'tele'), size=0.12)
    S.move(v.g, t + 0.2, t + 2.6, pos=(-39.0, 0, -29.8), ease='lin')
    S.note('SOUND: three quick shots, two clangs, a crunch', 1.5, at=t + 0.3)
    S.wait(2.6)
    S.end(track((-41.8, 1.4, -33.6), (-40.0, 1.5, -29.6), (-42.6, 1.5, -33.2), (-41.2, 1.5, -29.6)), fov=46)

    # beat 2: the first swing
    t = S.begin('Q13c', SET, 'Beat 2: the Vanguard plants a foot and sweeps. A broad telegraph spreads across the dirt. The Gunslinger Quicksteps back out of it, and the sword smashes a post.', SKY)
    S.move(v.armR, t, t + 0.5, rot=(-90, 100, 0), ease='out')                         # drawn behind the shoulder
    S.move(v.sword, t, t + 0.3, rot=(0, 0, 0), ease='out')
    land = T.cone((-39.0, 0, -29.8), -90, 6.5, 120, t + 0.2, 1.0)
    S.move(v.armR, land - 0.05, land + 0.25, rot=(-90, -100, 0), ease='in')           # the sweep
    S.move(g.g, land - 0.35, land - 0.34, scl=(0.05, 1.6, 0.05), ease='lin')           # Quickstep: a blink back
    S.key(g.g, land - 0.33, pos=(-50.5, 0, -29.6), ease='lin')
    S.key(g.g, land - 0.22, scl=(1, 1, 1), ease='out')
    F.sparks((-45.0, 1.0, -29.6), land - 0.35, n=6, reach=1.0, mats=('indigo2', 'white'), size=0.1)
    pst = B['post']
    S.move(pst, land + 0.1, land + 0.7, pos=(-38.4, 1.4, -38.0), rot=(70, 20, 50), ease='out')
    S.key(pst, land + 1.3, pos=(-38.8, 0.2, -39.2), rot=(90, 20, 90), ease='in')
    F.debris((-37.2, 1.2, -34.6), land + 0.1, n=6, reach=3.0, mats=('wood',), size=0.3)
    say(S, 'OUTLAW GUNSLINGER', 'See? This is why nobody invites you indoors.', land + 0.6)
    S.wait(5.3)
    S.end(track((-31.0, 5.0, -38.0), (-43.0, 0.5, -30.0), (-33.0, 4.4, -39.0), (-45.0, 0.5, -30.4)), fov=50)

    # beat 3: close the distance
    t = S.begin('Q13d', SET, 'Beat 3, side-on tracking: three heavy steps and a diagonal strike; the Gunslinger dashes aside as the blade hits the ground. Quick Draw from the right pistol, Line Shot charging in the left.', SKY)
    S.move(v.g, t, t + 1.4, pos=(-44.0, 0, -29.8), ease='lin')
    S.move(v.armR, t + 0.6, t + 1.0, rot=(-170, 30, 0), ease='out')
    S.move(v.armR, t + 1.2, t + 1.45, rot=(-30, -20, 0), ease='in')
    S.move(g.g, t + 1.15, t + 1.45, pos=(-49.6, 0, -25.8), ease='out')               # the sideways dash
    F.dust((-46.6, 0, -30.4), t + 1.45, n=8, size=1.2, reach=2.8)
    for k in range(4):
        F.bolt((-49.2, 1.5, -26.2), (-44.2, 1.6, -29.6), t + 1.6 + k * 0.25)
    S.move(g.armL, t + 1.6, t + 1.9, rot=(-80, 15, 0))
    with S.under(g.guns['L']):
        charge = F.glow_on((0, -0.05, 0.08), t + 1.7, t + 5.9, 0.22, 'indigo2')
    S.wait(3.0)
    S.end(track((-46.0, 1.6, -37.8), (-45.0, 1.2, -29.0), (-48.6, 1.6, -37.8), (-47.6, 1.2, -28.0)), fov=46)

    # beat 4: the counterattack
    t = S.begin('Q13e', SET, 'Beat 4: the Vanguard turns and raises the sword for another sweep. Extreme close-up: the left pistol\'s chamber reaches full brightness.', SKY)
    S.move(v.g, t, t + 0.6, rot=(0, -40, 0))
    S.move(v.armR, t + 0.3, t + 1.0, rot=(-110, 90, 0))
    with S.under(g.guns['L']):
        full = S.sph('full', (0, -0.05, 0.1), 0.05, 'white')
    S.hide(full)
    S.move(full, t + 0.9, t + 1.5, scl=0.34, ease='in')
    S.wait(1.6)
    S.end(still(*near(S, g.guns['L'], t + 1.0, (0, -0.05, 0.08), (0.8, 0.4, -1.4))), fov=26)
    t = S.begin('Q13f', SET, 'The Gunslinger releases Line Shot. A 120-degree orbit: it strikes the raised guard and the Vanguard staggers back.', SKY)
    S.vanish(full, t + 0.05, 0.1)
    F.beam((-49.0, 1.5, -25.9), (-44.4, 2.0, -28.4), t + 0.05, mat='indigo2')
    S.move(v.g, t + 0.15, t + 0.7, pos=(-41.6, 0, -30.6), ease='out')
    S.move(v.body, t + 0.15, t + 0.5, rot=(-14, 0, 0), ease='out')
    S.key(v.body, t + 1.4, rot=(0, 0, 0), ease='io')
    S.note('SOUND: a rising whine, then a bass hit', 1.2, at=t)
    S.wait(2.0)
    S.end(track((-45.0, 2.4, -33.0), (-45.6, 1.4, -27.6), (-45.0, 2.2, -33.0), (-44.0, 1.4, -28.6)), fov=44, orbit=120)
    vp, vr, _ = S.nodes[v.g].local_at(S.now)
    chest = wpos(S, v.body, S.now, (0, 1.3, 0))
    freeze(S, 'Q13g', 'FREEZE FRAME on the Vanguard: the background turns into a hand-drawn splash panel.', 'THE VANGUARD',
           'When subtlety stops working.', (at(vp, vr[1], 3.6, -1.4, 1.0), chest), fov=40,      # low, in front: a hero angle
           splash={'subject': chest})
    t = S.begin('Q13h', SET, 'The Vanguard recovers, both hands on the sword. The Gunslinger twirls the right pistol.', SKY)
    S.move(v.armR, t, t + 0.6, rot=(-60, 0, 0))
    S.move(v.armL, t, t + 0.6, rot=(-60, 20, 0))
    S.move(g.guns['R'], t + 0.3, t + 1.3, rot=(720, 0, 0), ease='io')
    S.wait(1.6)
    S.end(track((-46.4, 1.5, -21.8), (-48.6, 1.4, -25.6), (-46.8, 1.5, -22.4), (-49.4, 1.4, -25.8)), fov=40)
    freeze(S, 'Q13i', 'FREEZE FRAME on the Gunslinger.', 'THE GUNSLINGER', 'Personal space enforcement.',
           ((-47.6, 1.5, -23.2), (-49.4, 1.5, -25.8)), fov=36)

    # beat 5: the interrupted duel
    t = S.begin('Q13j', SET, 'Beat 5: the Vanguard begins another charge. The Gunslinger spreads both arms and starts Overdrive; both pistols light up. A shell lands between them.', SKY)
    S.move(v.g, t + 0.2, t + 1.6, pos=(-45.0, 0, -29.0), ease='in')
    S.move(g.armR, t + 0.1, t + 0.5, rot=(-90, 0, -60))
    S.move(g.armL, t + 0.1, t + 0.5, rot=(-90, 0, 60))
    with S.under(g.body):
        F.glow_on((0, 1.1, 0), t + 0.5, t + 1.6, 1.6, 'indigo2')
    with S.under(g.guns['R']):
        F.glow_on((0, -0.05, 0.08), t + 0.5, t + 1.6, 0.3, 'indigo2')
    with S.under(g.guns['L']):
        F.glow_on((0, -0.05, 0.08), t + 0.5, t + 1.6, 0.3, 'indigo2')
    mid = (-46.8, 0.6, -27.4)
    F.blast(mid, t + 1.6, d=4.6)
    S.fade(t + 1.6, WHITE, 0.0)
    S.fade(t + 1.64, WHITE, 0.3)
    S.fade(t + 1.95, WHITE, 0.0)
    S.move(v.g, t + 1.62, t + 2.4, pos=(-40.0, 0, -31.0), rot=(0, -90, -80), ease='out')       # thrown east
    S.move(g.g, t + 1.62, t + 2.4, pos=(-50.4, 4.0, -24.0), rot=(0, 90, 120), ease='out')       # and the Gunslinger west, high
    say(S, 'OUTLAW GUNSLINGER', 'THIRD PARTY! THIRD PARTY!', t + 1.9, 1.6)
    S.wait(2.4)
    S.end(track((-43.0, 2.2, -36.0), (-47.6, 1.2, -27.4), (-43.0, 2.6, -37.0), (-47.4, 1.6, -27.0)), fov=48, shake=0.18)
    t = S.begin('Q13k', SET, 'Tracking: the Gunslinger tumbles through the air and disappears behind a ruined barricade.', SKY)
    S.key(g.g, t + 0.8, pos=(-51.4, 5.0, -19.6), rot=(0, 90, 400), ease='out')
    S.key(g.g, t + 1.6, pos=(-51.0, 1.6, -16.6), rot=(0, 90, 720), ease='in')                  # dropping behind the cover at the cut
    S.wait(1.6)
    S.end(track((-43.6, 3.4, -23.0), (-50.4, 3.6, -22.0), (-44.6, 2.8, -20.0), (-51.0, 2.0, -16.6)), fov=50)


# ---- Scene 14: The Mender's Worst Day ------------------------------------------------
def scene14(S, B, F, T):
    m, g = B['med'], B['gun']
    W = B['wounded']
    t = S.begin('Q14a', SET, 'Static medium shot: an Outlaw Mender kneels by two wounded soldiers. The Gunslinger drops into frame beside them. Silence.', SKY)
    S.note('SCENE 14: THE MENDER\'S WORST DAY', 2.4, at=t)
    S.move(g.g, t, t + 0.001, rot=(0, 90, 0), ease='lin')                                       # 720 is 0: unwound on the cut
    S.key(g.g, t + 0.45, pos=(-50.2, 0, -15.4), rot=(0, -100, 0), ease='in')
    S.move(g.armR, t + 0.4, t + 0.5, rot=(0, 0, 0))
    S.move(g.armL, t + 0.4, t + 0.5, rot=(0, 0, 0))
    S.move(g.body, t + 0.45, t + 0.6, pos=(0, -0.5, 0), ease='out')                             # lands in a crouch
    F.dust((-50.2, 0, -15.4), t + 0.45, n=6, size=0.8, reach=1.6)
    S.note('SOUND: silence after the landing', 1.2, at=t + 0.8)
    S.move(m.head, t + 1.6, t + 2.0, rot=(25, 60, 0))
    say(S, 'OUTLAW MENDER', "Oh, good. It's you again.", t + 2.3)
    S.wait(4.7)
    S.end(still((-48.0, 1.4, -19.6), (-52.0, 0.8, -15.6)), fov=42)

    t = S.begin('Q14b', SET, 'Beat 1, overhead: the left emitter heals the wounded, the right reaches the Gunslinger, then both cones close over the worst hurt. Green light gathers.', SKY)
    S.move(m.head, t, t + 0.4, rot=(0, 0, 0))
    S.move(m.armL, t + 0.2, t + 0.6, rot=(-90, -20, 0))
    S.move(m.armR, t + 0.3, t + 0.7, rot=(-90, 40, 0))
    T.cone((-52.0, 0, -14.6), 200, 4.0, 60, t + 0.5, 0.6, fill='heal', edge='holo', linger=3.6)        # left: the wounded
    T.cone((-52.0, 0, -14.6), 135, 4.0, 60, t + 0.6, 0.6, fill='heal', edge='holo', linger=1.4)        # right: the Gunslinger
    S.move(m.armR, t + 2.6, t + 3.4, rot=(-90, -10, 0), ease='io')
    T.cone((-52.0, 0, -14.6), 190, 4.2, 70, t + 2.9, 0.4, fill='heal', edge='holo', linger=1.8)        # brought together
    F.motes((-52.0, 1.0, -14.2), (-52.6, 0.4, -16.4), t + 1.2, t + 5.0, n=18)
    F.motes((-52.0, 1.0, -14.2), (-50.2, 0.4, -15.6), t + 1.2, t + 2.6, n=6)
    S.wait(5.2)
    S.end(track((-51.0, 9.0, -13.0), (-52.0, 0.2, -15.6), (-51.6, 8.4, -13.6), (-52.2, 0.2, -15.8)), fov=44, roll=(0, 8))

    t = S.begin('Q14c', SET, 'Beat 2: a shot strikes the cover. The right emitter turns on the shooter and lashes out a damaging cone; the soldier ducks away. The left keeps healing.', SKY)
    F.blast((-50.4, 1.4, -12.2), t + 0.2, d=1.6, smoke=False, debris=('slate2', 'stone'), sparks=8)
    s = B['sniper14']
    F.bolt((-38.6, 1.5, -9.2), (-50.4, 1.4, -12.2), t + 0.05, mat='beam', hit=False)
    S.move(m.armR, t + 0.5, t + 0.8, rot=(-90, 45, 0))
    T.cone((-52.0, 0, -14.6), 75, 9.0, 40, t + 0.8, 0.35, fill='boom', edge='tele', linger=0.4)
    F.sparks((-40.0, 1.2, -10.0), t + 1.2, n=8, reach=1.6, mats=('heal', 'boom'))
    S.move(s.g, t + 1.3, t + 2.2, pos=(-35.0, 0, -6.0), rot=(0, 60, 0), ease='out')
    T.cone((-52.0, 0, -14.6), 190, 4.2, 70, t, 0.01, fill='heal', edge='holo', linger=2.8)
    F.motes((-52.0, 1.0, -14.2), (-52.6, 0.4, -16.4), t, t + 2.8, n=10)
    S.wait(3.0)
    S.end(track((-55.6, 1.4, -18.6), (-48.0, 1.2, -12.0), (-56.0, 1.5, -18.0), (-46.0, 1.2, -11.0)), fov=48)
    freeze(S, 'Q14d', 'FREEZE FRAME on the Mender.', 'THE MENDER', 'Keeping idiots alive against their will.',
           ((-50.0, 1.2, -18.4), (-52.0, 1.0, -14.8)), fov=36)

    t = S.begin('Q14e', SET, 'Beat 3: the Gunslinger springs up and charges back into the fight. A red-orange circle fills beneath the Mender, who grabs a wounded soldier and gets out before it lands.', SKY)
    S.move(g.body, t + 0.1, t + 0.4, pos=(0, 0, 0), ease='out')
    say(S, 'OUTLAW GUNSLINGER', "You're a miracle worker!", t + 0.3)
    say(S, 'OUTLAW MENDER', "You're job security.", t + 2.4)
    S.move(g.g, t + 3.0, t + 4.2, pos=(-40.0, 0, -18.0), rot=(0, 100, 0), ease='in')
    S.move(m.head, t + 3.4, t + 3.8, rot=(0, -20, 0))
    S.key(m.head, t + 4.0, rot=(0, 20, 0))
    S.key(m.head, t + 4.2, rot=(0, 0, 0))
    lands = T.circle((-52.2, 0, -15.4), 3.4, t + 4.2, 2.4)
    S.move(m.head, t + 4.8, t + 5.1, rot=(40, 0, 0))
    say(S, 'OUTLAW MENDER', 'Oh, for the love of-', t + 5.0, 1.2)
    S.move(m.body, t + 5.5, t + 5.7, pos=(0, 0, 0))
    S.move(m.g, t + 5.7, t + 6.4, pos=(-57.4, 0, -19.6), ease='in')
    S.move(W[0].g, t + 5.7, t + 6.4, pos=(-58.4, 0.25, -20.4), ease='in')
    S.move(W[1].g, t + 6.0, t + 6.4, pos=(-55.2, 0.25, -20.6), ease='in')
    F.blast((-52.2, 0.8, -15.4), lands, d=5.2, debris=('canvas', 'patch', 'dirt'))
    S.wait(lands - t + 0.25)
    S.end(track((-46.0, 2.0, -21.0), (-51.6, 1.0, -15.4), (-45.0, 2.4, -22.0), (-53.0, 1.0, -17.0)), fov=46)


# ---- Scene 15: The Tinkerer's Tactical Superiority --------------------------------------
def scene15(S, B, F, T):
    k, b = B['tink'], B['bot']
    t = S.begin('Q15a', SET, 'Match cut through the explosion. Extreme close-up: a rifle\'s parts lock into place.', SKY)
    S.note('SCENE 15: THE TINKERER\'S TACTICAL SUPERIORITY', 2.4, at=t)
    S.fade(t - 0.01, (255, 206, 96), 0.0)
    S.fade(t, (255, 206, 96), 0.8)
    S.fade(t + 0.35, (255, 206, 96), 0.0)
    with S.under(k.rifle):
        parts = [S.box('bolt', (0.0, 0.14, 0.45), (0.06, 0.06, 0.3), 'steel'), S.box('sight', (0, 0.18, -0.05), (0.06, 0.08, 0.12), 'crimson2')]
    for i, p in enumerate(parts):
        S.move(p, t + 0.3 + 0.4 * i, t + 0.6 + 0.4 * i, pos=S.nodes[p].pos, rot=(0, 0, 360), ease='out')
    S.note('SOUND: three mechanical clacks', 1.2, at=t + 0.3)
    S.wait(1.6)
    S.end(still(*near(S, k.rifle, t + 1.0, (0, 0.1, 0.2), (-0.55, 0.3, -0.85))), fov=26)
    t = S.begin('Q15b', SET, 'An Ashcloak Tinkerer kneels behind a ruined column. A small combat bot unfolds beside them, then takes two steps backward.', SKY)
    S.move(b['g'], t + 0.4, t + 1.2, scl=(1, 1, 1), ease='out')
    for d_ in k.drones:
        p0 = S.nodes[d_].pos
        S.move(d_, t, t + 0.6, pos=(p0[0], p0[1] + 0.12, p0[2]), ease='io')
        S.key(d_, t + 1.2, pos=p0, ease='io')
        S.key(d_, t + 1.8, pos=(p0[0], p0[1] + 0.12, p0[2]), ease='io')
        S.key(d_, t + 2.4, pos=p0, ease='io')
    say(S, 'ASHCLOAK TINKERER', 'Mobile support unit. Advance.', t + 1.4)
    S.move(b['g'], t + 3.6, t + 4.4, pos=(37.4, 0, 11.2), ease='io')
    say(S, 'ASHCLOAK TINKERER', 'The other advance.', t + 4.8)
    S.wait(6.4)
    S.end(still((33.6, 1.2, 9.0), (36.2, 0.8, 12.6)), fov=40)

    t = S.begin('Q15c', SET, 'Beat 1: the Tinkerer points at an exposed firing position. The bot scuttles forward, anchors its legs and unfolds its weapon.', SKY)
    S.move(k.armL, t, t + 0.4, rot=(-90, -30, 0))
    S.move(b['g'], t + 0.5, t + 1.8, pos=(26.0, 0, 11.6), rot=(0, -96, 0), ease='io')
    for i, lg in enumerate(b['legs']):
        z = S.nodes[lg].rot[2]
        S.move(lg, t + 1.8, t + 2.1, rot=(0, 0, z * 2.0), ease='out')
    S.move(b['gun'], t + 2.0, t + 2.4, pos=(0, 1.0, 0.2), ease='out')
    F.dust((26.0, 0, 11.6), t + 1.85, n=4, size=0.6, reach=1.0)
    S.wait(2.8)
    S.end(track((30.8, 1.6, 6.4), (31.0, 0.6, 11.4), (29.6, 1.4, 6.8), (26.0, 0.6, 11.6)), fov=44)

    t = S.begin('Q15d', SET, 'Beat 2: the bot opens fire. The Outlaws duck behind the old pillars. The Tinkerer steps out, rifle braced, firing bursts while strafing; a shot hits the shoulder shield and they duck back.', SKY)
    for i in range(8):
        F.bolt((25.4, 1.0, 11.7), (11.2 + (i % 3) * 0.2, 1.3, 17.2 + (i % 4) * 1.2), t + 0.1 + i * 0.18, mat='beam', hit_mats=('beam', 'stone'))
    for i, o in enumerate(B['outlaws15']):
        S.move(o.g, t + 0.3, t + 0.9, pos=(8.2 - 0.6 * i, 0, 19.6 + (i - 1) * 2.4), ease='out')
    S.move(k.body, t + 1.2, t + 1.5, pos=(0, 0, 0))
    S.move(k.g, t + 1.4, t + 3.4, pos=(36.0, 0, 9.6), ease='io')
    for i in range(3):
        for j in range(3):
            F.bolt((34.6, 1.45, 9.8 + i * 0.8), (11.0, 1.4, 18.0 + i), t + 1.7 + i * 0.6 + j * 0.1, mat='tele', life=0.2, hit_mats=('tele', 'stone'))
    F.bolt((11.6, 1.6, 18.6), (36.4, 1.7, 10.2), t + 3.6, mat='holo', hit=False)
    F.sparks((36.4, 1.7, 10.2), t + 3.76, n=8, reach=1.2, mats=('crimson2', 'boom'))
    S.move(k.g, t + 3.8, t + 4.3, pos=(36.0, 0, 14.0), ease='out')
    S.move(k.body, t + 4.1, t + 4.4, pos=(0, -0.45, 0))
    S.wait(4.6)
    S.end(track((40.0, 2.2, 4.0), (30.0, 1.0, 13.0), (41.0, 2.2, 5.0), (33.0, 1.0, 12.0)), fov=50)

    t = S.begin('Q15e', SET, 'Beat 3, insert: the Heat gauge climbs toward the top, and the Tinkerer stops just short of overheating. The bot starts shaking; its vents glow red.', SKY)
    with S.under(k.rifle):
        S.box('gauge', (0.09, 0.0, 0.0), (0.02, 0.1, 0.62), 'hulla')
        heat = S.box('heat', (0.1, 0.0, -0.3), (0.02, 0.08, 0.02), 'tele')
        S.box('limit', (0.1, 0.0, 0.25), (0.025, 0.11, 0.02), 'beam')
    S.move(heat, t + 0.1, t + 1.4, pos=(0.1, 0.0, -0.02), scl=(0.02, 0.08, 0.54), ease='out')
    S.wait(1.6)
    S.end(still(*near(S, k.rifle, t + 1.0, (0.1, 0.0, 0.0), (0.2, 0.4, 1.35))), fov=24)
    t = S.begin('Q15f', SET, 'The Tinkerer, pleased; the bot rattles behind them.', SKY)
    say(S, 'ASHCLOAK TINKERER', 'Unlike my colleagues, this weapon understands restraint.', t + 0.2)
    S.appear(b['hot'], t + 2.6, 0.3, scl=S.nodes[b['hot']].scl)
    for i in range(10):
        S.key(b['shell'], t + 2.4 + i * 0.12, rot=(0, (6 if i % 2 else -6), (5 if i % 2 else -5)), ease='lin')
    S.key(b['shell'], t + 3.8, rot=(0, 0, 0), ease='lin')
    say(S, 'ASHCLOAK TINKERER', 'Present company excluded.', t + 3.3)
    S.wait(4.8)
    S.end(still((38.4, 1.45, 12.4), (31.0, 0.8, 12.6)), fov=42)
    freeze(S, 'Q15g', 'FREEZE FRAME on the Tinkerer.', 'THE TINKERER', 'Making problems that solve other problems.',
           ((33.0, 1.3, 12.6), (35.9, 1.0, 14.0)), fov=36)

    t = S.begin('Q15h', SET, 'Beat 4, over the shoulder: another burst. Before it lands, a glowing geometric pattern forms beneath the bot. The bot looks down.', SKY)
    S.move(k.body, t, t + 0.3, pos=(0, 0, 0))
    S.move(k.g, t + 0.2, t + 0.9, pos=(36.0, 0, 10.2))
    for j in range(3):
        F.bolt((34.6, 1.45, 10.4), (11.0, 1.4, 19.0), t + 1.0 + j * 0.12, mat='tele', life=0.25, hit_mats=('tele', 'stone'))
    lands = T.circle((26.0, 0, 11.6), 2.8, t + 1.2, 2.4, fill='weave', edge='indigo2')
    S.move(b['shell'], t + 2.0, t + 2.4, rot=(30, 0, 0))
    say(S, 'COMBAT BOT', 'Unfavorable geometry detected.', t + 1.9, 1.6)
    S.move(k.g, lands - 0.5, lands - 0.1, pos=(39.6, 0, 9.0), rot=(0, -90, -30), ease='out')
    S.wait(lands - t)
    S.end(track((38.4, 2.0, 8.0), (26.0, 0.4, 11.6), (38.8, 2.2, 7.4), (26.0, 0.4, 11.6)), fov=40)
    t = S.begin('Q15i', SET, 'The formation lands and blows the bot apart. One leg lands beside the Tinkerer.', SKY)
    S.vanish(b['g'], t, 0.03)
    col = S.cyl('weavepillar', (26.0, 3.0, 11.6), 5.4, 6.0, 'weave')
    S.hide(col)
    S.pop(col, t, 0.1, 0.15, 0.4, scl=S.nodes[col].scl)
    F.sparks((26.0, 1.0, 11.6), t, n=14, reach=4.0, mats=('weave', 'white', 'indigo2'))
    F.debris((26.0, 0.8, 11.6), t, n=7, reach=5.0, mats=('plate', 'steel'), size=0.35)
    leg = S.box('looseleg', (26.0, 1.0, 11.6), (0.08, 0.6, 0.08), 'steel')
    S.hide(leg)
    S.move(leg, t, t + 0.001, scl=(0.08, 0.6, 0.08), ease='lin')
    S.key(leg, t + 0.6, pos=(33.0, 4.0, 10.0), rot=(300, 0, 200), ease='out')
    S.key(leg, t + 1.2, pos=(38.8, 0.1, 9.4), rot=(90, 0, 360), ease='in')
    say(S, 'COMBAT BOT', 'Warranty void.', t + 1.8, 1.4)
    S.wait(3.4)
    S.end(still((42.6, 0.6, 6.4), (37.0, 0.5, 10.0)), fov=44)


# ---- Scene 16: Weaver vs. Shade ---------------------------------------------------------
def scene16(S, B, F, T):
    w, s = B['weav'], B['shade']
    t = S.begin('Q16a', SET, 'Extreme close-up: glowing strands coil around an Outlaw Weaver\'s fingers. They draw a circle in the air.', SKY)
    S.note('SCENE 16: WEAVER VS. SHADE', 2.4, at=t)
    S.move(w.armR, t, t + 0.4, rot=(-100, 0, 0))
    with S.under(w.armR):
        with S.group('strands', (0, -0.78, 0.04)) as sg:
            for i in range(6):
                a = 2 * math.pi * i / 6
                S.sph('strand', (0.16 * math.cos(a), 0.16 * math.sin(a), 0), 0.05, 'weave')
    S.move(sg, t, t + 2.0, rot=(0, 0, 540), ease='lin')
    ring = []
    hand = at(w.pos, w.yaw, 0.8, 0.36, 1.5)
    for i in range(12):
        a = 2 * math.pi * i / 12
        n = S.sph('stroke', (hand[0], hand[1] + 0.35 * math.sin(a), hand[2] + 0.35 * math.cos(a)), 0.07, 'weave')
        S.hide(n)
        S.pop(n, t + 0.6 + i * 0.08, 0.05, 1.2 - i * 0.08, 0.2, scl=0.07)
        ring.append(n)
    S.wait(2.2)
    S.end(still(*near(S, w.armR, t + 1.0, (0, -0.78, 0.04), (0.9, 0.12, -1.2))), fov=30)
    t = S.begin('Q16b', SET, 'Overhead: a formation appears beneath three Ashcloak soldiers. The Weaver spreads their hands; it grows. The soldiers try to escape. It lands.', SKY)
    S.move(w.armL, t, t + 0.4, rot=(-100, 0, 0))
    S.move(w.armR, t + 1.0, t + 1.6, rot=(-100, 60, 0))
    S.move(w.armL, t + 1.0, t + 1.6, rot=(-100, -60, 0))
    lands = T.circle((14.6, 0, 35.3), 3.6, t + 0.3, 1.0, fill='weave', edge='indigo2', linger=0.0)
    lands = T.circle((14.6, 0, 35.3), 5.4, lands, 2.4, fill='weave', edge='indigo2')
    say(S, 'ASHCLOAK SOLDIER', 'Is that ours?', t + 0.8)
    say(S, 'ASHCLOAK SOLDIER #2', "It's never ours!", t + 2.4)
    for i, sq in enumerate(B['trio16']):
        p = S.nodes[sq.g].pos
        S.move(sq.g, t + 2.4, lands, pos=(p[0] + 2.6 + i, 0, p[2] + (i - 1) * 2.0), rot=(0, 90, 0), ease='in')
        S.move(sq.g, lands, lands + 0.7, pos=(p[0] + 5 + i * 1.5, 0.2, p[2] + (i - 1) * 4.0), rot=(0, 90, 85), ease='out')
    col = S.cyl('engulf', (14.6, 2.5, 35.3), 11.0, 5.0, 'weave')
    S.hide(col)
    S.pop(col, lands, 0.12, 0.2, 0.5, scl=S.nodes[col].scl)
    F.sparks((14.6, 1.0, 35.3), lands, n=16, reach=6.0, mats=('weave', 'white'))
    S.wait(lands - t + 1.0)
    S.end(track((8.0, 22.0, 30.0), (12.0, 0.0, 35.0), (9.0, 20.0, 31.0), (13.6, 0.0, 35.3)), fov=46, roll=(0, -10))
    freeze(S, 'Q16c', 'FREEZE FRAME on the Weaver.', 'THE WEAVER', 'Weaponized finger painting.',
           (at(w.pos, w.yaw, 2.6, 1.0, 1.7), at(w.pos, w.yaw, 0.0, 0.0, 1.5)), fov=36)

    # beat 1: the ambush
    t = S.begin('Q16d', SET, 'Beat 1, rack focus: the Weaver in the foreground; behind them a translucent silhouette becomes an Ashcloak Shade in a low crouch. Right claw, left claw, right claw.', SKY)
    S.move(w.armR, t, t + 0.4, rot=(0, 0, 0))
    S.move(w.armL, t, t + 0.4, rot=(0, 0, 0))
    S.nodes[s.body].pos = (0.0, -0.5, 0.0)
    S.move(s.g, t + 0.6, t + 0.7, scl=(0.3, 0.3, 0.3), ease='lin')                # the shimmer
    S.key(s.g, t + 0.9, scl=(0.0, 0.0, 0.0), ease='lin')
    S.key(s.g, t + 1.1, scl=(1.0, 1.0, 1.0), ease='out')
    S.move(s.body, t + 1.4, t + 1.6, pos=(0, 0, 0))
    with S.under(w.body):
        shield = S.sph('shield', (0, 1.0, 0), 2.2, 'weave')
    S.hide(shield)
    S.move(s.armR, t + 1.7, t + 1.85, rot=(-100, -40, 0), ease='in')            # one: the back, on the shield
    S.pop(shield, t + 1.85, 0.05, 0.08, 0.2, scl=2.2)
    F.sparks(at(w.pos, w.yaw, -0.6, 0, 1.4), t + 1.85, n=8, reach=1.2, mats=('weave', 'white'))
    S.move(w.g, t + 1.9, t + 2.3, rot=(0, -100, 0))                                # the Weaver turns
    S.move(s.armL, t + 2.1, t + 2.25, rot=(-100, 40, 0), ease='in')              # two: avoided
    S.move(w.body, t + 2.15, t + 2.35, rot=(-12, 0, 0))
    S.key(w.body, t + 2.6, rot=(0, 0, 0))
    S.move(s.armR, t + 2.5, t + 2.65, rot=(-80, 30, 0), ease='in')               # three: the flank
    S.move(w.g, t + 2.65, t + 3.1, pos=(-3.0, 0, 36.0), ease='out')
    S.wait(3.4)
    S.end(still(at(w.pos, w.yaw, 2.4, 0.9, 1.6), at(w.pos, w.yaw, -2.0, 0.0, 1.0)), fov=(38, 42))

    # beat 2: create distance
    t = S.begin('Q16e', SET, 'Beat 2: the Weaver dashes back, the Shade pursues. A rectangle drawn across the ground between them; the Shade cuts round a pillar and the spell hits empty ground.', SKY)
    S.move(w.g, t, t + 0.4, pos=(3.0, 0, 38.0), ease='out')
    S.move(s.g, t + 0.2, t + 1.2, pos=(-1.0, 0, 37.2), rot=(0, 60, 0), ease='lin')
    S.move(w.armR, t + 0.5, t + 0.8, rot=(-90, 0, 0))
    lands = T.rect((0.6, 0, 38.0), -100, 10.0, 3.0, t + 0.8, 1.2, fill='weave', edge='indigo2')
    S.move(s.g, t + 1.3, t + 2.3, pos=(-2.6, 0, 44.0), rot=(0, 20, 0), ease='io')
    S.key(s.g, t + 2.9, pos=(1.6, 0, 46.6), rot=(0, 90, 0), ease='io')
    slab = S.box('weaveslab', (-4.2, 1.0, 37.0), (10.0, 2.0, 3.0), 'weave', rot=(0, -100, 0))
    S.hide(slab)
    S.pop(slab, lands, 0.08, 0.12, 0.35, scl=S.nodes[slab].scl)
    F.dust((-4.2, 0, 37.0), lands, n=6, size=1.0)
    S.wait(3.0)
    S.end(track((8.0, 4.0, 30.0), (0.0, 0.5, 40.0), (8.0, 4.6, 31.0), (-1.0, 0.5, 41.0)), fov=50)
    t = S.begin('Q16f', SET, 'The Weaver loses patience. The Shade obliges, crouches and vanishes.', SKY)
    say(S, 'OUTLAW WEAVER', 'Would you quit moving for FIVE SECONDS?!', t + 0.2)
    say(S, 'ASHCLOAK SHADE', 'Certainly.', t + 3.4)
    S.move(s.body, t + 4.0, t + 4.3, pos=(0, -0.55, 0))
    S.move(s.g, t + 4.4, t + 4.5, scl=(0.4, 0.4, 0.4), ease='lin')
    S.key(s.g, t + 4.6, scl=(1.0, 1.0, 1.0), ease='lin')
    S.key(s.g, t + 4.8, scl=(0.0, 0.0, 0.0), ease='lin')
    say(S, 'OUTLAW WEAVER', "That's worse!", t + 5.0)
    S.wait(6.4)
    eyes = S.box('shadeeyes', wpos(S, s.head, t + 4.3, (0, -0.1, 0.2)), (0.24, 0.05, 0.03), 'crimson2', rot=(0, 90, 0))
    S.hide(eyes)
    S.end(still((9.0, 1.7, 42.0), (3.0, 1.2, 41.4)), fov=46)
    S.appear(eyes, S.now + 0.1, 0.3)                                                # only the eyes are left
    S.vanish(eyes, S.now + 2.2, 0.2)
    freeze(S, 'Q16g', 'FREEZE FRAME on the place the Shade was: two red eyes, then nothing.', 'THE SHADE', 'Privacy is a privilege.',
           ((3.6, 1.3, 45.4), (1.6, 1.2, 46.6)), fov=34)

    # beat 3: the second ambush, on a slow 180-degree orbit
    t = S.begin('Q16h', SET, 'Beat 3, a slow 180-degree orbit: the Weaver turns, searching. Dust shifts behind them; a faint outline; the Shade lunges with both claws. The Weaver dashes clear; one claw clips the shield.', SKY)
    S.move(w.g, t, t + 3.0, rot=(0, 20, 0), ease='io')
    F.dust((1.2, 0, 40.6), t + 2.6, n=4, size=0.6, reach=0.8)
    S.move(s.g, t + 2.9, t + 2.91, pos=(1.4, 0, 40.6), rot=(0, 0, 0), ease='lin')
    S.key(s.g, t + 3.2, scl=(0.3, 0.3, 0.3), ease='lin')
    S.key(s.g, t + 3.4, scl=(1.0, 1.0, 1.0), ease='out')
    S.move(s.body, t + 3.2, t + 3.4, pos=(0, 0, 0))
    S.move(s.armR, t + 3.5, t + 3.7, rot=(-100, -20, 0), ease='in')
    S.move(s.armL, t + 3.5, t + 3.7, rot=(-100, 20, 0), ease='in')
    S.move(s.g, t + 3.4, t + 3.75, pos=(2.4, 0.6, 37.6), ease='out')
    S.key(s.g, t + 3.9, pos=(2.6, 0, 37.0), ease='in')
    S.move(w.g, t + 3.6, t + 3.95, pos=(0.0, 0, 33.4), ease='out')
    S.pop(shield, t + 3.75, 0.05, 0.06, 0.2, scl=2.2)
    F.sparks((2.0, 1.2, 36.0), t + 3.75, n=6, reach=1.0, mats=('weave', 'white'))
    S.wait(4.6)
    S.end(track((7.0, 1.8, 38.0), (3.0, 1.2, 38.0), (7.0, 2.4, 38.0), (2.0, 1.2, 36.0)), fov=44, orbit=180)

    # beat 4: area control
    t = S.begin('Q16i', SET, 'Beat 4: the Weaver draws a circle over where they stood and releases it as they retreat. The Shade lands in its centre and dashes straight out; the Weaver runs for their allies.', SKY)
    S.move(w.armR, t, t + 0.3, rot=(-90, 0, 0))
    lands = T.circle((2.2, 0, 37.2), 3.2, t + 0.3, 1.6, fill='weave', edge='indigo2')
    S.move(w.g, t + 0.4, t + 2.6, pos=(-7.0, 0, 30.0), rot=(0, -120, 0), ease='io')
    S.move(s.g, t + 0.6, t + 0.9, pos=(2.2, 0, 37.2), ease='in')
    S.move(s.g, lands - 0.4, lands - 0.15, pos=(7.0, 0, 39.8), ease='out')
    eng = S.cyl('engulf2', (2.2, 2.0, 37.2), 6.4, 4.0, 'weave')
    S.hide(eng)
    S.pop(eng, lands, 0.1, 0.12, 0.4, scl=S.nodes[eng].scl)
    S.wait(lands - t + 0.8)
    S.end(track((-6.0, 6.0, 44.0), (1.0, 0.5, 36.0), (-8.0, 6.4, 43.0), (0.0, 0.5, 35.0)), fov=48)

    # beat 5: an unexpected participant
    t = S.begin('Q16j', SET, 'Beat 5: the Shade pursues. The ground trembles; both stop. A large orange cone appears beneath them. They look at each other.', SKY)
    S.move(s.g, t, t + 1.4, pos=(-3.4, 0, 33.6), rot=(0, -120, 0), ease='io')
    S.move(w.g, t + 0.6, t + 1.2, rot=(0, 60, 0))
    lands = T.cone((10.0, 0, 46.0), -125, 15.0, 70, t + 1.8, 4.2)
    say(S, 'OUTLAW WEAVER', 'Yours?', t + 3.0)
    say(S, 'ASHCLOAK SHADE', 'No.', t + 4.4)
    S.move(w.g, lands - 0.6, lands - 0.2, pos=(-10.6, 0, 26.4), ease='out')
    S.move(s.g, lands - 0.6, lands - 0.2, pos=(4.0, 0, 28.0), rot=(0, 150, 0), ease='out')
    S.note('SOUND: the ground hums', 2.0, at=t + 1.4)
    S.wait(lands - t - 0.2)
    S.end(still((-10.0, 2.4, 40.0), (-5.0, 0.6, 32.0)), fov=48, shake=0.06)
    t = S.begin('Q16k', SET, 'A massive mechanical blade sweeps through and destroys the pillar between them. Low angle: a Warden Pruner steps through the rubble. The music cuts out.', SKY)
    P = B['pruners'][0]
    S.appear(P['g'], t - 0.25, 0.01, scl=S.nodes[P['g']].scl)
    S.move(P['g'], t - 0.2, t, pos=(9.0, 0, 48.0), ease='out')
    S.move(P['blade'], t, t + 0.35, rot=(-90, -110, 0), ease='in')
    S.vanish(B['pillar'], t + 0.3, 0.05)
    for i, n in enumerate(B['pillarBits']):
        S.appear(n, t + 0.3, 0.02, scl=(1.6, 1.3, 1.6))
        S.move(n, t + 0.33, t + 1.2, pos=(-3.0 - i * 1.2, 0.6, 42.0 - i * 1.4), rot=(80, 30 * i, 60), ease='out')
    F.debris((0.0, 2.0, 44.0), t + 0.3, n=8, reach=6.0, mats=('stone', 'stone2'), size=0.6)
    F.dust((0.0, 0, 44.0), t + 0.4, n=8, size=1.6, reach=3.4)
    S.move(P['g'], t + 1.4, t + 3.4, pos=(4.0, 0, 46.6), ease='io')
    S.note('MUSIC: cuts out', 2.0, at=t + 1.2)
    S.wait(4.0)
    S.end(track((-1.0, 0.4, 37.0), (3.0, 3.0, 45.0), (-1.4, 0.3, 36.6), (5.0, 4.2, 47.0)), fov=(46, 52))


# ---- Scene 17: Routine Maintenance ------------------------------------------------------
def scene17(S, B, F, T):
    t = S.begin('R17a', SET, 'Extreme wide: stone panels part across the valley. Mechanical limbs rise out of the earth: Warden Mowers, Pruners and Sprinklers. Their eyes light one after another.', SKY)
    S.note('ACT IV: THE GARDEN FIGHTS BACK. SCENE 17: ROUTINE MAINTENANCE', 3.0, at=t)
    for i, n in enumerate(B['panels']):
        p = S.nodes[n].pos
        S.move(n, t + 0.2 + i * 0.1, t + 0.9 + i * 0.1, pos=(p[0] + 2.4, p[1], p[2]), ease='out')
    machines = [m['g'] for m in B['mowers']] + [m['g'] for m in B['pruners'][1:]] + [m['g'] for m in B['sprinklers']]
    for i, g in enumerate(machines):
        p = S.nodes[g].pos
        S.appear(g, t + 0.45 + i * 0.15, 0.01, scl=S.nodes[g].scl)
        S.move(g, t + 0.5 + i * 0.15, t + 2.2 + i * 0.15, pos=(p[0], 0.0, p[2]), ease='out')
        F.dust((p[0], 0, p[2]), t + 0.6 + i * 0.15, n=3, size=1.0, reach=1.4)
    eyes = [m['eye'] for m in B['mowers']] + [m['eye'] for m in B['pruners'][1:]] + [m['eye'] for m in B['sprinklers']]
    for i, e in enumerate(eyes):
        sc = S.nodes[e].scl
        S.move(e, t + 2.6 + i * 0.12, t + 2.7 + i * 0.12, scl=(sc[0] * 1.8, sc[1] * 2.2, sc[2]), ease='out')
        S.key(e, t + 2.9 + i * 0.12, scl=sc, ease='in')
    say(S, 'WARDEN SYSTEMS', 'Unauthorized organisms detected.', t + 4.2)
    S.wait(6.4)
    S.end(track((30.0, 26.0, -50.0), (0.0, 0.0, 6.0), (36.0, 22.0, -46.0), (2.0, 0.0, 2.0)), fov=50)

    t = S.begin('R17b', SET, 'An Ashcloak formation turns to the machines; the front rank raises weapons. Four Mowers lower their chassis, and long telegraphs appear in parallel lanes.', SKY)
    A = B['formation17']
    for i, sq in enumerate(A):
        S.move(sq.g, t + 0.1 * (i % 4), t + 0.8, rot=(0, -90, 0))
        if i < 4:
            S.move(sq.armR, t + 0.8, t + 1.1, rot=(-90, 0, 0))
    for i, m in enumerate(B['mowers']):
        S.move(m['chassis'], t + 1.0, t + 1.4, pos=(0, -0.25, 0), ease='out')
    lanes = [T.rect((-4.0, 0, -22.0 + i * 2.8), 90, 34.0, 2.4, t + 1.4, 1.8) for i in range(4)]
    S.wait(3.4)
    S.end(still((-16.0, 1.6, -24.0), (10.0, 0.8, -18.0)), fov=48)

    t = S.begin('R17c', SET, 'Top-down: the Mowers charge. Most soldiers step out of the lanes; one keeps firing to the last moment and is sent tumbling into the supplies.', SKY)
    for i, m in enumerate(B['mowers']):
        S.move(m['g'], t, t + 1.4, pos=(30.0, 0, -22.0 + i * 2.8), ease='in')
    for i, sq in enumerate(A):
        p = S.nodes[sq.g].local_at(t)[0]
        if i != 1:
            S.move(sq.g, t + 0.2, t + 0.8, pos=(p[0] + 1.0, 0, p[2] + (1.4 if i % 4 in (0, 2) else -1.4)), ease='out')
    hero = A[1]
    for k in range(4):
        F.bolt((25.6, 1.5, -18.8), (12.0 + 3 * k, 0.9, -19.2), t + 0.1 + k * 0.2, mat='beam', hit_mats=('steel', 'boom'))
    S.move(hero.g, t + 1.3, t + 1.9, pos=(27.0, 1.8, -23.0), rot=(0, 0, 110), ease='out')
    S.key(hero.g, t + 2.4, pos=(25.4, 0.7, -25.6), rot=(0, 0, 200), ease='in')
    F.sparks((26.0, 1.2, -18.8), t + 1.3, n=10, reach=1.8, mats=('crimson2', 'boom'))
    S.wait(2.6)
    S.end(still((18.0, 30.0, -19.0), (18.0, 0.0, -18.6)), fov=44)

    t = S.begin('R17d', SET, 'A second soldier watches. The Mower turns toward him. He sprints.', SKY)
    two = A[5]
    say(S, 'ASHCLOAK SOLDIER', 'Did we just lose a man to a lawnmower?', t + 0.2)
    mw = B['mowers'][1]
    S.move(mw['g'], t + 3.2, t + 4.0, rot=(0, 30, 0), ease='io')
    say(S, 'WARDEN MOWER', 'Additional obstruction identified.', t + 4.1)
    say(S, 'ASHCLOAK SOLDIER', 'Oh, come on!', t + 5.8, 1.2)
    S.move(two.g, t + 6.2, t + 7.4, pos=(40.0, 0, -12.0), rot=(0, 60, 0), ease='in')
    S.move(mw['g'], t + 6.4, t + 7.8, pos=(38.0, 0, -14.0), ease='in')
    S.wait(7.8)
    S.end(still((24.6, 1.6, -21.6), (28.6, 1.5, -20.2)), fov=40)

    t = S.begin('R17e', SET, 'Crane shot: both sides abandon their positions. Sprinklers set slow-filling circles round the retreating troops; Pruners sweep between them. The battle dissolves into chaos.', SKY)
    for i, sp in enumerate(B['sprinklers']):
        p = S.nodes[sp['g']].pos
        for k in range(2):
            c = (p[0] + 5 * math.cos(i + k * 2.4), 0, p[2] + 5 * math.sin(i + k * 2.4))
            T.circle(c, 3.4, t + 0.4 + i * 0.4 + k * 1.1, 3.0, linger=0.1)
    for i, pr in enumerate(B['pruners'][1:]):
        p = S.nodes[pr['g']].pos
        T.cone((p[0], 0, p[2]), S.nodes[pr['g']].rot[1], 6.0, 140, t + 1.0 + i * 0.7, 1.4)
        S.move(pr['blade'], t + 2.3 + i * 0.7, t + 2.6 + i * 0.7, rot=(-90, -120, 0), ease='in')
    for i, o in enumerate(B['outlaws17']):
        p = S.nodes[o.g].pos
        S.move(o.g, t, t + 6.0, pos=(p[0] - 22.0, 0, p[2] - 6.0), rot=(0, -100, 0), ease='lin')
    for i, sq in enumerate(B['formation17']):
        p = S.nodes[sq.g].local_at(t)[0]
        if i not in (1, 5):
            S.move(sq.g, t + 0.2, t + 6.0, pos=(p[0] + 20.0, 0, p[2] + 4.0), rot=(0, 80, 0), ease='lin')
    S.wait(6.4)
    S.end(track((-10.0, 6.0, -40.0), (0.0, 0.0, 0.0), (-24.0, 44.0, -60.0), (2.0, 0.0, 6.0)), fov=52)


# ---- Scene 18: A Temporary Alliance -----------------------------------------------------
def scene18(S, B, F, T):
    v, g, m = B['van'], B['gun'], B['med']
    P = B['pruners'][1]
    # everyone into place off camera
    for n_, p_, r_ in ((g.g, (-9.0, 0, 4.0), (0, 90, 0)), (v.g, (-12.0, 0, 14.0), (0, 180, 0)),
                       (m.g, (-22.0, 0, -6.0), (0, 60, 0)), (P['g'], (-2.0, 0, 6.0), (0, -90, 0))):
        S.move(n_, S.now - 0.01, S.now, pos=p_, rot=r_, ease='lin')
    t = S.begin('R18a', SET, 'Ground-level tracking: the Gunslinger backs through the smoke firing both pistols at a Pruner. It keeps coming. Their shield breaks; they stumble against a column. The Pruner raises its blade; an orange cone fills.', SKY)
    S.note('SCENE 18: A TEMPORARY ALLIANCE', 2.4, at=t)
    S.move(g.armR, t, t + 0.2, rot=(-90, 0, 0))
    S.move(g.armL, t, t + 0.2, rot=(-90, 0, 0))
    S.move(g.g, t, t + 2.6, pos=(-16.2, 0, 6.0), rot=(0, 90, 0), ease='lin')
    for k in range(8):
        F.bolt((-9.8 - 0.8 * k, 1.5, 4.4 + 0.2 * k), (-2.2, 2.6, 6.0), t + 0.15 + k * 0.3, hit_mats=('indigo2', 'steel'))
    S.move(P['g'], t, t + 2.6, pos=(-9.0, 0, 6.0), ease='lin')
    with S.under(g.body):
        bub = S.sph('gshield', (0, 1.0, 0), 1.9, 'holo')
    S.hide(bub)
    S.pop(bub, t + 2.3, 0.05, 0.08, 0.12, scl=1.9)
    F.sparks((-15.0, 1.2, 6.0), t + 2.45, n=12, reach=1.8, mats=('holo', 'white'))
    S.move(g.body, t + 2.6, t + 2.9, rot=(0, 0, 14), pos=(0, -0.2, 0))
    S.move(P['blade'], t + 3.0, t + 3.4, rot=(-170, 0, 0), ease='out')
    lands = T.cone((-9.0, 0, 6.0), -90, 7.0, 70, t + 3.0, 3.1)
    say(S, 'OUTLAW GUNSLINGER', 'I would like to unsubscribe from gardening!', t + 3.1)
    S.wait(lands - t)
    S.end(track((-14.0, 0.4, 1.0), (-11.0, 1.4, 5.4), (-19.0, 0.4, 1.4), (-14.0, 1.8, 6.0)), fov=48)

    # beat 1: the rescue
    t = S.begin('R18b', SET, 'Beat 1: the Pruner swings. A huge sword intercepts the blade. Extreme close-up: metal grinding on metal. The Ashcloak Vanguard stands between them, guard raised.', SKY)
    S.move(v.g, t - 0.6, t, pos=(-13.6, 0, 6.0), rot=(0, 90, 0), ease='out')
    S.move(v.armR, t - 0.4, t, rot=(-150, 0, 20), ease='out')
    S.move(P['blade'], t, t + 0.2, rot=(-120, -30, 0), ease='in')
    for k in range(6):
        F.sparks((-12.4, 2.8, 6.0), t + 0.2 + k * 0.25, n=6, reach=1.2, mats=('boom', 'white', 'tele'), size=0.1, life=0.35)
    S.note('SOUND: metal grinding on metal', 1.8, at=t + 0.2)
    S.wait(1.8)
    S.end(still(*near(S, v.sword, t + 0.3, (0, -1.4, 0), (1.2, 0.3, -1.8))), fov=30, shake=0.04)
    t = S.begin('R18c', SET, 'The Gunslinger looks up at their rescuer.', SKY)
    say(S, 'OUTLAW GUNSLINGER', "Oh, it's you!", t + 0.2)
    say(S, 'ASHCLOAK VANGUARD', 'Unfortunately.', t + 1.85)
    S.wait(3.2)
    S.end(still((-17.4, 0.9, 3.2), (-13.6, 2.0, 6.0)), fov=40)

    # beat 2: take control
    t = S.begin('R18d', SET, 'Beat 2: the Vanguard throws the blade aside and drives the sword into the chassis. Sparks. The Pruner turns on its new attacker, and the Vanguard leads it away, turning its next cone from the wounded fighter.', SKY)
    S.move(v.armR, t, t + 0.3, rot=(-90, 90, 0), ease='out')
    S.move(P['blade'], t, t + 0.3, rot=(-60, 40, 0), ease='out')
    S.move(v.armR, t + 0.4, t + 0.7, rot=(-90, -60, 0), ease='in')
    F.sparks((-10.2, 2.0, 6.0), t + 0.7, n=14, reach=2.4)
    S.move(P['g'], t + 1.0, t + 1.8, rot=(0, -60, 0))
    S.move(v.g, t + 1.0, t + 2.6, pos=(-13.0, 0, 11.0), rot=(0, 120, 0), ease='io')
    S.move(P['g'], t + 2.0, t + 2.8, rot=(0, -30, 0))
    say(S, 'ASHCLOAK VANGUARD', 'Its flank! Move!', t + 2.4)
    say(S, 'OUTLAW GUNSLINGER', 'Look at us! Communicating!', t + 4.0)
    S.wait(6.0)
    S.end(track((-6.0, 1.8, 0.0), (-11.0, 1.4, 6.0), (-5.0, 2.0, 1.0), (-11.0, 1.4, 8.0)), fov=46)

    # beat 3: flanking attack
    t = S.begin('R18e', SET, 'Beat 3: the Gunslinger dashes out of the front, Quick Draw firing while Line Shot charges. The Vanguard guards the first sweep, then steps clear of the follow-up.', SKY)
    S.move(g.body, t, t + 0.2, rot=(0, 0, 0), pos=(0, 0, 0))
    S.move(g.g, t + 0.1, t + 0.4, pos=(-11.0, 0, -1.0), rot=(0, 40, 0), ease='out')
    for k in range(5):
        F.bolt((-10.8, 1.5, -0.6), (-9.0, 2.0, 5.4), t + 0.5 + k * 0.25)
    with S.under(g.guns['L']):
        F.glow_on((0, -0.05, 0.08), t + 0.6, t + 3.9, 0.3, 'indigo2')
    l1 = T.cone((-9.0, 0, 6.0), -30, 6.5, 90, t + 0.4, 1.2)
    S.move(v.armR, t + 0.6, t + 0.9, rot=(-100, 0, 0))
    S.move(P['blade'], l1 - 0.1, l1 + 0.2, rot=(-90, -90, 0), ease='in')
    F.sparks((-11.8, 2.2, 9.6), l1 + 0.15, n=10, reach=1.6)
    l2 = T.cone((-9.0, 0, 6.0), -10, 7.0, 70, l1 + 0.4, 1.0)
    S.move(v.g, l1 + 0.5, l1 + 0.9, pos=(-16.0, 0, 13.4), ease='out')
    S.wait(l2 - t + 0.2)
    S.end(track((-20.0, 3.0, -4.0), (-10.0, 1.2, 6.0), (-21.0, 3.4, -2.0), (-10.0, 1.2, 7.0)), fov=50)
    t = S.begin('R18f', SET, 'Side profile two-shot: the charged shot slams into the machine\'s exposed side. A plate of armor breaks away.', SKY)
    F.beam((-10.6, 1.5, -0.6), (-8.8, 2.4, 5.4), t + 0.2)
    pl = P['plate']
    S.move(pl, t + 0.3, t + 1.0, pos=(2.0, 3.4, 1.4), rot=(80, 40, 60), ease='out')
    S.key(pl, t + 1.6, pos=(2.6, 0.1, 2.0), rot=(90, 40, 90), ease='in')
    F.sparks((-8.8, 2.4, 5.4), t + 0.3, n=12, reach=2.2, mats=('indigo2', 'white', 'boom'))
    S.wait(2.2)
    S.end(still((-2.0, 1.8, -4.0), (-9.6, 1.6, 3.0)), fov=44)

    # beat 4: healer support
    t = S.begin('R18g', SET, 'Beat 4: the Mender arrives and turns both healing cones on the Vanguard and the Gunslinger.', SKY)
    S.move(m.body, t - 1.0, t - 0.8, pos=(0, 0, 0))
    S.move(m.g, t - 0.8, t + 0.8, pos=(-18.0, 0, 3.6), rot=(0, 60, 0), ease='out')
    S.move(m.armL, t + 0.6, t + 1.0, rot=(-90, 0, 0))
    S.move(m.armR, t + 0.6, t + 1.0, rot=(-90, 50, 0))
    T.cone((-18.0, 0, 3.6), 30, 10.5, 30, t + 1.0, 0.5, fill='heal', edge='holo', linger=5.0)
    T.cone((-18.0, 0, 3.6), 110, 8.0, 30, t + 1.1, 0.5, fill='heal', edge='holo', linger=5.0)
    F.motes((-17.6, 1.0, 4.0), (-16.0, 0.8, 13.0), t + 1.5, t + 6.0, n=10)
    F.motes((-17.6, 1.0, 4.0), (-11.0, 0.8, -1.0), t + 1.5, t + 6.0, n=10)
    S.move(v.head, t + 1.8, t + 2.2, rot=(0, -60, 0))
    say(S, 'ASHCLOAK VANGUARD', 'I did not request Outlaw medical assistance.', t + 2.2)
    say(S, 'OUTLAW MENDER', "And I didn't request an Ashcloak patient. We're all disappointed.", t + 5.4)
    S.move(v.head, t + 5.4, t + 5.8, rot=(0, 0, 0))
    S.wait(10.0)
    S.end(still((-8.0, 2.4, -8.0), (-15.0, 1.0, 6.0)), fov=48)

    # beat 5: the finisher
    t = S.begin('R18h', SET, 'Beat 5: the Pruner raises its blade again. The Vanguard steps out of the telegraph and swings into it during the recovery; the Gunslinger follows with a volley. The Pruner collapses.', SKY)
    S.move(P['blade'], t, t + 0.4, rot=(-170, 0, 0))
    S.move(m.armL, t, t + 0.4, rot=(0, 0, 0))
    S.move(m.armR, t, t + 0.4, rot=(0, 0, 0))
    l3 = T.cone((-9.0, 0, 6.0), -20, 6.5, 80, t + 0.2, 1.2)
    S.move(v.g, l3 - 0.4, l3 - 0.1, pos=(-14.6, 0, 9.0), ease='out')
    S.move(P['blade'], l3 - 0.1, l3 + 0.2, rot=(-60, -60, 0), ease='in')
    S.move(v.armR, l3 + 0.3, l3 + 0.6, rot=(-170, 20, 0))
    S.move(v.armR, l3 + 0.7, l3 + 0.95, rot=(-30, -20, 0), ease='in')
    F.sparks((-10.0, 2.0, 7.0), l3 + 0.95, n=16, reach=2.6)
    for k in range(6):
        F.bolt((-10.8, 1.5, -0.6), (-9.0, 2.2, 5.6), l3 + 1.0 + k * 0.15)
    S.move(P['frame'], l3 + 1.6, l3 + 2.6, rot=(0, 0, 80), ease='in')
    S.move(P['g'], l3 + 1.6, l3 + 2.6, pos=(-8.2, 0, 6.0), ease='in')
    F.dust((-6.6, 0, 6.0), l3 + 2.6, n=8, size=1.4, reach=3.0)
    S.wait(l3 - t + 3.0)
    S.end(track((-4.0, 1.2, -2.0), (-10.0, 1.6, 6.0), (-3.0, 1.0, -1.0), (-8.0, 1.0, 6.0)), fov=50)
    t = S.begin('R18i', SET, 'Its optical array flickers, and goes out.', SKY)
    eye = P['eye']
    sc = S.nodes[eye].scl
    say(S, 'WARDEN PRUNER', 'Maintenance... incomplete.', t + 0.3)
    for k in range(4):
        S.key(eye, t + 0.6 + k * 0.3, scl=(sc[0], sc[1] * (0.2 if k % 2 == 0 else 1.0), sc[2]), ease='lin')
    S.key(eye, t + 2.6, scl=(0, 0, 0), ease='in')
    S.wait(3.2)
    S.end(still(wpos(S, P['head'], t + 1.0, (0.4, 0.5, 2.4)), wpos(S, P['head'], t + 1.0, (0, 0.02, 0.46))), fov=32)
    t = S.begin('R18j', SET, 'The Gunslinger offers a fist bump. The Vanguard stares at it, then walks past.', SKY)
    S.move(g.g, t, t + 0.8, pos=(-13.4, 0, 3.0), rot=(0, 20, 0))
    S.move(g.armR, t + 0.8, t + 1.1, rot=(-80, -20, 0))
    S.move(v.g, t, t + 0.8, pos=(-13.6, 0, 6.0), rot=(0, 180, 0))
    S.move(v.head, t + 1.2, t + 1.5, rot=(30, 0, 0))
    say(S, 'OUTLAW GUNSLINGER', 'Best friends?', t + 1.4)
    say(S, 'ASHCLOAK VANGUARD', 'Temporary ceasefire.', t + 2.8)
    say(S, 'OUTLAW GUNSLINGER', 'Best enemies.', t + 4.6)
    S.move(v.head, t + 4.2, t + 4.5, rot=(0, 0, 0))
    S.move(v.g, t + 5.2, t + 7.2, pos=(-11.0, 0, 0.0), rot=(0, 150, 0), ease='io')
    S.move(g.armR, t + 5.6, t + 6.0, rot=(0, 0, 0))
    S.wait(7.4)
    S.end(still((-9.4, 1.5, 0.6), (-13.5, 1.4, 4.4)), fov=40)


# ---- Scene 19: The Groundskeeper ------------------------------------------------------
def scene19(S, B, F, T):
    v, g, m = B['van'], B['gun'], B['med']
    K, P = B['keeper'], B['pruners'][1]
    t = S.begin('R19a', SET, 'Low-angle reveal: a large Warden Groundskeeper emerges behind a ruined arch. A repair arm unfolds; repair energy streams into the downed Pruner, which twitches.', SKY)
    S.note('SCENE 19: THE GROUNDSKEEPER', 2.4, at=t)
    S.appear(K['g'], t - 0.05, 0.01, scl=S.nodes[K['g']].scl)
    S.move(K['g'], t, t + 2.2, pos=(1.0, 0, 24.0), ease='out')
    F.dust((1.0, 0, 24.0), t + 0.4, n=8, size=2.0, reach=4.0)
    S.move(K['repair'], t + 2.4, t + 3.2, rot=(108, 0, 0), ease='out')        # unfolds toward the downed Pruner
    tip = wpos(S, K['repair'], t + 3.3, (0, 1.3, 0))
    rb = beam_between(S, tip, (-7.6, 1.2, 6.0), 'heal', 0.35)
    S.hide(rb)
    S.appear(rb, t + 3.4, 0.2, scl=S.nodes[rb].scl)
    F.motes(tip, (-7.6, 1.2, 6.0), t + 3.5, t + 8.0, n=14)
    for k in range(6):
        S.key(P['frame'], t + 4.0 + k * 0.25, rot=(0, 0, 80 - (6 if k % 2 == 0 else 0)), ease='lin')
    say(S, 'WARDEN GROUNDSKEEPER', 'Damaged garden equipment detected.', t + 3.6)
    say(S, 'WARDEN GROUNDSKEEPER', 'Restoring functionality.', t + 5.8)
    say(S, 'OUTLAW GUNSLINGER', 'No! We just killed that!', t + 7.6)
    S.wait(10.0)
    S.end(track((-4.0, 0.4, 6.0), (1.0, 6.0, 22.0), (-3.0, 0.3, 4.0), (0.0, 7.0, 22.0)), fov=(50, 56))

    # beat 1: interrupt armor
    t = S.begin('R19b', SET, 'Beat 1: the channel begins; one interrupt armor pip appears over the machine. The Vanguard steps in front, guard up. The Mender fires an interrupt; the pip shatters. The channel goes on.', SKY)
    pip = S.box('pip', (1.0, 10.0, 23.0), (0.9, 0.9, 0.2), 'boom', rot=(0, 0, 45))
    plate = S.label('plate', (1.0, 11.8, 22.9), 'GROUNDSKEEPER - ELITE WARDEN', 1.0, (255, 230, 180))
    S.hide(plate)
    S.appear(plate, t + 0.3, 0.2, scl=1.0)
    tag = S.label('status', (1.0, 11.0, 22.9), 'ARMOR ACTIVE - REPAIR CAST', 0.8, (255, 200, 120))
    S.hide(pip)
    S.hide(tag)
    S.appear(pip, t + 0.3, 0.2, scl=(0.9, 0.9, 0.2))
    S.appear(tag, t + 0.3, 0.2, scl=1.0)
    S.move(v.g, t + 0.3, t + 1.6, pos=(-3.0, 0, 13.0), rot=(0, 0, 0), ease='io')
    S.move(v.armR, t + 1.4, t + 1.7, rot=(-100, 0, 0))
    S.move(m.g, t, t + 1.0, pos=(-12.0, 0, 8.0), rot=(0, 30, 0))
    S.move(m.armR, t + 1.8, t + 2.0, rot=(-110, 0, 0))
    F.bolt((-11.6, 1.8, 8.6), (1.0, 10.0, 23.0), t + 2.0, mat='heal', life=0.3, hit=False)
    S.vanish(pip, t + 2.3, 0.05)
    S.vanish(tag, t + 2.3, 0.05)
    tag = S.label('status', (1.0, 11.0, 22.9), 'ARMOR BROKEN - STILL CASTING', 0.8, (255, 200, 120))
    S.hide(tag)
    S.appear(tag, t + 2.35, 0.1, scl=1.0)
    F.sparks((1.0, 10.0, 23.0), t + 2.3, n=12, reach=1.8, mats=('boom', 'white'))
    S.wait(3.4)
    S.end(still((-10.0, 3.0, 4.0), (0.0, 7.0, 22.0)), fov=50)

    # beat 2: break the cast
    t = S.begin('R19c', SET, 'Beat 2: the Gunslinger picks Jolt Round from their wheel. Extreme close-up: electricity gathers round the main-hand pistol.', SKY)
    S.move(g.g, t - 0.4, t, pos=(-8.0, 0, 10.0), rot=(0, 30, 0))
    S.move(g.armR, t, t + 0.3, rot=(-100, 0, 0))
    with S.under(g.guns['R']):
        for k in range(6):
            a = 2 * math.pi * k / 6
            n = S.sph('arc', (0.12 * math.cos(a), -0.1 + 0.12 * math.sin(a), 0.1), 0.05, 'holo' if k % 2 else 'white')
            S.hide(n)
            S.pop(n, t + 0.4 + 0.12 * k, 0.04, 0.6, 0.1, scl=0.05)
    S.note('UI: the wheel opens and Jolt Round lights', 1.2, at=t + 0.1)
    S.wait(1.8)
    S.end(still(*near(S, g.guns['R'], t + 0.8, (0, -0.1, 0.1), (0.75, 0.25, -0.6))), fov=28)
    t = S.begin('R19d', SET, 'They fire. The round strikes, the repair beam collapses with a distinct interrupt crack, and the machine is Exposed.', SKY)
    F.bolt((-7.6, 1.6, 10.6), (0.6, 6.0, 22.4), t + 0.1, mat='holo', life=0.25)
    S.vanish(rb, t + 0.4, 0.1)
    S.move(K['repair'], t + 0.5, t + 1.0, rot=(140, 0, 0))
    S.vanish(tag, t + 0.4, 0.05)
    exp = S.label('exposed', (1.0, 11.0, 22.9), 'EXPOSED', 1.2, (255, 120, 90))
    S.hide(exp)
    S.appear(exp, t + 0.5, 0.15, scl=1.0)
    F.sparks((0.6, 6.0, 22.4), t + 0.35, n=14, reach=2.6, mats=('holo', 'white', 'boom'))
    S.note('SOUND: a distinct interrupt impact', 1.0, at=t + 0.35)
    say(S, 'OUTLAW GUNSLINGER', "There! I've professionally inconvenienced it!", t + 1.2)
    S.wait(4.0)
    S.end(still((-12.0, 2.0, 6.0), (0.0, 6.0, 22.0)), fov=44)

    # beat 3: the four-second damage window, cut fast
    t = S.begin('R19e', SET, 'Beat 3, rapid cuts: the Vanguard swings twice into the Exposed machine.', SKY)
    S.move(v.g, t, t + 0.3, pos=(-1.0, 0, 18.4))
    for k in range(2):
        S.move(v.armR, t + 0.2 + k * 0.5, t + 0.4 + k * 0.5, rot=(-90, 90 if k % 2 == 0 else -90, 0), ease='in')
        F.sparks((0.0, 2.6, 21.6), t + 0.4 + k * 0.5, n=10, reach=2.0)
    S.wait(1.2)
    S.end(still((-5.0, 2.4, 15.0), (0.0, 2.6, 21.0)), fov=40, shake=0.06)
    t = S.begin('R19f', SET, 'The Gunslinger alternates Quick Draw and Line Shot; a Tinkerer fires from across the ruins.', SKY)
    for k in range(3):
        F.bolt((-7.6, 1.6, 10.6), (0.0, 4.0, 22.0), t + 0.05 + k * 0.18)
    F.beam((-7.4, 1.6, 10.8), (0.4, 4.6, 22.2), t + 0.6)
    tk = B['tink']
    S.move(tk.g, t - 2.0, t - 0.1, pos=(16.0, 0, 30.0), rot=(0, -120, 0))
    S.move(tk.body, t - 0.2, t - 0.1, pos=(0, 0, 0))
    for k in range(3):
        F.bolt((15.0, 1.5, 29.4), (2.6, 4.0, 23.0), t + 0.3 + k * 0.12, mat='tele', life=0.25)
    S.wait(1.2)
    S.end(still((-11.0, 1.8, 8.0), (0.0, 4.0, 22.0)), fov=46)
    t = S.begin('R19g', SET, 'The Mender turns both emitters on the machine. Its armor fractures; sparks and fragments scatter.', SKY)
    S.move(m.armL, t, t + 0.2, rot=(-100, 0, 0))
    T.cone((-12.0, 0, 8.0), 35, 12.0, 30, t + 0.1, 0.3, fill='boom', edge='tele', linger=0.6)
    F.debris((1.0, 4.0, 22.0), t + 0.5, n=10, reach=6.0, mats=('warden', 'warden2', 'steel'), size=0.6)
    F.sparks((1.0, 4.0, 22.0), t + 0.5, n=16, reach=3.0)
    S.wait(1.4)
    S.end(still((6.0, 1.0, 14.0), (1.0, 4.0, 22.0)), fov=48, shake=0.08)

    # beat 4: the interruption
    t = S.begin('R19h', SET, 'Beat 4: the Vanguard raises the blade again. The Groundskeeper freezes, folds its repair arm, and turns its eye to the artifact. Every Warden nearby turns with it.', SKY)
    S.vanish(exp, t + 0.2, 0.1)
    S.vanish(plate, t + 0.2, 0.1)
    S.move(v.armR, t, t + 0.4, rot=(-170, 0, 0))
    S.move(K['repair'], t + 0.8, t + 1.4, rot=(170, 0, 0))
    S.move(K['head'], t + 1.4, t + 2.4, rot=(0, -50, 0), ease='io')
    for i, pr in enumerate(B['pruners'][2:]):
        S.move(pr['head'], t + 1.8 + 0.2 * i, t + 2.8 + 0.2 * i, rot=(0, -40, 0))
    S.move(g.armR, t + 2.6, t + 3.2, rot=(-20, 0, 0))
    S.move(g.armL, t + 2.6, t + 3.2, rot=(-20, 0, 0))
    say(S, 'OUTLAW GUNSLINGER', 'Did we win?', t + 3.4)
    say(S, 'OUTLAW MENDER', 'Why would you say that?', t + 5.1)
    S.wait(7.2)
    S.end(track((-14.0, 2.0, 4.0), (-2.0, 3.0, 18.0), (-15.0, 2.4, 3.0), (-4.0, 3.0, 16.0)), fov=48)


def beam_between(S, a, b, mat, thick):
    dx, dy, dz = b[0] - a[0], b[1] - a[1], b[2] - a[2]
    ln = math.sqrt(dx * dx + dy * dy + dz * dz)
    yaw = math.degrees(math.atan2(dx, dz))
    pitch = -math.degrees(math.asin(dy / ln))
    mid = lerp3(a, b, 0.5)
    return S.box('repairbeam', mid, (thick, thick, ln), mat, rot=(pitch, yaw, 0))


# ---- Scene 20: The Battlefield Collapse ------------------------------------------------
def scene20(S, B, F, T):
    v, g, m, tk = B['van'], B['gun'], B['med'], B['tink']
    t = S.begin('R20a', SET, 'Extreme wide: the artifact\'s great rings lift from the earth. Geometric lines light across the valley. The surviving Wardens stop and face the device.', SKY)
    S.note('SCENE 20: THE BATTLEFIELD COLLAPSE', 2.4, at=t)
    for k, lf in enumerate(B['lift']):
        p = S.nodes[lf].pos
        S.move(lf, t + 0.3 + 0.4 * k, t + 3.6 + 0.4 * k, pos=(p[0], p[1] + 6 + 3 * k, p[2]), rot=(0, 0, 0), ease='io')
    for k, sp in enumerate(B['spin']):
        S.move(sp, t, t + 26.0, rot=(0, (1 if k % 2 else -1) * 360, 0), ease='lin')
    for i, n in enumerate(B['lines']):
        S.appear(n, t + 1.6 + 0.15 * i, 0.4, scl=S.nodes[n].scl)
    say(S, 'WARDEN SYSTEMS', 'Primary directive acknowledged.', t + 4.0)
    S.wait(6.2)
    S.end(track((40.0, 30.0, -70.0), (0.0, 12.0, 0.0), (48.0, 26.0, -60.0), (0.0, 16.0, 0.0)), fov=50)
    t = S.begin('R20b', SET, 'The Gunslinger looks around.', SKY)
    say(S, 'OUTLAW GUNSLINGER', "I don't like synchronized behavior.", t + 0.4)
    S.wait(2.8)
    S.end(still((-11.0, 1.7, 7.0), (-8.0, 1.6, 10.0)), fov=36)

    # beat 1: the first pulse
    t = S.begin('R20c', SET, 'Beat 1: a wave of energy rolls out from the artifact. The Gunslinger and the Mender dash behind a massive pillar; the Vanguard raises the sword. The Tinkerer\'s surviving bot shuts down, and gets kicked.', SKY)
    wave = S.cyl('wave', (0, 0.6, 0), 10, 1.2, 'reliclight')
    S.hide(wave)
    S.move(wave, t + 0.2, t + 0.201, scl=(10, 0.6, 10), ease='lin')
    S.key(wave, t + 2.4, scl=(120, 0.6, 120), ease='out')
    S.key(wave, t + 2.6, scl=(0, 0, 0), ease='in')
    S.move(g.g, t + 0.3, t + 1.4, pos=(-31.6, 0, -4.6), ease='out')
    S.move(m.g, t + 0.3, t + 1.4, pos=(-32.4, 0, -3.0), ease='out')
    S.move(v.armR, t + 0.6, t + 0.9, rot=(-100, 0, 0))
    b2 = B['bot2']
    S.move(tk.g, t, t + 0.2, pos=(37.4, 0, 15.6), rot=(0, -100, 0))
    S.move(b2['shell'], t + 1.6, t + 2.2, rot=(0, 0, 0), pos=(0, -0.3, 0), ease='in')
    S.vanish(b2['eye'], t + 1.8, 0.2)
    S.move(tk.armL, t + 2.6, t + 2.8, rot=(-40, 0, 0))
    S.move(tk.body, t + 2.7, t + 2.9, rot=(0, 0, -10))
    S.key(tk.body, t + 3.2, rot=(0, 0, 0))
    S.note('SOUND: a deep pulse; a hollow metallic kick', 2.0, at=t + 0.2)
    S.wait(4.0)
    S.end(track((-20.0, 8.0, -24.0), (-10.0, 1.0, 0.0), (-24.0, 10.0, -26.0), (-20.0, 1.0, 2.0)), fov=56)

    # beat 2: the realization
    rk, en = B['rook'], B['engineer']
    t = S.begin('R20d', SET, 'Beat 2, close on Rook: the engineer\'s Lattice scanner fills with escalating warnings, then blows.', SKY)
    S.move(en.armR, t, t + 0.3, rot=(-90, 0, 0))
    S.appear(B['warn'], t + 0.3, 0.1, scl=S.nodes[B['warn']].scl)
    for k in range(6):
        S.key(B['warn'], t + 0.5 + k * 0.3, scl=(0.3, 0.2 * (0.4 if k % 2 else 1.0), 0.02), ease='lin')
    say(S, 'OUTLAW ENGINEER', 'Commander, the energy reading just exceeded the maximum measurable-', t + 0.4)
    blow = t + 4.3
    S.vanish(B['scanner'], blow, 0.05)
    S.vanish(B['warn'], blow, 0.05)
    F.sparks((-63.0, 11.2, -37.8), blow, n=10, reach=1.2, mats=('holo', 'white', 'boom'), size=0.08)
    F.smoke((-63.0, 11.0, -37.8), blow + 0.05, n=2, size=0.6, rise=0.8, life=1.2)
    say(S, 'ROOK', "Right. That's a number I understand.", blow + 0.6)
    S.move(rk.armR, blow + 2.6, blow + 3.0, rot=(-140, 0, 0))
    say(S, 'ROOK', 'EVERYBODY OFF THE RIDGE!', blow + 3.4, 1.6)
    S.wait(blow - t + 5.2)
    S.end(still((-58.4, 11.7, -37.0), (-62.6, 11.5, -39.2)), fov=36)
    t = S.begin('R20e', SET, 'Ashcloak command. Voss orders the withdrawal; the officer has conflicting orders; Voss grabs his shoulder.', SKY)
    vs, of = B['voss'], B['officer']
    say(S, 'VOSS', 'All units, immediate withdrawal!', t + 0.3)
    say(S, 'ASHCLOAK OFFICER', "We're receiving conflicting orders from the machinery!", t + 2.4)
    S.move(vs.g, t + 5.0, t + 5.4, rot=(0, -60, 0))
    S.move(vs.armR, t + 5.0, t + 5.4, rot=(-80, -30, 0))
    say(S, 'VOSS', 'THE MACHINERY DOES NOT OUTRANK ME!', t + 5.6, 2.2)
    S.wait(8.2)
    S.end(still((44.0, 1.8, -27.0), (49.6, 1.6, -29.2)), fov=38, shake=0.02)

    # beat 3: retreat
    t = S.begin('R20f', SET, 'Beat 3, wide side tracking: everyone runs. The Vanguard carries an injured Ashcloak soldier; the Gunslinger and Mender head for the ridge; the Weaver and the Shade break from separate cover; the Tinkerer drags the dead bot along.', SKY)
    inj = B['injured20']
    S.move(v.g, t - 0.4, t, pos=(18.0, 0, 6.6), rot=(0, 90, 0))
    S.move(v.g, t, t + 6.0, pos=(38.0, 0, 8.0), ease='lin')
    S.move(inj.g, t, t + 6.0, pos=(39.0, 0, 7.4), rot=(0, 90, 0), ease='lin')
    S.move(g.g, t, t + 6.0, pos=(-52.0, 0, -6.0), rot=(0, -90, 0), ease='lin')
    S.move(m.g, t, t + 6.0, pos=(-53.6, 0, -4.0), rot=(0, -90, 0), ease='lin')
    S.move(B['weav'].g, t - 0.4, t, pos=(-4.0, 0, 30.0), rot=(0, -100, 0))
    S.move(B['weav'].g, t + 0.6, t + 6.0, pos=(-34.0, 0, 26.0), ease='lin')
    sd = B['shade']
    S.move(sd.g, t - 0.4, t, pos=(6.0, 0, 30.0), rot=(0, 90, 0), scl=(1, 1, 1))
    S.move(sd.body, t - 0.4, t, pos=(0, 0, 0))
    S.move(sd.g, t + 0.8, t + 6.0, pos=(34.0, 0, 30.0), ease='lin')
    b2 = B['bot2']
    S.move(tk.g, t, t + 6.0, pos=(56.0, 0, 18.0), rot=(0, 80, 0), ease='lin')
    S.move(b2['g'], t + 0.3, t + 6.0, pos=(54.6, 0, 17.6), ease='lin')
    S.wait(2.0)
    S.end(track((19.0, 2.2, -8.0), (21.0, 1.2, 8.0), (26.0, 2.2, -7.5), (27.0, 1.2, 8.6)), fov=50, ease='lin')
    t = S.begin('R20f2', SET, 'The Gunslinger and the Mender run for the ridge.', SKY)
    S.wait(2.0)
    S.end(track((-36.0, 1.8, -14.0), (-38.4, 1.2, -5.0), (-43.0, 1.8, -14.0), (-45.2, 1.2, -5.5)), fov=46, ease='lin')
    t = S.begin('R20f3', SET, 'The Weaver and the Shade break from cover and run in opposite directions, the artifact blazing between them.', SKY)
    S.wait(2.0)
    S.end(track((0.0, 12.0, 64.0), (0.0, 2.0, 26.0), (0.0, 13.0, 66.0), (0.0, 3.0, 26.0)), fov=62, ease='lin')

    # beat 4: the final discharge
    t = S.begin('R20g', SET, 'Beat 4: the rings lock into alignment. The music stops mid-note. Silence. One mechanical tone.', SKY)
    for k, lf in enumerate(B['lift']):
        p = S.nodes[lf].local_at(t)[0]
        S.move(lf, t + 0.2, t + 1.4, pos=(0, 23.0, 0), ease='in')
    S.note('MUSIC: stops mid-note. Silence. One mechanical tone', 3.0, at=t + 1.4)
    S.wait(3.4)
    S.end(still((0.0, 4.0, -52.0), (0.0, 20.0, 0.0)), fov=40)
    t = S.begin('R20h', SET, 'Extreme close-up: the central core swells with light.', SKY)
    S.move(B['core'], t + 0.2, t + 2.0, scl=7.0, ease='in')
    S.wait(2.0)
    S.end(push((0.0, 24.0, -17.0), (0.0, 23.0, 0.0), 0.15), fov=34)
    t = S.begin('R20i', SET, 'Cut to the Gunslinger, looking over their shoulder.', SKY)
    S.move(g.head, t + 0.2, t + 0.7, rot=(0, 120, 0))
    say(S, 'OUTLAW GUNSLINGER', 'I have made a series of poor geographical decisions.', t + 0.8)
    S.wait(4.6)
    S.end(still((-50.4, 1.85, -3.2), (-52.0, 1.75, -6.0)), fov=32)
    t = S.begin('R20j', SET, 'Extreme wide: an enormous shockwave erupts from the artifact and swallows the battlefield. Barricades collapse, ruins break, the camera rises over the valley as it races toward both camps. Fade to pale white.', SKY)
    blast = S.sph('shockwave', (0, 6, 0), 10, 'white')
    edge = S.sph('shockedge', (0, 4, 0), 12, 'reliclight')
    S.hide(blast)
    S.hide(edge)
    S.move(edge, t + 0.1, t + 0.101, scl=12, ease='lin')
    S.key(edge, t + 4.6, scl=(330, 90, 330), ease='out')
    S.move(blast, t + 0.15, t + 0.151, scl=10, ease='lin')
    S.key(blast, t + 4.8, scl=(320, 86, 320), ease='out')
    for k in range(12):
        a = 2 * math.pi * k / 12
        r = 18 + 4 * (k % 3)
        F.debris((r * math.cos(a), 1.0, r * math.sin(a)), t + 0.5 + 0.08 * k, n=4, reach=10.0, mats=('stone', 'wood', 'stone2'), size=1.2, life=1.6)
    S.note('SOUND: a muffled impact, then ringing', 3.0, at=t + 0.2)
    S.fade(t + 3.0, PALE, 0.0)
    S.fade(t + 4.6, PALE, 1.0)
    S.wait(5.2)
    S.end(track((60.0, 18.0, -90.0), (0.0, 4.0, 0.0), (90.0, 120.0, -170.0), (0.0, 0.0, 0.0)), fov=56, shake=0.25)
    t = S.begin('R20k', 'void', 'Cut to black. A heartbeat. An ancient mechanical voice.', BLACK)
    S.fade(t - 0.01, PALE, 1.0)
    S.fade(t, BLACK, 1.0)
    S.note('SOUND: a single heartbeat', 1.2, at=t + 0.8)
    say(S, 'UNKNOWN SYSTEM (V.O.)', 'Garden integrity... unstable.', t + 2.2, 2.6)
    S.card('EDENWARD', '', 3.6, at=t + 5.4)
    S.note('NEXT: the First Arrival cutscene begins', 3.0, at=t + 6.0)
    S.wait(9.2)
    S.end(still((0, 0, -15), (0, 0, 0)), fov=38)
