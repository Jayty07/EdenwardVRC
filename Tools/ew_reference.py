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


# ---- EwNet: how enemy state is packed for the network, and the shapes of an enemy's cast ----

STEP = 0.02


def to_i32(x):
    x &= 0xFFFFFFFF
    return x - (1 << 32) if x & 0x80000000 else x


def unity_round(x):
    """Mathf.RoundToInt rounds a half to the even number, as Python's round does."""
    return int(round(x))


def pack_a(state, pips, cast, group, enrage, yaw_deg):
    yaw = unity_round((yaw_deg % 360.0) / 360.0 * 4096.0) & 4095
    return (state & 7) | ((pips & 3) << 3) | ((cast & 15) << 5) | ((group & 63) << 9) | ((enrage & 15) << 15) | (yaw << 19)


def unpack_a(a):
    return (a & 7, (a >> 3) & 3, (a >> 5) & 15, (a >> 9) & 63, (a >> 15) & 15, ((a >> 19) & 4095) * 360.0 / 4096.0)


def pack_health(share, target_id):
    h = unity_round(min(1.0, max(0.0, share)) * 65535.0)
    t = 0 if target_id < 0 else min(target_id + 1, 32767)
    return h | (t << 16)


def unpack_health(v):
    return ((v & 65535) / 65535.0, ((v >> 16) & 32767) - 1)


def pack_point(x, z):
    ix = min(32767, max(-32768, unity_round(x / STEP)))
    iz = min(32767, max(-32768, unity_round(z / STEP)))
    return to_i32((ix & 65535) + iz * 65536)


def unpack_point(v):
    low = v & 65535
    x = low - 65536 if low >= 32768 else low
    return (x * STEP, ((v - low) // 65536) * STEP)


FLAG_CHARGE, FLAG_REPAIR, FLAG_CENTRED, FLAG_OFFSET, FLAG_REVERSE = 1, 2, 4, 8, 16
SHAPE_RECT = 2


def shape_origin(shape, shapes, spread, flags, a, k, aim, yaw_deg):
    """Where shape k of a cast starts: (x, z)."""
    ax, az = aim
    fx, fz = forward(yaw_deg)
    if flags & FLAG_REVERSE:
        k = shapes - 1 - k
    if shape == SHAPE_RECT:
        rx, rz = fz, -fx
        side = (k - (shapes - 1) * 0.5) * spread
        if flags & FLAG_OFFSET:
            side += spread * 0.5
        x, z = ax + rx * side, az + rz * side
        if flags & FLAG_CENTRED:
            x, z = x - fx * a * 0.5, z - fz * a * 0.5
        return (x, z)
    if k == 0 or shapes < 2:
        return (ax, az)
    turn = math.radians(yaw_deg + k * 137.5)
    out = spread * math.sqrt(k / (shapes - 1))
    return (ax + math.sin(turn) * out, az + math.cos(turn) * out)


def mark_x(player_id):
    return max(0, min(player_id, 32000)) * STEP


def mark(x):
    return unity_round(x / STEP)


def group_pips(pips, players):
    return min(pips, max(players, 1) - 1)


# ---- items and loot: mirrors of EwItem.cs and EwLoot.cs. The tables come from the same CSV files the bake reads ----

import csv as _csv
import os as _os

_DATA = _os.path.join(_os.path.dirname(_os.path.abspath(__file__)), '..', 'Data')


def _table(name):
    with open(_os.path.join(_DATA, name), newline='', encoding='utf-8') as fh:
        return list(_csv.DictReader(fh))


def _tuning():
    return {r['key']: float(r['value']) for r in _table('tuning.csv')}


MAKER_ROWS = _table('manufacturers.csv')
ITEM_ROWS = _table('items.csv')
LOOT_ROWS = _table('loot.csv')
TUNING = _tuning()
MAKERS = len(MAKER_ROWS)
KINDS = len(ITEM_ROWS) // MAKERS
MAKER_SPAN = 16
AUGMENTS = len(_table('augments.csv'))
WEAPON_KINDS = 6
KIND_CORE, KIND_PLATING, KIND_MODULE, KIND_ENERGY, KIND_SEGMENTED = 6, 7, 8, 9, 10
STAT_KEYS = ['precision', 'tempo', 'guard', 'flow']
STYLE = {'signature': 0, 'primary': 1, 'single': 2, 'chosen': 3}
ST_WEAPON, ST_HEALTH, ST_ARMOR, ST_SHIELD, ST_POWER, ST_PRECISION = 0, 1, 2, 3, 4, 5
M64 = (1 << 64) - 1


def item_id(kind, maker):
    return 1 + kind * MAKER_SPAN + maker


def item_kind(i):
    return (i - 1) // MAKER_SPAN


def item_maker(i):
    return (i - 1) % MAKER_SPAN


def tray_of_kind(kind):
    if kind < WEAPON_KINDS:
        return 0
    return {KIND_CORE: 1, KIND_PLATING: 2, KIND_MODULE: 4}.get(kind, 3)


def fixed_value(level, rarity):
    return (10.0 + 2.0 * level) * (1.0, 1.0, 1.1, 1.375)[rarity]


def item_budget(kind, level, rarity):
    rate = (0, 20, 25, 31)[rarity]
    weight = 10000
    if kind == KIND_PLATING:
        weight = 7500
    elif kind == KIND_MODULE:
        weight = 5625
    elif kind > KIND_MODULE:
        weight = 0
    return (level * rate * weight + 50000) // 100000


def rng_step(s):
    s ^= (s << 13) & M64
    s ^= s >> 7
    s ^= (s << 17) & M64
    return s


def item_seed(i, level, rarity, roll):
    s = 0x9E3779B97F4A7C15 ^ (roll & 0xFFFF) ^ ((i & 0xFFFF) << 20) ^ ((level & 0xFF) << 36) ^ ((rarity & 3) << 44)
    return rng_step(rng_step(rng_step(s)))


def rng_take(s, n):
    return (s >> 33) % n


def item_secondaries(i, level, rarity, roll, points):
    if points <= 0 or rarity <= 0:
        return [-1, 0, -1, 0]
    maker = item_maker(i)
    style = STYLE[MAKER_ROWS[maker]['style']]
    s = rng_step(item_seed(i, level, rarity, roll))
    r1 = rng_take(s, 4)
    s = rng_step(s)
    r2 = rng_take(s, 3)
    s = rng_step(s)
    r3 = rng_take(s, 201)
    count = 2 if rarity >= 2 else 1
    if style == 2 or points < 2:
        count = 1
    first = r1
    if style == 0:
        first = STAT_KEYS.index(MAKER_ROWS[maker]['stat'])
    elif style == 3:
        first = roll & 3
    second, a = -1, points
    if count == 2:
        second = (first + 1 + r2) & 3
        if style == 3:
            second = (roll >> 2) & 3
            if second == first:
                second = (first + 1) & 3
        share = 500 + r3 if style == 0 else 500
        a = (points * share + 500) // 1000
        a = max(1, min(points - 1, a))
    return [first, a, second, points - a]


def item_stats(i, level, rarity, roll):
    st = [0.0] * 9
    kind = item_kind(i)
    fv = fixed_value(level, rarity)
    power = health = False
    if kind < WEAPON_KINDS:
        st[ST_WEAPON] = fv
        power = True
    elif kind == KIND_CORE:
        st[ST_HEALTH] = fv * TUNING['CORE_HEALTH']
        power = True
    elif kind == KIND_PLATING:
        st[ST_ARMOR] = fv
        health = True
    elif kind != KIND_MODULE:
        st[ST_SHIELD] = fv * TUNING['SHIELD_CAPACITY']
        return st
    budget = item_budget(kind, level, rarity)
    if budget <= 0:
        return st
    first = 0
    if power or health:
        first = budget * (6 if MAKER_ROWS[item_maker(i)]['style'] == 'primary' else 5) // 10
    if power:
        st[ST_POWER] = first
    if health:
        st[ST_HEALTH] += first * TUNING['HEALTH_PER_POINT']
    sec = item_secondaries(i, level, rarity, roll, budget - first)
    if sec[0] >= 0:
        st[ST_PRECISION + sec[0]] += sec[1]
    if sec[2] >= 0:
        st[ST_PRECISION + sec[2]] += sec[3]
    return st


def item_name(i, level, rarity, roll):
    st = item_stats(i, level, rarity, roll)
    top, most = -1, 0.0
    for k in range(4):
        if st[ST_PRECISION + k] > most:
            most, top = st[ST_PRECISION + k], k
    model = ITEM_ROWS[item_kind(i) * MAKERS + item_maker(i)]['name']
    if top < 0:
        return model
    own = MAKER_ROWS[item_maker(i)]['stat']
    if own in STAT_KEYS and st[ST_PRECISION + STAT_KEYS.index(own)] >= st[ST_PRECISION + top]:
        top = STAT_KEYS.index(own)
    return MAKER_ROWS[item_maker(i)][STAT_KEYS[top]] + ' ' + model


def item_augments(i, level, rarity, roll):
    none = 15 | (15 << 4)
    if item_kind(i) <= KIND_MODULE or rarity <= 0:
        return none
    maker = item_maker(i)
    first = maker % AUGMENTS
    s = rng_step(rng_step(item_seed(i, level, rarity, roll)))
    other = rng_take(s, AUGMENTS - 1)
    if MAKER_ROWS[maker]['style'] == 'chosen':
        first = (roll >> 4) % AUGMENTS
        other = (roll >> 8) % (AUGMENTS - 1)
    if rarity < 2:
        return first | (15 << 4)
    return first | (((first + 1 + other) % AUGMENTS) << 4)


def loot_seed(seed, enemy, player, draw):
    s = 0xD1B54A32D192ED03 ^ (seed & 0x7FFFFFFF) ^ ((enemy & 0xFFF) << 32) ^ ((player & 0xFFF) << 44) ^ ((draw & 0xFF) << 56)
    return rng_step(rng_step(rng_step(s)))


def loot_roll(seed, enemy, player, draw, rank, level, cls, set_maker=-1):
    res = [0, level, 0, 0]
    row = LOOT_ROWS[rank]
    s = loot_seed(seed, enemy, player, draw)
    if rng_take(s, 100) >= int(row['chance']):
        return res
    s = rng_step(s)
    w = rng_take(s, 100)
    tray = 0 if w < 30 else 1 if w < 50 else 2 if w < 70 else 3 if w < 82 else 4
    s = rng_step(s)
    weights = [int(row[k]) for k in ('common', 'fine', 'rare', 'epic')]
    ticket = rng_take(s, sum(weights))
    rarity = 3
    for r in range(4):
        ticket -= weights[r]
        if ticket < 0:
            rarity = r
            break
    if tray == 4 and rarity == 0:
        rarity = 1
    s = rng_step(s)
    pick = rng_take(s, 1000)
    s = rng_step(s)
    kind = KIND_MODULE
    if tray == 0:
        kind = cls
        if pick >= unity_round(TUNING['LOOT_OWN_CLASS'] * 1000):
            kind = rng_take(s, WEAPON_KINDS)
    elif tray == 1:
        kind = KIND_CORE
    elif tray == 2:
        kind = KIND_PLATING
    elif tray == 3:
        kind = KIND_ENERGY if pick < unity_round(TUNING['LOOT_ENERGY'] * 1000) else KIND_SEGMENTED
    s = rng_step(s)
    drops = [m for m in range(MAKERS) if MAKER_ROWS[m]['drops'].strip() == 'yes']
    maker = drops[rng_take(s, len(drops))]
    if 0 <= set_maker < MAKERS and draw == 0:
        maker, rarity = set_maker, 3
    s = rng_step(s)
    res[0], res[2], res[3] = item_id(kind, maker), rarity, rng_take(s, 65536)
    return res


def loot_shards(seed, enemy, player, rank, level):
    s = rng_step(loot_seed(seed, enemy, player, 255))
    return max(1, int(LOOT_ROWS[rank]['shards']) * level * (80 + rng_take(s, 41)) // 100)


def item_checks():
    # the design document's own example: a level 10 Rare pistol deals 33, and its 25 points buy 12 Power and 13 secondary points
    st = item_stats(item_id(0, 0), 10, 2, 7)
    assert abs(st[ST_WEAPON] - 33.0) < 1e-9 and st[ST_POWER] == 12 and sum(st[5:9]) == 13, st
    # and a level 10 Rare shield holds 198
    assert abs(item_stats(item_id(KIND_ENERGY, 3), 10, 2, 1)[ST_SHIELD] - 198.0) < 1e-9
    assert [item_budget(k, 6, 2) for k in (0, KIND_CORE, KIND_PLATING, KIND_MODULE, KIND_ENERGY)] == [15, 15, 11, 8, 0]
    for i in [int(r['id']) for r in ITEM_ROWS]:
        maker = MAKER_ROWS[item_maker(i)]
        kind = item_kind(i)
        for level in (1, 6, 17, 30):
            for rarity in range(4):
                for roll in (0, 1, 999, 65535, 12345):
                    st = item_stats(i, level, rarity, roll)
                    budget = item_budget(kind, level, rarity)
                    spent = st[ST_POWER] + sum(st[5:9])
                    if kind == KIND_PLATING:
                        spent += st[ST_HEALTH] / TUNING['HEALTH_PER_POINT']
                    # every point of the budget is spent, and never one more
                    assert abs(spent - budget) < 1e-9, (i, level, rarity, roll, st, budget)
                    carried = [k for k in range(4) if st[5 + k] > 0]
                    if kind <= KIND_MODULE and budget > 0:
                        most = 1 if rarity == 1 or maker['style'] == 'single' else 2
                        assert 1 <= len(carried) <= most, (i, level, rarity, roll, st)
                        if maker['style'] == 'signature':
                            own = STAT_KEYS.index(maker['stat'])
                            # its own stat is always there, and never the smaller of two
                            assert own in carried and st[5 + own] == max(st[5:9]), (i, st)
                    if rarity == 0:
                        assert spent == 0
                    a = item_augments(i, level, rarity, roll)
                    if kind > KIND_MODULE and rarity >= 2:
                        assert (a & 15) < AUGMENTS and ((a >> 4) & 15) < AUGMENTS and (a & 15) != ((a >> 4) & 15), (i, a)
    # loot: nothing the table forbids ever drops, and the shares come out near the weights
    counts = [[0] * 4 for _ in LOOT_ROWS]
    drops = [0] * len(LOOT_ROWS)
    makers = [0] * MAKERS
    own = weapons = 0
    N = 40000
    for rank in range(len(LOOT_ROWS)):
        for n in range(N):
            it = loot_roll(1 + n * 7919, n % 19, 1 + n % 40, 0, rank, 8, 2)
            if it[0] == 0:
                continue
            drops[rank] += 1
            counts[rank][it[2]] += 1
            makers[item_maker(it[0])] += 1
            kind = item_kind(it[0])
            assert MAKER_ROWS[item_maker(it[0])]['drops'].strip() == 'yes'
            assert not (kind == KIND_MODULE and it[2] == 0)
            assert int(LOOT_ROWS[rank][('common', 'fine', 'rare', 'epic')[it[2]]]) > 0 or (kind == KIND_MODULE and it[2] == 1)
            if kind < WEAPON_KINDS:
                weapons += 1
                own += kind == 2
        assert abs(drops[rank] / N - int(LOOT_ROWS[rank]['chance']) / 100.0) < 0.012, (rank, drops[rank] / N)
    assert max(makers) < min(m for m in makers[:6]) * 1.08 and makers[6] == 0 and makers[7] == 0, makers
    # a raid's own set: the first roll is an Epic from it, and the second is the ordinary table's
    deep = [k for k in range(MAKERS) if MAKER_ROWS[k]['key'] == 'deep'][0]
    for n in range(500):
        one = loot_roll(77 + n, 17, 3, 0, 5, 30, 1, deep)
        two = loot_roll(77 + n, 17, 3, 1, 5, 30, 1, deep)
        assert item_maker(one[0]) == deep and one[2] == 3 and item_maker(two[0]) != deep, (one, two)
    assert abs(own / weapons - (0.6 + 0.4 / 6)) < 0.02, own / weapons
    return counts, drops, N


def net_checks():
    # a marked player's id survives the trip in place of an aim
    for pid in (0, 1, 7, 255, 31999):
        assert mark(unpack_point(pack_point(mark_x(pid), 0.0))[0]) == pid, pid
    assert mark(mark_x(40000)) == 32000
    # reversed lanes keep their places and land in the opposite order
    fwd = [shape_origin(SHAPE_RECT, 6, 6.0, FLAG_CENTRED, 40.0, k, (0.0, 0.0), 0.0) for k in range(6)]
    rev = [shape_origin(SHAPE_RECT, 6, 6.0, FLAG_CENTRED | FLAG_REVERSE, 40.0, k, (0.0, 0.0), 0.0) for k in range(6)]
    assert rev == fwd[::-1] and [round(p[0], 6) for p in fwd] == [-15.0, -9.0, -3.0, 3.0, 9.0, 15.0]
    # a boss's interrupt armor: none alone, then one pip for each player beyond the first
    assert [group_pips(2, p) for p in (0, 1, 2, 3, 5)] == [0, 0, 1, 2, 2] and group_pips(0, 4) == 0
    # every field survives packing, at its largest and smallest
    for state, pips, cast, group, enrage, yaw in ((0, 0, 0, 1, 0, 0.0), (3, 3, 15, 63, 15, 359.9), (1, 2, 4, 5, 7, 123.4), (2, 0, 9, 40, 1, -90.0)):
        a = pack_a(state, pips, cast, group, enrage, yaw)
        assert 0 <= a < (1 << 31), a
        got = unpack_a(a)
        assert got[:5] == (state, pips, cast, group, enrage), (got, state, pips, cast, group, enrage)
        want = yaw % 360.0
        assert min(abs(got[5] - want), 360.0 - abs(got[5] - want)) <= 360.0 / 4096.0 / 2 + 1e-9, (got[5], want)
    for share, target in ((1.0, -1), (0.0, 0), (0.5, 7), (0.123, 32000), (0.999, 99999)):
        v = pack_health(share, target)
        assert 0 <= v < (1 << 31)
        s, t = unpack_health(v)
        assert abs(s - share) <= 0.5 / 65535 + 1e-9
        assert t == (target if target < 32767 else 32766) or (target < 0 and t == -1), (t, target)
    for x, z in ((0.0, 0.0), (12.34, -56.78), (-0.02, 0.02), (-150.0, 31.99), (655.34, -655.36), (-655.36, 655.34)):
        v = pack_point(x, z)
        assert -(1 << 31) <= v < (1 << 31)
        gx, gz = unpack_point(v)
        assert abs(gx - x) <= STEP / 2 + 1e-9 and abs(gz - z) <= STEP / 2 + 1e-9, ((x, z), (gx, gz))
    # the Groundskeeper's lanes: five lanes 6 m apart and 3 m wide leave 3 m of safe ground between them,
    # and the second pass, shifted by half the spread, covers exactly that ground
    first = [shape_origin(SHAPE_RECT, 5, 6.0, FLAG_CENTRED, 30.0, k, (0.0, 0.0), 0.0) for k in range(5)]
    second = [shape_origin(SHAPE_RECT, 5, 6.0, FLAG_CENTRED | FLAG_OFFSET, 30.0, k, (0.0, 0.0), 0.0) for k in range(5)]
    assert [round(p[0], 6) for p in first] == [-12.0, -6.0, 0.0, 6.0, 12.0] and all(abs(p[1] + 15.0) < 1e-9 for p in first)
    assert [round(p[0], 6) for p in second] == [-9.0, -3.0, 3.0, 9.0, 15.0]
    for x in (-9.0, -3.0, 3.0, 9.0):          # the middle of each safe strip of the first pass
        assert not any(in_rect(x, 0.0, o[0], o[1], 0.0, 30.0, 3.0) for o in first)
        assert any(in_rect(x, 0.0, o[0], o[1], 0.0, 30.0, 3.0) for o in second)
    for x in (-12.0, -6.0, 0.0, 6.0, 12.0):   # and where the first pass landed is safe in the second
        assert any(in_rect(x, 0.0, o[0], o[1], 0.0, 30.0, 3.0) for o in first)
        assert not any(in_rect(x, 0.0, o[0], o[1], 0.0, 30.0, 3.0) for o in second)
    # the Sprinkler's three circles: the first under the target, the others no farther than the spread
    circles = [shape_origin(0, 3, 5.0, 0, 3.0, k, (10.0, -20.0), 45.0) for k in range(3)]
    assert circles[0] == (10.0, -20.0)
    assert abs(math.hypot(circles[1][0] - 10.0, circles[1][1] + 20.0) - 5.0 * math.sqrt(0.5)) < 1e-9
    assert abs(math.hypot(circles[2][0] - 10.0, circles[2][1] + 20.0) - 5.0) < 1e-9
    print('EwNet: packing survives a round trip, and the lane and circle patterns are as designed')
    print('\n-- network packing, for EwSelfTest --')
    print('PackA(1, 2, 4, 5, 7, 123.4)   =', pack_a(1, 2, 4, 5, 7, 123.4))
    print('PackA(3, 3, 15, 63, 15, 359.9)=', pack_a(3, 3, 15, 63, 15, 359.9))
    print('PackHealth(0.5, 7)            =', pack_health(0.5, 7))
    print('PackHealth(1, -1)             =', pack_health(1.0, -1))
    print('PackPoint(12.34, -56.78)      =', pack_point(12.34, -56.78))
    print('PackPoint(-150, 31.98)        =', pack_point(-150.0, 31.98))
    print('lane 3 of 5, second pass      =', shape_origin(SHAPE_RECT, 5, 6.0, FLAG_CENTRED | FLAG_OFFSET, 30.0, 3, (0.0, 0.0), 90.0))


if __name__ == '__main__':
    net_checks()
    item_checks()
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
