"""Cutscene 01, sequence P: the animated prologue, "A Brief History of Terrible Decisions".

The owner's script asks for hand-drawn ink animation with comic-book transitions.
This blockout stands in for that with flat cut-out shapes on one long parchment
wall, filmed head-on like a rostrum camera over a drawing. Each of the script's
eight pages has its own stretch of wall, 60 m from the next, and small insert
panels above and below it.

Every narrator line is the script's, word for word, and every page starts at
the time the script gives it. cine01.py calls set_pages() to build the wall and
prologue() to put the shots at the start of the timeline.
"""
import math
import random

BLACK, WHITE = (0, 0, 0), (255, 255, 255)
PARCH = (228, 212, 172)
NARRATOR = (238, 224, 186)
INK = (40, 34, 30)
STAMP = (184, 36, 40)

VOICE = 'NARRATOR (V.O.)'
RATE = 2.9                                # words a second: the pace that fits the script's page times
PAGE = (0.0, 15.0, 32.0, 49.0, 65.0, 81.0, 97.0, 111.0, 120.0)   # when each page starts; the last is the end
PX = [60.0 * k for k in range(8)]         # where each page sits along the wall
FOV = 40.0
STEP, THICK, WIPE_Z = 0.008, 0.002, -2.6  # shapes are stacked 8 mm apart; wipes pass in front of them all
L_WALL, L_STAIN = 1, 1.5

HEADINGS = ('A BRIGHT AND WONDERFUL FUTURE', 'THE EDEN INITIATIVE', 'FIVE VERY UNFORTUNATE GARDENS', 'THE ASHCLOAK', 'SEVENTEEN WORLDS AT WAR', 'THE OUTLAWS', 'THE LAST GARDEN', 'WELCOME TO FERONIA')

LINES = (
    "Ah, civilization. Humanity's greatest achievement. We conquered the stars, built magnificent cities, "
    "and discovered thousands of new ways to argue over who owned what.",
    "Progress!",
    "Naturally, someone decided the solution to all our problems was to build paradise. Six perfect garden worlds, "
    "tended by machines that would never tire, complain, or demand a salary.",
    "And it worked! A little too well, actually. Five worlds grew themselves straight into oblivion. "
    "The experts called it an unforeseen complication.",
    "Everyone else called it a disaster.",
    "From the ashes came the Ashcloak. They rescued the helpless, fed the hungry, and promised that nobody "
    "would ever suffer through chaos again.",
    "Unfortunately, their definition of order came with a rather extensive list of terms and conditions.",
    "Seventeen worlds were dragged into war. Some joined willingly. Some needed convincing. And some discovered "
    "that the Ashcloak's idea of diplomacy involved an alarming amount of artillery.",
    "Naturally, not everyone appreciated being told how to live. Across nine worlds, rebels, deserters, "
    "and professional troublemakers decided they'd had enough.",
    "They became the Outlaws. Not terribly organized, but enthusiastic!",
    "Then, against all odds, someone found something worth fighting for. The sixth Eden. Lost for centuries, "
    "untouched by war, and somehow still alive.",
    "Naturally, everyone wanted it.",
    "Two factions. One paradise. Absolutely no chance of this ending peacefully.",
    "Welcome to Feronia!",
)

# the star chart of pages 1 and 5: three worlds drawn by hand, then fourteen more. Seventeen in all.
TRIO = ((0.0, 0.2, 1.1, 'pblue'), (4.2, 1.3, 0.9, 'pgreen'), (-4.0, -0.9, 1.0, 'gold'))
CHART = ((-15.6, 5.2, 2.4, 'pblue', True), (-9.8, 6.6, 1.5, 'gold', False), (-8.3, 2.6, 1.8, 'pgreen', True),
         (-13.2, -0.8, 2.0, 'pplum', False), (-16.4, -5.2, 1.6, 'pgrey2', False), (-9.6, -5.4, 2.6, 'pteal', True),
         (-3.0, -6.0, 1.4, 'gold', False), (3.8, -5.8, 2.0, 'pblue', True), (9.4, -4.4, 1.6, 'pgreen', False),
         (15.8, -5.4, 2.2, 'pbrown', True), (12.6, 0.4, 2.6, 'pteal', False), (16.6, 4.6, 1.5, 'pplum', False),
         (8.6, 5.4, 2.0, 'gold', True), (-2.2, 6.4, 1.6, 'pgrey2', False))
ROUTES = ((0, 1), (1, 13), (13, 12), (12, 11), (11, 10), (10, 8), (8, 9), (8, 7), (7, 6), (6, 5), (5, 4), (4, 3),
          (3, 0), (3, 2), (2, 1))                                   # between the fourteen
LINKS = ((5, 2), (2, 0), (0, 1), (1, 13), (1, 15), (16, 0), (9, 2), (10, 0))   # into the three; counted over all seventeen
NINE = (1, 2, 5, 7, 9, 10, 12, 14, 16)                               # the nine worlds that turn against the Ashcloak
EDEN3 = ((-10.5, 3.8), (0.0, 3.8), (10.5, 3.8), (-10.5, -3.6), (0.0, -3.6), (10.5, -3.6))


def materials(S):
    """Flat colours. All unlit, so a shape is one even colour, like paint on paper."""
    for name, rgb in (('parch', PARCH), ('parch2', (246, 238, 214)), ('parch3', (221, 204, 163)), ('ink', INK),
                      ('pgrey', (150, 142, 130)), ('pgrey2', (182, 176, 164)), ('pdark', (66, 62, 70)), ('gold', (206, 158, 44)),
                      ('pgreen', (86, 160, 84)), ('pgreen2', (132, 204, 108)), ('pforest', (46, 108, 64)),
                      ('pblue', (92, 140, 190)), ('pteal', (64, 150, 150)), ('pplum', (140, 96, 156)),
                      ('pbrown', (150, 108, 70)), ('pskin', (226, 192, 162)), ('ppink', (236, 128, 176)),
                      ('pwarden', (198, 192, 170)), ('pash', (150, 148, 142)), ('phull', (152, 120, 90)),
                      ('ppatch', (190, 150, 100)), ('pcanvas', (214, 202, 168)), ('pindigo', (74, 78, 184)),
                      ('pstamp', STAMP), ('pchar', (44, 38, 36)), ('psmoke', (120, 116, 112)), ('pglow', (252, 238, 168))):
        S.mat(name, rgb, True)


# ---- where the camera stands ----------------------------------------------------
def view(x, y, d):
    """A head-on camera d metres from the wall. (x, y) is the middle of the picture that shows above the subtitles."""
    cy = y - 0.0764 * d
    return ((x, cy, -d), (x, cy, 0.0))


def glide(a, b):
    return (a[0], a[1], b[0], b[1])


def hold(a):
    return (a[0], a[1], a[0], a[1])


def toward(cam, x, y, z=WIPE_Z):
    """Where to put something at depth z so that this camera sees it over the wall point (x, y)."""
    cx, cy, cz = cam[0]
    k = (z - cz) / -cz
    return (cx + (x - cx) * k, cy + (y - cy) * k)


def frame(cam):
    """The whole picture on the wall: left, right, bottom, top."""
    cx, cy, cz = cam[0]
    hh = math.tan(math.radians(FOV * 0.5)) * -cz
    hw = hh * 16.0 / 9.0
    return (cx - hw, cx + hw, cy - hh, cy + hh)


# ---- drawing --------------------------------------------------------------------
class Ink:
    """Draws flat shapes. Each new shape sits a little nearer the camera than the last, so it covers what came before."""

    def __init__(self, S, z0=0.0, floor=WIPE_Z + 0.3):
        self.S, self.z, self.floor = S, z0, floor

    def _next(self):
        self.z -= STEP
        assert self.z > self.floor, 'too many shapes on one page'
        return self.z

    def rect(self, name, x, y, w, h, mat, rot=0.0, ol=0.07):
        z = self._next()
        if ol:
            self.S.box(name + 'Ink', (x, y, z + STEP * 0.5), (w + 2 * ol, h + 2 * ol, THICK), 'ink', rot=(0, 0, rot))
        return self.S.box(name, (x, y, z), (w, h, THICK), mat, rot=(0, 0, rot))

    def disc(self, name, x, y, d, mat, ol=0.07):
        z = self._next()
        if ol:
            self.S.sph(name + 'Ink', (x, y, z + STEP * 0.5), (d + 2 * ol, THICK, d + 2 * ol), 'ink', rot=(90, 0, 0), detail=2)
        return self.S.sph(name, (x, y, z), (d, THICK, d), mat, rot=(90, 0, 0), detail=2)

    def line(self, name, x0, y0, x1, y1, w, mat='ink'):
        dx, dy = x1 - x0, y1 - y0
        return self.S.box(name, ((x0 + x1) / 2, (y0 + y1) / 2, self._next()), (math.hypot(dx, dy), w, THICK), mat,
                          rot=(0, 0, math.degrees(math.atan2(dy, dx))))

    def text(self, name, x, y, words, em, rgb=INK, rot=0.0):
        return self.S.label(name, (x, y, self._next()), words, em, rgb, rot=(0, 0, rot))


def _size(node, k):
    """A flat shape's scale at k times its size. Its thickness is left alone, so it keeps its place in the stack."""
    s = node.scl
    if node.prim == 'sphere':                 # a disc: a sphere lying on its side, thin along its second axis
        return (s[0] * k, s[1], s[2] * k)
    return (s[0] * k, s[1] * k, s[2])


def fhide(S, n):
    """Start a flat shape, or a group of them, at no size."""
    node = S.nodes[n]
    assert not node.keys
    node.keys.append((0.0, node.pos, node.rot, _size(node, 0.0), 0))


def fshow(S, n, t, dur=0.22, ease='out', k=1.0):
    S.move(n, t, t + dur, scl=_size(S.nodes[n], k), ease=ease)


def fgone(S, n, t, dur=0.18):
    S.move(n, t, t + dur, scl=_size(S.nodes[n], 0.0), ease='in')


def slam(S, n, t, big=2.5):
    """A stamp: it arrives large and lands at its size in an eighth of a second."""
    node = S.nodes[n]
    S.hold(n, t)
    S.key(n, t + 0.001, scl=_size(node, big), ease='lin')
    S.key(n, t + 0.13, scl=node.scl, ease='in')


def bob(S, n, t0, t1, x, y, lift=0.14, beat=0.2):
    """Marching on the spot: up and down between t0 and t1."""
    S.hold(n, t0)
    k, t = 0, t0 + beat
    while t < t1 - 1e-6:
        S.key(n, t, pos=(x, y + (lift if k % 2 == 0 else 0.0), 0), ease='lin')
        k, t = k + 1, t + beat
    S.key(n, t1, pos=(x, y, 0), ease='lin')


def shot(S, sid, t0, t1, slate, cam, ease='io', shake=0.0):
    assert abs(S.now - t0) < 1e-6, 'shot %s does not start where the last one ended' % sid
    S.begin(sid, 'pages', slate, PARCH)
    S.now = t1
    S.end(cam, fov=FOV, ease=ease, shake=shake)


def tell(S, t, k):
    """The narrator's line k, starting at time t. Returns when it ends."""
    return S.say(VOICE, LINES[k], rate=RATE, at=t)


def heading(S, k):
    """The script's name for page k, shown as a note while the page opens."""
    S.note('PAGE %d OF 8: %s' % (k, HEADINGS[k - 1]), 2.6, at=PAGE[k - 1] + 0.3)


# ---- cut-out figures --------------------------------------------------------------
def world(S, I, x, y, d, mat, city):
    with S.group('world', (x, y, 0)) as g:
        I.disc('globe', 0, 0, d, mat)
        I.disc('shine', -0.2 * d, 0.18 * d, 0.24 * d, 'parch2', ol=0)
        if city:
            r = d / 2
            for dx, hh in ((-0.3 * r, 0.3 * d), (0.0, 0.42 * d), (0.32 * r, 0.24 * d)):
                I.rect('tower', dx, math.sqrt(r * r - dx * dx) + hh / 2 - 0.04, 0.13 * d, hh, 'pdark', ol=0.04)
    return g


def chart(S, I, lively):
    """The star chart. Returns the seventeen worlds, the routes into the middle three, and the ships on the routes."""
    pts = [(x, y) for x, y, d, m in TRIO] + [(x, y) for x, y, d, m, c in CHART]
    for a, b in ROUTES:
        I.line('route', pts[a + 3][0], pts[a + 3][1], pts[b + 3][0], pts[b + 3][1], 0.07)
    links = []
    for a, b in LINKS:
        (x0, y0), (x1, y1) = pts[a], pts[b]
        ln = math.hypot(x1 - x0, y1 - y0)
        with S.group('link', (x0, y0, 0), (0, 0, math.degrees(math.atan2(y1 - y0, x1 - x0)))) as lk:
            I.rect('route', ln / 2, 0, ln, 0.07, 'ink', ol=0)
        links.append(lk)
    for a, b in ((0, 1), (11, 10), (5, 4)):
        x, y = (pts[a + 3][0] + pts[b + 3][0]) / 2, (pts[a + 3][1] + pts[b + 3][1]) / 2
        I.rect('panel', x - 0.55, y, 0.5, 0.2, 'pblue', ol=0.04)
        I.rect('panel', x + 0.55, y, 0.5, 0.2, 'pblue', ol=0.04)
        I.rect('station', x, y, 0.5, 0.5, 'pgrey2', ol=0.05)
    darts = []
    if lively:
        for a, b in ((1, 13), (12, 11), (8, 9), (5, 4), (3, 0)):
            (x0, y0), (x1, y1) = pts[a + 3], pts[b + 3]
            with S.group('dart', (x0, y0, 0), (0, 0, math.degrees(math.atan2(y1 - y0, x1 - x0)))) as dt:
                I.rect('ship', 0, 0, 0.5, 0.18, 'ink', ol=0)
            darts.append((dt, (x0, y0), (x1, y1)))
    worlds = [world(S, I, x, y, d, m, False) for x, y, d, m in TRIO]
    worlds += [world(S, I, x, y, d, m, c) for x, y, d, m, c in CHART]
    return worlds, links, darts


def ruler(S, I, x, y, robe, face):
    """A cartoon ruler, feet at (x, y). One arm to shake hands with, one to hide a gun behind the robe."""
    d = {}
    with S.group('ruler', (x, y, 0), scl=(face, 1, 1)) as g:
        d['g'] = g
        with S.group('gunarm', (-0.2, 1.85, 0), (0, 0, -90)) as ga:
            d['gunarm'] = ga
            I.rect('arm', 0.65, 0, 1.3, 0.26, robe)
            with S.group('gun', (1.35, 0.04, 0)) as gun:
                d['gun'] = gun
                I.rect('grip', -0.05, -0.28, 0.24, 0.42, 'pdark', ol=0.04)
                I.rect('barrel', 0.3, 0.0, 0.95, 0.26, 'pdark', ol=0.04)
            I.disc('hand', 1.3, 0, 0.36, 'pskin', ol=0.05)
        I.rect('robe', 0, 1.1, 1.4, 2.2, robe)
        I.rect('trim', 0, 0.12, 1.4, 0.24, 'gold', ol=0)
        I.disc('head', 0, 2.68, 0.95, 'pskin')
        I.disc('eye', 0.22, 2.76, 0.1, 'ink', ol=0)
        I.rect('moustache', 0.2, 2.5, 0.42, 0.08, 'ink', ol=0)
        I.rect('crown', 0, 3.24, 0.9, 0.28, 'gold', ol=0.05)
        for dx in (-0.33, 0.0, 0.33):
            I.rect('point', dx, 3.44, 0.2, 0.2, 'gold', rot=45, ol=0.04)
        with S.group('shakearm', (0.5, 1.9, 0), (0, 0, -72)) as sa:
            d['shake'] = sa
            I.rect('arm', 0.875, 0, 1.75, 0.26, robe)
            I.disc('hand', 1.75, 0, 0.36, 'pskin', ol=0.05)
    return d


def pwarden(S, I, name, x, y, s=1.0, face=1):
    """A Warden as a paper cut-out, feet at (x, y). 3.4 m tall at size 1."""
    d = {}
    with S.group(name, (x, y, 0), scl=(face * s, s, 1)) as g:
        d['g'] = g
        with S.group('armB', (-0.5, 2.3, 0), (0, 0, -90)) as ab:
            d['armB'] = ab
            I.rect('arm', 0.7, 0, 1.4, 0.3, 'pdark', ol=0.05)
        I.rect('legs', 0, 0.5, 1.0, 1.0, 'pdark')
        I.rect('body', 0, 1.8, 1.7, 1.6, 'pwarden')
        I.rect('head', 0, 3.02, 1.0, 0.72, 'pwarden')
        I.rect('eye', 0.14, 3.04, 0.58, 0.16, 'eye', ol=0.03)
        with S.group('armA', (0.5, 2.3, 0), (0, 0, -90)) as aa:
            d['armA'] = aa
            I.rect('arm', 0.7, 0, 1.4, 0.3, 'pdark', ol=0.05)
    return d


def person(S, I, name, x, y, h, cloth, face=1, fist=False, pack=False):
    """A small person, feet at (x, y)."""
    with S.group(name, (x, y, 0), scl=(face, 1, 1)) as g:
        if pack:
            I.disc('bundle', -0.26 * h, 0.5 * h, 0.36 * h, 'ppatch', ol=0.04)
        I.rect('legs', 0, 0.06 * h, 0.2 * h, 0.14 * h, 'pdark', ol=0.04)
        I.rect('body', 0, 0.38 * h, 0.34 * h, 0.52 * h, cloth, ol=0.05)
        I.disc('head', 0, 0.8 * h, 0.3 * h, 'pskin', ol=0.05)
        if fist:
            I.line('arm', 0.12 * h, 0.56 * h, 0.34 * h, 0.96 * h, 0.09 * h, cloth)
            I.disc('fist', 0.36 * h, 1.0 * h, 0.14 * h, 'pskin', ol=0.04)
    return g


def trooper(S, I, name, x, y, h=2.6, face=1, officer=False):
    """An Ashcloak soldier, feet at (x, y). The arm hangs at the side until it is keyed."""
    d = {}
    with S.group(name, (x, y, 0), scl=(face, 1, 1)) as g:
        d['g'] = g
        I.rect('legs', 0, 0.1 * h, 0.3 * h, 0.2 * h, 'pdark', ol=0.05)
        I.rect('body', 0, 0.47 * h, 0.46 * h, 0.56 * h, 'pash', ol=0.06)
        I.rect('sash', 0.0, 0.47 * h, 0.12 * h, 0.56 * h, 'crimson2', ol=0)
        I.rect('helm', 0, 0.87 * h, 0.36 * h, 0.26 * h, 'pdark', ol=0.06)
        I.rect('visor', 0.06 * h, 0.87 * h, 0.2 * h, 0.06 * h, 'crimson2', ol=0)
        if officer:
            I.rect('cap', 0.0, 1.03 * h, 0.46 * h, 0.08 * h, 'crimson2', ol=0.05)
        with S.group('arm', (0.12 * h, 0.66 * h, 0), (0, 0, -80)) as a:
            d['arm'] = a
            I.rect('arm', 0.22 * h, 0, 0.44 * h, 0.11 * h, 'pash', ol=0.05)
            I.disc('hand', 0.44 * h, 0, 0.12 * h, 'pskin', ol=0.04)
    return d


def oship(S, I, name, x, y, s=1.0, face=1):
    """An Outlaw ship: patched, with an indigo pennant."""
    with S.group(name, (x, y, 0), scl=(face * s, s, 1)) as g:
        I.rect('flame', -1.75, 0, 0.9, 0.36, 'boom', ol=0.04)
        I.rect('nose', 1.4, 0, 0.68, 0.68, 'phull', rot=45)
        I.line('mast', -0.9, 0.4, -0.9, 1.7, 0.08)
        I.rect('pennant', -1.5, 1.5, 1.1, 0.4, 'indigo2', ol=0.04)
        I.rect('hull', 0, 0, 2.8, 0.95, 'phull')
        I.rect('patch', -0.4, 0.08, 0.8, 0.45, 'ppatch', ol=0.04)
        I.rect('canvas', -0.2, 0.62, 1.6, 0.34, 'pcanvas', ol=0.05)
    return g


def aship(S, I, name, x, y, s=1.0, face=1):
    """An Ashcloak warship: armoured, with a crimson emblem."""
    with S.group(name, (x, y, 0), scl=(face * s, s, 1)) as g:
        I.rect('prow', 1.55, 0, 0.8, 0.8, 'pash', rot=45)
        I.rect('fin', -1.1, 0.7, 0.9, 0.6, 'pdark')
        I.rect('hull', 0, 0, 3.2, 1.0, 'pdark')
        I.rect('plate', 0.15, -0.05, 2.2, 0.5, 'pash', ol=0.04)
        I.rect('emblem', -0.2, -0.05, 0.42, 0.42, 'crimson2', ol=0.03)
    return g


def burst(S, I, name, x, y, d, hidden=True):
    """A drawn explosion: an eight-pointed star with a white core."""
    with S.group(name, (x, y, 0)) as g:
        I.rect('edge', 0, 0, d * 0.86 + 0.2, d * 0.86 + 0.2, 'ink', ol=0)
        I.rect('edge', 0, 0, d * 0.86 + 0.2, d * 0.86 + 0.2, 'ink', rot=45, ol=0)
        I.rect('spikes', 0, 0, d * 0.86, d * 0.86, 'tele', ol=0)
        I.rect('spikes', 0, 0, d * 0.86, d * 0.86, 'tele', rot=45, ol=0)
        I.disc('fire', 0, 0, d * 0.8, 'boom', ol=0)
        I.disc('core', 0, 0, d * 0.38, 'white', ol=0)
    if hidden:
        fhide(S, g)
    return g


def flame(S, I, name, x, y, s):
    with S.group(name, (x, y, 0)) as g:
        I.rect('outer', 0, 0, s, s, 'tele', rot=45, ol=0.04)
        I.rect('inner', 0, -0.12 * s, 0.55 * s, 0.55 * s, 'boom', rot=45, ol=0)
    return g


def flicker(S, n, t0, t1, beat=0.2):
    k, t = 0, t0
    S.hold(n, t0)
    while t < t1:
        t += beat
        S.key(n, t, scl=(0.8, 1.22, 1) if k % 2 == 0 else (1.0, 1.0, 1), ease='lin')
        k += 1


def stamp(S, I, name, x, y, rows, em, rot, w, h):
    """A rubber-stamp mark: red words in a red frame. Hidden until it lands."""
    with S.group(name, (x, y, 0), (0, 0, rot)) as g:
        t = 0.22
        for sx, sy, ww, hh in ((0, h / 2, w + t, t), (0, -h / 2, w + t, t), (-w / 2, 0, t, h), (w / 2, 0, t, h)):
            I.rect('edge', sx, sy, ww, hh, 'pstamp', ol=0)
        for i, words in enumerate(rows):
            I.text('words', 0, ((len(rows) - 1) * 0.5 - i) * em * 1.08, words, em, STAMP)
    fhide(S, g)
    return g


# ---- the wall and its pages ---------------------------------------------------------
def set_pages(S, R):
    G = R['pg'] = {}
    rng = random.Random(11)
    with S.in_set('pages'):
        S.flat_sets.add('pages')
        S.box('wall', (210, 0, 1.0), (620, 110, 0.2), 'parch', layer=L_WALL)
        for k in range(46):                                   # faint stains, so the paper is not one flat field
            S.box('stain', (rng.uniform(-40, 470), rng.uniform(-40, 40), 0.7), (rng.uniform(5, 14), rng.uniform(1.5, 5), 0.05),
                  'parch3', rot=(0, 0, rng.uniform(-25, 25)), layer=L_STAIN)
        for build in (page1, page2, page3, page4, page5, page6, page7, page8):
            build(S, G)


def prologue(S, R):
    G = R['pg']
    S.fades[0] = (0.0, BLACK, 1.0)                            # the script: fade in from black
    for play in (play1, play2, play3, play4, play5, play6, play7, play8):
        play(S, G)
    assert abs(S.now - PAGE[8]) < 1e-6


# ---- page 1, 0:00: A BRIGHT AND WONDERFUL FUTURE ---------------------------------
def page1(S, G):
    I = Ink(S)
    g = G[1] = {}
    with S.group('page1', (PX[0], 0, 0)):
        g['world'], g['link'], g['dart'] = chart(S, I, True)
        for n in g['world'][:3] + g['link']:
            fhide(S, n)
        g['king'] = [ruler(S, I, -2.3, -1.19, 'pteal', 1), ruler(S, I, 2.3, -1.19, 'pplum', -1)]
        for k in g['king']:
            fhide(S, k['g'])
            fhide(S, k['gun'])
        with S.group('hand', (12, -8, 0)) as h:                 # the origin is the tip of the pen
            g['hand'] = h
            I.rect('forearm', 2.95, -3.5, 1.0, 5.4, 'pskin', rot=40)
            I.rect('cuff', 2.3, -2.72, 1.36, 0.7, 'pblue', rot=40)
            I.line('pen', 0, 0, 0.95, -1.15, 0.14)
            I.disc('fist', 1.15, -1.35, 1.25, 'pskin')
        W = Ink(S, WIPE_Z, WIPE_Z - 1.0)
        with S.group('turnA', (40, 0, 0)) as fa:                # the page that turns, seen from page 1
            g['turnA'] = fa
            W.rect('shadow', -15.5, 0, 1.0, 24, 'pgrey', ol=0)
            W.rect('leaf', 0, 0, 30, 24, 'parch2', ol=0)
            W.rect('edge', -15.0, 0, 0.14, 24, 'ink', ol=0)
        fhide(S, fa)


def play1(S, G):
    g, X = G[1], PX[0]
    w, hand = g['world'], g['hand']
    S.fade(1.2, BLACK, 0.0)
    heading(S, 1)

    shot(S, 'P1a', 0.0, 4.6, 'Fade in from black. A tiny planet appears on blank parchment. A hand draws another, then another.',
         glide(view(X, 0.2, 9), view(X, 0.2, 8.4)), ease='lin')
    fshow(S, w[0], 1.0, 0.35)
    tell(S, 1.3, 0)
    t = 1.5
    for k in (1, 2):
        x, y, d, m = TRIO[k]
        r = d / 2 + 0.06
        S.move(hand, t, t + 0.65, pos=(x + r, y, 0))
        for q in range(1, 5):                                   # the pen goes once round the new world
            a = q * math.pi / 2
            S.key(hand, t + 0.65 + q * 0.16, pos=(x + r * math.cos(a), y + r * math.sin(a), 0), ease='lin')
        fshow(S, w[k], t + 0.95, 0.35)
        t += 1.45
    S.move(hand, t, t + 0.7, pos=(12, -9, 0), ease='in')
    fgone(S, hand, t + 0.7, 0.05)

    shot(S, 'P1b', 4.6, 10.2, 'The camera pulls back: a star chart of civilizations, stations and busy trade routes.',
         glide(view(X, 0.2, 8.4), view(X, 0, 30)))
    for k, ln in enumerate(g['link']):
        fshow(S, ln, 5.1 + 0.3 * k, 0.5)
    for dt, a, b in g['dart']:
        S.key(dt, 7.5, pos=(b[0], b[1], 0), ease='lin')
        S.key(dt, 15.0, pos=(a[0], a[1], 0), ease='lin')

    shot(S, 'P1c', 10.2, 10.7, 'Two cartoon rulers shake hands over a planet.', glide(view(X, 0, 30), view(X, 0.3, 11)), ease='in')
    shot(S, 'P1d', 10.7, 15.0, 'Both immediately pull guns on each other.', glide(view(X, 0.3, 11), view(X, 0.3, 10.4)), ease='lin')
    for k in g['king']:
        fshow(S, k['g'], 10.25, 0.2)
        S.move(k['shake'], 10.7, 11.0, rot=(0, 0, 18))
        for j, a in enumerate((8, 24, 8, 24, 16)):
            S.key(k['shake'], 11.0 + 0.15 * (j + 1), rot=(0, 0, a))
        fshow(S, k['gun'], 12.1, 0.08)
        S.move(k['gunarm'], 12.12, 12.3, rot=(0, 0, 22), ease='out')
    tell(S, 12.6, 1)

    # the page turns: a leaf sweeps in from the right and covers the picture
    cam = view(X, 0.3, 10.42)
    x0, x1, y0, y1 = frame(cam)
    ax, bx = toward(cam, x1, 0)[0] + 16.8, toward(cam, x0, 0)[0] + 13.5      # the leaf is 30 m wide
    S.note('TRANSITION: the page flips', 0.9, at=14.4)
    S.nodes[g['turnA']].keys[0] = (0.0, (ax - X, cam[0][1], 0.0), (0.0, 0.0, 0.0), (0.0, 0.0, 1.0), 0)
    fshow(S, g['turnA'], 14.4, 0.02)
    S.key(g['turnA'], 14.98, pos=(bx - X, cam[0][1], 0), ease='in')
    fgone(S, g['turnA'], 15.0, 0.02)


# ---- page 2, 0:15: THE EDEN INITIATIVE -------------------------------------------
GY2 = -6.0                      # the ground line of page 2
TREE_X = -5.5


def page2(S, G):
    I = Ink(S)
    g = G[2] = {'eden': []}
    with S.group('page2', (PX[1], 0, 0)):
        g['title'] = I.text('title', 0, 5.4, 'THE EDEN INITIATIVE', 1.8)
        g['rule'] = I.rect('rule', 0, 4.2, 24, 0.14, 'gold', ol=0)
        fhide(S, g['title'])
        fhide(S, g['rule'])
        for i in range(6):
            with S.group('eden', (-13.75 + 5.5 * i, 1.9, 0)) as e:
                I.disc('globe', 0, 0, 3.0, 'pgreen')
                I.disc('sea', -0.5, -0.35, 1.2, 'pblue', ol=0)
                I.disc('land', 0.55, 0.5, 0.9, 'pgreen2', ol=0)
                I.text('number', 0, -2.15, str(i + 1), 0.8)
            fhide(S, e)
            g['eden'].append(e)
        I.line('ground', -18, GY2, 18, GY2, 0.1)
        with S.group('tree', (TREE_X, GY2, 0)) as tr:
            g['tree'] = tr
            I.rect('trunk', 0, 1.7, 0.9, 3.4, 'pbrown')
            for dx, dy, dd in ((-1.2, 3.45, 2.5), (1.2, 3.45, 2.5), (0, 4.3, 2.5), (0, 3.2, 2.1)):
                I.disc('leaves', dx, dy, dd, 'pgreen')
        fhide(S, tr)
        g['seed'] = I.disc('seed', TREE_X - 0.13, GY2 + 1.82, 0.32, 'pbrown', ol=0)
        fhide(S, g['seed'])
        g['gardener'] = pwarden(S, I, 'gardener', -17.6, GY2)
        fhide(S, g['gardener']['g'])
        g['unpaid'] = pwarden(S, I, 'unpaid', 10.5, GY2, face=-1)
        with S.group('sign', (10.5, GY2 + 1.5, 0)) as sg:
            g['sign'] = sg
            I.rect('board', 0, 0, 6.8, 2.5, 'parch2', ol=0.1)
            I.text('row', 0, 0.52, 'UNPAID SINCE', 0.72)
            I.text('row', 0, -0.52, 'ACTIVATION', 0.72)
        fhide(S, sg)
        W = Ink(S, WIPE_Z, WIPE_Z - 1.0)
        with S.group('turnB', (0, 0, 0)) as fb:                 # the same leaf, seen from page 2
            g['turnB'] = fb
            W.rect('leaf', 0, 0, 64, 40, 'parch2', ol=0)
            W.rect('edge', 32.0, 0, 0.3, 40, 'ink', ol=0)
            W.rect('shadow', 33.2, 0, 2.0, 40, 'pgrey', ol=0)


def play2(S, G):
    g, X = G[2], PX[1]
    gd, up = g['gardener'], g['unpaid']
    stop = TREE_X - 2.0                                         # where the gardener stands to plant the seed
    heading(S, 2)

    shot(S, 'P2a', 15.0, 19.5, 'The page flips. Six planets beneath the words THE EDEN INITIATIVE.',
         glide(view(X, 0, 30), view(X, 0, 28.5)), ease='lin')
    cam = view(X, 0, 30)
    x0, x1, y0, y1 = frame(cam)
    bx = toward(cam, x0, 0)[0] - 35.0                           # the leaf is 64 m wide, with a shadow on its right edge
    S.nodes[g['turnB']].pos = (0.0, cam[0][1], 0.0)
    S.move(g['turnB'], 15.0, 15.5, pos=(bx - X, cam[0][1], 0), ease='out')
    fgone(S, g['turnB'], 15.5, 0.02)
    fshow(S, g['title'], 15.4, 0.25)
    fshow(S, g['rule'], 15.6, 0.3)
    for i, e in enumerate(g['eden']):
        fshow(S, e, 15.9 + 0.22 * i, 0.25)
    tell(S, 16.0, 2)

    close = view(X + TREE_X - 0.5, GY2 + 3.1, 17)
    shot(S, 'P2b', 19.5, 21.9, 'A mechanical gardener plants a tiny seed.', glide(close, view(X + TREE_X - 0.5, GY2 + 3.1, 16.4)), ease='lin')
    close = view(X + TREE_X - 0.5, GY2 + 3.1, 16.4)
    fshow(S, gd['g'], 19.5, 0.02)
    k, t = 0, 19.55
    while t < 20.7 - 1e-6:                                      # it walks in from the left
        u = (t + 0.115 - 19.55) / 1.15
        S.key(gd['g'], t + 0.115, pos=(-17.6 + (stop + 17.6) * min(1.0, u), GY2 + (0.16 if k % 2 == 0 else 0.0), 0), ease='lin')
        k, t = k + 1, t + 0.115
    S.key(gd['g'], 20.72, pos=(stop, GY2, 0), ease='lin')
    S.move(gd['armA'], 20.5, 20.75, rot=(0, 0, -20))
    fshow(S, g['seed'], 20.75, 0.06)
    S.move(gd['armA'], 20.95, 21.2, rot=(0, 0, -62))
    S.move(g['seed'], 20.95, 21.25, pos=(TREE_X, GY2 + 0.16, S.nodes[g['seed']].pos[2]), ease='in')
    S.move(gd['g'], 21.35, 21.75, rot=(0, 0, -11))             # it leans over to look

    shot(S, 'P2c', 21.9, 23.4, 'It sprouts at once into an enormous tree and launches the gardener out of frame.', hold(close), shake=0.16)
    fgone(S, g['seed'], 21.9, 0.04)
    fshow(S, g['tree'], 21.92, 0.3)
    S.move(gd['g'], 21.94, 22.8, pos=(-17, 15, 0), rot=(0, 0, 560), ease='out')
    fgone(S, gd['g'], 22.8, 0.05)

    shot(S, 'P2d', 23.4, 26.5, 'The camera pulls back: the six garden worlds, and one very large tree.', glide(close, view(X, 0, 30)))

    shot(S, 'P2e', 26.5, 32.0, 'A Warden holds up a sign: UNPAID SINCE ACTIVATION.',
         glide(view(X + 10.5, GY2 + 2.7, 12), view(X + 10.5, GY2 + 2.7, 11.2)), ease='lin')
    for arm in (up['armA'], up['armB']):
        S.move(arm, 26.6, 26.85, rot=(0, 0, -28))
    fshow(S, g['sign'], 26.7, 0.14, k=1.18)
    S.key(g['sign'], 26.96, scl=(1, 1, 1))


# ---- page 3, 0:32: FIVE VERY UNFORTUNATE GARDENS ----------------------------------
def page3(S, G):
    I = Ink(S)
    g = G[3] = {'eden': [], 'num': [], 'bloom': [], 'vine': [], 'canopy': [], 'over': [], 'stamp': [], 'clip': []}
    with S.group('page3', (PX[2], 0, 0)):
        for i, (x, y) in enumerate(EDEN3):
            with S.group('eden', (x, y, 0)) as e:
                I.disc('globe', 0, 0, 5.0, 'pgreen')
                I.disc('sea', -0.9, -0.7, 1.9, 'pblue', ol=0)
                I.disc('land', 1.0, 0.8, 1.4, 'pgreen2', ol=0)
            g['eden'].append(e)
            g['num'].append(I.text('number', x - 3.0, y - 2.1, str(i + 1), 0.9))
        for x, y in EDEN3[:5]:
            for bx, by in ((-1.2, 1.1), (0.7, -0.3), (1.5, 1.3), (-0.4, -1.5)):
                b = I.disc('bloom', x + bx, y + by, 0.6, 'ppink', ol=0)
                fhide(S, b)
                g['bloom'].append(b)
        # world 1: a city, and the vegetation that eats it
        x, y = EDEN3[0]
        for dx, hh in ((-1.3, 1.2), (-0.65, 1.9), (0.0, 2.5), (0.65, 1.6), (1.3, 1.1)):
            I.rect('tower', x + dx, y + math.sqrt(6.25 - dx * dx) + hh / 2 - 0.05, 0.5, hh, 'pgrey2', ol=0.05)
        for dx, dy, dd in ((-1.5, 2.6, 1.6), (1.5, 2.5, 1.6), (-0.7, 3.2, 1.8), (0.8, 3.1, 1.7), (0.0, 4.2, 1.9),
                           (-1.0, 4.1, 1.4), (0.9, 4.0, 1.3)):
            with S.group('vine', (x + dx, y + dy, 0)) as v:
                I.disc('leaves', 0, 0, dd, 'pgreen2')
            fhide(S, v)
            g['vine'].append(v)
        # world 2: a skyscraper, and the gardener that trims it into a shrub
        x, y = EDEN3[1]
        with S.group('skyscraper', (x + 0.45, y + 2.45, 0)) as tw:
            g['tower'] = tw
            I.rect('tower', 0, 1.6, 1.0, 3.2, 'pgrey2', ol=0.05)
            for wy in (0.6, 1.3, 2.0, 2.7):
                I.rect('window', 0, wy, 0.5, 0.16, 'ink', ol=0)
        with S.group('shrub', (x + 0.45, y + 2.45 + 1.75, 0)) as sh:
            g['shrub'] = sh
            for dx, dy, dd in ((-0.5, 0, 1.2), (0.5, 0, 1.2), (0, 0.45, 1.3)):
                I.disc('leaves', dx, dy, dd, 'pgreen2')
        fhide(S, sh)
        g['trimmer'] = pwarden(S, I, 'trimmer', x - 1.2, y + 2.19, 0.42)
        for dx in (-0.3, 0.25, 0.6):
            c = I.rect('clipping', x + 0.45 + dx, y + 2.45 + 2.9, 0.3, 0.3, 'pgrey2', ol=0)
            fhide(S, c)
            g['clip'].append(c)
        # world 3: a canopy that swallows the planet
        x, y = EDEN3[2]
        for dx, dy, dd in ((-1.4, 1.3, 3.4), (1.4, 1.3, 3.4), (0.0, 2.2, 3.4), (-1.5, -1.0, 3.4), (1.5, -1.0, 3.4), (0.0, -0.2, 4.4)):
            with S.group('canopy', (x + dx, y + dy, 0)) as c:
                I.disc('leaves', 0, 0, dd, 'pforest', ol=0.08)
            fhide(S, c)
            g['canopy'].append(c)
        # worlds 4 and 5: overgrown
        for x, y in EDEN3[3:5]:
            for dx, dy, dd in ((-1.3, 1.4, 2.4), (1.4, 0.9, 2.6), (-0.2, -1.2, 3.0), (0.2, 2.4, 2.0)):
                with S.group('growth', (x + dx, y + dy, 0)) as o:
                    I.disc('leaves', 0, 0, dd, 'pgreen2')
                fhide(S, o)
                g['over'].append(o)
        for i, (x, y) in enumerate(EDEN3[:5]):
            g['stamp'].append(stamp(S, I, 'lost', x + 0.2, y + 0.1, ('LOST',), 2.0, (-12, 8, -7, 11, -9)[i], 6.4, 2.6))
        W = Ink(S, WIPE_Z, WIPE_Z - 1.0)
        with S.group('burnA', (4.5, -40, 0)) as ba:              # the origin is the burning edge, at the top
            g['burnA'] = ba
            W.rect('char', 0, -16, 56, 32, 'pchar', ol=0)
            W.rect('ember', 0, -0.5, 56, 1.0, 'tele', ol=0)
            W.rect('glow', 0, 0.25, 56, 0.5, 'boom', ol=0)
            for k in range(22):
                W.rect('tongue', -26.25 + 2.5 * k, 0.6 + 0.3 * (k % 3), 1.3, 1.3, 'boom' if k % 2 else 'tele', rot=45, ol=0)
        fhide(S, ba)


def play3(S, G):
    g, X = G[3], PX[2]
    heading(S, 3)

    shot(S, 'P3a', 32.0, 36.4, 'The five completed garden worlds bloom with life.', glide(view(X, 0.1, 30), view(X, 0.1, 28.5)), ease='lin')
    for k, b in enumerate(g['bloom']):
        fshow(S, b, 32.5 + 0.07 * k, 0.25)
    tell(S, 33.0, 3)

    shot(S, 'P3b', 36.4, 41.1, 'Then things go wrong: plants eat a city, a gardener trims a skyscraper into a shrub, a canopy swallows a planet.',
         glide(view(X, 4.4, 23), view(X, 4.4, 21.5)), ease='lin')
    for k, v in enumerate(g['vine']):
        fshow(S, v, 36.7 + 0.22 * k, 0.3)
    tr = g['trimmer']
    S.move(tr['armA'], 37.4, 37.6, rot=(0, 0, 20))
    for k in range(9):
        S.key(tr['armA'], 37.6 + 0.2 * (k + 1), rot=(0, 0, -25 if k % 2 == 0 else 20))
    S.move(g['tower'], 38.0, 39.2, scl=(1, 0.42, 1))
    fshow(S, g['shrub'], 38.5, 0.7)
    for k, c in enumerate(g['clip']):
        p = S.nodes[c].pos
        fshow(S, c, 38.1 + 0.3 * k, 0.05)
        S.key(c, 38.75 + 0.3 * k, pos=(p[0] + 0.9 + 0.3 * k, p[1] - 3.2, p[2]), ease='in')
        fgone(S, c, 38.75 + 0.3 * k, 0.05)
    for k, c in enumerate(g['canopy']):
        fshow(S, c, 39.1 + 0.22 * k, 0.35)
    for k, o in enumerate(g['over']):
        fshow(S, o, 39.9 + 0.12 * k, 0.3)

    shot(S, 'P3c', 41.1, 43.0, 'Five massive stamps slam onto the planets: LOST. LOST. LOST. LOST. LOST.', hold(view(X, 0.1, 30)), shake=0.3)
    for k, s in enumerate(g['stamp']):
        slam(S, s, 41.25 + 0.3 * k)

    shot(S, 'P3d', 43.0, 47.5, 'The sixth planet disappears from the chart.', glide(view(X, 0.1, 30), view(X + 4.5, -1.6, 21)))
    tell(S, 43.3, 4)
    fgone(S, g['eden'][5], 46.3, 0.35)
    fgone(S, g['num'][5], 46.3, 0.35)

    # the page burns away: a charred sheet with a burning edge climbs the picture
    cam = view(X + 4.5, -1.6, 21)
    shot(S, 'P3e', 47.5, 49.0, 'A page burns away.', hold(cam))
    S.note('TRANSITION: the page burns away', 1.4, at=47.55)
    x0, x1, y0, y1 = frame(cam)
    ya, yb = toward(cam, 0, y0)[1] - 2.6, toward(cam, 0, y1)[1] + 0.8
    ba = g['burnA']
    S.nodes[ba].keys[0] = (0.0, (4.5, ya, 0.0), (0.0, 0.0, 0.0), (0.0, 0.0, 1.0), 0)
    fshow(S, ba, 47.55, 0.02)
    S.key(ba, 48.95, pos=(4.5, yb, 0), ease='in')
    fgone(S, ba, 49.0, 0.02)
    # words cannot be covered, so each goes out as the burning edge reaches it
    k = (WIPE_Z - cam[0][2]) / -cam[0][2]
    for n in g['num'][:5] + g['stamp']:
        wy = S.nodes[n].pos[1] - 1.2
        need = cam[0][1] + (wy - cam[0][1]) * k
        u = math.sqrt(min(1.0, max(0.0, (need - ya) / (yb - ya))))
        fgone(S, n, 47.57 + 1.38 * u, 0.06)


# ---- page 4, 0:49: THE ASHCLOAK ---------------------------------------------------
def page4(S, G):
    I = Ink(S)
    g = G[4] = {'fire': [], 'refugee': [], 'banner': [], 'guard': [], 'strip': []}
    GY = -4.2
    with S.group('page4', (PX[3], 0, 0)):
        for x, y, d in ((-3.2, 6.4, 2.4), (3.0, 7.0, 1.7)):    # burning worlds in the sky
            I.disc('world', x, y, d, 'pgrey')
            g['fire'].append(flame(S, I, 'fire', x - 0.3 * d, y + 0.5 * d, 0.7 * d))
            g['fire'].append(flame(S, I, 'fire', x + 0.3 * d, y + 0.42 * d, 0.5 * d))
        for k, hh in enumerate((5.2, 7.6, 4.0, 6.4, 3.2, 4.8)):  # a ruined city
            x, mat = -18.0 + 2.3 * k, 'pdark' if k % 2 else 'pgrey'
            I.rect('ruin', x, GY + hh / 2, 1.7, hh, mat)
            I.rect('broken', x + 0.25, GY + hh - 0.1, 1.2, 1.2, mat, rot=30 + 15 * (k % 2), ol=0)
            if k % 2 == 0:
                g['fire'].append(flame(S, I, 'fire', x, GY + hh + 0.9, 1.5))
        for k in range(5):
            I.disc('smoke', -17.5 + 2.3 * k, GY + 9.0 + 0.7 * (k % 2), 2.0 + 0.4 * (k % 3), 'psmoke', ol=0)
        I.line('ground', -40, GY, 19, GY, 0.1)
        for k in range(7):
            g['refugee'].append(person(S, I, 'refugee', -9.0 + 1.33 * k, GY, 1.7 + 0.2 * (k % 3), ('pbrown', 'pgrey', 'pteal')[k % 3],
                                       pack=(k % 2 == 0)))
        for x in (9.0, 12.6, 16.2):
            with S.group('banner', (x, GY, 0)) as b:
                I.rect('pole', 0, 4.2, 0.22, 8.4, 'pdark', ol=0.05)
                I.rect('flag', 1.25, 6.4, 2.3, 3.6, 'crimson2')
                I.rect('mark', 1.25, 6.6, 0.8, 0.8, 'pdark', rot=45, ol=0)
            S.nodes[b].keys.append((0.0, S.nodes[b].pos, (0.0, 0.0, 0.0), (1.0, 0.0, 1.0), 0))    # folded flat until it rises
            g['banner'].append(b)
        for x in (7.6, 11.2, 14.8):
            g['guard'].append(trooper(S, I, 'guardian', x, GY, 3.2, face=-1))
        g['officer'] = trooper(S, I, 'officer', 4.2, GY, 3.2, face=-1, officer=True)
        # the list of regulations: two lengths hanging from the officer's hand, then a ribbon along the ground
        for k in range(2):
            with S.group('strip', (2.41, -2.1 - 0.5 - 1.05 * k, 0)) as st:
                I.rect('paper', 0, 0, 1.3, 1.05, 'parch2', ol=0.06)
                I.rect('rule', -0.1, 0.22, 0.8, 0.07, 'ink', ol=0)
                I.rect('rule', 0.0, -0.18, 0.9, 0.07, 'ink', ol=0)
            fhide(S, st)
            g['strip'].append((st, -1.0))
        for k in range(28):
            x = 1.76 - 0.625 - 1.25 * k
            with S.group('strip', (x, GY + 0.45, 0)) as st:
                I.rect('paper', 0, 0, 1.25, 0.8, 'parch2', ol=0.06)
                for dx in (-0.36, 0.0, 0.36):
                    I.rect('rule', dx, 0.02 if dx else -0.06, 0.07, 0.5 if dx else 0.36, 'ink', ol=0)
            fhide(S, st)
            g['strip'].append((st, x - 0.625))
        with S.group('roll', (1.76, GY + 0.66, 0)) as rl:
            g['roll'] = rl
            I.disc('paper', 0, 0, 1.3, 'parch2', ol=0.07)
            I.line('turn', -0.5, 0, 0.5, 0, 0.08)
            I.disc('core', 0, 0, 0.4, 'pbrown', ol=0.04)
        fhide(S, rl)
        W = Ink(S, WIPE_Z, WIPE_Z - 1.0)
        with S.group('burnB', (-6, 0, 0)) as bb:                 # the origin is the burning edge, at the bottom
            g['burnB'] = bb
            W.rect('char', 0, 18, 64, 36, 'pchar', ol=0)
            W.rect('ember', 0, 0.5, 64, 1.0, 'tele', ol=0)
            W.rect('glow', 0, -0.25, 64, 0.5, 'boom', ol=0)
            for k in range(25):
                W.rect('tongue', -30 + 2.5 * k, -0.6 - 0.3 * (k % 3), 1.3, 1.3, 'boom' if k % 2 else 'tele', rot=45, ol=0)


def play4(S, G):
    g, X = G[4], PX[3]
    GY = -4.2
    heading(S, 4)

    cam = view(X - 6, 1.0, 26)
    shot(S, 'P4a', 49.0, 53.3, 'The burnt page lifts away: devastated cities, and refugees fleeing burning worlds.',
         glide(cam, view(X - 3, 1.0, 26)), ease='lin')
    x0, x1, y0, y1 = frame(cam)
    ya, yb = toward(cam, 0, y0)[1] - 1.2, toward(cam, 0, y1)[1] + 2.8
    S.nodes[g['burnB']].pos = (-6.0, ya, 0.0)
    S.move(g['burnB'], 49.0, 49.7, pos=(-6, yb, 0), ease='io')
    fgone(S, g['burnB'], 49.7, 0.02)
    tell(S, 49.5, 5)
    for n in g['fire']:
        flicker(S, n, 49.0, 53.4)
    for k, r in enumerate(g['refugee']):
        p = S.nodes[r].pos
        S.move(r, 49.0, 58.0, pos=(p[0] + 3.2, p[1], 0), ease='lin')

    shot(S, 'P4b', 53.3, 58.0, 'Armored figures extend their hands toward the survivors. Crimson banners rise.',
         glide(view(X + 7, 0.6, 20), view(X + 8, 0.6, 18.5)), ease='lin')
    for k, gd in enumerate(g['guard']):
        S.move(gd['arm'], 53.6 + 0.2 * k, 54.3 + 0.2 * k, rot=(0, 0, 8))
    for k, b in enumerate(g['banner']):
        S.move(b, 55.2 + 0.35 * k, 56.2 + 0.35 * k, scl=(1, 1, 1), ease='out')

    shot(S, 'P4c', 58.0, 65.0, 'An Ashcloak officer unrolls an enormous list of regulations. It keeps unrolling.',
         glide(view(X + 3.4, -1.0, 15), view(X - 28, -1.6, 15)), ease='in')
    tell(S, 58.3, 6)
    S.move(g['officer']['arm'], 58.1, 58.4, rot=(0, 0, -4))
    speed, t_roll = 5.6, 58.9
    for k, (st, edge) in enumerate(g['strip']):
        if k < 2:
            fshow(S, st, 58.45 + 0.17 * k, 0.1)                 # the two hanging lengths
        else:
            fshow(S, st, t_roll + (1.76 - edge) / speed - 0.12, 0.08)
    rl = g['roll']
    fshow(S, rl, t_roll - 0.1, 0.1)
    dist = speed * (65.0 - t_roll)
    S.key(rl, 65.0, pos=(1.76 - dist, GY + 0.66, 0), rot=(0, 0, math.degrees(dist / 0.65)), ease='lin')


# ---- page 5, 1:05: SEVENTEEN WORLDS AT WAR ----------------------------------------
def page5(S, G):
    I = Ink(S)
    g = G[5] = {'red': [], 'ship': [], 'fire': [], 'badge': [], 'burst': [], 'soldier': [], 'scarf': []}
    spots = [(x, y, d) for x, y, d, m in TRIO] + [(x, y, d) for x, y, d, m, c in CHART]
    with S.group('page5', (PX[4], 0, 0)):
        g['world'], links, darts = chart(S, I, False)
        for x, y, d in spots:
            with S.group('red', (x, y, 0)) as r:
                I.disc('glow', 0, 0, d, 'crimson2')
            fhide(S, r)
            g['red'].append(r)
        for x, y, d, m, city in CHART:
            if city:
                f = flame(S, I, 'fire', x + 0.1, y + d * 0.5 + d * 0.5, 0.6 * d)
                fhide(S, f)
                g['fire'].append(f)
        for k in NINE:
            x, y, d = spots[k]
            with S.group('badge', (x, y, 0)) as b:
                I.rect('mark', 0, 0, 0.62 * d, 0.62 * d, 'indigo2', rot=45, ol=0.06)
                I.disc('dot', 0, 0, 0.2 * d, 'parch2', ol=0)
            fhide(S, b)
            g['badge'].append(b)
        for k in (2, 10, 3, 12):                                # warships come down over four worlds
            x, y, d, m, city = CHART[k]
            sh = aship(S, I, 'warship', x, y + d * 0.5 + (1.9 if city else 1.0), 0.8, face=1 if x < 0 else -1)
            fhide(S, sh)
            g['ship'].append(sh)
        with S.group('insignia', (0, 0.4, 0)) as ins:           # a stand-in: the faction crests are not drawn yet
            g['insignia'] = ins
            I.disc('seal', 0, 0, 8.0, 'crimson2', ol=0.12)
            I.disc('field', 0, 0, 6.2, 'pdark', ol=0)
            I.line('stroke', -1.5, -1.9, 0, 2.1, 0.55, 'parch2')
            I.line('stroke', 1.5, -1.9, 0, 2.1, 0.55, 'parch2')
            I.line('bar', -0.95, -0.5, 0.95, -0.5, 0.45, 'parch2')
        g['flood'] = I.disc('flood', 0, -2, 80, 'boom', ol=0)
        fhide(S, g['flood'])
        for x, y, d in ((-8.3, 2.6, 4), (12.6, 0.4, 5), (-13.2, -0.8, 5), (8.6, 5.4, 5), (0, 0, 6), (-9.6, -5.4, 7), (15.8, -5.4, 7),
                        (-15.6, 5.2, 8), (3.8, -5.8, 8), (-2.2, 6.4, 8), (9.4, -4.4, 9), (-4, -0.9, 10), (16.6, 4.6, 10),
                        (-16, -5, 11), (4, 1.3, 12)):
            g['burst'].append(burst(S, I, 'blast', x, y, d))
        # insert, above and to the left: soldiers march beneath enormous iron banners
        I = Ink(S)                                              # an insert is its own picture, so its stack starts again
        ax, ay = -20.0, 28.0 - 2.6
        I.line('ground', ax - 14, ay, ax + 14, ay, 0.1)
        with S.group('march', (ax - 1.5, ay, 0)) as mr:
            g['march'] = mr
            for bx in (-5.6, -0.6, 4.4):
                I.rect('pole', bx, 3.2, 0.26, 6.4, 'pdark', ol=0.05)
                I.rect('iron', bx + 1.35, 4.5, 2.4, 3.4, 'pash')
                I.rect('mark', bx + 1.35, 4.7, 0.9, 0.9, 'crimson2', rot=45, ol=0)
            for k in range(8):
                g['soldier'].append(trooper(S, I, 'soldier', -7.6 + 1.9 * k, 0, 2.4))
            for k in (0, 1):                                    # the two who will desert
                with S.under(g['soldier'][k]['g']):
                    sc = I.rect('scarf', 0, 2.4 * 0.72, 0.95, 0.26, 'indigo2', ol=0)
                fhide(S, sc)
                g['scarf'].append(sc)
        # insert, above and to the right: the white flag
        I = Ink(S)
        with S.group('plea', (20, 28, 0)):
            I.disc('globe', -3.0, -0.8, 4.6, 'pblue')
            I.disc('land', -3.6, -0.2, 1.6, 'pgreen', ol=0)
            I.disc('land', -2.2, -1.7, 1.2, 'pgreen', ol=0)
            with S.group('whiteflag', (-3.0, 1.5, 0)) as wf:
                g['whiteflag'] = wf
                I.line('stick', 0, 0, 0, 1.6, 0.09)
                I.rect('flag', 0.55, 1.25, 1.0, 0.66, 'white', ol=0.06)
            fhide(S, wf)
            g['stamper'] = trooper(S, I, 'stamper', 4.6, -3.1, 3.2, face=-1)
            with S.under(g['stamper']['arm']):
                I.rect('handle', 1.41 + 0.5, 0, 1.0, 0.26, 'pbrown', ol=0.05)
                I.rect('block', 1.41 + 1.15, 0, 0.45, 1.1, 'pdark', ol=0.05)
            g['denied'] = stamp(S, I, 'denied', -2.6, -0.3, ('REQUEST', 'DENIED'), 1.25, 8, 6.8, 3.3)


def play5(S, G):
    g, X = G[5], PX[4]
    ins = g['insignia']
    heading(S, 5)

    shot(S, 'P5a', 65.0, 65.6, 'The Ashcloak insignia slams onto the galactic map.', hold(view(X, 0, 30)), shake=0.4)
    S.nodes[ins].keys.append((0.0, (0.0, 0.4, 0.0), (0.0, 0.0, 0.0), (3.4, 3.4, 1.0), 0))
    S.move(ins, 65.0, 65.15, scl=(1, 1, 1), ease='in')
    S.move(ins, 65.6, 66.2, pos=(3.0, 7.0, 0), scl=(0.36, 0.36, 1))

    shot(S, 'P5b', 65.6, 67.9, 'Seventeen planets glow red.', glide(view(X, 0, 30), view(X, 0, 28)), ease='lin')
    for k, r in enumerate(g['red']):
        fshow(S, r, 65.8 + 0.115 * k, 0.2)
    tell(S, 66.0, 7)

    shot(S, 'P5c', 67.9, 69.6, 'Soldiers march beneath enormous iron banners.', hold(view(X - 20, 28.4, 13)))
    mr = g['march']
    ay = 28.0 - 2.6
    S.move(mr, 67.9, 69.6, pos=(-20 + 2.0, ay, 0), ease='lin')
    for k, sd in enumerate(g['soldier']):
        x = -7.6 + 1.9 * k
        bob(S, sd['g'], 67.9 + 0.1 * (k % 2), 69.6, x, 0)

    shot(S, 'P5d', 69.6, 72.0, 'Warships descend. Cities burn.', glide(view(X, 1.5, 24), view(X, 1.5, 22)), ease='lin')
    for k, sh in enumerate(g['ship']):
        p = S.nodes[sh].pos
        S.nodes[sh].keys[0] = (0.0, (p[0], p[1] + 12.0, p[2]), (0.0, 0.0, 0.0), (0.0, 0.0, 1.0), 0)
        fshow(S, sh, 69.6, 0.02)
        S.move(sh, 69.75 + 0.22 * k, 70.75 + 0.22 * k, pos=p, ease='out')
    for k, f in enumerate(g['fire']):
        fshow(S, f, 70.5 + 0.2 * k, 0.2)
        flicker(S, f, 70.7 + 0.2 * k, 72.0)

    shot(S, 'P5e', 72.0, 76.0, 'One planet shows a little white flag. An Ashcloak soldier stamps it: REQUEST DENIED.', hold(view(X + 20, 28.2, 13)))
    wf, st = g['whiteflag'], g['stamper']
    fshow(S, wf, 72.3, 0.2)
    for k in range(5):
        S.key(wf, 72.75 + 0.22 * k, rot=(0, 0, 12 if k % 2 == 0 else -12))
    S.move(st['arm'], 72.9, 73.3, rot=(0, 0, 58))
    S.key(st['arm'], 73.56, rot=(0, 0, -2), ease='in')
    S.move(st['g'], 73.34, 73.56, pos=(2.0, -3.1, 0), ease='in')
    slam(S, g['denied'], 73.56, big=1.8)
    S.key(wf, 73.7, rot=(0, 0, -50), ease='out')
    S.move(st['g'], 73.8, 74.3, pos=(3.6, -3.1, 0))
    S.move(st['arm'], 73.8, 74.3, rot=(0, 0, -70))

    shot(S, 'P5f', 76.0, 81.0, 'The illustrated explosions fill the frame.', glide(view(X, 0, 30), view(X, 0, 26)), ease='lin', shake=0.25)
    for k, b in enumerate(g['burst']):
        fshow(S, b, 76.15 + 0.26 * k, 0.3)
        S.key(b, 80.9, scl=(1.25, 1.25, 1), ease='lin')
        fgone(S, b, 81.0, 0.02)
    fshow(S, g['flood'], 79.9, 0.8, ease='in')
    fgone(S, g['flood'], 81.0, 0.02)
    for sh in g['ship']:
        fgone(S, sh, 81.0, 0.02)
    for f in g['fire']:
        fgone(S, f, 81.0, 0.02)


# ---- page 6, 1:21: THE OUTLAWS -----------------------------------------------------
def page6(S, G):
    I = Ink(S)
    g = G[6] = {'crowd': [], 'chimney': [], 'poser': [], 'leg': [], 'dust': []}
    with S.group('page6', (PX[5], 0, 0)):
        I.line('ground', -9, -5.6, 9, -5.6, 0.1)
        I.rect('pole', -3.2, 0.6, 0.3, 12.4, 'pbrown')
        with S.group('flag', (-3.2, -3.6, 0)) as fl:
            g['flag'] = fl
            I.rect('cloth', 3.25, 0, 6.2, 3.6, 'indigo2')
            I.rect('stripe', 3.25, -1.0, 6.2, 0.5, 'parch2', ol=0)
            I.rect('star', 2.0, 0.55, 1.1, 1.1, 'parch2', rot=45, ol=0)
        for k, (x, cloth) in enumerate(((-7.0, 'pbrown'), (-5.2, 'pteal'), (-1.2, 'ppatch'), (0.6, 'pindigo'), (2.4, 'pbrown'),
                                        (4.2, 'pplum'), (6.0, 'pteal'))):
            p = person(S, I, 'rebel', x, -5.6, 2.3 + 0.25 * (k % 3), cloth, face=1 if x < -3.2 else -1, fist=True)
            fhide(S, p)
            g['crowd'].append(p)

        # insert, above and to the left: workers sabotage factories
        I = Ink(S)                                              # an insert is its own picture, so its stack starts again
        with S.group('sabotage', (-20, 28, 0)):
            I.line('ground', -11, -2.8, 11, -2.8, 0.1)
            for cx in (-4.9, -3.1):
                with S.group('chimney', (cx, 0.3, 0)) as ch:
                    I.rect('stack', 0, 1.5, 0.8, 3.0, 'pgrey2')
                    I.rect('rim', 0, 3.0, 1.1, 0.3, 'pdark', ol=0.04)
                g['chimney'].append(ch)
            I.rect('factory', -2.6, -1.2, 8.4, 3.2, 'pdark')
            for k in range(3):
                I.rect('roof', -5.4 + 2.8 * k, 0.4, 2.0, 2.0, 'pdark', rot=45, ol=0)
            I.rect('mark', -5.6, -1.2, 0.9, 0.9, 'crimson2', rot=45, ol=0)
            with S.group('gear', (-1.6, -1.2, 0)) as gr:
                g['gear'] = gr
                I.rect('tooth', 0, 0, 3.0, 0.6, 'pgrey2', ol=0.05)
                I.rect('tooth', 0, 0, 0.6, 3.0, 'pgrey2', ol=0.05)
                I.disc('wheel', 0, 0, 2.2, 'pgrey2', ol=0.05)
                I.disc('hub', 0, 0, 0.6, 'ink', ol=0)
            g['worker'] = person(S, I, 'worker', 5.0, -2.8, 2.4, 'pbrown', face=-1, fist=True)
            with S.group('wrench', (4.3, -0.5, 0)) as wr:
                g['wrench'] = wr
                I.rect('shaft', 0, 0, 1.1, 0.18, 'ink', ol=0)
                I.rect('jaw', 0.55, 0, 0.3, 0.5, 'ink', ol=0)
            fhide(S, wr)
            g['pow'] = burst(S, I, 'pow', -1.6, -1.2, 3.6)

        # insert, straight above: settlers steal ships and supplies
        I = Ink(S)
        with S.group('theft', (0, 28, 0)):
            I.line('ground', -11, -2.8, 11, -2.8, 0.1)
            I.rect('depot', -6.2, -1.3, 4.4, 3.0, 'pash')
            I.rect('mark', -6.2, -1.0, 0.9, 0.9, 'crimson2', rot=45, ol=0)
            for cx, cy in ((-3.1, -2.3), (-2.0, -2.3), (-2.55, -1.3)):
                I.rect('crate', cx, cy, 1.0, 1.0, 'pbrown')
            g['guard'] = trooper(S, I, 'guard', -0.4, -2.8, 2.6)
            with S.group('getaway', (3.4, -0.9, 0)) as gw:
                g['getaway'] = gw
                I.line('rope', 0.2, -0.4, 0.2, -1.3, 0.07)
                for cx, cy in ((-0.35, -1.75), (0.75, -1.75), (0.2, -0.95)):
                    I.rect('crate', cx, cy, 0.8, 0.8, 'pbrown', ol=0.05)
                with S.group('hull', (0, 0, 0), scl=(1.25, 1.25, 1)):
                    oship(S, I, 'ship', 0, 0)
                person(S, I, 'settler', -0.6, 0.55, 1.1, 'pteal', fist=True)
                person(S, I, 'settler', 0.5, 0.55, 1.1, 'pplum', face=-1, fist=True)

        # insert, above and to the right: the wanted poster
        I = Ink(S)
        with S.group('poster', (24, 28.3, 0)):
            I.rect('sheet', 0, 0, 6.0, 7.8, 'parch2', ol=0.12)
            I.disc('nail', 0, 3.55, 0.24, 'ink', ol=0)
            I.text('wanted', 0, 2.7, 'WANTED:', 1.05)
            I.rect('picture', 0, 0.3, 3.1, 3.1, 'parch3', ol=0.06)
            I.rect('shoulders', 0, -0.72, 2.3, 0.9, 'pindigo', ol=0.05)
            I.rect('hood', 0, 0.75, 1.7, 1.7, 'pindigo', rot=45, ol=0.05)
            I.disc('face', 0, 0.5, 1.3, 'pskin', ol=0.05)
            I.disc('eye', -0.27, 0.6, 0.14, 'ink', ol=0)
            I.disc('eye', 0.27, 0.6, 0.14, 'ink', ol=0)
            I.rect('grin', 0, 0.2, 0.5, 0.08, 'ink', ol=0)
            I.text('charge', 0, -2.2, 'EXISTING WITHOUT', 0.47)
            I.text('charge', 0, -2.9, 'PERMISSION', 0.47)

        # insert, straight below: the heroic pose
        I = Ink(S)
        with S.group('pose', (0, -28, 0)):
            I.line('ground', -11, -2.6, 11, -2.6, 0.1)
            with S.group('stolen', (0, -0.2, 0)) as sh:
                g['stolen'] = sh
                for lx, sgn in ((-2.8, 1), (2.8, -1)):
                    with S.group('leg', (lx, 0.1, 0)) as lg:
                        I.line('strut', 0, 0, 0, -2.5, 0.22, 'pdark')
                        I.rect('foot', 0, -2.45, 0.9, 0.2, 'pdark', ol=0)
                    g['leg'].append((lg, sgn))
                I.rect('nose', 4.5, 1.3, 1.9, 1.9, 'phull', rot=45)
                I.line('mast', -2.6, 2.4, -2.6, 4.2, 0.12)
                I.rect('pennant', -3.5, 3.9, 1.7, 0.6, 'indigo2', ol=0.05)
                I.rect('hull', 0, 1.3, 9.0, 2.6, 'phull')
                I.rect('patch', -1.6, 1.6, 2.0, 1.1, 'ppatch', ol=0.05)
                I.rect('canvas', 0.8, 2.75, 4.4, 0.5, 'pcanvas', ol=0.05)
                I.rect('oldmark', 2.6, 1.3, 1.0, 1.0, 'crimson2', rot=45, ol=0.04)
                I.line('paint', 1.9, 0.6, 3.3, 2.0, 0.26, 'indigo2')
            for k, (x, cloth) in enumerate(((-3.2, 'pteal'), (-1.6, 'pbrown'), (0.0, 'pindigo'), (1.6, 'pplum'), (3.2, 'ppatch'))):
                g['poser'].append(person(S, I, 'outlaw', x, -2.6, 1.9 + 0.1 * (k % 3), cloth, face=1 if k < 3 else -1, fist=True))
            for x in (-5.6, 5.6):
                for dx, dy, dd in ((0.0, 0.0, 1.5), (0.9, 0.35, 1.2), (1.7, -0.1, 1.0)):
                    d = I.disc('dust', x + (dx if x > 0 else -dx), -2.2 + dy, dd, 'pgrey2', ol=0)
                    fhide(S, d)
                    g['dust'].append(d)

        W = Ink(S, WIPE_Z, WIPE_Z - 1.0)
        for side, name in ((-1, 'tornL'), (1, 'tornR')):          # the crimson banner, in two halves
            with S.group(name, (side * 12.0, -2.0, 0)) as hf:
                g[name] = hf
                W.rect('cloth', 0, 0, 24, 30, 'crimson2', ol=0)
                W.rect('hem', 0, 13.2, 24, 1.4, 'pdark', ol=0)
                for k in range(9):
                    if (k % 2 == 0) == (side < 0):
                        W.rect('tooth', -side * 12.0, -13.0 + 3.25 * k, 2.3, 2.3, 'crimson2', rot=45, ol=0)


def play6(S, G):
    g, X = G[6], PX[5]
    g5, X5 = G[5], PX[4]
    heading(S, 6)

    shot(S, 'P6a', 81.0, 84.8, 'A crimson banner tears in half. Beneath it, an indigo flag rises.', glide(view(X, 0, 26), view(X, 0.6, 22)))
    for name, side in (('tornL', -1), ('tornR', 1)):
        S.move(g[name], 81.15, 81.95, pos=(side * 38.0, -2.0 + side * 3.0, 0), rot=(0, 0, -side * 9.0), ease='in')
        fgone(S, g[name], 82.0, 0.02)
    S.move(g['flag'], 81.6, 82.9, pos=(-3.2, 4.6, 0), ease='out')
    for k, p in enumerate(g['crowd']):
        fshow(S, p, 82.9 + 0.2 * k, 0.2)
    tell(S, 82.0, 8)

    shot(S, 'P6b', 84.8, 86.6, 'Across nine of the seventeen worlds, resistance symbols appear.', hold(view(X5, 0, 29)))
    for k, b in enumerate(g5['badge']):
        fshow(S, b, 85.0 + 0.15 * k, 0.2)

    shot(S, 'P6c', 86.6, 87.7, 'Deserters flee military formations.', hold(view(X5 - 20, 28.4, 13)))
    ay = 28.0 - 2.6
    S.move(g5['march'], 86.6, 87.7, pos=(-20 + 4.2, ay, 0), ease='lin')
    for k, sd in enumerate(g5['soldier']):
        x = -7.6 + 1.9 * k
        if k < 2:
            fshow(S, g5['scarf'][k], 86.72 + 0.08 * k, 0.06)
            S.move(sd['g'], 86.75 + 0.08 * k, 86.87 + 0.08 * k, scl=(-1, 1, 1))
            S.key(sd['g'], 87.68, pos=(x - 9.5, 0, 0), ease='in')
        else:
            bob(S, sd['g'], 86.6 + 0.1 * (k % 2), 87.7, x, 0)

    shot(S, 'P6d', 87.7, 88.8, 'Workers sabotage factories.', hold(view(X - 20, 28.2, 13)))
    gr, wr = g['gear'], g['wrench']
    S.move(gr, 86.0, 88.06, rot=(0, 0, -620), ease='lin')
    S.key(gr, 88.14, rot=(0, 0, -606), ease='out')
    fshow(S, wr, 87.76, 0.05)
    S.move(wr, 87.82, 88.06, pos=(-1.3, -1.0, 0), rot=(0, 0, 540), ease='lin')
    fgone(S, wr, 88.06, 0.04)
    fshow(S, g['pow'], 88.05, 0.12)
    fgone(S, g['pow'], 88.45, 0.2)
    S.move(g['chimney'][0], 88.1, 88.6, rot=(0, 0, 34), ease='in')
    S.move(g['chimney'][1], 88.18, 88.7, rot=(0, 0, -22), ease='in')

    shot(S, 'P6e', 88.8, 89.9, 'Settlers steal ships and supplies.', hold(view(X + 0.8, 28.2, 13)))
    S.move(g['getaway'], 88.85, 89.88, pos=(11.5, 5.4, 0), rot=(0, 0, 14), ease='in')
    S.move(g['guard']['arm'], 88.85, 89.0, rot=(0, 0, 62))
    for k in range(5):
        S.key(g['guard']['arm'], 89.0 + 0.16 * (k + 1), rot=(0, 0, 40 if k % 2 == 0 else 66))
    fgone(S, g['getaway'], 89.9, 0.02)

    shot(S, 'P6f', 89.9, 91.95, 'A wanted poster reads: WANTED: EXISTING WITHOUT PERMISSION.', glide(view(X + 24, 28.3, 16.4), view(X + 24, 28.3, 15.6)),
         ease='lin')

    shot(S, 'P6g', 91.95, 92.95, 'A group poses heroically beneath a stolen ship.', glide(view(X, -27.6, 15.6), view(X, -27.6, 15)), ease='lin')
    shot(S, 'P6h', 92.95, 93.6, 'The ship immediately falls off its landing gear.', hold(view(X, -27.6, 15)), shake=0.14)
    S.move(g['stolen'], 93.0, 93.16, pos=(0, -2.05, 0), rot=(0, 0, -5), ease='in')
    for lg, sgn in g['leg']:
        S.move(lg, 93.0, 93.16, rot=(0, 0, -sgn * 76), ease='in')
    for k, p in enumerate(g['poser']):
        q = S.nodes[p].pos
        S.move(p, 93.12 + 0.03 * k, 93.27 + 0.03 * k, pos=(q[0], q[1] + 0.55, 0), ease='out')
        S.key(p, 93.45 + 0.03 * k, pos=q, ease='in')
    for k, d in enumerate(g['dust']):
        fshow(S, d, 93.14 + 0.04 * (k % 3), 0.3, k=1.5)
        fgone(S, d, 93.9 + 0.1 * (k % 3), 0.5)
    shot(S, 'P6i', 93.6, 97.0, 'The group holds its pose in front of the fallen ship.', glide(view(X, -27.6, 15), view(X, -27.6, 14.2)), ease='lin')
    tell(S, 93.35, 9)


# ---- page 7, 1:37: THE LAST GARDEN -------------------------------------------------
ROUTE_Y = 1.3
SHIP_X = (6.0, 52.8)            # the small ship's journey, in metres from page 7's middle
SHIP_T = (100.4, 105.3)


def ship_x(t):
    u = min(1.0, max(0.0, (t - SHIP_T[0]) / (SHIP_T[1] - SHIP_T[0])))
    return SHIP_X[0] + (SHIP_X[1] - SHIP_X[0]) * (u * u * (3.0 - 2.0 * u))


def when_ship_at(x):
    lo, hi = SHIP_T
    for i in range(40):
        mid = (lo + hi) / 2
        if ship_x(mid) < x:
            lo = mid
        else:
            hi = mid
    return lo


def page7(S, G):
    I = Ink(S)
    g = G[7] = {'dot': [], 'trail': []}
    FY = -4.0
    with S.group('page7', (PX[6], 0, 0)):
        I.line('floor', -12, FY, 12, FY, 0.1)
        I.rect('leg', -3.6, -3.0, 0.4, 2.0, 'pbrown')
        I.rect('leg', 4.6, -3.0, 0.4, 2.0, 'pbrown')
        I.rect('table', 0.5, -1.9, 11.0, 0.5, 'pbrown')
        with S.group('chart', (-3.9, 2.5, 0), (0, 0, 14)) as ch:
            g['chart'] = ch
            I.rect('paper', 0, 0, 6.0, 3.6, 'parch2', ol=0.08)
        g['glow'] = I.disc('glow', 4.6, -0.5, 8.4, 'pglow', ol=0)
        fhide(S, g['glow'])
        with S.under(ch):                                       # the chart's ink goes over the lantern light
            I.line('coast', -2.6, 1.2, -1.2, 0.9, 0.06)
            I.line('coast', -1.2, 0.9, -0.6, 1.4, 0.06)
            I.line('coast', 0.6, -1.3, 2.4, -1.0, 0.06)
            I.rect('rose', -2.2, -1.1, 0.6, 0.6, 'pgrey', rot=45, ol=0.04)
            for dx, dy in ((-1.6, 0.2), (0.2, 1.2), (1.5, -0.3), (2.3, 1.3), (-0.4, -1.2)):
                I.rect('star', dx, dy, 0.18, 0.18, 'ink', rot=45, ol=0)
            for k in range(6):
                d = I.disc('route', -2.2 + 0.9 * k, -1.0 + 0.42 * k, 0.3, 'pindigo', ol=0)
                fhide(S, d)
                g['dot'].append(d)
        with S.group('navigator', (-7.4, FY, 0)):
            I.rect('cloak', 0, 1.7, 2.2, 3.4, 'pdark')
            I.rect('hood', 0.05, 3.85, 1.9, 1.9, 'pindigo', rot=45)
            I.disc('face', 0.3, 3.6, 0.95, 'pskin', ol=0.05)
            with S.group('arm', (0.8, 2.7, 0), (0, 0, 20)) as na:
                g['navarm'] = na
                I.rect('sleeve', 1.1, 0, 2.2, 0.36, 'pdark')
                I.disc('hand', 2.2, 0, 0.4, 'pskin', ol=0.05)
        with S.group('lantern', (5.0, -1.65, 0)):
            I.disc('ring', 0, 1.45, 0.5, 'ink', ol=0)
            I.disc('hole', 0, 1.45, 0.3, 'parch', ol=0)
            I.rect('base', 0, 0.1, 0.9, 0.2, 'pdark', ol=0.04)
            I.rect('glass', 0, 0.65, 0.7, 0.9, 'pgrey2', ol=0.05)
            g['lit'] = I.rect('light', 0, 0.65, 0.7, 0.9, 'boom', ol=0)
            I.rect('cap', 0, 1.2, 0.9, 0.2, 'pdark', ol=0.04)
        fhide(S, g['lit'])
        x = 4.0
        while x < 55.7:                                         # the forgotten route, one dot at a time
            d = I.disc('route', x, ROUTE_Y, 0.3, 'pindigo', ol=0)
            fhide(S, d)
            g['trail'].append((d, x))
            x += 1.5
        rng = random.Random(3)
        for k in range(16):
            sx, sy = 13 + 2.6 * k + rng.uniform(-0.8, 0.8), rng.choice((-1, 1)) * rng.uniform(1.6, 5.2) + ROUTE_Y
            I.rect('star', sx, sy, 0.22, 0.22, 'ink', rot=45, ol=0)
        g['ship'] = oship(S, I, 'smallship', SHIP_X[0], ROUTE_Y)
        fhide(S, g['ship'])


def play7(S, G):
    g, X = G[7], PX[6]
    X8 = PX[7]
    heading(S, 7)

    shot(S, 'P7a', 97.0, 100.4, 'A hooded navigator places an old chart on a table. A glowing lantern reveals a forgotten star route.',
         glide(view(X - 0.5, 0.6, 17), view(X + 0.5, 0.8, 15)))
    S.move(g['chart'], 97.2, 98.0, pos=(0.4, 0.2, 0), rot=(0, 0, 3))
    S.move(g['navarm'], 97.2, 98.0, rot=(0, 0, -24))
    tell(S, 97.6, 10)
    fshow(S, g['lit'], 98.3, 0.1)
    fshow(S, g['glow'], 98.35, 0.6)
    for k, d in enumerate(g['dot']):
        fshow(S, d, 98.9 + 0.17 * k, 0.12)
    for d, x in g['trail']:
        t = 99.95 + 0.07 * (x - 4.0) / 1.5 if x < 11.0 else when_ship_at(x - 5.0)
        fshow(S, d, t, 0.1)

    shot(S, 'P7b', 100.4, 105.4, 'The camera follows a small Outlaw ship toward an uncharted planet.',
         glide(view(X + 7, ROUTE_Y, 16), view(X + 55.5, ROUTE_Y, 16)))
    sp = g['ship']
    fshow(S, sp, 100.34, 0.06)
    S.move(sp, SHIP_T[0], SHIP_T[1], pos=(SHIP_X[1], ROUTE_Y, 0))

    shot(S, 'P7c', 105.4, 111.0, 'The planet blooms in brilliant green.', glide(view(X + 55.5, ROUTE_Y, 16), view(X8, 1.0, 23)))
    g8 = G[8]
    fshow(S, g8['green'], 105.6, 0.7)
    for k, f in enumerate(g8['flower']):
        fshow(S, f, 106.2 + 0.08 * k, 0.2)
    for k, lf in enumerate(g8['leaf']):
        fshow(S, lf, 106.5 + 0.07 * k, 0.2)
    tell(S, 107.0, 11)
    fgone(S, sp, 111.0, 0.01)                                   # the fleet's lead ship takes its place


# ---- page 8, 1:51: WELCOME TO FERONIA ----------------------------------------------
OUTLAW_FLEET = ((-7.2, ROUTE_Y, 1.0), (-10.6, 4.3, 0.9), (-11.6, -1.5, 0.8), (-14.6, 2.3, 1.0))
ASH_FLEET = ((7.2, ROUTE_Y, 1.0), (10.6, 4.1, 0.9), (11.6, -1.3, 0.9), (14.6, 2.5, 0.8))


def page8(S, G):
    I = Ink(S)
    g = G[8] = {'flower': [], 'leaf': [], 'outlaw': [], 'ash': [], 'burst': [], 'late': []}
    with S.group('page8', (PX[7], 0, 0)):
        I.disc('uncharted', 0, 1.0, 7.0, 'parch2', ol=0.1)
        g['num'] = I.text('number', -4.5, -1.7, '6', 0.9)
        with S.group('green', (0, 1.0, 0)) as gn:
            g['green'] = gn
            I.disc('globe', 0, 0, 7.0, 'pgreen2', ol=0)
            I.disc('sea', -1.3, -1.0, 2.6, 'pblue', ol=0)
            I.disc('land', 1.4, 1.2, 2.2, 'pgreen', ol=0)
            I.disc('land', -1.6, 1.7, 1.4, 'pgreen', ol=0)
            I.disc('land', 1.2, -1.9, 1.2, 'pgreen', ol=0)
        fhide(S, gn)
        for k in range(10):
            a = 2 * math.pi * k / 10 + 0.3
            f = I.disc('flower', 2.9 * math.cos(a), 1.0 + 2.9 * math.sin(a), 0.6, 'ppink' if k % 2 else 'gold', ol=0)
            fhide(S, f)
            g['flower'].append(f)
        for k in range(8):
            a = 2 * math.pi * k / 8
            lf = I.rect('leaf', 4.1 * math.cos(a), 1.0 + 4.1 * math.sin(a), 0.9, 0.9, 'pgreen', rot=45, ol=0)
            fhide(S, lf)
            g['leaf'].append(lf)
        for k, (x, y, s) in enumerate(OUTLAW_FLEET):
            sh = oship(S, I, 'outlaw', x if k == 0 else x - 24, y, s)
            fhide(S, sh)
            g['outlaw'].append(sh)
        for k, (x, y, s) in enumerate(ASH_FLEET):
            sh = aship(S, I, 'ashcloak', x + 24, y, s, face=-1)
            fhide(S, sh)
            g['ash'].append(sh)
        for x, y, d in ((0, 1.3, 6), (-3, 3, 8), (3.5, -0.5, 9), (-5, -2, 10), (6, 4, 11), (0, 1, 16)):
            g['burst'].append(burst(S, I, 'blast', x, y, d))
        g['flood'] = I.disc('flood', 0, 0, 80, 'boom', ol=0)
        fhide(S, g['flood'])
        for x, y, d in ((-7, 3.6, 9), (6.5, -1.2, 11), (0.5, 2.2, 7)):
            g['late'].append(burst(S, I, 'blast', x, y, d))
        g['white'] = S.box('white', (0, 0, WIPE_Z + 0.1), (70, 46, THICK), 'white')
        fhide(S, g['white'])
        W = Ink(S, WIPE_Z, WIPE_Z - 1.0)
        for side, name in ((-1, 'tearL'), (1, 'tearR')):          # the picture itself, torn down the middle
            with S.group(name, (side * 9.0, 0.0, 0)) as hf:
                g[name] = hf
                W.rect('half', 0, 0, 18, 24, 'boom', ol=0)
                for k in range(11):
                    if (k % 2 == 0) == (side < 0):
                        W.rect('tooth', -side * 9.0, -11.0 + 2.2 * k, 1.6, 1.6, 'boom', rot=45, ol=0)
                for bx, by, bd in ((-3.5 * side, 2.6, 5.0), (-5.5 * side, -3.0, 4.0)):
                    W.rect('spikes', bx, by, bd, bd, 'tele', ol=0)
                    W.rect('spikes', bx, by, bd, bd, 'tele', rot=45, ol=0)
                    W.disc('core', bx, by, bd * 0.5, 'white', ol=0)
            fhide(S, hf)


def play8(S, G):
    g, X = G[8], PX[7]
    heading(S, 8)

    shot(S, 'P8a', 111.0, 116.3, 'Crimson and indigo fleets race toward the planet. The narrator pauses.',
         glide(view(X, 1.0, 23), view(X, 1.3, 19)))
    for k, sh in enumerate(g['outlaw']):
        x, y, s = OUTLAW_FLEET[k]
        fshow(S, sh, 111.0, 0.01)
        if k:
            S.move(sh, 111.02 + 0.1 * k, 112.3 + 0.1 * k, pos=(x, y, 0), ease='out')
        S.move(sh, 112.7, 116.3, pos=(x + 1.3, y, 0), ease='lin')
    for k, sh in enumerate(g['ash']):
        x, y, s = ASH_FLEET[k]
        fshow(S, sh, 111.0, 0.01)
        S.move(sh, 111.02 + 0.1 * k, 112.3 + 0.1 * k, pos=(x, y, 0), ease='out')
        S.move(sh, 112.7, 116.3, pos=(x - 1.3, y, 0), ease='lin')
    tell(S, 112.0, 12)

    shot(S, 'P8b', 116.3, 118.85, 'The ships collide in an enormous illustrated explosion.', glide(view(X, 1.3, 19), view(X, 1.3, 17)),
         ease='lin', shake=0.2)
    for fleet, side in ((g['outlaw'], -1), (g['ash'], 1)):
        for k, sh in enumerate(fleet):
            S.key(sh, 116.5, pos=(side * (1.2 + 1.6 * k), ROUTE_Y + (0.0, 1.2, -1.2, 0.4)[k], 0), ease='in')
            fgone(S, sh, 116.52, 0.1)
    for k, b in enumerate(g['burst']):
        fshow(S, b, 116.48 + 0.12 * k, 0.25)
    fshow(S, g['flood'], 117.1, 0.5, ease='in')
    fgone(S, g['num'], 116.9, 0.1)                              # words cannot be covered, so the number goes as the blast reaches it
    for k, b in enumerate(g['late']):
        fshow(S, b, 117.3 + 0.2 * k, 0.25)
    tell(S, 117.25, 13)

    # the screen tears open: the picture splits down the middle, with white light behind it
    cam = view(X, 1.3, 17)
    shot(S, 'P8c', 118.85, 120.0, 'THE SCREEN TEARS OPEN. The drawn explosion becomes a fully rendered 3D blast.', hold(cam), shake=0.16)
    S.note('TRANSITION: the screen tears open', 1.1, at=118.85)
    cy = cam[0][1]
    fshow(S, g['white'], 118.86, 0.01)
    for name, side in (('tearL', -1), ('tearR', 1)):
        n = g[name]
        S.nodes[n].keys[0] = (0.0, (side * 9.0, cy, 0.0), (0.0, 0.0, 0.0), (0.0, 0.0, 1.0), 0)
        fshow(S, n, 118.86, 0.01)
        S.move(n, 118.95, 119.9, pos=(side * 24.0, cy + side * 1.6, 0), rot=(0, 0, -side * 9.0), ease='in')
    S.fade(119.5, WHITE, 0.0)
    S.fade(119.92, WHITE, 1.0)
    S.fade(119.999, WHITE, 1.0)
