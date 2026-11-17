"""Edenward cinematic blockout: check the Unity player's logic.

EwCinePlayer.cs cannot be run outside Unity, so this is a line-by-line Python copy
of its playback code, working on the same baked arrays. It plays the cinematic
frame by frame, as the full cut, as the short cut and from a late start, and
compares what the copy would show with the reference evaluation in cinelib.py:
every moving object, the camera, the fade and each caption.

  python3 check_player.py
"""
import math

import cine01
from cinelib import Scene, ease


class Player:
    """Mirrors the fields and methods of EwCinePlayer."""

    def __init__(self, S):
        self.S = S
        tracks = [n for n in S.nodes if n.keys]
        self.tracks = tracks
        self.set_track_start, self.set_track_count = [], []
        for si in range(len(S.sets)):
            ix = [k for k, n in enumerate(tracks) if n.set == si]
            self.set_track_start.append(ix[0] if ix else 0)
            self.set_track_count.append(len(ix))
        self.track_key_start, self.track_key_count = [], []
        self.key_time, self.key_pos, self.key_rot, self.key_scl, self.key_ease = [], [], [], [], []
        for n in tracks:
            self.track_key_start.append(len(self.key_time))
            self.track_key_count.append(len(n.keys))
            for k in n.keys:
                self.key_time.append(k[0])
                self.key_pos.append(k[1])
                self.key_rot.append(k[2])
                self.key_scl.append(k[3])
                self.key_ease.append(k[4])
        self.short_ranges = []
        for sh in S.shots:
            if not sh.core:
                continue
            if self.short_ranges and abs(self.short_ranges[-1] - sh.t0) < 1e-6:
                self.short_ranges[-1] = sh.t0 + sh.dur
            else:
                self.short_ranges += [sh.t0, sh.t0 + sh.dur]
        self.length = S.length
        self.applied = [None] * len(tracks)      # what each Transform currently holds
        self.playing = False

    def play(self, short_cut, start_at):
        S = self.S
        self.short_cut = short_cut
        self.clock = max(0.0, start_at)
        self.range_ix = 0
        if short_cut:
            ranges = len(self.short_ranges) // 2
            while self.range_ix < ranges and self.clock >= self.short_ranges[self.range_ix * 2 + 1]:
                self.range_ix += 1
            if self.range_ix >= ranges:
                self.range_ix = 0
                self.clock = self.short_ranges[0]
            elif self.clock < self.short_ranges[self.range_ix * 2]:
                self.clock = self.short_ranges[self.range_ix * 2]
        elif self.clock >= self.length:
            self.clock = 0.0
        self.track_state = [0] * len(self.tracks)
        self.track_cursor = list(self.track_key_start)
        self.shot_ix = -1
        self.active_set = -1
        self.line_ix = self.note_ix = self.card_ix = self.fade_ix = 0
        self.playing = True
        self.evaluate()

    def update(self, dt):
        if not self.playing:
            return
        self.clock += min(dt, 0.25)
        if self.short_cut:
            ranges = len(self.short_ranges) // 2
            while self.range_ix < ranges and self.clock >= self.short_ranges[self.range_ix * 2 + 1]:
                over = self.clock - self.short_ranges[self.range_ix * 2 + 1]
                self.range_ix += 1
                if self.range_ix < ranges:
                    self.clock = self.short_ranges[self.range_ix * 2] + over
            if self.range_ix >= ranges:
                self.playing = False
                return
        elif self.clock >= self.length:
            self.playing = False
            return
        self.evaluate()

    def evaluate(self):
        S, t = self.S, self.clock
        if self.shot_ix < 0:
            self.shot_ix = 0
        while self.shot_ix + 1 < len(S.shots) and t >= S.shots[self.shot_ix + 1].t0:
            self.shot_ix += 1
        sh = S.shots[self.shot_ix]
        self.active_set = sh.set
        u = ease(sh.ease, (t - sh.t0) / sh.dur)
        pos = [sh.cam[0][i] + (sh.cam[2][i] - sh.cam[0][i]) * u for i in range(3)]
        look = [sh.cam[1][i] + (sh.cam[3][i] - sh.cam[1][i]) * u for i in range(3)]
        if sh.shake > 0:
            a = sh.shake
            pos = [pos[0] + a * math.sin(t * 37.0), pos[1] + a * math.sin(t * 29.0 + 1.3), pos[2] + a * 0.5 * math.sin(t * 23.0 + 2.1)]
        self.cam = (tuple(pos), tuple(look), sh.fov[0] + (sh.fov[1] - sh.fov[0]) * u)

        k0 = self.set_track_start[self.active_set]
        for k in range(k0, k0 + self.set_track_count[self.active_set]):
            n = self.track_key_count[k]
            if n == 0:
                continue
            a = self.track_key_start[k]
            last = a + n - 1
            state = self.track_state[k]
            if t <= self.key_time[a]:
                if state != 1:
                    self.applied[k] = (self.key_pos[a], self.key_rot[a], self.key_scl[a])
                    self.track_state[k] = 1
                continue
            if t >= self.key_time[last]:
                if state != 2:
                    self.applied[k] = (self.key_pos[last], self.key_rot[last], self.key_scl[last])
                    self.track_state[k] = 2
                continue
            c = self.track_cursor[k]
            while c + 1 < last and self.key_time[c + 1] <= t:
                c += 1
            self.track_cursor[k] = c
            self.track_state[k] = 0
            span = self.key_time[c + 1] - self.key_time[c]
            w = 1.0
            if span > 0.0001:
                w = ease(self.key_ease[c + 1], (t - self.key_time[c]) / span)
            self.applied[k] = tuple(tuple(x[c][i] + (x[c + 1][i] - x[c][i]) * w for i in range(3))
                                    for x in (self.key_pos, self.key_rot, self.key_scl))

        f = S.fades
        while self.fade_ix + 1 < len(f) and t >= f[self.fade_ix + 1][0]:
            self.fade_ix += 1
        fc, fa = f[self.fade_ix][1], f[self.fade_ix][2]
        if self.fade_ix + 1 < len(f) and t > f[self.fade_ix][0]:
            span = f[self.fade_ix + 1][0] - f[self.fade_ix][0]
            fu = (t - f[self.fade_ix][0]) / span if span > 0.0001 else 1.0
            nxt = f[self.fade_ix + 1]
            fc = tuple(fc[i] + (nxt[1][i] - fc[i]) * fu for i in range(3))
            fa = fa + (nxt[2] - fa) * fu
        self.fade = (fc, fa)

        self.card_ix, self.card = self.cue(S.cards, self.card_ix, t)
        self.line_ix, self.line = self.cue(S.lines, self.line_ix, t)
        self.note_ix, self.note = self.cue(S.notes, self.note_ix, t)

    @staticmethod
    def cue(cues, ix, t):
        while ix < len(cues) and t >= cues[ix][0] + cues[ix][1]:
            ix += 1
        return ix, (ix if ix < len(cues) and t >= cues[ix][0] else -1)


def close(a, b, tol=1e-6):
    return all(abs(x - y) <= tol for x, y in zip(a, b))


def run(S, label, short_cut, start_at, fps):
    p = Player(S)
    p.play(short_cut, start_at)
    frames = bad = 0
    shown = 0.0
    while p.playing:
        t = p.clock
        frames += 1
        shown += 1.0 / fps
        k0 = p.set_track_start[p.active_set]
        for k in range(k0, k0 + p.set_track_count[p.active_set]):
            want = p.tracks[k].local_at(t)
            got = p.applied[k]
            if got is None or not all(close(g, w) for g, w in zip(got, want)):
                bad += 1
                if bad < 5:
                    print('   track', p.tracks[k].name, 'at', round(t, 3), got, want)
        cpos, clook, cfov = S.camera_at(t)
        if not (close(p.cam[0], cpos) and close(p.cam[1], clook) and abs(p.cam[2] - cfov) < 1e-6):
            bad += 1
        fc, fa = S.fade_at(t)
        if abs(fa - p.fade[1]) > 1e-6 or (fa > 0.001 and not close(fc, p.fade[0], 1e-4)):
            bad += 1
        for cues, got in ((S.cards, p.card), (S.lines, p.line), (S.notes, p.note)):
            want = Scene.cue_at(cues, t)
            if (want is None) != (got < 0) or (want is not None and cues[got] is not want):
                bad += 1
        p.update(1.0 / fps)
    print('%-34s %6d frames, %5.1f s on screen, %d differences' % (label, frames, shown, bad))
    return bad


def main():
    S = cine01.build()
    for name, cues in (('lines', S.lines), ('notes', S.notes), ('cards', S.cards)):
        for a, b in zip(cues[:-1], cues[1:]):
            assert a[0] + a[1] <= b[0] + 1e-6, '%s overlap at %.2f' % (name, b[0])
    bad = 0
    bad += run(S, 'full cut, 30 frames a second', False, 0.0, 30)
    bad += run(S, 'full cut, 90 frames a second', False, 0.0, 90)
    bad += run(S, 'full cut, 11 frames a second', False, 0.0, 11)
    bad += run(S, 'short cut, 30 frames a second', True, 0.0, 30)
    bad += run(S, 'short cut, 7 frames a second', True, 0.0, 7)
    bad += run(S, 'full cut from 5:00', False, 300.0, 30)
    bad += run(S, 'short cut from 5:00', True, 300.0, 30)
    print('all the same' if bad == 0 else 'DIFFERENCES FOUND: %d' % bad)
    return 1 if bad else 0


if __name__ == '__main__':
    raise SystemExit(main())
