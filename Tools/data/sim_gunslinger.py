"""A paper Gunslinger on a training dummy, from the numbers in Data/abilities.csv and Data/tuning.csv.

    python3 Tools/data/sim_gunslinger.py

It answers the kit's open question in section 9 of the design document: do the Charge numbers
give an Overdrive window about every 40 seconds? It also gives the damage a second to expect on
the dummy, in shots, so the combat meter's reading in the proving ground can be checked.

The player is a simple one: both pistols always firing and always hitting, every Line Shot held
to full, wheel abilities used as they come off cooldown when there is Charge for them, and
Overdrive switched on at a chosen amount of Charge and run until the bar is empty.
"""
import csv
import os

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, '..', '..', 'Data')
AB = {r['key']: r for r in csv.DictReader(open(os.path.join(DATA, 'abilities.csv'), newline='', encoding='utf-8'))}
TU = {r['key']: float(r['value']) for r in csv.DictReader(open(os.path.join(DATA, 'tuning.csv'), newline='', encoding='utf-8'))}


def num(key, col):
    return float(AB[key][col])


def run(start_at, wheel=('scatter_shot', 'barrage', 'jolt_round'), seconds=600.0, tempo=6.0, flow=6.0, dt=0.01,
        qd_gain=None, ls_gain_full=None):
    qd_gain = num('quick_draw', 'gain') if qd_gain is None else qd_gain
    ls_gain = num('line_shot', 'gain_full') if ls_gain_full is None else ls_gain_full
    charge, od, t = 0.0, False, 0.0
    lock = 0.0
    next_qd, hold = 0.0, 0.0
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
        hold += dt
        full = TU['OVERDRIVE_LINE_SHOT_HOLD'] if od else num('line_shot', 'hold')
        if hold >= full:
            shots['line_shot'] += num('line_shot', 'power_full')
            charge += ls_gain * gain
            hold = 0.0
        for k in wheel:
            if t >= ready[k] and charge >= num(k, 'cost'):
                charge -= num(k, 'cost')
                ready[k] = t + num(k, 'cooldown') / (1.0 + tempo / 100.0)
                n = max(1, int(num(k, 'pulses')))
                for i in range(n):
                    pulses.append((t + num(k, 'cast') + i * num(k, 'pulse_gap'), k, num(k, 'power')))
        for p in [p for p in pulses if p[0] <= t]:
            shots[p[1]] += p[2]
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
    show('  Overdrive at a full bar, no wheel abilities', run(100, wheel=()))
    r = run(100)
    print('  where the damage comes from, at a full bar: ' + ', '.join('%s %.0f%%' % (k, v / sum(r['shots'].values()) * 100) for k, v in r['shots'].items()))
    print('Smaller gains, to reach a window about every 40 seconds:')
    for qd, ls in ((2, 7), (2, 6), (1.5, 5)):
        show('  Quick Draw +%g, Line Shot +%g at a full hold, full bar' % (qd, ls), run(100, qd_gain=qd, ls_gain_full=ls))
