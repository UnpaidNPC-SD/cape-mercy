# Draws rajzok/kikoto_elrendezes.svg: the harbour site plan with the proposed, more natural arrangement.
import math, struct, sys
OUT, GROUND = sys.argv[1], sys.argv[2]
f = open(GROUND, 'rb'); assert f.read(4) == b'CMG1'
nx, nz = struct.unpack('<ii', f.read(8)); g, gx0, gz0 = struct.unpack('<fff', f.read(12))
hh = struct.unpack('<%df' % (nx * nz), f.read(4 * nx * nz))
def raw(i, j):
    i = max(0, min(nx - 1, i)); j = max(0, min(nz - 1, j)); v = hh[j * nx + i]
    t = min(1, max(0, (v + 1.5) / 2)); return v + t * t * (3 - 2 * t)
def nat(x, z):
    fi = (x - gx0) / g; fj = (z - gz0) / g; i = math.floor(fi); j = math.floor(fj); u = fi - i; v = fj - j
    return raw(i, j) * (1 - u) * (1 - v) + raw(i + 1, j) * u * (1 - v) + raw(i, j + 1) * (1 - u) * v + raw(i + 1, j + 1) * u * v

XMIN, XMAX, ZMIN, ZMAX = -195.0, -25.0, 80.0, 190.0
K = 8.0
OX, OY = 40.0, 150.0
def P(x, z): return (OX + (x - XMIN) * K, OY + (ZMAX - z) * K)
INK = "#3b2a1a"
o = []
def a(s): o.append(s)
def poly(pts, fill, stroke=INK, sw=1.2, extra=""):
    a('<polygon points="' + " ".join("%.1f,%.1f" % P(x, z) for x, z in pts) + f'" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')
def pline(pts, stroke, sw, extra=""):
    a('<polyline points="' + " ".join("%.1f,%.1f" % P(x, z) for x, z in pts) + f'" fill="none" stroke="{stroke}" stroke-width="{sw}" {extra}/>')
def text(x, z, s, size=13, extra=""):
    px, py = P(x, z); a(f'<text x="{px:.1f}" y="{py:.1f}" font-size="{size}" {extra}>{s}</text>')
def rot(cx, cz, yaw, x, z):
    y = math.radians(yaw); return (cx + x * math.cos(y) + z * math.sin(y), cz - x * math.sin(y) + z * math.cos(y))
def box(cx, cz, yaw, x0, x1, z0, z1):
    return [rot(cx, cz, yaw, x, z) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
def house(cx, cz, yaw, l, w, fill, stroke=INK, sw=1.4, extra="", ridge=True):
    poly(box(cx, cz, yaw, -l / 2, l / 2, -w / 2, w / 2), fill, stroke, sw, extra)
    if ridge: pline([rot(cx, cz, yaw, -l / 2, 0), rot(cx, cz, yaw, l / 2, 0)], "#2a1d12", 1.2, extra)

a('<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="1100" viewBox="0 0 1600 1100" font-family="Georgia, \'Times New Roman\', serif" fill="#3b2a1a">')
a('<rect width="1600" height="1100" fill="#efe4cc"/><rect x="14" y="14" width="1572" height="1072" fill="none" stroke="#b9a77f" stroke-width="2"/>')
a('<text x="40" y="62" font-size="36" font-weight="bold">Cape Mercy kikötője – javasolt elrendezés</text>')
a('<text x="40" y="92" font-size="15" font-style="italic">Helyszínrajz, M = 1:1000-ig nagyítva (1 m = 8 px). Halvány / szaggatott = mai hely, ha változik. Szintvonalak 1 m-enként (a térkép talaja).</text>')
a('<text x="40" y="116" font-size="15" font-style="italic">Elv: a munkaházak a parton sorban (halászház, kereskedőház, csarnok, fogadó), kis piactér a part kanyarulatánál; a lakóházak hátrébb, a lejtőn, kilátással az öbölre; köztük ösvény.</text>')

# ---- ground: height bands in 1 m cells (runs merged), water / ice paler
cols = ["#cfe0ea", "#c7d3b0", "#bccaa2", "#b0c095", "#a5b689", "#9aac7e", "#90a274", "#86986b", "#7d8e63"]
a(f'<clipPath id="map"><rect x="{OX}" y="{OY}" width="{(XMAX - XMIN) * K}" height="{(ZMAX - ZMIN) * K}"/></clipPath><g clip-path="url(#map)">')
z = ZMAX
while z > ZMIN:
    x = XMIN; run_c = None; run_x = x
    while x <= XMAX:
        hgt = nat(x + 0.5, z - 0.5)
        c = cols[0] if hgt < 0 else cols[min(len(cols) - 1, 1 + int(hgt))]
        if c != run_c:
            if run_c is not None:
                px, py = P(run_x, z); a(f'<rect x="{px:.1f}" y="{py:.1f}" width="{(x - run_x) * K + 0.4:.1f}" height="{K + 0.4:.1f}" fill="{run_c}"/>')
            run_c, run_x = c, x
        x += 1.0
    px, py = P(run_x, z); a(f'<rect x="{px:.1f}" y="{py:.1f}" width="{(x - run_x) * K:.1f}" height="{K + 0.4:.1f}" fill="{run_c}"/>')
    z -= 1.0
# shore line (height 0) as dots of marching
for zz in [ZMIN + i * 0.5 for i in range(int((ZMAX - ZMIN) * 2))]:
    for xx in [XMIN + i * 0.5 for i in range(int((XMAX - XMIN) * 2))]:
        h0 = nat(xx, zz); h1 = nat(xx + 0.5, zz); h2 = nat(xx, zz + 0.5)
        if (h0 < 0) != (h1 < 0) or (h0 < 0) != (h2 < 0):
            px, py = P(xx, zz); a(f'<circle cx="{px:.1f}" cy="{py:.1f}" r="1.3" fill="#5f7f90"/>')
a('</g>')
text(-120, 160, "az öböl (befagyott)", 18, 'font-style="italic" fill="#5f7f90"')

# ---- the dock's ice edge and the mooring posts
pline([(-152, 142.3), (-72, 142.3)], "#7a9aaa", 2, 'stroke-dasharray="8 5"'); text(-151, 144.5, "a kikötői jégsáv pereme, cölöpök", 11, 'fill="#4f6f80"')
for k in range(8):
    px, py = P(-150 + k * 11, 142.3); a(f'<circle cx="{px:.1f}" cy="{py:.1f}" r="3" fill="#6b4a2e"/>')

# ---- the village path (proposal)
path = [(-166, 142), (-158, 128), (-150, 116), (-138, 110.5), (-118, 110.5), (-100, 112), (-90, 112.5), (-78, 109.5), (-70, 112), (-64, 117), (-56, 118), (-47, 124), (-40, 140), (-40, 160), (-44, 172)]
pline(path, "#d9c9a3", 7, 'stroke-linecap="round" stroke-linejoin="round"'); pline(path, "#a8936a", 1, 'stroke-dasharray="3 4"')
up1 = [(-110, 111.2), (-110.5, 105.5)]; up2 = [(-70, 112), (-66, 106), (-62, 104.5)]
for pp in (up1, up2):
    pline(pp, "#d9c9a3", 5, 'stroke-linecap="round"'); pline(pp, "#a8936a", 1, 'stroke-dasharray="3 4"')
text(-150, 112.6, "ösvény", 12, 'font-style="italic" fill="#7a6640"')

# ---- the market square (piactér)
sq = [(-95.5, 127.5), (-88.5, 127.8), (-80, 126.5), (-71, 122.5), (-66.5, 126), (-69, 132), (-80, 133.5), (-95, 132)]
poly(sq, "#e3d3a8", "#a8936a", 1, 'stroke-dasharray="4 3" opacity="0.9"')
text(-86, 130.3, "PIACTÉR", 14, 'font-weight="bold" fill="#7a6640"')

RED, NEW, OLD = "#9a4a35", "#c8783a", "none"
# fish house + barrel pyramid + its woodshed
house(-135, 121, 0, 20, 9, RED); text(-141, 121.6, "halászház", 13, 'fill="#fff"')
# trading house: today (dashed) and moved 5 m west
house(-99, 122, 0, 18, 9, OLD, "#9a4a35", 1.2, 'stroke-dasharray="6 4"', ridge=False)
house(-104, 122, 0, 18, 9, RED); poly(box(-104, 122, 0, -9, 9, 4.5, 7.0), "#c9a878", INK, 1)
text(-110.5, 121.6, "kereskedőház", 13, 'fill="#fff"'); text(-100.5, 118.6, "← 5 m nyugatra", 11, 'fill="#9a4a35" font-weight="bold"')
# market hall (new)
house(-80.5, 118.5, 15, 18, 10, NEW, INK, 2)
poly(box(-80.5, 118.5, 15, -2, 2, 5, 6.75), "#c9a878", INK, 1)
text(-86, 117.4, "VÁSÁRCSARNOK", 13, 'font-weight="bold" fill="#fff"'); text(-86.5, 114.6, "(új, 15°-kal a part felé fordítva)", 10, 'fill="#fff"')
# inn
house(-58.8, 130.8, 315, 18, 9, RED); poly(box(-58.8, 130.8, 315, -2, 2, 4.5, 6.25), "#c9a878", INK, 1)
text(-62, 131, "fogadó", 13, 'fill="#fff"')
# boathouse (x = gate), whale station (deck + slipway)
house(-44, 179.5, 210, 12, 7, RED, ridge=False); pline([rot(-44, 179.5, 210, -6, 0), rot(-44, 179.5, 210, 6, 0)], "#2a1d12", 1.2)
text(-41, 183, "csónakház", 13)
poly(box(-171, 153, -37, -5, 5, -4.5, 4.5), "#c9a878"); poly(box(-171, 153, -37, 5, 22.5, -3.5, 3.5), "#c9a878")
text(-188, 147, "bálnafeldolgozó", 13)
# woodsheds (trading house's moves with it)
for (x, z, b, moved) in ((-48.1, 130.7, 315, False), (-97.5, 114.4, 0, True), (-126.5, 113.4, 0, False)):
    poly(box(x, z, b, -1.5, 1.5, -0.65, 0.65), "#8a6a44")
house(-92.5, 114.4, 0, 3, 1.3, OLD, "#8a6a44", 1, 'stroke-dasharray="3 2"', ridge=False)
# barrel pyramid, racks, upturned boats
px, py = P(-119.7, 121.7); a(f'<circle cx="{px:.1f}" cy="{py:.1f}" r="5" fill="#9b6b3f" stroke="{INK}"/>')
for x, z, b in ((-149, 107.5, 42), (-156.5, 104.5, 48), (-158.5, 112, 45), (-147.5, 99.5, 51)):
    pline([rot(x, z, b, -1.6, 0), rot(x, z, b, 1.6, 0)], "#6b4a2e", 3)
for x, z, b in ((-153.8, 123, 20), (-159.8, 126.8, 44), (-163.8, 132.6, 68), (-165, 139.6, 92)):
    pline([rot(x, z, b, -2.5, 0), rot(x, z, b, 2.5, 0)], "#4a5a5a", 3, 'stroke-dasharray="2 2"')
text(-172, 101, "halszárítók", 11); text(-180, 128, "hálószárítók", 11)
for x, z, b in ((-177.1, 167.9, 53), (-56.3, 170.1, 328), (-62.5, 166.3, 328)):
    poly(box(x, z, b - 90, -4.25, 4.25, -0.93, 0.93), "#e8e2d4")

# ---- dwellings (proposal): 10 x 7 m, gable to the bay, on the slope behind
DW = "#b5654a"
for (x, z, b, nm, dx) in ((-110.5, 101, 355, "lakóház 1", -7), (-61, 101, 340, "lakóház 2", -5)):
    house(x, z, b, 10, 7, DW, INK, 1.6, 'stroke-dasharray="6 3"')
    poly(box(x, z, b, 1.5, 4.5, -6.6, -5.3), "#8a6a44", INK, 0.8)                    # its woodshed behind
    text(x + dx, z - 0.6, nm, 13, 'fill="#fff" font-weight="bold"')
text(-118, 94.5, "lejtő, ~3 m, kilátás az öbölre", 10, 'font-style="italic"')
text(-70, 94.5, "sík hely a fogadó mögött, ~2 m", 10, 'font-style="italic"')

# ---- scale bar, north arrow
sx0, sy0 = P(-190, 84)
a(f'<rect x="{sx0:.1f}" y="{sy0 - 6:.1f}" width="{20 * K:.1f}" height="6" fill="none" stroke="{INK}"/><rect x="{sx0:.1f}" y="{sy0 - 6:.1f}" width="{10 * K:.1f}" height="6" fill="{INK}"/>')
a(f'<text x="{sx0:.1f}" y="{sy0 + 14:.1f}" font-size="12">0        10       20 m</text>')
nx_, ny_ = P(-32, 186)
a(f'<polygon points="{nx_},{ny_ - 4} {nx_ - 9},{ny_ + 26} {nx_},{ny_ + 18} {nx_ + 9},{ny_ + 26}" fill="{INK}"/><text x="{nx_}" y="{ny_ + 44}" font-size="15" font-weight="bold" text-anchor="middle">É</text>')

# ---- legend (right column)
lx, ly = 1415, 170
items = [("Mai ház", RED, ""), ("Áthelyezett ház új helye", RED, ""), ("Mai hely (áthelyezésnél)", "none", 'stroke-dasharray="6 4"'),
         ("Új: vásárcsarnok", NEW, ""), ("Javasolt lakóház", DW, 'stroke-dasharray="6 3"'), ("Fáskamra", "#8a6a44", ""),
         ("Tornác / fedélzet", "#c9a878", ""), ("Piactér", "#e3d3a8", "")]
a(f'<text x="{lx}" y="{ly}" font-size="17" font-weight="bold">Jelmagyarázat</text>')
for i, (nm, fc, ex) in enumerate(items):
    y = ly + 22 + i * 24
    a(f'<rect x="{lx}" y="{y}" width="26" height="14" fill="{fc}" stroke="{INK}" {ex}/><text x="{lx + 34}" y="{y + 12}" font-size="12">{nm}</text>')
y = ly + 22 + len(items) * 24 + 26
a(f'<text x="{lx}" y="{y}" font-size="17" font-weight="bold">Változások</text>')
notes = ["1. Kereskedőház 5 m-rel", "   nyugatra (X -99 → -104),", "   fáskamrája vele megy.",
         "   A raktár, a főkönyv és", "   a pult vele mozog.", "",
         "2. Vásárcsarnok a part", "   kanyarulatánál, 15°-kal", "   elfordítva: a piactér", "   felé néz, nem sorban áll.", "",
         "3. Piactér a csarnok, a", "   kereskedőház és a fogadó", "   között, az öbölre nyílik.", "",
         "4. Ösvény a házak mögött:", "   bálnafeldolgozó → halász-", "   ház → piactér → fogadó →", "   csónakház; leágazás", "   a lakóházakhoz.", "",
         "5. Két lakóház a lejtőn,", "   10 × 7 m, oromzattal az", "   öböl felé, fáskamrával.", "",
         "Minden hely javaslat:", "F9-cel bármi módosítható."]
for i, s in enumerate(notes):
    a(f'<text x="{lx}" y="{y + 22 + i * 17}" font-size="12">{s}</text>')
a('</svg>')
open(OUT, 'w', encoding='utf-8').write("\n".join(o))
print("ok", len(o))
