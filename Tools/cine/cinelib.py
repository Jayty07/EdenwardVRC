"""Edenward cinematic blockout: the data model.

One Scene holds everything a blockout cinematic needs: materials, sets made of
simple shapes, a camera move per shot, keyframed movement, subtitles, sound
notes, title cards and screen fades. Everything is a pure function of time, so
any frame can be drawn on its own.

Two programs read a Scene:
  render.py  draws preview frames with a small software renderer.
  bake.py    writes the C# data that the Unity player and scene builder use.

Conventions match Unity: metres, Y up, +Z forward, left-handed, Euler angles in
degrees applied in Unity's order (Z, then X, then Y), vertical field of view.
"""
import bisect

EASE = {'lin': 0, 'in': 1, 'out': 2, 'io': 3}
PRIMS = ('cube', 'sphere', 'cyl', 'capsule', 'text')


def ease(code, u):
    """The four easing curves. The Unity player implements the same four."""
    if u <= 0.0:
        return 0.0
    if u >= 1.0:
        return 1.0
    if code == 1:
        return u * u
    if code == 2:
        return 1.0 - (1.0 - u) * (1.0 - u)
    if code == 3:
        return u * u * (3.0 - 2.0 * u)
    return u


def v3(x):
    if isinstance(x, (int, float)):
        return (float(x), float(x), float(x))
    return (float(x[0]), float(x[1]), float(x[2]))


def lerp3(a, b, u):
    return (a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u, a[2] + (b[2] - a[2]) * u)


def add3(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


class Node:
    __slots__ = ('ix', 'name', 'set', 'parent', 'prim', 'pos', 'rot', 'scl', 'mat', 'layer', 'detail', 'keys',
                 'text', 'rgb', 'height', '_times')

    def __init__(self, ix, name, set_ix, parent, prim, pos, rot, scl, mat, layer, detail):
        self.ix, self.name, self.set, self.parent, self.prim = ix, name, set_ix, parent, prim
        self.pos, self.rot, self.scl = v3(pos), v3(rot), v3(scl)
        self.mat, self.layer, self.detail = mat, layer, detail
        self.keys = []  # (time, pos, rot, scl, ease code)
        self.text, self.rgb, self.height = None, None, 0.0   # only for words drawn in the set
        self._times = None                                   # the key times, kept for quick look-up

    def local_at(self, t):
        """Local position, rotation and scale at time t."""
        k = self.keys
        if not k:
            return self.pos, self.rot, self.scl
        if t <= k[0][0]:
            return k[0][1], k[0][2], k[0][3]
        if t >= k[-1][0]:
            return k[-1][1], k[-1][2], k[-1][3]
        times = self._times
        if times is None or len(times) != len(k):
            times = self._times = [x[0] for x in k]
        i = bisect.bisect_right(times, t) - 1
        a, b = k[i], k[i + 1]
        span = b[0] - a[0]
        u = ease(b[4], (t - a[0]) / span) if span > 1e-9 else 1.0
        return lerp3(a[1], b[1], u), lerp3(a[2], b[2], u), lerp3(a[3], b[3], u)


class Shot:
    __slots__ = ('sid', 't0', 'dur', 'set', 'slate', 'bg', 'core', 'cam', 'fov', 'ease', 'shake', 'roll', 'orbit')


class _Ctx:
    def __init__(self, enter, leave):
        self._enter, self._leave = enter, leave

    def __enter__(self):
        return self._enter()

    def __exit__(self, *a):
        self._leave()
        return False


class Scene:
    def __init__(self, title):
        self.title = title
        self.mats = []       # (name, (r, g, b) 0..255, unlit)
        self.mat_ix = {}
        self.sets = []
        self.nodes = []
        self.shots = []
        self.lines = []      # (t, dur, speaker, text)
        self.notes = []      # (t, dur, text)
        self.cards = []      # (t, dur, title, sub)
        self.fades = [(0.0, (0, 0, 0), 0.0)]  # (t, rgb, alpha), linear between keys
        self.cuts = []       # (name, function that says whether a shot is in the cut)
        self.flat_sets = set()   # sets made of flat art on a wall, filmed head-on
        self.now = 0.0
        self._set = -1
        self._parent = -1
        self._open = None

    # ---- materials and sets -------------------------------------------------
    def mat(self, name, rgb, unlit=False):
        self.mat_ix[name] = len(self.mats)
        self.mats.append((name, tuple(int(c) for c in rgb), bool(unlit)))

    def in_set(self, name):
        def enter():
            if name not in self.sets:
                self.sets.append(name)
            self._set = self.sets.index(name)
            self._parent = -1
            return self._set

        def leave():
            self._set, self._parent = -1, -1
        return _Ctx(enter, leave)

    # ---- nodes --------------------------------------------------------------
    def _node(self, name, prim, pos, rot, scl, mat, layer, detail):
        assert self._set >= 0, 'nodes are made inside a set'
        ix = len(self.nodes)
        m = self.mat_ix[mat] if mat is not None else -1
        self.nodes.append(Node(ix, '%s_%d' % (name, ix), self._set, self._parent, prim, pos, rot, scl, m, layer, detail))
        return ix

    def group(self, name, pos=(0, 0, 0), rot=(0, 0, 0), scl=1.0):
        """An empty parent. Use as: with S.group('warden', pos) as g: ..."""
        ix = self._node(name, None, pos, rot, scl, None, 3, 0)
        prev = self._parent

        def enter():
            self._parent = ix
            return ix

        def leave():
            self._parent = prev
        return _Ctx(enter, leave)

    def under(self, ix):
        """Add more children to a group made earlier."""
        prev = self._parent

        def enter():
            self._parent = ix
            return ix

        def leave():
            self._parent = prev
        return _Ctx(enter, leave)

    def box(self, name, pos, size, mat, rot=(0, 0, 0), layer=3):
        return self._node(name, 'cube', pos, rot, v3(size), mat, layer, 0)

    def sph(self, name, pos, size, mat, rot=(0, 0, 0), layer=3, detail=0):
        return self._node(name, 'sphere', pos, rot, v3(size), mat, layer, detail)

    def cyl(self, name, pos, diam, height, mat, rot=(0, 0, 0), layer=3):
        # Unity's cylinder is 1 across and 2 tall.
        return self._node(name, 'cyl', pos, rot, (diam, height * 0.5, diam), mat, layer, 0)

    def cap(self, name, pos, diam, height, mat, rot=(0, 0, 0), layer=3):
        # Unity's capsule is 1 across and 2 tall.
        return self._node(name, 'capsule', pos, rot, (diam, height * 0.5, diam), mat, layer, 0)

    def label(self, name, pos, text, height, rgb, rot=(0, 0, 0), layer=3):
        """Words standing in the set, such as a sign or a stamp. They face -Z, toward a camera looking along +Z."""
        ix = self._node(name, 'text', pos, rot, 1.0, None, layer, 0)
        n = self.nodes[ix]
        n.text, n.rgb, n.height = text, tuple(int(c) for c in rgb), float(height)
        return ix

    def path(self, ix):
        """Path of a node under the Sets object, as Transform.Find wants it."""
        parts = []
        n = self.nodes[ix]
        while True:
            parts.append(n.name)
            if n.parent < 0:
                break
            n = self.nodes[n.parent]
        parts.append(self.sets[self.nodes[ix].set])
        return '/'.join(reversed(parts))

    # ---- keyframes ----------------------------------------------------------
    def _last(self, n):
        node = self.nodes[n]
        if node.keys:
            return node.keys[-1]
        return (0.0, node.pos, node.rot, node.scl, 0)

    def hold(self, n, t):
        """Keep the node as it is until time t."""
        last = self._last(n)
        node = self.nodes[n]
        if not node.keys:
            node.keys.append((0.0, last[1], last[2], last[3], 0))
        assert t >= node.keys[-1][0] - 1e-6, 'keys go forward in time: %s' % node.name
        if t > node.keys[-1][0] + 1e-6:
            node.keys.append((float(t), last[1], last[2], last[3], 0))

    def key(self, n, t, pos=None, rot=None, scl=None, ease='io'):
        """Reach this state at time t, moving from the previous key."""
        last = self._last(n)
        node = self.nodes[n]
        if not node.keys:
            node.keys.append((0.0, last[1], last[2], last[3], 0))
        assert t >= node.keys[-1][0] - 1e-6, 'keys go forward in time: %s' % node.name
        p = v3(pos) if pos is not None else last[1]
        r = v3(rot) if rot is not None else last[2]
        s = v3(scl) if scl is not None else last[3]
        node.keys.append((float(max(t, node.keys[-1][0])), p, r, s, EASE[ease]))

    def move(self, n, t0, t1, pos=None, rot=None, scl=None, ease='io'):
        """Stay put until t0, then change over t0..t1."""
        self.hold(n, t0)
        self.key(n, t1, pos, rot, scl, ease)

    def hide(self, n):
        """Start at zero size. Call this while building the set."""
        node = self.nodes[n]
        assert not node.keys
        node.keys.append((0.0, node.pos, node.rot, (0.0, 0.0, 0.0), 0))

    def appear(self, n, t, dur=0.3, ease='out', scl=None):
        self.move(n, t, t + dur, scl=self.nodes[n].scl if scl is None else scl, ease=ease)

    def vanish(self, n, t, dur=0.3, ease='in'):
        self.move(n, t, t + dur, scl=(0, 0, 0), ease=ease)

    def pop(self, n, t, grow=0.15, stay=0.2, fade=0.5, scl=None):
        """An effect that grows, holds for a moment and shrinks away."""
        self.appear(n, t, grow, 'out', scl)
        self.vanish(n, t + grow + stay, fade)

    # ---- the timeline -------------------------------------------------------
    def begin(self, sid, set_name, slate, bg=(0, 0, 0), core=True):
        assert self._open is None, 'the previous shot is still open'
        sh = Shot()
        sh.sid, sh.t0, sh.set, sh.slate, sh.bg, sh.core = sid, self.now, self.sets.index(set_name), slate, tuple(bg), core
        self._open = sh
        return self.now

    def wait(self, d):
        self.now += d
        return self.now

    def say(self, speaker, text, rate=2.7, gap=0.35, dur=None, advance=True, at=None):
        """A spoken line. Its length comes from its word count. Returns its end time.

        With at, the line is placed at that time and the cursor stays where it is.
        """
        words = len(text.split())
        d = dur if dur is not None else max(1.3, 0.45 + words / rate)
        t = self.now if at is None else float(at)
        self.lines.append((t, d, speaker, text))
        end = t + d
        if advance and at is None:
            self.now = end + gap
        return end

    def note(self, text, dur=3.0, at=None):
        self.notes.append((self.now if at is None else at, dur, text))

    def card(self, title, sub='', dur=4.0, at=None):
        self.cards.append((self.now if at is None else at, dur, title, sub))

    def fade(self, t, rgb, a):
        assert t >= self.fades[-1][0] - 1e-6, 'fade keys go forward in time'
        self.fades.append((float(t), tuple(rgb), float(a)))

    def end(self, cam, fov=45.0, ease='io', shake=0.0, roll=0.0, orbit=0.0):
        """Close the open shot. cam is (posA, lookA, posB, lookB). roll tilts the picture, in degrees, at the start and the end (a Dutch angle)."""
        sh = self._open
        sh.dur = self.now - sh.t0
        assert sh.dur > 0.05, 'shot %s has no length' % sh.sid
        sh.cam = tuple(v3(c) for c in cam)
        sh.fov = (float(fov), float(fov)) if isinstance(fov, (int, float)) else (float(fov[0]), float(fov[1]))
        sh.ease, sh.shake = EASE[ease], float(shake)
        sh.orbit = float(orbit)
        sh.roll = (float(roll), float(roll)) if isinstance(roll, (int, float)) else (float(roll[0]), float(roll[1]))
        self.shots.append(sh)
        self._open = None

    # ---- reading it back ----------------------------------------------------
    @property
    def length(self):
        return self.shots[-1].t0 + self.shots[-1].dur

    def cut_ranges(self, keep):
        """The parts of the timeline a cut plays, as [start, end] pairs."""
        ranges = []
        for sh in self.shots:
            if not keep(sh):
                continue
            if ranges and abs(ranges[-1][1] - sh.t0) < 1e-6:
                ranges[-1][1] = sh.t0 + sh.dur
            else:
                ranges.append([sh.t0, sh.t0 + sh.dur])
        return ranges

    def shot_at(self, t):
        starts = [s.t0 for s in self.shots]
        i = max(0, min(len(self.shots) - 1, bisect.bisect_right(starts, t) - 1))
        return i, self.shots[i]

    def camera_at(self, t):
        """Camera position, look-at point and field of view at time t."""
        _, sh = self.shot_at(t)
        u = ease(sh.ease, (t - sh.t0) / sh.dur)
        look = lerp3(sh.cam[1], sh.cam[3], u)
        pos = orbit_pos(sh, u, look)
        fov = sh.fov[0] + (sh.fov[1] - sh.fov[0]) * u
        if sh.shake > 0.0:
            pos = add3(pos, shake_offset(t - sh.t0, sh.shake))     # counted from the shot's start, so a shot looks the same wherever it sits
        return pos, look, fov

    def roll_at(self, t):
        """How far the camera is rolled about its view at time t, in degrees, as Unity's positive z turns it: the picture leans the other way."""
        _, sh = self.shot_at(t)
        u = ease(sh.ease, (t - sh.t0) / sh.dur)
        return sh.roll[0] + (sh.roll[1] - sh.roll[0]) * u

    def fade_at(self, t):
        f = self.fades
        if t <= f[0][0]:
            return f[0][1], f[0][2]
        if t >= f[-1][0]:
            return f[-1][1], f[-1][2]
        i = bisect.bisect_right([x[0] for x in f], t) - 1
        a, b = f[i], f[i + 1]
        span = b[0] - a[0]
        u = (t - a[0]) / span if span > 1e-9 else 1.0
        return lerp3(a[1], b[1], u), a[2] + (b[2] - a[2]) * u

    @staticmethod
    def cue_at(cues, t):
        """The cue showing at time t, or None. Cues are (t, dur, ...)."""
        hit = None
        for c in cues:
            if c[0] <= t < c[0] + c[1]:
                hit = c
        return hit


def orbit_pos(sh, u, look):
    """Where the camera stands a share u through a shot. With an orbit, it swings that many degrees round
    the point it looks at (about Y, as Unity's positive yaw turns), its offset from that point going from
    the start's to the end's; without one, it moves in a straight line."""
    import math
    if abs(sh.orbit) < 1e-6:
        return lerp3(sh.cam[0], sh.cam[2], u)
    oa = (sh.cam[0][0] - sh.cam[1][0], sh.cam[0][1] - sh.cam[1][1], sh.cam[0][2] - sh.cam[1][2])
    ob = (sh.cam[2][0] - sh.cam[3][0], sh.cam[2][1] - sh.cam[3][1], sh.cam[2][2] - sh.cam[3][2])
    o = lerp3(oa, ob, u)
    a = math.radians(sh.orbit * u)
    c, s = math.cos(a), math.sin(a)
    return (look[0] + o[0] * c + o[2] * s, look[1] + o[1], look[2] - o[0] * s + o[2] * c)


def shake_offset(t, amp):
    """Camera shake at t seconds into a shot. The Unity player uses the same three sines."""
    import math
    return (amp * math.sin(t * 37.0), amp * math.sin(t * 29.0 + 1.3), amp * 0.5 * math.sin(t * 23.0 + 2.1))


# ---- camera helpers: each returns (posA, lookA, posB, lookB) ----------------
def still(pos, look):
    return (pos, look, pos, look)


def push(pos, look, k):
    """Move a fraction k of the way toward the look-at point."""
    return (pos, look, lerp3(v3(pos), v3(look), k), look)


def pan(pos, look_a, look_b):
    return (pos, look_a, pos, look_b)


def dolly(pos_a, pos_b, look):
    return (pos_a, look, pos_b, look)


def track(pos_a, look_a, pos_b, look_b):
    return (pos_a, look_a, pos_b, look_b)
