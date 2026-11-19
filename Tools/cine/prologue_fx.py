"""Cutscene 01, sequence P: the effects pass and the camera direction of the animated prologue.

The owner asked on 19 November 2026 for the prologue to look like a high-budget cinematic, with
effects and camera angles. The pages themselves stay as prologue.py draws them, word for word and
beat for beat. This pass runs after the timeline is built and adds two things:

  - effects that leave the paper: sparks, debris and smoke that fly out of the page toward the
    camera, shock rings, dust, embers, a sunburst behind the title and the last garden, glows,
    speed lines and paper shreds. Every effect is placed by reading the page itself: when a blast,
    a stamp or a fire appears, at the time and place it appears, so the effects stay in step with
    the drawings if those are retimed;
  - camera direction: each shot is re-angled about the point it looks at, with high and low
    angles, Dutch tilts, push-ins and zoom punches, while the shots that end in a page turn, a burn
    or a tear still end head-on, because those wipes are placed for a head-on camera.

Everything is ink and paper, as the script asks: flat shapes with ink outlines, moving in depth.
Effects stay behind the wipes' plane, so a page turn still covers them.
"""
import math
import random

from cinelib import ease
import prologue as P

NEAR_Z = P.WIPE_Z + 0.45          # the nearest an effect comes to the camera: just behind the wipes
FLAT = P.THICK


# ---- where things are ---------------------------------------------------------------
def _rot(r):
    """Unity's Euler rotation as a 3x3: Z, then X, then Y."""
    x, y, z = (math.radians(a) for a in r)
    cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    rz = ((cz, -sz, 0), (sz, cz, 0), (0, 0, 1))
    rx = ((1, 0, 0), (0, cx, -sx), (0, sx, cx))
    ry = ((cy, 0, sy), (0, 1, 0), (-sy, 0, cy))

    def mul(a, b):
        return tuple(tuple(sum(a[i][k] * b[k][j] for k in range(3)) for j in range(3)) for i in range(3))
    return mul(ry, mul(rx, rz))


def world_pos(S, ix, t):
    """Where a node's origin is in its set at time t."""
    p = (0.0, 0.0, 0.0)
    n = S.nodes[ix]
    pos, _, _ = n.local_at(t)
    p = pos
    while n.parent >= 0:
        par = S.nodes[n.parent]
        ppos, prot, pscl = par.local_at(t)
        m = _rot(prot)
        q = (p[0] * pscl[0], p[1] * pscl[1], p[2] * pscl[2])
        p = tuple(ppos[i] + sum(m[i][k] * q[k] for k in range(3)) for i in range(3))
        n = par
    return p


def appears(S, ix):
    """The first time a node grows from nothing, or None."""
    k = S.nodes[ix].keys
    for a, b in zip(k, k[1:]):
        if abs(a[3][0]) < 1e-6 and abs(b[3][0]) > 1e-6:
            return a[0]
    return None


def nodes_named(S, set_name, stem):
    si = S.sets.index(set_name)
    return [n.ix for n in S.nodes if n.set == si and n.name.rsplit('_', 1)[0] == stem]


def shot(S, sid):
    for sh in S.shots:
        if sh.sid == sid:
            return sh
    raise KeyError(sid)


# ---- the pieces an effect is made of --------------------------------------------------
class Fx:
    """Makes flat ink particles in the pages set, each hidden until its moment."""

    def __init__(self, S, seed):
        self.S, self.rng = S, random.Random(seed)
        self.count = 0

    def _flat(self, name, kind, size, mat, outline):
        """A flat shape facing the camera, inside its own moving group, with an ink edge behind it."""
        S = self.S
        with S.group(name, (0, 0, 0)) as g:
            if kind == 'disc':
                if outline:
                    S.sph(name + 'Ink', (0, 0, FLAT), (size + outline, FLAT, size + outline), 'ink', rot=(90, 0, 0), detail=2)
                S.sph(name + 'Fill', (0, 0, 0), (size, FLAT, size), mat, rot=(90, 0, 0), detail=2)
            else:
                w, h = size if isinstance(size, tuple) else (size, size)
                if outline:
                    S.box(name + 'Ink', (0, 0, FLAT), (w + outline, h + outline, FLAT), 'ink')
                S.box(name + 'Fill', (0, 0, 0), (w, h, FLAT), mat)
        self.count += 1
        return g

    def particle(self, name, kind, size, mat, t, life, p0, p1, spin=0.0, grow=(1.0, 1.0, 0.0), outline=0.0, ez='out', rot0=0.0):
        """One particle: appears at p0 at time t, travels to p1 over life seconds, growing from grow[0]
        to grow[1] and shrinking away over the last grow[2] share of its life."""
        S = self.S
        g = self._flat(name, kind, size, mat, outline)
        z0 = max(p0[2], NEAR_Z)
        z1 = max(p1[2], NEAR_Z)
        a, b = (p0[0], p0[1], z0), (p1[0], p1[1], z1)
        k0, k1, fade = grow
        S.nodes[g].keys.append((0.0, a, (0, 0, rot0), (0, 0, 0), 0))
        S.key(g, t, pos=a, rot=(0, 0, rot0), scl=(0, 0, 0), ease='lin')
        S.key(g, t + 0.001, scl=(k0, k0, 1), ease='lin')
        mid = t + life * (1.0 - fade)
        if fade > 0.0:
            u = ease(EZ[ez], 1.0 - fade)
            pm = tuple(a[i] + (b[i] - a[i]) * u for i in range(3))
            S.key(g, mid, pos=pm, rot=(0, 0, rot0 + spin * (1.0 - fade)), scl=(k1, k1, 1), ease=ez)
            S.key(g, t + life, pos=b, rot=(0, 0, rot0 + spin), scl=(0, 0, 0), ease='lin')
        else:
            S.key(g, t + life, pos=b, rot=(0, 0, rot0 + spin), scl=(k1, k1, 1), ease=ez)
            S.key(g, t + life + 0.001, scl=(0, 0, 0), ease='lin')
        return g

    # ---- effects ----
    def sparks(self, x, y, t, n=12, reach=4.0, mats=('boom', 'tele', 'white'), size=0.32, life=0.7, out=1.6):
        """Diamonds flung out of the page in every direction, some straight at the camera."""
        r = self.rng
        for k in range(n):
            a = 2 * math.pi * (k + r.random() * 0.6) / n
            d = reach * r.uniform(0.55, 1.15)
            self.particle('spark', 'rect', size * r.uniform(0.6, 1.3), r.choice(mats), t + r.uniform(0, 0.06), life * r.uniform(0.7, 1.2),
                          (x, y, -0.3), (x + d * math.cos(a), y + d * math.sin(a), -0.3 - out * r.random()),
                          spin=r.uniform(-360, 360), grow=(1.0, 0.7, 0.35), rot0=45.0)

    def debris(self, x, y, t, n=7, reach=5.5, mats=('pdark', 'pash', 'phull', 'parch3'), size=0.7, life=1.1):
        """Chunks with ink edges that tumble out and fall."""
        r = self.rng
        for k in range(n):
            a = r.uniform(0.15, math.pi - 0.15) if k % 3 else r.uniform(0, 2 * math.pi)
            d = reach * r.uniform(0.5, 1.0)
            self.particle('debris', 'rect', (size * r.uniform(0.6, 1.4), size * r.uniform(0.4, 0.9)), r.choice(mats),
                          t + r.uniform(0, 0.08), life * r.uniform(0.8, 1.2),
                          (x, y, -0.35), (x + d * math.cos(a), y + d * math.sin(a) - 2.0, -0.4 - 1.2 * r.random()),
                          spin=r.uniform(-540, 540), grow=(1.0, 1.0, 0.25), outline=0.12, ez='out', rot0=r.uniform(0, 90))

    def smoke(self, x, y, t, n=5, size=2.2, rise=3.0, life=1.8, mats=('psmoke', 'pgrey', 'pgrey2')):
        """Billowing ink-edged puffs that swell, drift up and toward the camera, then shrink away."""
        r = self.rng
        for k in range(n):
            ox, oy = r.uniform(-1, 1) * size * 0.6, r.uniform(-0.4, 0.6) * size * 0.5
            self.particle('smoke', 'disc', size * r.uniform(0.6, 1.1), r.choice(mats), t + 0.05 * k, life * r.uniform(0.85, 1.15),
                          (x + ox, y + oy, -0.25), (x + ox * 1.8, y + oy + rise * r.uniform(0.6, 1.2), -0.9 - r.random()),
                          grow=(0.3, 1.6, 0.3), outline=0.16, ez='out')

    def dust(self, x, y, t, width=4.0, n=6, size=1.1, life=0.8):
        """A low cloud that kicks out sideways from a landing."""
        r = self.rng
        for k in range(n):
            side = -1 if k % 2 else 1
            self.particle('dust', 'disc', size * r.uniform(0.7, 1.2), r.choice(('parch3', 'pgrey2', 'psmoke')), t + r.uniform(0, 0.05),
                          life * r.uniform(0.8, 1.2), (x + side * width * 0.3, y, -0.3),
                          (x + side * width * r.uniform(0.7, 1.2), y + r.uniform(0.2, 1.0), -0.6 - 0.6 * r.random()),
                          grow=(0.4, 1.4, 0.4), outline=0.1, ez='out')

    def ring(self, x, y, t, r1=6.0, n=14, size=(0.7, 0.16), mat='ink', life=0.45):
        """A shock ring: dashes that race outward from a point."""
        for k in range(n):
            a = 2 * math.pi * k / n
            self.particle('ring', 'rect', size, mat, t, life, (x + 0.6 * math.cos(a), y + 0.6 * math.sin(a), -0.32),
                          (x + r1 * math.cos(a), y + r1 * math.sin(a), -0.32), grow=(0.6, 1.4, 0.35), rot0=math.degrees(a))

    def embers(self, x0, x1, y0, t0, t1, n=14, rise=6.0, mats=('boom', 'tele', 'gold')):
        """Glowing bits that drift up over a span of time, swaying, and wink out."""
        r = self.rng
        for k in range(n):
            t = t0 + (t1 - t0) * (k + r.random()) / n
            x = r.uniform(x0, x1)
            self.particle('ember', 'disc', r.uniform(0.12, 0.26), r.choice(mats), t, r.uniform(1.0, 1.8),
                          (x, y0, -0.3), (x + r.uniform(-1.5, 1.5), y0 + rise * r.uniform(0.6, 1.1), -0.5 - 1.4 * r.random()),
                          grow=(1.0, 0.8, 0.3), ez='lin')

    def shreds(self, x, y, t, n=16, reach=14.0, mats=('parch', 'parch2', 'parch3', 'boom'), life=1.0):
        """Torn paper scraps flung at the camera."""
        r = self.rng
        for k in range(n):
            a = r.uniform(0, 2 * math.pi)
            d = reach * r.uniform(0.4, 1.0)
            self.particle('shred', 'rect', (r.uniform(0.5, 1.3), r.uniform(0.3, 0.8)), r.choice(mats), t + r.uniform(0, 0.15),
                          life * r.uniform(0.7, 1.1), (x + r.uniform(-3, 3), y + r.uniform(-3, 3), -0.4),
                          (x + d * math.cos(a), y + d * math.sin(a), NEAR_Z), spin=r.uniform(-720, 720), grow=(1.0, 1.3, 0.2),
                          outline=0.08, ez='out', rot0=r.uniform(0, 180))

    def leaves(self, x, y, t, n=12, reach=6.0, life=1.6):
        """Petals and leaves that spill out and drift down."""
        r = self.rng
        for k in range(n):
            a = r.uniform(0, 2 * math.pi)
            d = reach * r.uniform(0.5, 1.0)
            self.particle('petal', 'rect', 0.42, r.choice(('pgreen', 'pgreen2', 'ppink', 'gold')), t + r.uniform(0, 0.4),
                          life * r.uniform(0.8, 1.2), (x, y, -0.3), (x + d * math.cos(a), y + d * math.sin(a) - 1.5, -0.4 - 1.2 * r.random()),
                          spin=r.uniform(-300, 300), grow=(0.6, 1.0, 0.3), outline=0.06, ez='out', rot0=45)

    def speed(self, x, y, t, life=0.5, n=10, length=9.0, height=8.0, direction=1):
        """Speed lines that whip across a beat."""
        r = self.rng
        for k in range(n):
            yy = y + r.uniform(-height / 2, height / 2)
            xx = x - direction * length
            self.particle('speed', 'rect', (r.uniform(2.0, 4.5), 0.09), 'ink', t + r.uniform(0, 0.12), life,
                          (xx, yy, -0.35), (xx + direction * length * 2, yy, -0.35), grow=(1.0, 1.0, 0.0), ez='lin')

    def rays(self, x, y, t0, t1, n=12, length=22.0, mats=('parch2', 'gold'), z=0.25, turn=25.0):
        """A propaganda sunburst behind a subject: long wedges that fan out and slowly turn."""
        S = self.S
        with S.group('rays', (x, y, z)) as g:
            for k in range(n):
                a = 360.0 * k / n
                with S.group('ray', (0, 0, 0), (0, 0, a)):
                    S.box('wedge', (length / 2, 0, 0), (length, length * math.tan(math.radians(180.0 / n)) * 0.9, FLAT),
                          mats[k % len(mats)])
        S.nodes[g].keys.append((0.0, (x, y, z), (0, 0, 0), (0, 0, 0), 0))
        S.key(g, t0, scl=(0, 0, 0), ease='lin')
        S.key(g, t0 + 0.45, rot=(0, 0, turn * 0.15), scl=(1, 1, 1), ease='out')
        S.key(g, t1 - 0.25, rot=(0, 0, turn), scl=(1, 1, 1), ease='lin')
        S.key(g, t1, rot=(0, 0, turn * 1.05), scl=(0, 0, 0), ease='in')
        return g

    def glow(self, x, y, t0, t1, d=9.0, mats=('pglow', 'gold', 'parch2'), z=0.2, beat=0.6):
        """Rings of light behind a subject that pulse."""
        S = self.S
        out = []
        for k, m in enumerate(mats):
            size = d * (1.0 + 0.28 * (len(mats) - k))
            n = S.sph('glow', (x, y, z - 0.01 * k), (size, FLAT, size), m, rot=(90, 0, 0), detail=2)
            S.nodes[n].keys.append((0.0, (x, y, z - 0.01 * k), (90, 0, 0), (0, 0, 0), 0))
            S.key(n, t0, scl=(0, 0, 0), ease='lin')
            S.key(n, t0 + 0.4, scl=(size, FLAT, size), ease='out')
            tt, big = t0 + 0.4, False
            while tt + beat < t1 - 0.3:
                tt += beat
                f = 1.06 if big else 0.97
                S.key(n, tt, scl=(size * f, FLAT, size * f), ease='io')
                big = not big
            S.key(n, t1, scl=(0, 0, 0), ease='in')
            out.append(n)
        return out


EZ = {'lin': 0, 'in': 1, 'out': 2, 'io': 3}


# ---- the effects of each page ---------------------------------------------------------
def effects(S, R):
    with S.in_set('pages'):
        F = Fx(S, 19)
        # page 1: the pen leaves a flick of ink each time a world is drawn; trade ships trail speed lines
        for ix in nodes_named(S, 'pages', 'world')[:3]:
            t = appears(S, ix)
            if t is not None and t > 0.5:
                x, y, _ = world_pos(S, ix, t + 0.3)
                F.ring(x, y, t + 0.05, r1=2.0, n=8, size=(0.3, 0.07), life=0.35)
        # page 1: the guns come out with a glint
        for ix in nodes_named(S, 'pages', 'gun'):
            t = appears(S, ix)
            if t is not None:
                x, y, _ = world_pos(S, ix, t + 0.2)
                F.sparks(x, y, t, n=6, reach=1.2, mats=('white', 'pglow'), size=0.22, life=0.45, out=0.6)
        # page 2: a sunburst behind the title, and the tree bursts out of the ground in leaves and dirt
        p2a = shot(S, 'P2a')
        F.rays(P.PX[1], 2.6, p2a.t0 + 0.15, p2a.t0 + p2a.dur + 0.05, n=14, length=17.0, mats=('parch2', 'parch3'))
        for ix in nodes_named(S, 'pages', 'tree'):
            t = appears(S, ix)
            if t is not None:
                x, y, _ = world_pos(S, ix, t + 0.3)
                F.leaves(x, y + 3.0, t + 0.1, n=14, reach=7.0)
                F.dust(x, P.GY2, t, width=5.0, n=8, size=1.4)
                F.debris(x, P.GY2 + 0.4, t, n=6, reach=4.0, mats=('pbrown', 'pgreen', 'parch3'), size=0.5)
        # page 3: every stamp lands with a shock ring and a cloud of ink dust
        for ix in nodes_named(S, 'pages', 'lost'):
            t = landed(S, ix)
            if t is not None:
                x, y, _ = world_pos(S, ix, t + 0.2)
                F.ring(x, y, t, r1=4.5, n=12)
                F.dust(x, y - 1.2, t, width=4.0, n=6)
        # pages 3 and 4: the burning page throws embers
        for stem, k in (('burnA', 3), ('burnB', 4)):
            for ix in nodes_named(S, 'pages', stem):
                t = appears(S, ix)
                if t is not None:
                    x, y, _ = world_pos(S, ix, t + 0.6)
                    F.embers(x - 14, x + 14, y - 8, t, t + 1.6, n=22, rise=10)
        # page 4: the burning worlds smoke and spark the whole time they are seen
        p4a, p4b = shot(S, 'P4a'), shot(S, 'P4b')
        for ix in [i for i in nodes_named(S, 'pages', 'fire') if world_pos(S, i, 0)[0] < P.PX[4] - 20]:
            t = appears(S, ix)
            t = p4a.t0 if t is None else max(t, p4a.t0)
            x, y, _ = world_pos(S, ix, t + 0.2)
            F.embers(x - 1.2, x + 1.2, y, t, p4b.t0 + p4b.dur, n=7, rise=4.5)
            F.smoke(x, y + 1.0, t + 0.4, n=2, size=1.6, rise=2.5, life=2.4)
        # page 5: the insignia slams down with a shock ring and a flash; every blast throws fire, smoke and debris
        for ix in nodes_named(S, 'pages', 'insignia'):
            t = landed(S, ix)
            if t is not None:
                x, y, _ = world_pos(S, ix, t + 0.2)
                F.ring(x, y, t, r1=12.0, n=20, size=(1.2, 0.24))
                F.dust(x, y - 2.0, t, width=9.0, n=8, size=2.0)
                flash(S, t, 0.38)
        blasts = sorted((appears(S, ix), ix) for ix in nodes_named(S, 'pages', 'blast') if appears(S, ix) is not None)
        flashed = []
        for t, ix in blasts:
            x, y, _ = world_pos(S, ix, t + 0.2)
            big = S.nodes[ix].scl[0] > 0 and len([c for c in S.nodes if c.parent == ix]) > 0
            F.sparks(x, y, t, n=10, reach=5.0)
            F.debris(x, y, t + 0.02, n=5, reach=6.0)
            F.smoke(x, y + 0.5, t + 0.15, n=3, size=2.6, rise=3.5)
            if not flashed or t - flashed[-1] > 1.4:
                flashed.append(t)
        for t in flashed[:2]:
            flash(S, t, 0.3)
        # page 5: the white flag gets denied with a thump
        for ix in nodes_named(S, 'pages', 'denied'):
            t = landed(S, ix)
            if t is not None:
                x, y, _ = world_pos(S, ix, t + 0.2)
                F.ring(x, y, t, r1=3.5, n=10, mat='pstamp', size=(0.5, 0.12))
        # page 6: the falling ship hits the ground in a cloud of dust and loose bolts
        p6h = shot(S, 'P6h')
        for ix in nodes_named(S, 'pages', 'pose'):
            x, y, _ = world_pos(S, ix, p6h.t0)
            F.dust(x + 1.5, y, p6h.t0 + 0.15, width=8.0, n=10, size=1.8, life=1.2)
            F.debris(x + 1.5, y + 1.0, p6h.t0 + 0.12, n=6, reach=4.0, mats=('pdark', 'phull', 'ppatch'), size=0.35)
        # page 6: the tearing banner sheds threads
        p6a = shot(S, 'P6a')
        for ix in nodes_named(S, 'pages', 'flag')[:1]:
            x, y, _ = world_pos(S, ix, p6a.t0 + 1.0)
            F.shreds(x, y + 3.0, p6a.t0 + 0.5, n=10, reach=6.0, mats=('crimson2', 'pstamp', 'pdark'), life=1.2)
        # page 7: the lantern glows; the last garden blooms behind a sunburst, a glow and a spray of petals
        p7a, p7c = shot(S, 'P7a'), shot(S, 'P7c')
        for ix in nodes_named(S, 'pages', 'lantern'):
            x, y, _ = world_pos(S, ix, p7a.t0)
            F.glow(x, y + 0.5, p7a.t0 + 0.3, p7a.t0 + p7a.dur, d=0.8, mats=('pglow', 'gold'), z=-0.05, beat=0.5)
        p8b = shot(S, 'P8b')
        for ix in nodes_named(S, 'pages', 'green'):          # the last garden, drawn on page 8, blooms in shot P7c
            t = appears(S, ix) or p7c.t0
            x, y, _ = world_pos(S, ix, t + 0.3)
            F.rays(x, y, t, p8b.t0 + 0.2, n=16, length=24.0, mats=('pglow', 'parch2'), z=0.4, turn=45.0)
            F.glow(x, y, t + 0.1, p8b.t0 + 0.2, d=7.4, z=0.3)
            F.leaves(x, y, t + 0.3, n=18, reach=8.0, life=2.0)
        # page 8: the fleets streak in; the collision blows out sparks, smoke and paper; the tear throws shreds
        p8a, p8c = shot(S, 'P8a'), shot(S, 'P8c')
        F.speed(P.PX[7], 1.0, p8a.t0 + 0.05, life=0.6, n=12, length=12.0, height=10.0, direction=1)
        F.speed(P.PX[7], 1.0, p8a.t0 + 0.15, life=0.6, n=12, length=12.0, height=10.0, direction=-1)
        F.shreds(P.PX[7], 1.3, p8c.t0 + 0.05, n=26, reach=18.0)
        F.embers(P.PX[7] - 10, P.PX[7] + 10, -6, p8c.t0, p8c.t0 + p8c.dur, n=16, rise=12)
    return F.count


def landed(S, ix):
    """When a stamp lands: the end of the slam that brings it down to size, or when it appears."""
    k = S.nodes[ix].keys
    for a, b in zip(k, k[1:]):
        if b[3][0] > 1e-6 and a[3][0] > b[3][0] * 1.5:
            return b[0]
    return appears(S, ix)


def flash(S, t, peak):
    """A short white flash at an impact: at most peak opacity, up in 0.04 s and gone in 0.3 s.
    Kept rare and soft, well under three flashes a second, for photosensitive players."""
    keys = [(t, (255, 255, 255), 0.0), (t + 0.04, (255, 255, 255), peak), (t + 0.34, (255, 255, 255), 0.0)]
    f = S.fades
    # only where the screen is otherwise clear
    for a, b in zip(f, f[1:]):
        if a[0] < t + 0.4 and b[0] > t - 0.05 and (a[2] > 0.001 or b[2] > 0.001):
            return
    f.extend(keys)
    f.sort(key=lambda k: k[0])


# ---- camera direction -----------------------------------------------------------------
# For each shot: (yaw, pitch, roll) at its start and end, in degrees, the field of view at its start
# and end, and how much nearer (below 1) or farther the camera stands. Yaw swings the camera round
# the point it looks at, pitch lifts it (negative looks up from below), roll is a Dutch tilt.
# Shots that end in a page turn, a burn or a tear end head-on: their end is (0, 0, 0).
HEAD_ON = (0.0, 0.0, 0.0)
DIRECTION = {
    'P1a': ((-14, 10, 0), (-7, 6, 0), (40, 36), 1.0),
    'P1b': ((-7, 6, 0), (12, 16, 0), (36, 46), 1.0),
    'P1c': ((12, 16, 0), (2, 4, -7), (46, 38), 1.0),
    'P1d': ((2, 4, -7), HEAD_ON, (38, 40), 1.0),
    'P2a': ((0, -16, 0), (0, -5, 0), (52, 40), 1.0),
    'P2b': ((20, 6, 0), (13, 4, 0), (38, 34), 0.9),
    'P2c': ((-12, -14, 9), (-12, -14, 9), (36, 44), 0.9),
    'P2d': ((-6, -8, 4), (5, 7, 0), (40, 46), 1.0),
    'P2e': ((15, 4, 0), HEAD_ON, (36, 40), 1.0),
    'P3a': ((-18, 9, 0), (10, 6, 0), (40, 40), 1.0),
    'P3b': ((13, -9, -7), (-9, -5, 7), (40, 38), 1.0),
    'P3c': ((0, -10, 0), (0, -10, 0), (44, 38), 1.0),
    'P3d': (HEAD_ON, HEAD_ON, (40, 32), 1.0),
    'P3e': (HEAD_ON, HEAD_ON, (40, 40), 1.0),
    'P4a': ((-16, 11, 5), (-7, 6, 2), (44, 40), 1.0),
    'P4b': ((9, -17, 0), (4, -11, 0), (42, 38), 1.0),
    'P4c': ((-11, -6, 0), HEAD_ON, (38, 40), 1.0),
    'P5a': ((0, 7, 0), (0, 7, 0), (48, 40), 1.0),
    'P5b': ((15, 11, 0), (6, 6, -5), (40, 38), 1.0),
    'P5c': ((-7, -18, 7), (7, -16, 7), (40, 40), 1.0),
    'P5d': ((11, 15, -9), (-4, 9, -4), (42, 40), 1.0),
    'P5e': ((-9, 4, 0), (-3, 2, 0), (40, 36), 1.0),
    'P5f': ((0, 0, 9), (0, 0, -9), (44, 38), 1.0),
    'P6a': ((0, -17, 0), (0, -8, 0), (44, 40), 1.0),
    'P6b': ((13, 8, 0), (-9, 6, 0), (40, 40), 1.0),
    'P6c': ((-13, 4, 7), (-13, 4, 7), (40, 38), 1.0),
    'P6d': ((13, -6, -7), (13, -6, -7), (40, 38), 1.0),
    'P6e': ((-9, -8, 0), (5, -4, 0), (40, 40), 1.0),
    'P6f': (HEAD_ON, HEAD_ON, (44, 34), 1.0),
    'P6g': ((0, -19, 0), (0, -19, 0), (40, 38), 0.85),
    'P6h': ((0, -6, 7), (0, -6, 7), (42, 42), 1.0),
    'P6i': ((11, 2, 0), HEAD_ON, (40, 40), 1.0),
    'P7a': ((-15, 6, 0), (-6, 4, 0), (40, 34), 1.0),
    'P7b': ((11, -6, 0), (-7, -2, 0), (40, 40), 1.0),
    'P7c': ((0, -13, 0), (0, -4, 0), (34, 44), 1.0),
    'P8a': ((-17, 4, -7), (9, 4, 6), (42, 40), 1.0),
    'P8b': ((0, 0, 10), HEAD_ON, (42, 40), 1.0),
}


def _orbit(pos, look, yaw, pitch, k):
    """Swing a camera about the point it looks at."""
    v = [pos[i] - look[i] for i in range(3)]
    d = math.sqrt(sum(x * x for x in v)) * k
    # the original direction, as yaw and pitch, then add the new angles
    y0 = math.atan2(v[0], -v[2])
    p0 = math.atan2(v[1], math.hypot(v[0], v[2]))
    y1, p1 = y0 + math.radians(yaw), p0 + math.radians(pitch)
    return (look[0] + d * math.cos(p1) * math.sin(y1), look[1] + d * math.sin(p1), look[2] - d * math.cos(p1) * math.cos(y1))


def direct(S):
    """Re-angle the prologue's shots. Returns how many were changed."""
    done = 0
    for sh in S.shots:
        if sh.sid not in DIRECTION:
            continue
        a, b, fov, k = DIRECTION[sh.sid]
        pa, la, pb, lb = sh.cam
        pa = _orbit(pa, la, a[0], a[1], k)
        pb = _orbit(pb, lb, b[0], b[1], k if b != HEAD_ON else 1.0)
        sh.cam = (pa, la, pb, lb)
        sh.fov = (float(fov[0]), float(fov[1]))
        sh.roll = (float(a[2]), float(b[2]))
        done += 1
    return done
