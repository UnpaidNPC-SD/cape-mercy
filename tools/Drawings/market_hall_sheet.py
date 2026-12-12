# Draws rajzok/vasarcsarnok_terv.svg: the market hall design sheet (plan, front, west end, cross section).
import math, sys
OUT = sys.argv[1]
S = 30.0                     # px per metre (1:100 on screen-ish)
L, W, E, PITCH = 18.0, 10.0, 3.5, 31.0
T = 0.2
RIDGE = E + (W / 2) * math.tan(math.radians(PITCH))
PHW, PD, PPITCH = 2.0, 1.75, 35.0
PE = 2.75
PRIDGE = PE + PHW * math.tan(math.radians(PPITCH))
INK = "#3b2a1a"
o = []
def a(s): o.append(s)
def rect(x, y, w, h, fill, stroke=INK, sw=1.2, extra=""):
    swa = "" if "stroke-width" in extra else f' stroke-width="{sw}"'
    a(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" fill="{fill}" stroke="{stroke}"{swa} {extra}/>')
def poly(pts, fill, stroke=INK, sw=1.2, extra=""):
    a('<polygon points="' + " ".join(f"{x:.1f},{y:.1f}" for x, y in pts) + f'" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')
def line(x1, y1, x2, y2, stroke=INK, sw=1.2, extra=""):
    a(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')
def text(x, y, s, size=14, extra=""):
    a(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" {extra}>{s}</text>')
def dim(x1, y1, x2, y2, label, off=0, vertical=False):
    line(x1, y1, x2, y2, sw=0.8, extra='marker-start="url(#tick)" marker-end="url(#tick)"')
    if vertical:
        text((x1 + x2) / 2 - 6 + off, (y1 + y2) / 2, label, 12, f'text-anchor="middle" transform="rotate(-90 {(x1 + x2) / 2 - 6 + off:.1f} {(y1 + y2) / 2:.1f})"')
    else:
        text((x1 + x2) / 2, (y1 + y2) / 2 - 5 + off, label, 12, 'text-anchor="middle"')
def person(x, y, h=1.75, label=None, fill="#5d6b78"):
    # x = middle, y = feet (px)
    r = 0.12 * S
    a(f'<circle cx="{x:.1f}" cy="{y - h * S + r:.1f}" r="{r:.1f}" fill="{fill}"/>')
    rect(x - 0.2 * S, y - (h - 0.27) * S, 0.4 * S, (h - 0.27 - 0.8) * S, fill, "none")
    rect(x - 0.17 * S, y - 0.85 * S, 0.14 * S, 0.85 * S, fill, "none")
    rect(x + 0.03 * S, y - 0.85 * S, 0.14 * S, 0.85 * S, fill, "none")
    if label: text(x, y + 14, label, 11, 'text-anchor="middle" font-style="italic"')

a('<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="1100" viewBox="0 0 1600 1100" font-family="Georgia, \'Times New Roman\', serif" fill="#3b2a1a">')
a('''<defs>
<marker id="tick" markerWidth="8" markerHeight="8" refX="4" refY="4" orient="auto"><path d="M1 7L7 1" stroke="#3b2a1a" stroke-width="1"/></marker>
<pattern id="boards" patternUnits="userSpaceOnUse" width="9" height="20"><rect width="9" height="20" fill="#8f3d2c"/><rect width="2" height="20" fill="#5e2418"/></pattern>
<pattern id="hboards" patternUnits="userSpaceOnUse" width="20" height="6"><rect width="20" height="6" fill="#8f3d2c"/><rect width="20" height="1.2" fill="#5e2418"/></pattern>
<pattern id="shingle" patternUnits="userSpaceOnUse" width="18" height="12"><rect width="18" height="12" fill="#6b6a66"/><path d="M0 6H18M0 12H18M5 0V6M13 6V12" stroke="#46443f" stroke-width="1"/></pattern>
<pattern id="stone" patternUnits="userSpaceOnUse" width="24" height="12"><rect width="24" height="12" fill="#a29d93"/><path d="M0 6H24M0 12H24M8 0V6M18 6V12" stroke="#6d685f" stroke-width="0.9"/></pattern>
<pattern id="planks" patternUnits="userSpaceOnUse" width="20" height="5"><rect width="20" height="5" fill="#d6b88c"/><rect width="20" height="0.8" fill="#9a7a52"/></pattern>
<pattern id="logs" patternUnits="userSpaceOnUse" width="8" height="8"><rect width="8" height="8" fill="#8a6a44"/><circle cx="4" cy="4" r="3.2" fill="#c49a62" stroke="#5c4128" stroke-width="0.8"/></pattern>
<pattern id="earth" patternUnits="userSpaceOnUse" width="12" height="12"><rect width="12" height="12" fill="#b8ad93"/><path d="M0 12L12 0" stroke="#8d8269" stroke-width="0.8"/></pattern>
</defs>''')
a('<rect width="1600" height="1100" fill="#efe4cc"/><rect x="14" y="14" width="1572" height="1072" fill="none" stroke="#b9a77f" stroke-width="2"/>')
text(40, 62, "Vásárcsarnok", 36, 'font-weight="bold"')
text(312, 62, "(a kereskedőház és a fogadó között, a kis piactéren)", 20)
text(40, 90, f"Három árusítóhely egy csarnokban: Halpiac · Szerszám és felszerelés · Tűzifa és olaj – 18 × 10 m, eresz {E:.1f} m, tető {PITCH:.0f}°, gerinc {RIDGE:.2f} m a padló felett. M = 1:100 (1 m = {S:.0f} px)", 15, 'font-style="italic"')

# ---------------------------------------------------------------- A. front elevation (north, from the square / bay)
ax0, base = 90.0, 400.0          # x = -9 at ax0 + 0.3 S; floor line at base
def ex(x): return ax0 + (x + 9.6) * S
def ey(y): return base - y * S
text(ex(-9.6), ey(RIDGE) - 40, "Homlokzat – észak (a piactér és a kikötő felől)", 17, 'font-weight="bold"')
rect(ex(-9.6) - 10, ey(-0.75), (19.2 * S) + 20, 0.2 * S, "url(#earth)", "none")
rect(ex(-9.125), ey(0), 18.25 * S, 0.6 * S, "url(#stone)")                                     # plinth
rect(ex(-9), ey(E), 18 * S, E * S, "url(#boards)")                                           # wall
rect(ex(-9.3), ey(RIDGE), 18.6 * S, (RIDGE - E + 0.15) * S, "url(#shingle)")                 # front roof slope
line(ex(-9.3), ey(RIDGE), ex(9.3), ey(RIDGE), sw=2.5)
for x0 in (-7.5, -4.75, 3.75, 6.5):                                                           # windows
    rect(ex(x0) - 3, ey(2.25) - 3, 1.0 * S + 6, 1.25 * S + 6, "#e8dcc0")
    rect(ex(x0), ey(2.25), 1.0 * S, 1.25 * S, "#3d4650")
    line(ex(x0 + 0.5), ey(2.25), ex(x0 + 0.5), ey(1.0), "#e8dcc0", 2); line(ex(x0), ey(1.625), ex(x0 + 1), ey(1.625), "#e8dcc0", 2)
    rect(ex(x0 - 0.12), ey(1.0), 1.24 * S, 0.08 * S, "#e8dcc0")
# porch: two posts, gable with shingle roof, open double door behind
rect(ex(-1.0), ey(2.25), 2.0 * S, 2.25 * S, "#2a1d12")
rect(ex(-1.0) - 0.9 * S + 4, ey(2.25), 0.2 * S, 2.25 * S, "#6b4a2e"); rect(ex(1.0) + 0.7 * S - 4, ey(2.25), 0.2 * S, 2.25 * S, "#6b4a2e")
for px in (-PHW + 0.1, PHW - 0.1):
    rect(ex(px) - 0.1 * S, ey(PE), 0.2 * S, PE * S, "#7a5434")
rect(ex(-PHW), ey(PE), 2 * PHW * S, 0.22 * S, "#7a5434")
poly([(ex(-PHW - 0.35), ey(PE - 0.2)), (ex(0), ey(PRIDGE + 0.12)), (ex(PHW + 0.35), ey(PE - 0.2))], "url(#shingle)")
poly([(ex(-PHW), ey(PE)), (ex(0), ey(PRIDGE - 0.15)), (ex(PHW), ey(PE))], "url(#boards)")
# steps down from the porch
for k in range(4):
    rect(ex(-1.5), ey(-0.15 * k), 3.0 * S, 0.15 * S, "#b58a5c")
# chimney of the stove (on the front slope, near x 4.5)
rect(ex(4.2), ey(RIDGE - 0.45 + 0.8), 0.6 * S, 1.6 * S, "url(#stone)")
for i, s in enumerate((0.0, 0.5, 1.0)):
    a(f'<circle cx="{ex(4.5) + i * 9:.1f}" cy="{ey(RIDGE + 0.6 + s) :.1f}" r="{6 + i * 4}" fill="#cfcac0" opacity="{0.55 - i * 0.12:.2f}"/>')
# stall names under the elevation
for cx, nm in ((-6, "Halpiac"), (0, "Szerszám, felszerelés"), (6, "Tűzifa és olaj")):
    text(ex(cx), ey(-1.25), nm, 13, 'text-anchor="middle" font-style="italic"')
dim(ex(-9), ey(-1.65), ex(9), ey(-1.65), "18,0 m")
dim(ex(9.45), ey(0), ex(9.45), ey(E), f"{E:.1f}", vertical=True, off=22)
dim(ex(9.9), ey(0), ex(9.9), ey(RIDGE), f"{RIDGE:.2f}", vertical=True, off=22)

# ---------------------------------------------------------------- B. west end elevation (gable, towards the trading house)
bx0 = 860.0
def wx(z): return bx0 + (6.0 - z) * S            # looking east: north (+z) is on the left
text(wx(8.5), ey(RIDGE) - 40, "Oldalnézet – nyugat (a kereskedőház felől)", 17, 'font-weight="bold"')
rect(wx(9.0), ey(-0.75), 15.5 * S, 0.2 * S, "url(#earth)", "none")
rect(wx(5.125), ey(0), 10.25 * S, 0.6 * S, "url(#stone)")
poly([(wx(5), ey(0)), (wx(5), ey(E)), (wx(0), ey(RIDGE)), (wx(-5), ey(E)), (wx(-5), ey(0))], "url(#boards)")
poly([(wx(5.35), ey(E - 0.2)), (wx(0), ey(RIDGE + 0.18)), (wx(-5.35), ey(E - 0.2)), (wx(-5.35), ey(E - 0.05)), (wx(0), ey(RIDGE + 0.02)), (wx(5.35), ey(E - 0.05))], "#6b4a2e")   # barge boards
# end door (into the aisle) + small steps, a window behind the fish stall, a small gable window
rect(wx(3.0), ey(2.25), 1.0 * S, 2.25 * S, "#2a1d12")
rect(wx(3.0) - 0.95 * S, ey(2.25), 0.9 * S, 2.25 * S, "#6b4a2e", extra='opacity="0.85"')
for k in range(4): rect(wx(3.25), ey(-0.15 * k), 1.5 * S, 0.15 * S, "#b58a5c")
for z0 in (-1.75,):
    rect(wx(z0) - 3, ey(2.25) - 3, 1.0 * S + 6, 1.25 * S + 6, "#e8dcc0"); rect(wx(z0), ey(2.25), 1.0 * S, 1.25 * S, "#3d4650")
rect(wx(0.4), ey(5.2), 0.8 * S, 0.6 * S, "#3d4650", extra='stroke-width="3"')
# the porch in profile (on the north side = left)
rect(wx(6.75), ey(PE), 1.75 * S, 0.2 * S, "#7a5434")
rect(wx(6.75), ey(PE), 0.2 * S, PE * S, "#7a5434")
poly([(wx(6.95), ey(PE - 0.1)), (wx(6.95), ey(PRIDGE)), (wx(5.0), ey(PRIDGE + 0.2)), (wx(5.0), ey(PE + 0.6))], "url(#shingle)")
rect(wx(6.75), ey(0), 1.75 * S, 0.12 * S, "#b58a5c")
dim(wx(5), ey(-1.65), wx(-5), ey(-1.65), "10,0 m")
dim(wx(6.75), ey(-1.15), wx(5), ey(-1.15), "1,75")

# ---------------------------------------------------------------- C. cross section through the fish stall (x = -6), looking west
cx0 = 1240.0
def sx(z): return cx0 + (6.0 - z) * S
text(sx(6.4), ey(RIDGE) - 40, "Keresztmetszet a halpiacon át", 17, 'font-weight="bold"')
rect(sx(7.0), ey(-0.75), 13 * S, 0.2 * S, "url(#earth)", "none")
rect(sx(5.125), ey(0), 10.25 * S, 0.6 * S, "url(#stone)")
rect(sx(5), ey(0.0), 10 * S, 0.1 * S, "url(#planks)")
# walls (cut) and the roof slopes with a truss
rect(sx(5), ey(E), T * S, E * S, "#5e2418"); rect(sx(-5 + T), ey(E), T * S, E * S, "#5e2418")
poly([(sx(5.35), ey(E - 0.2)), (sx(0), ey(RIDGE)), (sx(-5.35), ey(E - 0.2)), (sx(-5.35), ey(E - 0.05)), (sx(0), ey(RIDGE + 0.17)), (sx(5.35), ey(E - 0.05))], "#46443f")
line(sx(4.8), ey(E), sx(-4.8), ey(E), "#7a5434", 5)                                          # tie beam
line(sx(0), ey(E), sx(0), ey(RIDGE - 0.1), "#7a5434", 4)
line(sx(4.8), ey(E + 0.1), sx(0), ey(RIDGE - 0.12), "#7a5434", 4); line(sx(-4.8), ey(E + 0.1), sx(0), ey(RIDGE - 0.12), "#7a5434", 4)
# front wall window (aisle side) and the high window over the stall at the back
rect(sx(5.0), ey(2.25), T * S, 1.25 * S, "#9fb3c0"); rect(sx(-4.8), ey(3.15), T * S, 0.75 * S, "#9fb3c0")
# back wall: shelf with salted fish tubs + a rail with hanging fish
rect(sx(-4.3), ey(2.3), 0.5 * S, 2.3 * S, "none", "#7a5434", 2)
for y in (0.12, 0.8, 1.5): line(sx(-4.3), ey(y), sx(-4.8), ey(y), "#7a5434", 3)
for y in (0.15, 0.83): rect(sx(-4.35), ey(y + 0.45), 0.42 * S, 0.45 * S, "#9b6b3f")
line(sx(-3.6), ey(2.6), sx(-4.8), ey(2.6), "#4a4a4a", 2)
for k in range(3): poly([(sx(-3.9 - k * 0.25), ey(2.58)), (sx(-3.82 - k * 0.25), ey(1.95)), (sx(-3.98 - k * 0.25), ey(1.95))], "#8c9aa0")
# the seller behind the counter, the counter with a sloping fish display, a buyer in the aisle
person(sx(-2.25), ey(0), label="árus")
rect(sx(-0.25), ey(1.0), 0.65 * S, 1.0 * S, "url(#boards)")
poly([(sx(-0.25), ey(1.0)), (sx(-0.9), ey(1.0)), (sx(-0.9), ey(1.25)), (sx(-0.25), ey(1.08))], "#c8d4d8")
for k in range(3): a(f'<ellipse cx="{sx(-0.45 - k * 0.15):.1f}" cy="{ey(1.12 + k * 0.04):.1f}" rx="8" ry="3" fill="#7d8a90"/>')
person(sx(1.6), ey(0), label="vevő", fill="#7c6a58")
# zones
for z0, z1, nm in ((4.8, -0.25, "vevőtér (folyosó) 5,05 m"), (-0.25, -0.9, "pult"), (-0.9, -4.3, "árus helye 2,4 m"), (-4.3, -4.8, "polc")):
    dim(sx(z0), ey(-1.25), sx(z1), ey(-1.25), "")
    text((sx(z0) + sx(z1)) / 2, ey(-1.25) + 16, nm, 11, 'text-anchor="middle"')
text(sx(5.6), ey(-2.0) + 8, "észak (piactér)", 11, 'font-style="italic"'); text(sx(-4.4), ey(-2.0) + 8, "dél", 11, 'font-style="italic"')

# ---------------------------------------------------------------- D. plan
P = 30.0
px0, pz0 = 110.0, 610.0
def X(x): return px0 + (x + 9.0) * P
def Z(z): return pz0 + (6.9 - z) * P   # north (front, +z) up
text(X(-9), Z(10.4) - 6, "Alaprajz (észak felül)", 17, 'font-weight="bold"')
rect(X(-9.125), Z(5.125), 18.25 * P, 10.25 * P, "#a29d93")
rect(X(-8.8), Z(4.8), 17.6 * P, 9.6 * P, "url(#planks)")
# walls with openings (front: windows + double door; back: 3 high windows; ends: door + window)
def wall_x(z, x0, x1):  # a wall along x between x0..x1 at z (centre line), drawn thick
    rect(X(x0), Z(z + T / 2), (x1 - x0) * P, T * P, "#5e2418", "none")
def wall_z(x, z0, z1):
    rect(X(x - T / 2), Z(z1), T * P, (z1 - z0) * P, "#5e2418", "none")
def gap_x(z, x0, x1, kind):
    col = "#9fb3c0" if kind == "w" else "#efe4cc"
    rect(X(x0), Z(z + T / 2), (x1 - x0) * P, T * P, col, "none")
def gap_z(x, z0, z1, kind):
    col = "#9fb3c0" if kind == "w" else "#efe4cc"
    rect(X(x - T / 2), Z(z1), T * P, (z1 - z0) * P, col, "none")
wall_x(4.9, -9, 9); wall_x(-4.9, -9, 9); wall_z(-8.9, -5, 5); wall_z(8.9, -5, 5)
for x0 in (-7.5, -4.75, 3.75, 6.5): gap_x(4.9, x0, x0 + 1.0, "w")
gap_x(4.9, -1.0, 1.0, "d")
for x0 in (-6.5, -0.5, 5.5): gap_x(-4.9, x0, x0 + 1.0, "w")
for xx in (-8.9, 8.9):
    gap_z(xx, 2.0, 3.0, "d"); gap_z(xx, -2.75, -1.75, "w")
# open door leaves
for sgn in (-1, 1):
    line(X(sgn * 1.0), Z(4.8), X(sgn * 1.0), Z(3.8), "#6b4a2e", 3)
    a(f'<path d="M{X(sgn * 0.0):.1f} {Z(4.8):.1f} A {P:.1f} {P:.1f} 0 0 {1 if sgn < 0 else 0} {X(sgn * 1.0):.1f} {Z(3.8):.1f}" fill="none" stroke="#6b4a2e" stroke-width="0.8" stroke-dasharray="3 3"/>')
line(X(-8.8), Z(3.0), X(-7.8), Z(3.0), "#6b4a2e", 3); line(X(8.8), Z(3.0), X(7.8), Z(3.0), "#6b4a2e", 3)
# porch + steps (front), end steps
rect(X(-PHW), Z(5 + PD), 2 * PHW * P, PD * P, "url(#planks)")
for px in (-PHW + 0.1, PHW - 0.1): rect(X(px) - 0.1 * P, Z(5 + PD - 0.05), 0.2 * P, 0.2 * P, "#7a5434")
for k in range(4): rect(X(-1.5), Z(5 + PD + 0.3 * (k + 1)), 3.0 * P, 0.3 * P, "#c9a878")
for xx, sg in ((-9.125, -1), (9.125, 1)):
    for k in range(4):
        x0 = xx + sg * 0.3 * k
        rect(min(X(x0), X(x0 + sg * 0.3)), Z(3.25), 0.3 * P, 1.5 * P, "#c9a878")
# trusses (dashed, overhead)
for tx in (-6, -3, 0, 3, 6):
    line(X(tx), Z(4.8), X(tx), Z(-4.8), "#7a5434", 1, 'stroke-dasharray="6 4"')
line(X(-8.8), Z(0), X(8.8), Z(0), "#7a5434", 0.8, 'stroke-dasharray="2 4"')
# stalls: low partitions, counters (gap for the seller at one end), shelves / racks, seller spots
for xx in (-3, 3):
    rect(X(xx - 0.05), Z(-0.9), 0.1 * P, 3.9 * P, "#6b4a2e", "none")
stalls = [(-9, -3, "HALPIAC", "#7d9aa8"), (-3, 3, "SZERSZÁM ÉS FELSZERELÉS", "#8a8a7a"), (3, 9, "TŰZIFA ÉS OLAJ", "#a0703c")]
for x0, x1, nm, col in stalls:
    c0, c1 = x0 + (0.3 if x0 > -9 else 0.2), x1 - 1.0
    rect(X(c0), Z(-0.25), (c1 - c0) * P, 0.65 * P, "#7a5434")                    # counter
    text((X(x0) + X(x1)) / 2, Z(-4.3) + 2 - 8 * 0 - 0 + 0, "", 1)
    text((X(x0) + X(x1)) / 2, Z(0.45), nm, 13, f'text-anchor="middle" font-weight="bold" fill="{col}"')
    a(f'<circle cx="{(X(c0) + X(c1)) / 2:.1f}" cy="{Z(-1.6):.1f}" r="{0.3 * P:.1f}" fill="#5d6b78"/>')
    text((X(c0) + X(c1)) / 2 + 14, Z(-1.6) + 4, "árus", 10)
    text((X(c1) + X(x1)) / 2, Z(-0.6), "→", 12, 'text-anchor="middle"')
# fish stall: fish display on the counter, salted fish barrels, fish crates, hanging fish rail
for k in range(9): a(f'<ellipse cx="{X(-8.4 + k * 0.5):.1f}" cy="{Z(-0.55):.1f}" rx="6" ry="2.5" fill="#c8d4d8"/>')
for k in range(3): a(f'<circle cx="{X(-8.35 + k * 0.6):.1f}" cy="{Z(-4.25):.1f}" r="{0.27 * P:.1f}" fill="#9b6b3f" stroke="{INK}" stroke-width="0.8"/>')
rect(X(-6.4), Z(-3.6), 1.27 * P, 0.9 * P, "#b58a5c"); rect(X(-5.0), Z(-3.6), 1.27 * P, 0.9 * P, "#b58a5c")
line(X(-8.7), Z(-4.6), X(-3.2), Z(-4.6), "#4a4a4a", 2)
# tools stall: a tool wall + shelf on the back wall, oars, rope coils, a crate of hooks
rect(X(-2.7), Z(-4.3), 5.0 * P, 0.5 * P, "#8a6a44")
for k in range(9): line(X(-2.5 + k * 0.55), Z(-4.3), X(-2.5 + k * 0.55), Z(-4.75), "#3b2a1a", 1.5)
for k in range(2): a(f'<circle cx="{X(-2.2 + k * 0.85):.1f}" cy="{Z(-3.2):.1f}" r="{0.38 * P:.1f}" fill="none" stroke="#9b8a6a" stroke-width="3"/>')
rect(X(1.2), Z(-3.0), 1.06 * P, 0.63 * P, "#b58a5c")
# firewood & oil stall: a log stack along the back wall, lamp oil barrels, crates of firewood
rect(X(3.4), Z(-4.25), 4.2 * P, 0.9 * P, "url(#logs)")
for k in range(3): a(f'<circle cx="{X(8.2):.1f}" cy="{Z(-4.15 + k * 1.05):.1f}" r="{0.5 * P:.1f}" fill="#9b6b3f" stroke="{INK}" stroke-width="0.8"/>')
rect(X(3.5), Z(-2.4), 1.06 * P, 0.63 * P, "#8a6a44"); rect(X(4.7), Z(-2.4), 1.06 * P, 0.63 * P, "#8a6a44")
# stove in the aisle (front slope chimney)
rect(X(4.2), Z(2.55), 0.6 * P, 0.6 * P, "#2b2b2b"); text(X(4.95), Z(2.25) + 4, "kályha", 11)
# aisle label, entrances
text(X(-4.5), Z(2.0), "VEVŐTÉR – végigjárható folyosó (5 m)", 13, 'text-anchor="middle" font-style="italic"')
text(X(0), Z(5 + PD + 1.6) + 10, "főbejárat (tornác, lépcső le a piactérre)", 11, 'text-anchor="middle"')
text(X(-9.4), Z(3.6), "oldalbejárat", 11, 'text-anchor="end"'); text(X(9.4), Z(3.6), "oldalbejárat", 11)
# dimensions
dim(X(-9), Z(-5.6), X(9), Z(-5.6), "18,0 m", off=24)
for x0, x1 in ((-9, -3), (-3, 3), (3, 9)): dim(X(x0), Z(-5.1), X(x1), Z(-5.1), "6,0", off=18)
dim(X(-9.6), Z(5), X(-9.6), Z(-5), "10,0 m", vertical=True, off=-6)
# north arrow
nx, ny = X(9) + 40, Z(6.5)
poly([(nx, ny - 22), (nx - 8, ny + 6), (nx, ny), (nx + 8, ny + 6)], INK); text(nx, ny + 22, "É", 14, 'text-anchor="middle" font-weight="bold"')

# ---------------------------------------------------------------- E. notes
nx0, ny0 = 860.0, 590.0
text(nx0, ny0, "Leírás", 19, 'font-weight="bold"')
notes = [
    "Ugyanabban a stílusban, mint a többi ház: deszkaborítás, kő lábazat, zsindelytető, nyitott tetőszék.",
    "Elöl a piactér felé tornác (4 × 1,75 m) kétszárnyú, nyitott ajtóval; két végén oldalajtó",
    "    (nyugat: a kereskedőház felé, kelet: a fogadó felé) – a csarnok végigjárható.",
    "Elöl a vevőtér: 5 m széles folyosó a három árus előtt. Hátul a 3 árusítóhely, egyenként 6 m,",
    "    alacsony (1,2 m) deszkafal választja el őket. Mindegyikben: 1 m magas pult, a pult végén",
    "    0,9–1 m rés, ahol az árus bemegy, mögötte 2,4 m mély szabad hely az NPC-nek, a falon polc / állvány.",
    "A hátsó falon magas ablakok (a polcok fölött) adnak fényt az árusoknak.",
    "Halpiac: lejtős halpult (jég/só rajta, a játék halaival), sózott halas hordók, halas ládák,",
    "    rúd felakasztott halakkal.",
    "Szerszám és felszerelés: szerszámfal (kalapács, fejsze, kések), polc, evezők, kötélkötegek,",
    "    horgos láda, vödrök, lámpások.",
    "Tűzifa és olaj: hasábfa-rakás a hátsó falon, a mod saját lámpaolajos hordói, tűzifás ládák,",
    "    lámpaolajos üvegek a pulton.",
    "A vevőtérben egy öntöttvas kályha, kéménye az első tetősíkon át (füsttel).",
    "Padló 2,0 m-en a tenger felett (mint a kereskedőházé); a telket a ház alatt elegyengetjük.",
    "Építés: szabály-alapon, a validátorral (HIBA NÉLKÜL), aztán jöhet a berendezés és az NPC-k helye",
    "    (a gazdasági szál kap pontokat: pult teteje, árus helye – mint a kereskedőháznál).",
]
for i, s in enumerate(notes):
    text(nx0, ny0 + 28 + i * 21, s, 13.5)
a('</svg>')
open(OUT, 'w', encoding='utf-8').write("\n".join(o))
print("ok", OUT, f"ridge {RIDGE:.2f}, porch ridge {PRIDGE:.2f}")
