#!/usr/bin/env python3
"""Every class on a training dummy, from the numbers in Data/abilities.csv and Data/tuning.csv.

    python3 Tools/data/sim_classes.py            the tables
    python3 Tools/data/sim_classes.py --detail   and where each class's damage and healing comes from

Each class uses every ability on its Abilities page that deals damage (or, for the healers, that
heals) as soon as it is off cooldown and there is resource for it, for five minutes, against one
target and against a pack of five. The rules are the game's (EwCombat, EwVanguard):

  - A hit is weapon damage x shots x (1 + Power / 100), with the expected critical hits added
    (Precision 12%, 50% more). The test character of the proving ground: level 6, weapon 24,
    Power 15, Precision 12%, Tempo 6%, Flow 6%. One shot is 27.6 damage before crits.
  - No tiers, no grid, no gear augments, no enemy Armor, no tank stance.
  - Both arms fire the weapon attack whenever they are free. Using an ability takes an arm off its
    weapon for ARM_USE seconds (opening the wheel, picking and aiming) plus the game's 0.25 s
    pause; a held shot or a channel keeps the arm until it is let go. Casts fill while the arms
    do other things, as in the game, where casting never blocks.
  - In the pack every area ability reaches all five targets; an ability that hits the first
    target in its line reaches one. For the heals, every ally stands inside every heal's shape.
  - Signatures: Overdrive at a full bar; Redline, Full Charge, Tapestry, Night Hunt and Exo Surge
    on cooldown. Party haste at the start of the fight (its cooldown is the whole five minutes).
  - Finishers wait for 80% of the bar. The Tinkerer keeps Heat under the top and holds the rifle
    at 96. Resource abilities (Cell Shunt, Adrenaline, Coolant Flush) are used when they help.
  - VR: the Vanguard's swings are full Sweeps at the weapon's rate; the Mender's two emitters
    overlap on a single target; the Shade's desktop combo and its attack from behind are left out.
"""
import csv
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, '..', '..', 'Data')
ROWS = list(csv.DictReader(open(os.path.join(DATA, 'abilities.csv'), newline='', encoding='utf-8')))
AB = {r['key']: r for r in ROWS}
TU = {r['key']: float(r['value']) for r in csv.DictReader(open(os.path.join(DATA, 'tuning.csv'), newline='', encoding='utf-8'))}

WEAPON, POWER, PRECISION, TEMPO, FLOW = 24.0, 15.0, 12.0, 6.0, 6.0
SHOT = WEAPON * (1.0 + POWER / 100.0)
CRIT = 1.0 + PRECISION / 100.0 * TU['CRIT_BONUS']
ARM_USE = 0.6
BREATH = 0.25
SECONDS = 300.0
DT = 0.01

CLASSES = ['gunslinger', 'vanguard', 'mender', 'weaver', 'shade', 'tinkerer']
HEALERS = ['gunslinger', 'mender', 'weaver']
TOP = dict(gunslinger=100.0, vanguard=100.0, mender=4.0, weaver=100.0, shade=5.0, tinkerer=100.0)
WEAPONS = dict(gunslinger=('quick_draw', 'quick_draw'), vanguard=('chain_swing', 'arc_shot'), mender=('emitter_pulse', 'emitter_pulse'),
               weaver=('thread_bolt', 'thread_bolt'), shade=('claw_strike', 'claw_strike'), tinkerer=('rifle_shot', 'marking_dart'))
SIGNATURE = dict(gunslinger='overdrive', vanguard='redline', mender='full_charge', weaver='tapestry', shade='night_hunt', tinkerer='exo_surge')
HASTE = dict(weaver='quickweave', shade='hunting_frenzy', tinkerer='overclock_pulse')


def f(key, col):
    return float(AB[key][col])


def flags(key):
    return AB[key]['flags'].split()


def page(cls, heal):
    """The abilities a class uses: everything on its page that deals damage, or that heals."""
    out = []
    for r in ROWS:
        if r['class'] != cls or r['slot'] not in ('wheel',) or r['shape'] == 'none':
            continue
        fl = r['flags'].split()
        if float(r['power']) <= 0 and float(r['power_full']) <= 0 and 'mark' not in fl and 'hot' not in fl:
            continue
        heals = 'heal' in r['flags'].split()
        if heal and cls == 'gunslinger' and 'mend' in r['flags'].split():
            heals = True                                  # Mending Rounds on: Line Shot heals too
        if heals == heal:
            out.append(r['key'])
    return out


def run(cls, targets, heal=False, arm_use=ARM_USE):
    top = TOP[cls]
    res = top if cls in ('mender', 'weaver') else 0.0
    used = page(cls, heal)
    main_weapon, off_weapon = WEAPONS[cls]
    mending = heal and cls == 'gunslinger'               # Mending Rounds on: the pistols heal
    count_weapon = (not heal) or mending
    cd = {k: 0.0 for k in used}
    extras = {}
    for k in ('cell_shunt', 'adrenaline', 'coolant_flush', 'hot_reload', 'prime_the_engine'):
        if AB[k]['class'] == cls:
            extras[k] = 0.0
    arm_busy = [0.0, 0.0]
    shot_acc = [0.0, 0.0]
    pending = []                                          # (time, key, shots, gains)
    done = {}
    t = 0.0
    sig = SIGNATURE[cls]
    sig_ready, sig_until = 0.0, -1.0
    od = False
    haste_until = -1.0
    if cls in HASTE:
        haste_until = 40.0
    overheat_until = -1.0
    hold_key, hold_end, hold_arm = None, -1.0, -1
    channel = None                                        # (key, next tick, end, arm)
    stats = dict(overheats=0)

    def credit(key, amount):
        done[key] = done.get(key, 0.0) + amount

    def gain(amount):
        nonlocal res, overheat_until
        if amount <= 0:
            return
        k = 1.0 + FLOW / 100.0
        if cls == 'vanguard' and t < sig_until:
            k *= 2.0                                      # Redline: Momentum twice as fast
        if cls == 'shade' and t < sig_until:
            k *= 2.0                                      # Night Hunt: Edge twice as fast
        if od:
            k = 0.0                                       # Overdrive gains nothing while it drains
        res = min(top, res + amount * k)
        if cls == 'tinkerer' and res >= top and t >= sig_until and t >= overheat_until:
            overheat_until = t + 3.0
            stats['overheats'] += 1

    marked_until = [-1.0, 0.0]                            # a party mark on the target: until, share

    def mult(key, weapon=False, both=False):
        m = CRIT
        if t < marked_until[0] and not heal:
            m *= 1.0 + marked_until[1]
        if t < sig_until and cls in ('mender', 'weaver', 'shade', 'tinkerer'):
            m *= 1.2                                      # a later class's signature
        if cls == 'tinkerer' and not heal:
            if 30.0 <= res <= 70.0 or t < sig_until:
                m *= 1.15                                 # the middle band of Heat
            m *= 1.0 + TU['DRONE_DAMAGE']                 # the Spark Drone
        if cls == 'mender' and weapon and both and targets == 1:
            m *= 1.3                                      # both emitters on one foe
        return m

    def reach(key):
        return targets if (AB[key]['hits'] == 'all' or heal) else 1

    def land(key, shots, give, echo=False, first=False):
        hit = shots * SHOT * reach(key)
        credit(key, hit)
        if not echo:
            gain(give)
        fl = flags(key)
        if not first:
            return
        # what the first landing leaves: a ricochet, damage or healing over time, a party mark
        if 'ricochet' in fl and targets > 1:
            credit(key, f(key, 'extra') * SHOT * mult(key) * min(2, targets - 1))
        if 'dot' in fl or 'hot' in fl:
            ticks = max(1, int(round(f(key, 'extra_seconds'))))
            for i in range(ticks):
                pending.append((t + 1.0 + i, key, f(key, 'extra') / ticks, 0.0, True, False))
        if 'mark' in fl:
            marked_until[0] = t + f(key, 'extra_seconds')
            marked_until[1] = f(key, 'extra')

    while t < SECONDS:
        h = 1.3 if t < haste_until else 1.0
        tempo_cd = DT * h * (1.0 + TEMPO / 100.0)        # cooldowns run down faster with Tempo and haste
        for k in cd:
            cd[k] = max(0.0, cd[k] - tempo_cd)
        for k in extras:
            extras[k] = max(0.0, extras[k] - tempo_cd)
        sig_ready = max(0.0, sig_ready - tempo_cd) if t >= sig_until and not od else sig_ready

        # resource drift in combat
        if cls == 'mender':
            res = min(top, res + 0.0625 * top * DT)
        if cls == 'tinkerer':
            if t < sig_until:
                res = 50.0                                # Exo Surge holds Heat in the middle
            else:
                res = max(0.0, res - 0.05 * top * DT)

        # signatures
        if cls == 'gunslinger':
            if od:
                res -= TU['OVERDRIVE_DRAIN'] * DT
                if res <= 0:
                    res, od = 0.0, False
                    sig_ready = f(sig, 'cooldown')
            elif sig_ready <= 0 and res >= top:
                od = True
                res -= f(sig, 'cost')
        elif sig_ready <= 0 and t >= sig_until:
            sig_until = t + (TU['REDLINE_SECONDS'] if cls == 'vanguard' else 10.0)
            sig_ready = f(sig, 'cooldown')
            if cls == 'mender':
                res = top

        # resource abilities
        if 'cell_shunt' in extras and extras['cell_shunt'] <= 0 and res <= top - 2:
            res = min(top, res + f('cell_shunt', 'gain') * (1 + FLOW / 100))
            extras['cell_shunt'] = f('cell_shunt', 'cooldown')
        if 'adrenaline' in extras and extras['adrenaline'] <= 0 and res <= top - 3 and not heal:
            gain(f('adrenaline', 'gain'))
            extras['adrenaline'] = f('adrenaline', 'cooldown')
        if 'coolant_flush' in extras and extras['coolant_flush'] <= 0 and res >= 85:
            res -= f('coolant_flush', 'cost')
            extras['coolant_flush'] = f('coolant_flush', 'cooldown')
        for k in ('hot_reload', 'prime_the_engine'):
            if k in extras and extras[k] <= 0 and res <= top - f(k, 'gain') and not od:
                gain(f(k, 'gain'))
                extras[k] = f(k, 'cooldown')

        # a held shot lets go; a channel ticks
        if hold_key and t >= hold_end:
            land(hold_key, f(hold_key, 'power_full'), f(hold_key, 'gain_full'))
            cd[hold_key] = f(hold_key, 'cooldown')
            hold_key = None
        if channel:
            key, nxt, end, arm = channel
            if t >= nxt:
                land(key, f(key, 'power'), f(key, 'gain'))
                channel = (key, nxt + f(key, 'repeat') / h, end, arm) if nxt + f(key, 'repeat') / h <= end + 1e-6 else None
                if channel is None:
                    cd[key] = f(key, 'cooldown')

        # abilities: a free arm takes the best one that is ready and affordable
        for arm in (1, 0):
            if arm_busy[arm] > t:
                continue
            best, best_value = None, 0.0
            for k in used:
                if cd[k] > 0 or (k == hold_key) or (channel and channel[0] == k):
                    continue
                cost = f(k, 'cost')
                finisher = 'finisher' in flags(k)
                if finisher and res < max(cost, 0.8 * top):
                    continue
                if not finisher and res < cost - 1e-9:
                    continue
                if cls == 'tinkerer' and f(k, 'gain') > 0 and (t < overheat_until or (res + f(k, 'gain') > 95 and t >= sig_until)):
                    continue
                if f(k, 'hold') > 0 and hold_key:
                    continue
                if 'channel' in flags(k) and channel:
                    continue
                shots = max(f(k, 'power'), f(k, 'power_full')) * max(1, int(f(k, 'pulses'))) + f(k, 'extra') * ('dot' in flags(k) or 'hot' in flags(k))
                if 'mark' in flags(k):
                    shots = 50.0                                 # a mark goes out as soon as it is ready
                if 'ricochet' in flags(k):
                    shots += f(k, 'extra') * min(2, targets - 1)
                if finisher:
                    shots *= res
                if 'echo' in flags(k):
                    shots *= 2
                value = shots * reach(k)
                if value > best_value:
                    best, best_value = k, value
            if best is None:
                continue
            k = best
            cost = f(k, 'cost')
            spent = res if 'finisher' in flags(k) else cost
            if cls == 'weaver' and t < sig_until:
                spent = 0.0                               # Tapestry: no Focus spent
            res -= spent
            if 'channel' in flags(k):
                end = t + arm_use + f(k, 'hold') / h
                channel = (k, t + arm_use, end, arm)
                arm_busy[arm] = end + BREATH
                cd[k] = 999.0                             # set when the channel ends
                continue
            if f(k, 'hold') > 0:
                full = TU['OVERDRIVE_LINE_SHOT_HOLD'] if (od and k == 'line_shot') else f(k, 'hold')
                hold_key, hold_end, hold_arm = k, t + arm_use + full, arm
                arm_busy[arm] = hold_end + BREATH
                cd[k] = 999.0
                continue
            arm_busy[arm] = t + arm_use + BREATH
            cd[k] = f(k, 'cooldown')
            when = t + arm_use + f(k, 'cast') / h
            per = f(k, 'power') * (spent if 'finisher' in flags(k) else 1.0)
            for i in range(max(1, int(f(k, 'pulses')))):
                pending.append((when + i * f(k, 'pulse_gap'), k, per, f(k, 'gain'), False, i == 0))
            if 'echo' in flags(k):
                pending.append((when + 0.5, k, per, 0.0, True, False))

        # pulses land
        if pending:
            keep = []
            for p in pending:
                if p[0] <= t:
                    land(p[1], p[2] * mult(p[1]), p[3], p[4], p[5])
                else:
                    keep.append(p)
            pending = keep

        # the weapon attacks
        free = [arm_busy[0] <= t, arm_busy[1] <= t]
        rifle_held = cls == 'tinkerer' and (t < overheat_until or (res >= 96 and t >= sig_until))
        for arm in (0, 1):
            if not free[arm]:
                continue
            key = main_weapon if arm == 0 else off_weapon
            if cls == 'tinkerer' and arm == 0 and rifle_held:
                continue
            gap = f(key, 'repeat')
            if od and key == 'quick_draw':
                gap = TU['OVERDRIVE_QUICK_DRAW_REPEAT']
            if cls == 'vanguard' and arm == 0:
                gap = TU['SWING_RECOVER']
            if cls == 'vanguard' and arm == 1:
                gap = TU['ARC_SHOT_RATE']
            shot_acc[arm] += DT * h / gap
            while shot_acc[arm] >= 1.0:
                shot_acc[arm] -= 1.0
                if cls == 'vanguard' and arm == 0:
                    # a full Sweep: one hit and its bonus, to everything in its cone
                    s = 1.0 * (1 + TU['SWING_FULL_BONUS']) * (1 + TU['REDLINE_BONUS'] if t < sig_until else 1.0) * TU['VANGUARD_HIT']
                    if count_weapon:
                        credit(key, s * SHOT * CRIT * targets)
                    gain(min(targets, 3) * TU['SWING_MOMENTUM'] + 3.0)
                elif cls == 'vanguard' and arm == 1:
                    if count_weapon:
                        credit(key, TU['ARC_SHOT_HITS'] * TU['VANGUARD_HIT'] * SHOT * CRIT)
                    gain(TU['ARC_SHOT_MOMENTUM'])
                else:
                    if count_weapon:
                        n = targets if (AB[key]['hits'] == 'all' or mending) else 1
                        credit(key, f(key, 'power') * SHOT * mult(key, True, free[0] and free[1]) * n)
                    gain(f(key, 'gain'))
        t += DT

    total = sum(done.values())
    run.stats = stats
    return total / SECONDS, {k: v / SECONDS for k, v in sorted(done.items(), key=lambda kv: -kv[1])}


def table(title, rows, unit):
    print(title)
    print('  %-11s %12s %16s %14s' % ('class', 'one target', 'pack of five', 'per target'))
    for cls, one, five in rows:
        print('  %-11s %10.0f %s %14.0f %s %12.0f' % (cls, one, unit, five, unit, five / 5.0))


if __name__ == '__main__':
    detail = '--detail' in sys.argv
    print('Five minutes on the training dummy. One shot is %.1f damage; crits add %.0f%%. No Armor, tiers, grid or gear.\n' % (SHOT, (CRIT - 1) * 100))
    dps = []
    parts = {}
    for cls in CLASSES:
        one, p1 = run(cls, 1)
        five, p5 = run(cls, 5)
        dps.append((cls, one, five))
        parts[cls] = (p1, p5)
    table('Damage a second, every damaging ability on the page on cooldown:', dps, 'DPS')
    print('  desktop, where an ability is a key and costs an arm only the 0.25 s pause: ' + ', '.join(
        '%s %.0f / %.0f' % (cls, run(cls, 1, arm_use=0.0)[0], run(cls, 5, arm_use=0.0)[0]) for cls in CLASSES))
    print()
    hps = []
    for cls in HEALERS:
        one, h1 = run(cls, 1, heal=True)
        five, h5 = run(cls, 5, heal=True)
        hps.append((cls, one, five))
        parts[cls + ' heals'] = (h1, h5)
    table('Healing a second, every heal on the page on cooldown (all healing counted, none wasted):', hps, 'HPS')
    if detail:
        for name, (p1, p5) in parts.items():
            print('\n' + name + ', one target: ' + ', '.join('%s %.0f' % (k, v) for k, v in p1.items()))
            print(name + ', five targets: ' + ', '.join('%s %.0f' % (k, v) for k, v in p5.items()))
