"""A paper Gunslinger on a training dummy, from the numbers in Data/abilities.csv and Data/tuning.csv.

    python3 Tools/data/sim_gunslinger.py

It answers the kit's question in section 9 of the design document: how often does an Overdrive
window come round? It also gives the damage a second to expect on the dummy, in shots, and the
share each ability has of it, so the combat meter's reading in the proving ground can be checked.

The player is a simple one: both arms' weapon attack always firing and always hitting, except
that the off arm stops while it charges Line Shot; every Line Shot held to full; the damaging
wheel abilities used as they come off cooldown when there is Charge for them; and Overdrive
switched on at a chosen amount of Charge and run until the bar is empty.
"""
import csv
import os

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, '..', '..', 'Data')
AB = {r['key']: r for r in csv.DictReader(open(os.path.join(DATA, 'abilities.csv'), newline='', encoding='utf-8'))}
TU = {r['key']: float(r['value']) for r in csv.DictReader(open(os.path.join(DATA, 'tuning.csv'), newline='', encoding='utf-8'))}


def num(key, col):
    return float(AB[key][col])


def run(start_at, wheel=('scatter_shot', 'barrage', 'fan_fire', 'deadeye', 'bullet_storm', 'jolt_round'), seconds=600.0, tempo=6.0, flow=6.0, dt=0.01,
        qd_gain=None, ls_gain_full=None):
    qd_gain = num('quick_draw', 'gain') if qd_gain is None else qd_gain
    ls_gain = num('line_shot', 'gain_full') if ls_gain_full is None else ls_gain_full
    charge, od, t = 0.0, False, 0.0
    lock = 0.0
    next_qd, next_qd2, hold, ls_ready = 0.0, 0.0, 0.0, 0.0
    ready = {k: 0.0 for k in wheel}
    pulses = []                                  # (time, shots)
    shots = {k: 0.0 for k in ('quick_draw', 'line_shot') + tuple(wheel)}
    windows, od_time = [], 0.0
    while t < seconds:
        gain = 0.0 if od else 1.0 + flow / 100.0
        if t >= next_qd:
            shots['quick_draw'] += num('quick_draw', 'power')
            charge += qd_gain * gain
            next_qd = t + (TU['OVERDRIVE_QUICK_DRAW_REPEAT'] if od else num('quick_draw', 'repeat'))
        if t < ls_ready and TU['SECOND_PISTOL_RATE'] > 0 and t >= next_qd2:
            # the off arm fires the weapon attack whenever it is not charging Line Shot
            shots['quick_draw'] += num('quick_draw', 'power')
            charge += qd_gain * gain
            next_qd2 = t + (TU['OVERDRIVE_QUICK_DRAW_REPEAT'] if od else num('quick_draw', 'repeat')) / TU['SECOND_PISTOL_RATE']
        if t >= ls_ready:
            hold += dt                                # the hold starts when Line Shot's cooldown is over
        full = TU['OVERDRIVE_LINE_SHOT_HOLD'] if od else num('line_shot', 'hold')
        if hold >= full:                              # every Line Shot is held to full, so the curve does not matter here
            shots['line_shot'] += num('line_shot', 'power_full')
            charge += ls_gain * gain
            hold = 0.0
            ls_ready = t + num('line_shot', 'cooldown') / (1.0 + tempo / 100.0)
        for k in wheel:
            if t >= ready[k] and charge >= num(k, 'cost'):
                charge -= num(k, 'cost')
                ready[k] = t + num(k, 'cooldown') / (1.0 + tempo / 100.0)
                n = max(1, int(num(k, 'pulses')))
                for i in range(n):
                    pulses.append((t + num(k, 'cast') + i * num(k, 'pulse_gap'), k, num(k, 'power')))
        for p in [p for p in pulses if p[0] <= t]:
            shots[p[1]] += p[2]
            charge += num(p[1], 'gain') * gain        # a builder gives Charge with each pulse that hits
            pulses.remove(p)
        charge = min(charge, TU['CHARGE_MAX'])
        if od:
            od_time += dt
            charge -= TU['OVERDRIVE_DRAIN'] * dt
            if charge <= 0:
                charge, od, lock = 0.0, False, t + num('overdrive', 'cooldown')
        elif t >= lock and charge >= max(start_at, num('overdrive', 'cost')):
            od = True
            windows.append(t)
        t += dt
    gaps = [b - a for a, b in zip(windows, windows[1:])]
    return dict(per_second=sum(shots.values()) / seconds, shots=shots, windows=len(windows),
                gap=sum(gaps) / len(gaps) if gaps else float('nan'), od_share=od_time / seconds,
                od_length=od_time / max(1, len(windows)))


def show(title, r):
    print('%-58s %5.2f shots a second, Overdrive every %4.1f s for %4.1f s (%2.0f%% of the time)'
          % (title, r['per_second'], r['gap'], r['od_length'], r['od_share'] * 100))


if __name__ == '__main__':
    print('The table as it stands: Quick Draw +%g a hit, Line Shot +%g at a full hold' % (num('quick_draw', 'gain'), num('line_shot', 'gain_full')))
    show('  Overdrive as soon as it has 30 Charge', run(30))
    show('  Overdrive at a full bar', run(100))
    show('  Overdrive at a full bar, weapon attack and Line Shot only', run(100, wheel=()))
    r = run(100)
    print('  where the damage comes from, at a full bar: ' + ', '.join('%s %.0f%%' % (k, v / sum(r['shots'].values()) * 100) for k, v in r['shots'].items()))
    tap, full, hold, cool = num('line_shot', 'power'), num('line_shot', 'power_full'), num('line_shot', 'hold'), num('line_shot', 'cooldown')
    print('Line Shot by how long it is held (%g s to full, %g s cooldown from the shot, before Tempo):' % (hold, cool))
    for label, h in (('a tap', 0.0), ('held for half the time', hold / 2), ('held for three quarters', hold * 0.75), ('held to full', hold)):
        size = tap + (full - tap) * (h / hold) ** TU['HOLD_CURVE']
        print('  %-26s %5.2f shots a shot, one every %4.1f s, %.2f a second' % (label, size, h + cool, size / max(h + cool, 0.1)))
