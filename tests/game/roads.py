"""Writes roads.txt: what decides the tab and the place of every road and every ready-made intersection in the game."""
import glob, os
from concurrent.futures import ProcessPoolExecutor
from unity import Game, GAME, WORK

ROAD, RACE, CITY, MANUAL, CAR = 9, 28, 1, 0, 1


def scan(name):
    g = Game(); f = g.file(name); out = []
    for pid, (cid, at, size, st) in f.objects.items():
        if cid != 114: continue
        script = g.head(f, pid)[3]
        if not script or script[0] not in ('NetInfo', 'BuildingInfo'): continue
        m = g.mono(f, pid)
        if not m['m_availableIn'] & CITY or m['m_placementStyle'] != MANUAL: continue
        cls = g.follow(f, m['m_class'])
        if not cls or g.mono(*cls)['m_service'] not in (ROAD, RACE): continue
        title, _, parts = g.go(f, m['$go'])
        row = [script[0], title, m['m_UICategory'], m['m_UIPriority'], int(bool(m['m_requiredModderPack1'] or m['m_requiredModderPack2']))]
        if script[0] == 'NetInfo':
            lanes = m['m_lanes']
            # The game's own page leaves out what cars cannot use, such as tram tracks.
            if not any(l['m_vehicleType'] & CAR for l in lanes): continue
            ai, rules = '', False
            for c in parts:
                n = f.objects[c][0] == 114 and g.head(f, c)[3]
                if n and n[0].endswith('AI'): ai, rules = n[0], g.mono(f, c).get('m_highwayRules', False)
            row += [m['m_halfWidth'], int(rules), int(any(l['m_laneType'] & 2 for l in lanes)), int(m['m_createPavement']), m['m_requiredExpansion'], ai,
                    ';'.join('%d,%d,%d,%d' % (l['m_laneType'], l['m_vehicleType'], l['m_vehicleCategoryPart1'], l['m_direction']) for l in lanes)]
        out.append('\t'.join(str(v) for v in row))
    return out


if __name__ == '__main__':
    files = [os.path.basename(p) for p in glob.glob(os.path.join(GAME, 'sharedassets*.assets'))] + ['resources.assets']
    with ProcessPoolExecutor() as pool:
        rows = sorted(r for found in pool.map(scan, files, chunksize=2) for r in found)
    with open(os.path.join(WORK, 'roads.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(rows) + '\n')
    print(sum(r.startswith('NetInfo') for r in rows), 'roads and', sum(r.startswith('BuildingInfo') for r in rows), 'buildings')
