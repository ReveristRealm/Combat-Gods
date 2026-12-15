"""Generates Frostveil Pass data: heightmap, splat map, layout JSON.
Coordinates are ruins-local (AutumnRuins scene before it is moved), x/z in metres, y up.
"""
import json, math, os, sys
import numpy as np
from scipy.interpolate import CubicSpline
from skimage import measure

OUT = sys.argv[1] if len(sys.argv) > 1 else '/tmp/frostveil'
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)

# Terrain block
TX0, TZ0, TW, TL, TH, TBASE = -45.0, 90.0, 90.0, 170.0, 60.0, -2.0
RES = 257
SPLAT = 128

# ---- path centreline -------------------------------------------------------
ctrl = np.array([(0, 90), (3, 102), (7, 116), (4, 132), (-5, 148), (-9, 164), (-4, 180), (2, 194), (0, 206), (0, 214)], float)
cs = CubicSpline(ctrl[:, 1], ctrl[:, 0])
path_z = np.linspace(88, 214, 700)
path_x = cs(path_z)
PATH = np.stack([path_x, path_z], 1)
SEAM_H, TOP_H = 4.5, 24.0          # metres above TBASE

def path_height(z):
    t = np.clip((z - 92) / (206 - 92), 0, 1)
    t = t * t * (3 - 2 * t) * 0.35 + t * 0.65
    return SEAM_H + (TOP_H - SEAM_H) * t

PLAZA = (0.0, 222.0, 15.0)         # x, z, radius
PAD_Z = 150.0
PAD = (float(cs(PAD_Z)) + 9.5, PAD_Z, 6.5)
HALF_W = 5.5

def smooth(t):
    t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)

# grid
xs = TX0 + np.arange(RES) / (RES - 1) * TW
zs = TZ0 + np.arange(RES) / (RES - 1) * TL
GX, GZ = np.meshgrid(xs, zs)          # [j(z), i(x)]
pts = np.stack([GX.ravel(), GZ.ravel()], 1)

def dist_to_path(p):
    d = np.full(len(p), 1e9); zz = np.zeros(len(p))
    for k in range(0, len(PATH), 1):
        dd = np.hypot(p[:, 0] - PATH[k, 0], p[:, 1] - PATH[k, 1])
        m = dd < d; d[m] = dd[m]; zz[m] = PATH[k, 1]
    return d, zz

dp, dz = dist_to_path(pts)
floor_path = dp - HALF_W
d_plaza = np.hypot(pts[:, 0] - PLAZA[0], pts[:, 1] - PLAZA[1]) - PLAZA[2]
d_pad = np.hypot(pts[:, 0] - PAD[0], pts[:, 1] - PAD[1]) - PAD[2]
h_path = path_height(dz)
h_plaza = np.full(len(pts), TOP_H)
h_pad = np.full(len(pts), path_height(PAD_Z))
# soft-min of floors
F = np.stack([floor_path, d_plaza, d_pad])
H = np.stack([h_path, h_plaza, h_pad])
w = np.exp(-np.clip(F, -20, 60) / 2.0); w /= w.sum(0)
floor_d = F.min(0)
base = (H * w).sum(0)

# noise
def vnoise(p, scale, seed):
    r = np.random.default_rng(seed)
    g = r.random((64, 64))
    u = p[:, 0] / scale; v = p[:, 1] / scale
    i0 = np.floor(u).astype(int); j0 = np.floor(v).astype(int)
    fu = smooth(u - i0); fv = smooth(v - j0)
    a = g[i0 % 64, j0 % 64]; b = g[(i0 + 1) % 64, j0 % 64]
    c = g[i0 % 64, (j0 + 1) % 64]; d = g[(i0 + 1) % 64, (j0 + 1) % 64]
    return (a * (1 - fu) + b * fu) * (1 - fv) + (c * (1 - fu) + d * fu) * fv

n1 = vnoise(pts + 300, 9.0, 1); n2 = vnoise(pts + 300, 3.5, 2)
out = np.clip(floor_d, 0, None)
n3 = vnoise(pts + 50, 18.0, 3)
rise = 22 * smooth(out / 13) + 16 * smooth((out - 10) / 16) + (n1 - 0.5) * 11 * smooth(out / 5) + (n3 - 0.5) * 12 * smooth(out / 8) + (n2 - 0.5) * 3.0 * smooth(out / 3)
floor_bump = (n2 - 0.5) * 0.25 * (1 - smooth((floor_d + 2) / 2))
h = base + rise + floor_bump
h = np.clip(h, 0, TH - 0.5)
HM = h.reshape(RES, RES)

# write heights uint16 little endian [z rows][x cols]
(np.clip(HM / TH, 0, 1) * 65535).round().astype('<u2').tofile(os.path.join(OUT, 'heights.raw'))

def height_at(x, z):
    """bilinear sample of designed heightmap (metres above TBASE)."""
    fi = (x - TX0) / TW * (RES - 1); fj = (z - TZ0) / TL * (RES - 1)
    if fi < 0 or fj < 0 or fi > RES - 1 or fj > RES - 1: return None
    i0, j0 = int(fi), int(fj); i1, j1 = min(i0 + 1, RES - 1), min(j0 + 1, RES - 1)
    a, b = fi - i0, fj - j0
    return (HM[j0, i0] * (1 - a) + HM[j0, i1] * a) * (1 - b) + (HM[j1, i0] * (1 - a) + HM[j1, i1] * a) * b

# ---- splat ------------------------------------------------------------------
gy, gx = np.gradient(HM, TL / (RES - 1), TW / (RES - 1))
slope = np.degrees(np.arctan(np.hypot(gx, gy)))
FD = floor_d.reshape(RES, RES); DP = dp.reshape(RES, RES)
cliff = smooth((slope - 30) / 12)
trail = (1 - smooth((DP - (HALF_W - 2.2)) / 2.0)) * (1 - cliff)
plaza_stone = (1 - smooth((np.hypot(GX - PLAZA[0], GZ - PLAZA[1]) - 9) / 3))
trail = np.maximum(trail, plaza_stone * 0.8)
snow = np.clip(1 - cliff - trail, 0, 1)
W3 = np.stack([snow, trail, cliff], -1)
W3 /= W3.sum(-1, keepdims=True) + 1e-6
# resample to SPLAT
idx = np.linspace(0, RES - 1, SPLAT).round().astype(int)
S = W3[np.ix_(idx, idx)]
(S * 255).round().astype(np.uint8).tofile(os.path.join(OUT, 'splat.raw'))   # [z][x][layer]

# ---- walls: contour of floor_d = WALL_D ---------------------------------------
WALL_D = 3.2
cont = measure.find_contours(FD, WALL_D)
cont = max(cont, key=len)
wall = [(TX0 + c[1] / (RES - 1) * TW, TZ0 + c[0] / (RES - 1) * TL) for c in cont]
# simplify to ~3.5 m segments
simp = [wall[0]]
for p in wall[1:]:
    if math.dist(p, simp[-1]) >= 3.5: simp.append(p)
simp.append(wall[-1])
# order: start from the west end at the south edge
if simp[0][0] > simp[-1][0]: simp = simp[::-1]
west_start, east_end = simp[0], simp[-1]
walls = []
# ruins corridor (z 66 -> 90) on the ruins terrain, joining Edge 22 / Edge 24 ends
walls.append({'name': 'Corridor West', 'points': [[-2.9, 66.2], [-7.5, 72.0], [-8.5, 82.0], [west_start[0], 89.0], [west_start[0], west_start[1]]]})
walls.append({'name': 'Pass Rim', 'points': [[round(a, 2), round(b, 2)] for a, b in simp]})
walls.append({'name': 'Corridor East', 'points': [[east_end[0], east_end[1]], [east_end[0], 89.0], [8.5, 82.0], [7.5, 72.0], [2.9, 66.2]]})

# ---- dressing -----------------------------------------------------------------
items = []
ROCK_R = {1: 2.8, 2: 2.6, 3: 2.2, 4: 1.7, 5: 1.4, 6: 0.6, 7: 0.5, 8: 0.4, 9: 0.4, 10: 0.4, 11: 0.3, 12: 0.2}
def footprint(prefab, s):
    if prefab.startswith('P_Rock_'): return ROCK_R[int(prefab[7:9])] * s * 0.8
    if 'Log' in prefab: return 1.6 * s
    if 'Stump' in prefab: return 0.7 * s
    if 'Tree' in prefab: return 0.6
    if prefab in ('Column_Round', 'Statue_Fox', 'Statue_Stag'): return 0.7 * s
    if prefab in ('Arch_Round', 'Doors_RoundArch'): return 1.4 * s
    return 0.0
def add(prefab, x, z, yaw=None, s=1.0, dy=0.0, sx=None, sy=None, sz=None):
    yaw = float(rng.uniform(0, 360)) if yaw is None else yaw
    it = {'p': prefab, 'x': round(float(x), 2), 'z': round(float(z), 2), 'yaw': round(yaw, 1), 's': round(float(s), 3)}
    r = footprint(prefab, s)
    if r: it['r'] = round(r, 2)
    if dy: it['dy'] = round(float(dy), 2)
    if sx is not None: it['sx'], it['sy'], it['sz'] = round(sx, 4), round(sy, 4), round(sz, 4)
    items.append(it)

def fd_at(x, z):
    fi = (x - TX0) / TW * (RES - 1); fj = (z - TZ0) / TL * (RES - 1)
    if fi < 0 or fj < 0 or fi > RES - 1 or fj > RES - 1: return None
    return FD[int(round(fj)), int(round(fi))]
def slope_at(x, z):
    fi = (x - TX0) / TW * (RES - 1); fj = (z - TZ0) / TL * (RES - 1)
    return slope[int(round(fj)), int(round(fi))]

OAK = ['P_OakTree_01_Winter', 'P_OakTree_02_Winter', 'P_OakTree_03_Winter', 'P_OakTree_04_Winter', 'P_OakTree_05_Winter', 'P_OakTree_06_Winter', 'P_OakTree_07_Winter']
BIRCH = ['P_BirchTree_0%d_Winter' % i for i in range(1, 8)]
OAK_A = ['P_OakTree_01_Autumn', 'P_OakTree_03_Autumn', 'P_OakTree_05_Autumn', 'P_OakTree_06_Autumn']
BIRCH_A = ['P_BirchTree_01_Autumn', 'P_BirchTree_02_Autumn', 'P_BirchTree_03_Autumn', 'P_BirchTree_05_Autumn']
ROCK = ['P_Rock_%02d_Winter' % i for i in range(1, 13)]
ROCKG = ['P_RockGroup_%02d_Winter' % i for i in range(1, 8)]
PLANT = ['P_Plant_01_Winter_01', 'P_Plant_01_Winter_02', 'P_Plant_02_Winter_01', 'P_Plant_02_Winter_03', 'P_CoverPlant_01_Winter', 'P_CoverPlant_03_Winter', 'P_CoverPlant_05_Winter']
GRASS = ['P_Grass_01_Winter_01', 'P_Grass_01_Winter_03', 'P_Grass_02_Winter_02', 'P_Grass_03_Winter_01']
BUSH = ['P_BirchBush_0%d_Winter' % i for i in range(1, 6)]

def autumn_mix(z):
    return float(np.clip((112 - z) / 22, 0, 0.85))

# trees by dart throwing
placed = []
def free(x, z, r):
    return all((x - a) ** 2 + (z - b) ** 2 > (r + c) ** 2 for a, b, c in placed)
tries = 0
while tries < 20000:
    tries += 1
    x = rng.uniform(TX0 + 2, TX0 + TW - 2); z = rng.uniform(TZ0 + 2, TZ0 + TL - 2)
    f = fd_at(x, z)
    if f is None or f < WALL_D + 1.0 or f > 34: continue
    if slope_at(x, z) > 50: continue
    dens = 1.0 if f < 18 else 0.5
    if rng.random() > dens: continue
    birch = rng.random() < 0.45
    r = 2.0 if birch else 2.9
    if not free(x, z, r): continue
    aut = rng.random() < autumn_mix(z)
    if birch:
        add(rng.choice(BIRCH_A if aut else BIRCH), x, z, s=rng.uniform(0.75, 1.15))
    else:
        add(rng.choice(OAK_A if aut else OAK), x, z, s=rng.uniform(0.55, 0.85))
    placed.append((x, z, r))

# a few winter birches beside the ruins corridor to start the change
for x, z in [(-10.5, 79), (-11.5, 86), (10.5, 80), (12, 87), (-9.5, 70.5), (10, 70)]:
    add(rng.choice(BIRCH), x, z, s=rng.uniform(0.7, 0.95))
    placed.append((x, z, 2.4))

# rocks along the rim walls to hide them
for k in range(len(simp) - 1):
    (ax, az), (bx, bz) = simp[k], simp[k + 1]
    for t in (0.0, 0.5):
        x, z = ax + (bx - ax) * t, az + (bz - az) * t
        # push outward (away from floor): step toward larger floor_d
        best = (x, z); bf = fd_at(x, z) or 0
        for ang in range(0, 360, 45):
            nx, nz = x + 0.8 * math.cos(math.radians(ang)), z + 0.8 * math.sin(math.radians(ang))
            f = fd_at(nx, nz)
            if f is not None and f > bf: best, bf = (nx, nz), f
        if rng.random() < 0.7:
            add(rng.choice(ROCK[:5]), best[0], best[1], s=rng.uniform(0.55, 1.0), dy=-0.4)
        else:
            add(rng.choice(ROCK[5:9]), best[0], best[1], s=rng.uniform(1.2, 2.0), dy=-0.2)

# craggy outcrops on the valley walls
for _ in range(400):
    x = rng.uniform(TX0 + 2, TX0 + TW - 2); z = rng.uniform(TZ0 + 4, TZ0 + TL - 2)
    f = fd_at(x, z)
    if f is None or not (6 < f < 20): continue
    if not free(x, z, 3.0): continue
    add(rng.choice(ROCK[:4]), x, z, s=rng.uniform(0.9, 1.7), dy=-0.8)
    placed.append((x, z, 3.0))
    if sum(1 for i in items if i['p'] in ROCK[:4]) > 90: break

# plants and grass at the floor edge, logs and stumps
for _ in range(900):
    x = rng.uniform(TX0 + 2, TX0 + TW - 2); z = rng.uniform(TZ0 + 1, TZ0 + TL - 2)
    f = fd_at(x, z)
    if f is None or not (-1.8 < f < 2.6): continue
    if np.hypot(x - PLAZA[0], z - PLAZA[1]) < 11: continue
    r = rng.random()
    if r < 0.45: add(rng.choice(GRASS), x, z, s=rng.uniform(0.8, 1.3))
    elif r < 0.8: add(rng.choice(PLANT), x, z, s=rng.uniform(0.7, 1.2))
    elif r < 0.93: add(rng.choice(BUSH), x, z, s=rng.uniform(0.45, 0.7))
    else: add(rng.choice(ROCKG + ROCK[8:]), x, z, s=rng.uniform(1.0, 1.8))
for x, z in [(float(cs(120)) - 6.0, 120), (float(cs(171)) + 6.2, 171), (float(cs(186)) - 6.0, 186)]:
    add(rng.choice(['P_Log_01_Winter', 'P_Log_02_Winter']), x, z, s=rng.uniform(0.8, 1.0))
for x, z in [(float(cs(110)) + 6.0, 110), (float(cs(160)) - 6.2, 160), (float(cs(198)) + 6.0, 198)]:
    add(rng.choice(['P_Stump_01_Winter', 'P_Stump_02_Winter']), x, z, s=rng.uniform(0.8, 1.1))

# mountains around the outside
MTN = ['P_Mountain_01_Winter', 'P_Mountain_02_Winter', 'P_Mountain_03_Winter', 'P_Mountain_04_Winter']
for z in np.arange(100, 262, 26):
    for side in (-1, 1):
        x = side * rng.uniform(52, 62)
        add(rng.choice(MTN), x, z, sx=rng.uniform(0.05, 0.07), sy=rng.uniform(0.12, 0.18), sz=rng.uniform(0.035, 0.05), dy=-4)
for x in np.arange(-40, 41, 24):
    add(rng.choice(MTN), x + rng.uniform(-4, 4), 282 + rng.uniform(-3, 3), sx=rng.uniform(0.06, 0.08), sy=rng.uniform(0.16, 0.22), sz=rng.uniform(0.04, 0.05), dy=-4)

# summit plaza: gate, statues, ruined pillars
add('Doors_RoundArch', 0, 233.2, yaw=0, s=1.75)
add('Arch_Round', 0, 233.6, yaw=0, s=1.8)
add('Statue_Fox', -6.5, 228.0, yaw=150, s=0.9)
add('Statue_Stag', 6.5, 228.0, yaw=210, s=0.9)
for ang in range(-150, 151, 25):
    if abs(ang) > 150 or abs(ang) < 1e-6: continue
    if abs(abs(ang) - 180) < 30: continue
    a = math.radians(ang + 90)   # 0 deg = north
    x, z = PLAZA[0] + 13.0 * math.cos(a), PLAZA[1] + 13.0 * math.sin(a)
    if z < PLAZA[1] - 9: continue
    add('Column_Round', x, z, yaw=float(rng.uniform(0, 360)), s=float(rng.uniform(1.0, 1.6)))

# markers placed by code: bell, braziers, ice, snow
px = float(cs(PAD_Z))
markers = {
    'bell': [0.0, 220.0, 180.0],
    'braziers': [[PAD[0] - 4.5, PAD_Z - 3.5], [PAD[0] - 4.5, PAD_Z + 3.5], [-3.2, 207.5], [3.2, 207.5]],
    'ice': [[PAD[0] + 1.0, PAD_Z, 7.0, 5.0, 20.0]],
    'snowStartZ': 68.0,
}
for w_ in walls:
    w_['flat'] = [round(float(v), 2) for pt in w_.pop('points') for v in pt]
markers['braziers'] = [round(float(v), 2) for pt in markers['braziers'] for v in pt]
markers['ice'] = [round(float(v), 2) for pt in markers['ice'] for v in pt]
layout = {'terrain': {'x': TX0, 'z': TZ0, 'width': TW, 'length': TL, 'height': TH, 'baseY': TBASE, 'resolution': RES, 'splatResolution': SPLAT, 'seamRows': 14},
          'items': items, 'walls': walls, 'markers': markers}
json.dump(layout, open(os.path.join(OUT, 'layout.json'), 'w'), separators=(',', ':'))
np.save(os.path.join(OUT, 'hm.npy'), HM)
print('items', len(items), 'wall pts', len(simp), 'pad', PAD, 'heights', HM.min(), HM.max())
for m in ('bell',):
    print(m, height_at(0, 220))
