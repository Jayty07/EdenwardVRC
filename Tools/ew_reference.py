"""Reference implementations for Edenward's first code drop.

Run with:  python3 ew_reference.py
It checks the seal hash against published SipHash vectors and prints the
expected values that EwSelfTest.cs compares against inside Udon.
"""
import math

MASK = (1 << 64) - 1


def rotl(x, b):
    return ((x << b) | (x >> (64 - b))) & MASK


def sipround(v):
    v0, v1, v2, v3 = v
    v0 = (v0 + v1) & MASK; v1 = rotl(v1, 13); v1 ^= v0; v0 = rotl(v0, 32)
    v2 = (v2 + v3) & MASK; v3 = rotl(v3, 16); v3 ^= v2
    v0 = (v0 + v3) & MASK; v3 = rotl(v3, 21); v3 ^= v0
    v2 = (v2 + v1) & MASK; v1 = rotl(v1, 17); v1 ^= v2; v2 = rotl(v2, 32)
    return [v0, v1, v2, v3]


def siphash(data: bytes, k0: int, k1: int, outlen: int = 16) -> bytes:
    """SipHash-2-4 with a 64-bit (outlen 8) or 128-bit (outlen 16) tag."""
    v = [k0 ^ 0x736f6d6570736575, k1 ^ 0x646f72616e646f6d,
         k0 ^ 0x6c7967656e657261, k1 ^ 0x7465646279746573]
    if outlen == 16:
        v[1] ^= 0xee
    n = len(data)
    whole = n - (n % 8)
    for i in range(0, whole, 8):
        m = int.from_bytes(data[i:i + 8], 'little')
        v[3] ^= m
        v = sipround(sipround(v))
        v[0] ^= m
    b = (n & 0xff) << 56
    for i, byte in enumerate(data[whole:]):
        b |= byte << (8 * i)
    v[3] ^= b
    v = sipround(sipround(v))
    v[0] ^= b
    v[2] ^= 0xee if outlen == 16 else 0xff
    for _ in range(4):
        v = sipround(v)
    out = (v[0] ^ v[1] ^ v[2] ^ v[3]).to_bytes(8, 'little')
    if outlen == 8:
        return out
    v[1] ^= 0xdd
    for _ in range(4):
        v = sipround(v)
    return out + (v[0] ^ v[1] ^ v[2] ^ v[3]).to_bytes(8, 'little')


# ---- experience curve (design document, section 11) ----
def minutes_for_level(level):
    if level < 1: return 0
    if level < 10: return 10 + 5 * (level - 1)
    if level < 20: return 60
    if level < 30: return 78
    return 0


def rate_per_minute(level):
    return 40 + 10 * level


def xp_for_level(level):
    return minutes_for_level(level) * rate_per_minute(level)


def xp_for_source(tenths_of_minute, level):
    return tenths_of_minute * rate_per_minute(level) // 10


# ---- telegraph shapes (design document, section 10) ----
def forward(yaw_deg):
    r = math.radians(yaw_deg)
    return (math.sin(r), math.cos(r))


def in_circle(px, pz, ox, oz, radius):
    dx, dz = px - ox, pz - oz
    return dx * dx + dz * dz <= radius * radius


def in_ring(px, pz, ox, oz, inner, outer):
    dx, dz = px - ox, pz - oz
    d2 = dx * dx + dz * dz
    return inner * inner <= d2 <= outer * outer


def in_cone(px, pz, ox, oz, yaw_deg, radius, angle_deg):
    dx, dz = px - ox, pz - oz
    d2 = dx * dx + dz * dz
    if d2 > radius * radius: return False
    if d2 < 1e-8: return True
    fx, fz = forward(yaw_deg)
    d = math.sqrt(d2)
    return (dx * fx + dz * fz) / d >= math.cos(math.radians(angle_deg * 0.5))


def in_rect(px, pz, ox, oz, yaw_deg, length, width):
    dx, dz = px - ox, pz - oz
    fx, fz = forward(yaw_deg)
    along = dx * fx + dz * fz
    side = dx * fz - dz * fx
    return 0.0 <= along <= length and abs(side) <= width * 0.5


if __name__ == '__main__':
    k0 = int.from_bytes(bytes(range(0, 8)), 'little')
    k1 = int.from_bytes(bytes(range(8, 16)), 'little')

    # Published vectors from the SipHash reference implementation (key 00..0f).
    assert siphash(b'', k0, k1, 8).hex() == '310e0edd47db6f72', siphash(b'', k0, k1, 8).hex()
    assert siphash(bytes(range(15)), k0, k1, 8).hex() == 'e545be4961ca29a1'
    assert siphash(b'', k0, k1, 16).hex() == 'a3817f04ba25a8e66df67214c7550293', siphash(b'', k0, k1, 16).hex()
    print('SipHash-2-4 matches the published 64-bit and 128-bit vectors')

    print('\n-- seal vectors for EwSelfTest (key 00..0f, message 00,01,02,...) --')
    for n in (0, 1, 7, 8, 15, 16, 63, 64, 1644):
        msg = bytes(i & 0xff for i in range(n))
        print(f'{n:5d} {siphash(msg, k0, k1, 16).hex()}')

    print('\n-- experience --')
    print('xp per level  :', {L: xp_for_level(L) for L in (1, 2, 9, 10, 19, 20, 29, 30)})
    print('minutes to 10 :', sum(minutes_for_level(L) for L in range(1, 10)))
    print('minutes to 20 :', sum(minutes_for_level(L) for L in range(1, 20)))
    print('minutes to 30 :', sum(minutes_for_level(L) for L in range(1, 30)))
    print('xp to 10/20/30:', [sum(xp_for_level(L) for L in range(1, c)) for c in (10, 20, 30)])
    print('sources at L1 :', {n: xp_for_source(t, 1) for n, t in
          (('story', 50), ('task', 25), ('discovery', 20), ('enemy', 1), ('expedition', 120),
           ('dungeon', 250), ('boss', 80), ('event', 50))})
    print('sources at L7 :', {n: xp_for_source(t, 7) for n, t in
          (('story', 50), ('task', 25), ('enemy', 1), ('expedition', 120))})

    print('\n-- geometry (x, z) --')
    cases = [
        ('circle  r5 at origin, point (3,4)', in_circle(3, 4, 0, 0, 5)),
        ('circle  r5 at origin, point (3,4.1)', in_circle(3, 4.1, 0, 0, 5)),
        ('ring    3..6, point (0,2.9)', in_ring(0, 2.9, 0, 0, 3, 6)),
        ('ring    3..6, point (0,4)', in_ring(0, 4, 0, 0, 3, 6)),
        ('ring    3..6, point (0,6.1)', in_ring(0, 6.1, 0, 0, 3, 6)),
        ('cone    yaw0 r10 90deg, point (0,5)', in_cone(0, 5, 0, 0, 0, 10, 90)),
        ('cone    yaw0 r10 90deg, point (4,5)', in_cone(4, 5, 0, 0, 0, 10, 90)),
        ('cone    yaw0 r10 90deg, point (6,5)', in_cone(6, 5, 0, 0, 0, 10, 90)),
        ('cone    yaw0 r10 90deg, point (0,-1)', in_cone(0, -1, 0, 0, 0, 10, 90)),
        ('cone    yaw90 r10 60deg, point (5,1)', in_cone(5, 1, 0, 0, 90, 10, 60)),
        ('cone    yaw90 r10 60deg, point (5,4)', in_cone(5, 4, 0, 0, 90, 10, 60)),
        ('cone    yaw0 r10 90deg, point (0,10.5)', in_cone(0, 10.5, 0, 0, 0, 10, 90)),
        ('rect    yaw0 len8 wid2, point (0.9,4)', in_rect(0.9, 4, 0, 0, 0, 8, 2)),
        ('rect    yaw0 len8 wid2, point (1.1,4)', in_rect(1.1, 4, 0, 0, 0, 8, 2)),
        ('rect    yaw0 len8 wid2, point (0,-0.1)', in_rect(0, -0.1, 0, 0, 0, 8, 2)),
        ('rect    yaw90 len8 wid2, point (4,0.9)', in_rect(4, 0.9, 0, 0, 90, 8, 2)),
        ('rect    yaw90 len8 wid2, point (4,1.2)', in_rect(4, 1.2, 0, 0, 90, 8, 2)),
        ('rect    yaw45 len8 wid2, point (3,3)', in_rect(3, 3, 0, 0, 45, 8, 2)),
        ('rect    yaw45 len8 wid2, point (6,6)', in_rect(6, 6, 0, 0, 45, 8, 2)),
    ]
    for name, result in cases:
        print(f'{name:42s} {result}')
