# Cape Mercy nautical chart (map item picture) -> CapeMercy/cm_chart.png, 2048x2048 RGBA, north up, +-1650 m.
# Shows land (cm_ground.bin) and the inner ice sheet (copy of IslandIce.Eval: Radius 1260, channel 25 m, bay); no floes.
# Font: the game's IMMORTAL font, exported from Sailwind_Data/sharedassets0.assets with UnityPy (not stored in git).
# Run: python -I tools/ChartGen/make_chart.py CapeMercy/cm_ground.bin <IMMORTAL.ttf> CapeMercy/cm_chart.png  (needs numpy, Pillow)
# If the ice settings (Radius, ChannelWidth, bay points) change, change them here too and re-run.
# Cape Mercy nautical chart in the style of the game's map textures.
# usage: python chart.py <cm_ground.bin> <font.ttf> <out.png>
import sys, struct, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageChops

gfile, font_path, out = sys.argv[1], sys.argv[2], sys.argv[3]
N = 2048           # texture size
EXT = 1650.0       # half width of the chart (m)
MPP = 2 * EXT / N

# ---------------- data
raw = open(gfile, 'rb').read()
assert raw[:4] == b'CMG1'
nx, nz = struct.unpack_from('<ii', raw, 4)
G, X0, Z0 = struct.unpack_from('<fff', raw, 12)
h = np.frombuffer(raw, '<f4', nx * nz, 24).reshape(nz, nx).astype(np.float64)
mat = np.frombuffer(raw, np.uint8, nx * nz, 24 + 4 * nx * nz).reshape(nz, nx)
t = np.clip((h + 1.5) / 2, 0, 1); h = h + t * t * (3 - 2 * t)   # Island.RaiseLand (1 m)

px = np.arange(N)
X, Z = np.meshgrid(-EXT + (px + 0.5) * MPP, EXT - (px + 0.5) * MPP)   # row 0 = north

def sample(arr, x, z, nearest=False):
    fi = (x - X0) / G; fj = (z - Z0) / G
    inside = (fi >= 0) & (fi < nx - 1) & (fj >= 0) & (fj < nz - 1)
    fi = np.clip(fi, 0, nx - 1.001); fj = np.clip(fj, 0, nz - 1.001)
    i = fi.astype(int); j = fj.astype(int)
    if nearest:
        return np.where(inside, arr[np.rint(fj).astype(int), np.rint(fi).astype(int)], 0), inside
    a, b = fi - i, fj - j
    v = (arr[j, i] * (1 - a) + arr[j, i + 1] * a) * (1 - b) + (arr[j + 1, i] * (1 - a) + arr[j + 1, i + 1] * a) * b
    return np.where(inside, v, -20.0), inside

H, _ = sample(h, X, Z)
M, _ = sample(mat, X, Z, nearest=True)
land = H > 0.0
# holes inside the island (low pockets) are land on the chart: flood the sea from the corner
_sea = Image.fromarray(np.where(land, 0, 255).astype(np.uint8), 'L').copy()
ImageDraw.floodfill(_sea, (0, 0), 128)
holes = np.asarray(_sea) == 255
print("hole px", holes.sum(), "lake px in holes", (holes & (M == 5)).sum())
land = land | holes

# ---------------- ice sheet edge (copy of IslandIce.Eval, open > 0.5)
def Hh(i, j):
    x = ((i.astype(np.int64) * 73856093) & 0xFFFFFFFF) ^ ((j.astype(np.int64) * 19349663) & 0xFFFFFFFF)
    x = x.astype(np.uint64)
    x ^= x >> np.uint64(13); x = (x * np.uint64(0x5bd1e995)) & np.uint64(0xFFFFFFFF); x ^= x >> np.uint64(15)
    return (x & np.uint64(0xFFFF)).astype(np.float64) / 65535.0
def noise(x, z):
    xi = np.floor(x); zi = np.floor(z); fx = x - xi; fz = z - zi
    fx = fx * fx * (3 - 2 * fx); fz = fz * fz * (3 - 2 * fz)
    xi = xi.astype(np.int64); zi = zi.astype(np.int64)
    l = lambda a, b, t: a + (b - a) * t
    return l(l(Hh(xi, zi), Hh(xi + 1, zi), fx), l(Hh(xi, zi + 1), Hh(xi + 1, zi + 1), fx), fz)
def fbm(x, z):
    x = np.asarray(x, float); z = np.asarray(z, float)
    return 0.5 * noise(x, z) + 0.3 * noise(x * 2.1 + 17, z * 2.1 - 5) + 0.2 * noise(x * 4.3 - 9, z * 4.3 + 3)

R, Ramp = 1260.0, 6.0
d = np.hypot(X, Z)
edgeR = R * (0.9 + 0.2 * fbm(X / 700 + 3, Z / 700 - 8))
open_ = np.clip((d - edgeR) / Ramp + 0.5, 0, 1)
tt = np.maximum(0, Z - 110)
bend = 20 * np.sin(tt / 140) + 11 * np.sin(tt / 63 + 1.3) - 11 * math.sin(1.3)
xc = -120 + bend * np.clip(tt / 120, 0, 1)
halfW = 12.5 + np.clip((fbm(Z / 90, np.full_like(Z, 3.3)) - 0.5) * 10, -3, 3)
ch = np.clip((halfW - np.abs(X - xc)) / Ramp + 0.5, 0, 1) * np.clip((Z - 152) / Ramp + 0.5, 0, 1)
open_ = np.where(Z > 152 - Ramp, np.maximum(open_, ch), open_)
# bay: convex hull of the four F9 points + margin
hull = [(-171, 162), (-108, 216), (-54, 171), (-135, 171)]
def seg_dist(px_, pz, a, b):
    ax, az = a; bx, bz = b; dx, dz = bx - ax, bz - az
    u = np.clip(((px_ - ax) * dx + (pz - az) * dz) / (dx * dx + dz * dz), 0, 1)
    return np.hypot(px_ - ax - u * dx, pz - az - u * dz)
box = (X > -260) & (X < 40) & (Z > 90) & (Z < 300)
bx, bz = X[box], Z[box]
inside = np.zeros(bx.shape, bool)
def side(p, q, ax, az): return (ax - q[0]) * (p[1] - q[1]) - (p[0] - q[0]) * (az - q[1])
for a in range(4):
    for b in range(a + 1, 4):
        for c in range(b + 1, 4):
            d1 = side(hull[a], hull[b], bx, bz); d2 = side(hull[b], hull[c], bx, bz); d3 = side(hull[c], hull[a], bx, bz)
            inside |= ~(((d1 < 0) | (d2 < 0) | (d3 < 0)) & ((d1 > 0) | (d2 > 0) | (d3 > 0)))
best = np.full(bx.shape, 1e9)
for a in range(4):
    for b in range(a + 1, 4):
        best = np.minimum(best, seg_dist(bx, bz, hull[a], hull[b]))
dist = np.where(inside, 0, best)
m = 22 * (0.8 + 0.4 * fbm(bx / 25 + 2, bz / 25))
ob = open_[box]; open_[box] = np.maximum(ob, np.clip((m - dist) / Ramp + 0.5, 0, 1))
ice = (open_ <= 0.5) & ~land
sea = ~(ice | land)
inner_sea = sea & (d < edgeR - 30)

# ---------------- helpers
def mask_img(m): return Image.fromarray((m * 255).astype(np.uint8), 'L')
def blur(m, r): return np.asarray(mask_img(m).filter(ImageFilter.GaussianBlur(r)), float) / 255.0
def soft_noise(scale, seed):
    return fbm(X / scale + seed, Z / scale - seed * 0.7)
def mix(a, b, t): t = np.clip(t, 0, 1)[..., None]; return a * (1 - t) + np.asarray(b, float) * t
def edge(m, w):  # outline band of a mask, w pixels wide
    img = mask_img(m)
    grow = np.asarray(img.filter(ImageFilter.MaxFilter(w)), bool)
    shrink = np.asarray(img.filter(ImageFilter.MinFilter(w)), bool)
    return grow & ~shrink

# ---------------- water: soft blotchy blue, lighter halo round the ice (like the game's charts)
n1 = soft_noise(600, 4.0); n2 = soft_noise(220, 9.0)
img = np.zeros((N, N, 3))
img[:] = (122, 176, 214)
img = mix(img, (98, 152, 198), (n1 - 0.45) * 2.2)
img = mix(img, (146, 196, 228), (n2 - 0.55) * 2.0)
solid = (ice | land).astype(float)
halo = blur(solid, 40)
img = mix(img, (214, 236, 246), halo * 1.25)
img = mix(img, (236, 246, 250), blur(solid, 10) * 1.1)

img = np.where(inner_sea[..., None], (112, 168, 208), img)

# ---------------- ice sheet: white with pale blue shading, darker blue towards the outer edge
ni = soft_noise(160, 2.0); ni2 = soft_noise(45, 6.0)
ice_c = np.zeros_like(img); ice_c[:] = (236, 243, 248)
ice_c = mix(ice_c, (214, 229, 240), (ni - 0.4) * 1.6)
ice_c = mix(ice_c, (226, 236, 244), (ni2 - 0.5) * 1.5)
inner = blur(ice.astype(float), 14)
ice_c = mix(ice_c, (186, 210, 228), (1 - inner) * 1.6 * ice)
img = np.where(ice[..., None], ice_c, img)

# ---------------- land: painted tundra / rock / snow with soft relief shading
# shading for a north-western light from the height
Hs = np.where(land, H, 0)
gz, gx = np.gradient(Hs, MPP)          # rows go south: gz = d/d(row)
shade = np.clip(0.95 + (gx + gz) * 0.7, 0.68, 1.18)
shade = blur(shade / 1.2, 4) * 1.2
land_c = np.zeros_like(img); land_c[:] = (150, 128, 96)                      # tundra brown
nl = soft_noise(90, 7.0)
land_c = mix(land_c, (128, 124, 88), (nl - 0.45) * 1.6)                     # olive patches
land_c = mix(land_c, (138, 132, 126), blur((M == 3).astype(float), 3))       # rock grey
land_c = mix(land_c, (170, 150, 116), blur((M == 1).astype(float), 3))       # gravel shore
land_c = mix(land_c, (238, 240, 242), blur((M == 4).astype(float), 4) * 0.9)  # snow fields
land_c = mix(land_c, (236, 239, 242), np.clip((H - 14) / 6, 0, 1) * 0.8)      # snowy tops
land_c = land_c * shade[..., None]
land_c = land_c * (0.82 + 0.18 * blur(land.astype(float), 6))[..., None]   # darker rim along the coast
img = np.where(land[..., None], land_c, img)

# outlines: thin dark line round the land, fainter blue-grey round the ice
img = np.where(edge(ice, 3)[..., None] & ~land[..., None], (96, 118, 140), img)
img = np.where((edge(land, 3) & land)[..., None], (62, 46, 34), img)

# ---------------- parchment border with torn, transparent edge
dx = np.minimum(px, N - 1 - px)
DX = np.minimum(dx[None, :], dx[:, None]).astype(float)
tear = 26 + 14 * soft_noise(25, 31.0) + 8 * soft_noise(6, 12.0)
alpha = np.clip((DX - tear) / 1.5, 0, 1)
par = blur((DX < tear + 55).astype(float), 22)
pc = np.zeros_like(img); pc[:] = (232, 206, 168)
pc = mix(pc, (214, 182, 140), (soft_noise(40, 3.0) - 0.45) * 1.6)
img = mix(img, pc, np.clip(par * 1.3, 0, 1))

out_img = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), 'RGB').convert('RGBA')
out_img.putalpha(mask_img(alpha))

# ---------------- text and compass
dr = ImageDraw.Draw(out_img)
def text(xy, s, size, fill, anchor='mm'):
    f = ImageFont.truetype(font_path, size)
    dr.text(xy, s, font=f, fill=fill, anchor=anchor)
text((N * 0.06, N * 0.80), "Cape", 190, (64, 84, 96, 255), "lm")
text((N * 0.10, N * 0.90), "Mercy", 190, (64, 84, 96, 255), "lm")

def compass(cx, cy, r):
    blk = (12, 12, 14, 255)
    for k in range(8):
        a = k * math.pi / 4
        L = r if k % 2 == 0 else r * 0.45
        w = r * 0.13 if k % 2 == 0 else r * 0.09
        tip = (cx + L * math.sin(a), cy - L * math.cos(a))
        l = (cx + w * math.sin(a - math.pi / 2), cy - w * math.cos(a - math.pi / 2))
        rr = (cx + w * math.sin(a + math.pi / 2), cy - w * math.cos(a + math.pi / 2))
        dr.polygon([tip, l, (cx, cy), rr], fill=blk)
    dr.ellipse([cx - r * 0.16, cy - r * 0.16, cx + r * 0.16, cy + r * 0.16], fill=blk)
    dr.ellipse([cx - r * 0.09, cy - r * 0.09, cx + r * 0.09, cy + r * 0.09], fill=(122, 176, 214, 255))
    sz = int(r * 0.42)
    text((cx, cy - r - sz * 0.75), "N", sz, blk); text((cx, cy + r + sz * 0.7), "S", sz, blk)
    text((cx + r + sz * 0.7, cy), "E", sz, blk); text((cx - r - sz * 0.75, cy), "W", sz, blk)
compass(N * 0.85, N * 0.15, 150)

out_img.save(out)
print("land px", land.sum(), "ice px", ice.sum(), "m/px", round(MPP, 3))
