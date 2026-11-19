"""Edenward cinematic blockout: check the Unity player's logic.

EwCinePlayer.cs cannot be run outside Unity, so this is a line-by-line Python copy
of its playback code, working on the same baked arrays. It plays the cinematic
frame by frame, in every cut, at several frame rates and from late starts, and
compares what the copy would show with the reference evaluation in cinelib.py:
every moving object, the camera, the fade and each caption. It also checks that
each cut shows exactly the shots it should, for exactly its length.

  python3 check_player.py
"""
import math

import cine01
from cinelib import Scene, ease


class Player:
    """Mirrors the fields and methods of EwCinePlayer."""

    def __init__(self, S):
        self.S = S
        tracks = sorted((n for n in S.nodes if n.keys), key=lambda n: n.set)
        self.tracks = tracks
        self.set_track_start, self.set_track_count = [], []
        for si in range(len(S.sets)):
            ix = [k for k, n in enumerate(tracks) if n.set == si]
            self.set_track_start.append(ix[0] if ix else 0)
            self.set_track_count.append(len(ix))
        self.track_key_start, self.track_key_count = [], []
        self.key_time, self.key_pos, self.key_rot, self.key_scl, self.key_ease, self.key_still = [], [], [], [], [], []
        for n in tracks:
            self.track_key_start.append(len(self.key_time))
            self.track_key_count.append(len(n.keys))
            for j, k in enumerate(n.keys):
                p = n.keys[j - 1] if j > 0 else None
                self.key_still.append(p is not None and p[1] == k[1] and p[2] == k[2] and p[3] == k[3])
                self.key_time.append(k[0])
                self.key_pos.append(k[1])
                self.key_rot.append(k[2])
                self.key_scl.append(k[3])
                self.key_ease.append(k[4])
        self.cut_ranges, self.cut_range_start, self.cut_range_count, self.cut_length = [], [], [], []
        for name, keep in S.cuts:
            rs = S.cut_ranges(keep)
            self.cut_range_start.append(len(self.cut_ranges) // 2)
            self.cut_range_count.append(len(rs))
            self.cut_length.append(sum(b - a for a, b in rs))
            for a, b in rs:
                self.cut_ranges += [a, b]
        self.length = S.length
        self.applied = [None] * len(tracks)      # what each Transform currently holds
        self.playing = False

    def chosen_cut(self, cut):
        if cut < 0 or cut >= len(self.cut_range_count):
            return 0
        return cut

    def play(self, cut, start_at):
        S = self.S
        self.cut_ix = self.chosen_cut(cut)
        self.range_first = self.cut_range_start[self.cut_ix]
        self.range_count = self.cut_range_count[self.cut_ix]
        want = max(0.0, start_at)
        self.range_ix = 0
        self.played_before = 0.0
        self.clock = self.cut_ranges[self.range_first * 2]
        while self.range_ix < self.range_count:
            range_start = self.cut_ranges[(self.range_first + self.range_ix) * 2]
            span = self.cut_ranges[(self.range_first + self.range_ix) * 2 + 1] - range_start
            if want < self.played_before + span:
                self.clock = range_start + (want - self.played_before)
                break
            self.played_before += span
            self.range_ix += 1
        if self.range_ix >= self.range_count:
            self.range_ix = 0
            self.played_before = 0.0
            self.clock = self.cut_ranges[self.range_first * 2]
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
        while self.range_ix < self.range_count and self.clock >= self.cut_ranges[(self.range_first + self.range_ix) * 2 + 1]:
            range_start = self.cut_ranges[(self.range_first + self.range_ix) * 2]
            range_end = self.cut_ranges[(self.range_first + self.range_ix) * 2 + 1]
            over = self.clock - range_end
            self.played_before += range_end - range_start
            self.range_ix += 1
            if self.range_ix < self.range_count:
                self.clock = self.cut_ranges[(self.range_first + self.range_ix) * 2] + over
        if self.range_ix >= self.range_count:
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
        look = [sh.cam[1][i] + (sh.cam[3][i] - sh.cam[1][i]) * u for i in range(3)]
        if abs(sh.orbit) > 1e-6:
            # the player turns the offset with Quaternion.Euler(0, orbit * u, 0)
            oa = [sh.cam[0][i] - sh.cam[1][i] for i in range(3)]
            ob = [sh.cam[2][i] - sh.cam[3][i] for i in range(3)]
            o = [oa[i] + (ob[i] - oa[i]) * u for i in range(3)]
            a = math.radians(sh.orbit * u)
            pos = [look[0] + o[0] * math.cos(a) + o[2] * math.sin(a), look[1] + o[1], look[2] - o[0] * math.sin(a) + o[2] * math.cos(a)]
        else:
            pos = [sh.cam[0][i] + (sh.cam[2][i] - sh.cam[0][i]) * u for i in range(3)]
        if sh.shake > 0:
            a = sh.shake
            ts = t - sh.t0
            pos = [pos[0] + a * math.sin(ts * 37.0), pos[1] + a * math.sin(ts * 29.0 + 1.3), pos[2] + a * 0.5 * math.sin(ts * 23.0 + 2.1)]
        self.cam = (tuple(pos), tuple(look), sh.fov[0] + (sh.fov[1] - sh.fov[0]) * u)
        self.roll = sh.roll[0] + (sh.roll[1] - sh.roll[0]) * u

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
            if self.key_still[c + 1]:
                # the player sets a step that changes nothing once, then leaves it
                if state == 3 and c == self.track_cursor[k]:
                    continue
                self.track_cursor[k] = c
                self.track_state[k] = 3
                self.applied[k] = (self.key_pos[c], self.key_rot[c], self.key_scl[c])
                continue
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
        # the slate's clock: time within the cut
        self.played = self.played_before + (t - self.cut_ranges[(self.range_first + self.range_ix) * 2])

    @staticmethod
    def cue(cues, ix, t):
        while ix < len(cues) and t >= cues[ix][0] + cues[ix][1]:
            ix += 1
        return ix, (ix if ix < len(cues) and t >= cues[ix][0] else -1)


def close(a, b, tol=1e-6):
    return all(abs(x - y) <= tol for x, y in zip(a, b))


def run(S, label, cut, start_at, fps):
    p = Player(S)
    p.play(cut, start_at)
    name, keep = S.cuts[p.cut_ix]
    allowed = set(sh.sid for sh in S.shots if keep(sh))
    begun = max(0.0, start_at)
    if begun >= p.cut_length[p.cut_ix]:
        begun = 0.0                      # a start past the end of the cut begins at the beginning
    frames = bad = 0
    seen = set()
    while p.playing:
        t = p.clock
        frames += 1
        sid = S.shots[p.shot_ix].sid
        seen.add(sid)
        if sid not in allowed or S.shot_at(t)[1].sid != sid:
            bad += 1
            if bad < 5:
                print('   shot', sid, 'shown at', round(t, 3), 'in cut', p.cut_ix)
        k0 = p.set_track_start[p.active_set]
        for k in range(k0, k0 + p.set_track_count[p.active_set]):
            want = p.tracks[k].local_at(t)
            got = p.applied[k]
            if got is None or not all(close(g, w) for g, w in zip(got, want)):
                bad += 1
                if bad < 5:
                    print('   track', p.tracks[k].name, 'at', round(t, 3), got, want)
        cpos, clook, cfov = S.camera_at(t)
        if not (close(p.cam[0], cpos) and close(p.cam[1], clook) and abs(p.cam[2] - cfov) < 1e-6 and abs(p.roll - S.roll_at(t)) < 1e-6):
            bad += 1
        fc, fa = S.fade_at(t)
        if abs(fa - p.fade[1]) > 1e-6 or (fa > 0.001 and not close(fc, p.fade[0], 1e-4)):
            bad += 1
        for cues, got in ((S.cards, p.card), (S.lines, p.line), (S.notes, p.note)):
            want = Scene.cue_at(cues, t)
            if (want is None) != (got < 0) or (want is not None and cues[got] is not want):
                bad += 1
        # the time within the cut must run on evenly: start offset plus the frames shown so far
        if abs(p.played - (begun + (frames - 1) / fps)) > 1e-6 * frames + 1e-6:
            bad += 1
            if bad < 5:
                print('   cut time', p.played, 'after', frames, 'frames')
        p.update(1.0 / fps)
    shown = frames / fps
    whole = p.cut_length[p.cut_ix] - begun
    if abs(shown - whole) > 1.5 / fps:
        bad += 1
        print('   length %.3f s shown, %.3f s expected' % (shown, whole))
    if begun <= 0 and fps >= 20 and seen != allowed:
        bad += 1
        print('   shots never shown:', sorted(allowed - seen))
    print('%-46s %6d frames, %6.1f s on screen, %d differences' % (label, frames, shown, bad))
    return bad


def main():
    S = cine01.build()
    for name, cues in (('lines', S.lines), ('notes', S.notes), ('cards', S.cards)):
        for a, b in zip(cues[:-1], cues[1:]):
            assert a[0] + a[1] <= b[0] + 1e-6, '%s overlap at %.2f' % (name, b[0])
    for a, b in zip(S.fades[:-1], S.fades[1:]):
        assert a[0] <= b[0], 'fade keys out of order at %.2f' % b[0]
    bad = 0
    for cut, (name, keep) in enumerate(S.cuts):
        for fps in (30, 90, 11):
            bad += run(S, 'cut %d, %d frames a second' % (cut, fps), cut, 0.0, fps)
        bad += run(S, 'cut %d from 2:05' % cut, cut, 125.0, 30)
        bad += run(S, 'cut %d from 4:40' % cut, cut, 280.0, 45)
    bad += run(S, 'a cut number that does not exist', 9, 0.0, 30)
    bad += run(S, 'cut 3 started past its end', 3, 4000.0, 30)
    print('all the same' if bad == 0 else 'DIFFERENCES FOUND: %d' % bad)
    return 1 if bad else 0


if __name__ == '__main__':
    raise SystemExit(main())
