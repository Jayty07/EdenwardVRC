"""Edenward cinematic blockout: check that the black room never shows in the picture.

While the cinematic plays, the player stands in the black room, which the Unity
builder puts above the pedestal. The live camera films the hidden set below the
pedestal. Both exist at once, so the camera must never look at the room, or a
black speck would appear in the sky of a shot.

Each player's room is raised by a step for each player number, so there are as
many places to check as there are steps. This script reads the numbers from the
C# files, walks every shot of the timeline, and measures how far outside the
picture every room stays.

  python3 check_room.py
"""
import math
import os
import re

import cine01

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
BUILDER = os.path.join(ROOT, 'Assets', 'Edenward', 'Editor', 'EwCine01Builder.cs')
PLAYER = os.path.join(ROOT, 'Assets', 'Edenward', 'Scripts', 'Cutscene', 'EwCinePlayer.cs')
ASPECT = 16.0 / 9.0


def number(text, pattern, what):
    m = re.search(pattern, text)
    assert m, 'could not find %s' % what
    return float(m.group(1))


def read_setup():
    b = open(BUILDER, encoding='utf-8').read()
    p = open(PLAYER, encoding='utf-8').read()
    setup = dict(
        stage_depth=number(b, r'StageDepth\s*=\s*([0-9.]+)f', 'the stage depth'),
        room_height=number(b, r'RoomHeight\s*=\s*([0-9.]+)f', 'the room height'),
        far=number(b, r'farClipPlane\s*=\s*([0-9.]+)f', "the camera's far plane"),
        slots=int(number(p, r'RoomSlots\s*=\s*([0-9]+)', 'the number of room steps')),
        spacing=number(p, r'roomSpacing\s*=\s*([0-9.]+)f', 'the room spacing'),
    )
    # the room's outer size, from the parts the builder makes
    lo, hi = [1e9] * 3, [-1e9] * 3
    parts = re.findall(r'RoomPart\("(\w+)",[^;]*?new Vector3\(([^)]*)\),\s*new Vector3\(([^)]*)\)\);', b)
    assert len(parts) == 6, 'expected six room parts, found %d' % len(parts)
    for name, pos, size in parts:
        c = [float(x.strip().rstrip('f')) for x in pos.split(',')]
        s = [float(x.strip().rstrip('f')) for x in size.split(',')]
        for i in range(3):
            lo[i] = min(lo[i], c[i] - s[i] / 2)
            hi[i] = max(hi[i], c[i] + s[i] / 2)
    setup['lo'], setup['hi'] = lo, hi
    return setup


def outside_by(S, t, point):
    """How many degrees outside the picture a point is at time t. Negative means it is in the picture."""
    pos, look, fov = S.camera_at(t)                 # the camera as the player sets it, shake included
    f = [look[i] - pos[i] for i in range(3)]
    ln = math.sqrt(sum(x * x for x in f))
    f = [x / ln for x in f]
    r = [f[2], 0.0, -f[0]]                      # up x forward
    ln = math.sqrt(sum(x * x for x in r))
    r = [x / ln for x in r]
    up = [f[1] * r[2] - f[2] * r[1], f[2] * r[0] - f[0] * r[2], f[0] * r[1] - f[1] * r[0]]
    d = [point[i] - pos[i] for i in range(3)]
    x, y, z = sum(d[i] * r[i] for i in range(3)), sum(d[i] * up[i] for i in range(3)), sum(d[i] * f[i] for i in range(3))
    if z <= 0.0:
        return 90.0                              # behind the camera
    roll = math.radians(S.roll_at(t))               # a Dutch angle turns the picture about the view
    x, y = x * math.cos(roll) + y * math.sin(roll), y * math.cos(roll) - x * math.sin(roll)
    half_v = fov / 2.0
    half_h = math.degrees(math.atan(math.tan(math.radians(half_v)) * ASPECT))
    return max(math.degrees(math.atan2(abs(x), z)) - half_h, math.degrees(math.atan2(abs(y), z)) - half_v)


def main():
    S = cine01.build()
    k = read_setup()
    base = k['room_height'] + k['stage_depth']              # the first room, in the stage's own space
    lo, hi = k['lo'], k['hi']
    print('stage %.0f m below the pedestal, first room %.0f m above it, %d rooms %.0f m apart, camera sees %.0f m'
          % (k['stage_depth'], k['room_height'], k['slots'], k['spacing'], k['far']))
    print('room, outside: %.1f x %.1f x %.1f m' % (hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2]))

    worst = (1e9, None, None, None)
    for sh in S.shots:
        for q in range(9):
            t = sh.t0 + sh.dur * (0.0005 + 0.999 * q / 8.0)
            for slot in range(k['slots']):
                y0 = base + slot * k['spacing']
                for ix in (lo[0], 0.0, hi[0]):
                    for iy in (lo[1], (lo[1] + hi[1]) / 2, hi[1]):
                        for iz in (lo[2], (lo[2] + hi[2]) / 2, hi[2]):
                            point = (ix, y0 + iy, iz)
                            away = outside_by(S, t, point)
                            if away < worst[0]:
                                dist = math.sqrt(sum((point[i] - S.camera_at(t)[0][i]) ** 2 for i in range(3)))
                                worst = (away, sh.sid, slot, dist)
    away, sid, slot, dist = worst
    print('%d shots checked at 9 moments each, against %d rooms' % (len(S.shots), k['slots']))
    print('nearest miss: room %d stays %.1f degrees outside the picture in shot %s, %.0f m from the camera' % (slot, away, sid, dist))
    ok = away > 5.0
    print('the black room never shows in the picture' if ok else 'A ROOM COMES WITHIN 5 DEGREES OF THE PICTURE: move the room or the shot')
    return 0 if ok else 1


if __name__ == '__main__':
    raise SystemExit(main())
