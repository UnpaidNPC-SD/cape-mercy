# Draws rajzok/hoember_terv.svg: the snowman design sheet (front, side, seasons, place). Measures in metres, see docs/snowman.md.
#   python tools\Drawings\snowman_sheet.py rajzok\hoember_terv.svg
import math, random, sys

INK, SNOW, SHADE, EDGE = "#3b2a1a", "#f4f8fb", "#cfdde8", "#8ba3b5"
COAL, CARROT, HAT, BAND, WOOD = "#26242a", "#e07b28", "#4a3626", "#735238", "#6e5a45"
BALLS = [(0.31, 0.42, 0.37), (0.88, 0.31, 0.29), (1.30, 0.21, 0.20)]   # centre height, half width, half height
o = []
def add(s): o.append(s)
def text(x, y, s, size=17, anchor="start", extra=""): add(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" text-anchor="{anchor}" {extra}>{s}</text>')
def line(x1, y1, x2, y2, col=INK, w=1.2, extra=""): add(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{col}" stroke-width="{w}" {extra}/>')

def ball(cx, cy, rx, ry, seed):
    rnd = random.Random(seed); n = 40; ph = [rnd.uniform(0, 6.28) for _ in range(3)]; p = []
    for i in range(n):
        a = 2 * math.pi * i / n
        k = 1 + 0.018 * math.sin(3 * a + ph[0]) + 0.012 * math.sin(5 * a + ph[1]) + 0.008 * math.sin(9 * a + ph[2])
        p.append(f"{cx + rx * k * math.cos(a):.1f},{cy + ry * k * math.sin(a):.1f}")
    add(f'<polygon points="{" ".join(p)}" fill="url(#ball)" stroke="{EDGE}" stroke-width="1.6" stroke-linejoin="round"/>')

def coal(x, y, r): add(f'<polygon points="{x-r:.1f},{y+r*.2:.1f} {x-r*.4:.1f},{y-r*.9:.1f} {x+r*.6:.1f},{y-r*.7:.1f} {x+r:.1f},{y+r*.3:.1f} {x+r*.2:.1f},{y+r:.1f}" fill="{COAL}"/>')
def hat(cx, brim, s, tilt, front=True):   # measures of the game's hat x 1.1
    p = lambda pts: " ".join(f"{cx+a*s:.1f},{brim-b*s:.1f}" for a, b in pts)
    w, edge = (.295, .012) if front else (.247, -.043)
    add(f'<g transform="rotate({tilt} {cx:.1f} {brim:.1f})"><polygon points="{p([(-.16,0),(-.165,.08),(-.12,.14),(-.095,.19),(-.09,.28),(-.04,.29),(0,.27),(.04,.29),(.09,.28),(.095,.19),(.12,.14),(.165,.08),(.16,0)])}" fill="{HAT}"/>'
        f'<polygon points="{p([(-.16,.03),(-.165,.083),(.165,.083),(.16,.03)])}" fill="{BAND}"/>'
        + (f'<polygon points="{p([(-.05,.02),(-.045,.095),(.045,.095),(.05,.02)])}" fill="none" stroke="#b08a3e" stroke-width="{.014*s:.1f}"/>' if front else "")
        + f'<path d="M{cx-w*s:.1f} {brim-edge*s:.1f} Q{cx:.1f} {brim-(-.05 if front else .075)*s:.1f} {cx+w*s:.1f} {brim-edge*s:.1f} L{cx+w*s:.1f} {brim-(edge+.02)*s:.1f} Q{cx:.1f} {brim-(-.02 if front else .1)*s:.1f} {cx-w*s:.1f} {brim-(edge+.02)*s:.1f}Z" fill="{HAT}"/></g>')
def twig(pts, s, cx, gy, w=6):
    for (x1, y1), (x2, y2), k in pts: line(cx + x1 * s, gy - y1 * s, cx + x2 * s, gy - y2 * s, WOOD, w * k, 'stroke-linecap="round"')

def man(cx, gy, s, side=False):
    arms = [((.24, .98), (.55, 1.22), 1), ((.55, 1.22), (.72, 1.42), .75), ((.55, 1.22), (.74, 1.25), .6), ((.47, 1.16), (.5, 1.33), .5),
            ((-.24, .96), (-.58, .92), 1), ((-.58, .92), (-.78, .99), .75), ((-.58, .92), (-.74, .82), .6)]
    if not side: twig(arms, s, cx, gy, s * .023)
    for i, (h, rx, ry) in enumerate(BALLS): ball(cx, gy - h * s, rx * s, ry * s, i + 3)
    if side:
        twig([((0, .97), (-.13, 1.12), 1), ((-.13, 1.12), (-.29, 1.20), .75), ((-.13, 1.12), (-.24, 1.30), .6)], s, cx, gy, s * .023)
        hy = gy - 1.29 * s
        add(f'<polygon points="{cx+.18*s:.1f},{hy-.03*s:.1f} {cx+.41*s:.1f},{hy+.02*s:.1f} {cx+.18*s:.1f},{hy+.03*s:.1f}" fill="{CARROT}" stroke="#a9551a" stroke-width="1"/>')
        coal(cx + .175 * s, gy - 1.345 * s, .018 * s)
        for y, x in ((1.02, .27), (.89, .31), (.76, .285)): coal(cx + x * s, gy - y * s, .02 * s)
    else:
        for x in (-.075, .075): coal(cx + x * s, gy - 1.345 * s, .022 * s)
        for x, y in ((-.095, 1.225), (-.05, 1.197), (0, 1.187), (.05, 1.197), (.095, 1.225)): coal(cx + x * s, gy - y * s, .013 * s)
        for y in (1.03, .89, .75): coal(cx, gy - y * s, .023 * s)
        add(f'<polygon points="{cx-.03*s:.1f},{gy-1.31*s:.1f} {cx+.03*s:.1f},{gy-1.315*s:.1f} {cx+.05*s:.1f},{gy-1.255*s:.1f}" fill="{CARROT}" stroke="#a9551a" stroke-width="1"/>')
    hat(cx, gy - 1.44 * s, s, -5 if not side else -4, not side)

def dim(x, y1, y2, label, left=True):
    line(x, y1, x, y2)
    for y in (y1, y2): line(x - 6, y + 4, x + 6, y - 4)
    text(x - 9 if left else x + 9, (y1 + y2) / 2 + 5, label, 15, "end" if left else "start")
def note(x, y, tx, ty, s, anchor="start"):
    line(x, y, tx, ty, "#8a6a44", 1); text(tx + (5 if anchor == "start" else -5), ty + 5, s, 15, anchor)

add(f'<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="1130" viewBox="0 0 1600 1130" font-family="Georgia, serif" fill="{INK}">')
add(f'<defs><radialGradient id="ball" cx=".38" cy=".3" r=".8"><stop offset="0" stop-color="#ffffff"/><stop offset=".6" stop-color="{SNOW}"/><stop offset="1" stop-color="{SHADE}"/></radialGradient></defs>')
add('<rect width="1600" height="1130" fill="#f3e9d6"/><rect x="14" y="14" width="1572" height="1102" fill="none" stroke="#3b2a1a" stroke-width="2"/>')
text(40, 60, "Cape Mercy – hóember (terv)", 34)
text(40, 88, "Méretek méterben, a hó felszínétől. A kalap a mentett „Snowman Hat”, a játékbeli alakjával.", 16)

# front and side
S, GY = 270, 620
for cx, title, side in ((275, "Elölnézet (a kikötő felől)", False), (740, "Oldalnézet (jobbra a kikötő)", True)):
    text(cx, 130, title, 21, "middle")
    man(cx, GY, S, side)
    add(f'<path d="M{cx-215} {GY} Q{cx-110} {GY-10} {cx} {GY-6} T{cx+215} {GY} V{GY+34} H{cx-215}Z" fill="{SNOW}" stroke="{EDGE}" stroke-width="1.4"/>')
dim(512, GY, GY - 1.68 * S, "≈ 1,7", False)
dim(980, GY, GY - .68 * S, "0,68", False); dim(980, GY - .68 * S, GY - 1.12 * S, "0,45", False); dim(980, GY - 1.12 * S, GY - 1.50 * S, "0,38", False)
for i, (h, rx, ry) in enumerate(BALLS): text(740 - (rx + (.14 if i == 2 else .03)) * S, GY - h * S + 5, "Ø " + f"{2*rx:.2f}".replace(".", ","), 15, "end")
note(740 + .38 * S, GY - 1.28 * S, 868, GY - 1.40 * S, "répa (150 carrot)")
note(740 + .1 * S, GY - 1.60 * S, 822, GY - 1.76 * S, "kalap: Snowman Hat")
note(740 + .31 * S, GY - .89 * S, 862, GY - 1.02 * S, "fekete kövek")
note(275 - .62 * S, GY - .93 * S, 70, GY - 1.12 * S, "uszadékfa ágak")

# seasons
text(40, 720, "Évszakok", 21)
SS, by = 118, 1010
for cx, title, snow, sub in ((165, "Tél", .60, "60 cm hó"), (445, "Olvadás / fagyás", .32, "kb. 30 cm hó"), (725, "Nyár", 0, "nincs hó a ponton")):
    text(cx, by + 54, title + ": " + sub, 16, "middle")
    add(f'<rect x="{cx-125}" y="{by}" width="250" height="30" fill="#a59a72"/>')
    px = cx - 92   # the player: feet on the ground, eyes at 1.6 m
    add(f'<circle cx="{px}" cy="{by-1.62*SS:.1f}" r="{.11*SS:.1f}" fill="#a08c74"/><path d="M{px-.2*SS:.1f} {by} V{by-1.3*SS:.1f} Q{px} {by-1.72*SS:.1f} {px+.2*SS:.1f} {by-1.3*SS:.1f} V{by}Z" fill="#a08c74"/>')
    if snow > 0:
        man(cx + 30, by - snow * SS, SS)
        add(f'<rect x="{cx-125}" y="{by-snow*SS:.1f}" width="250" height="{snow*SS:.1f}" fill="{SNOW}" stroke="{EDGE}" stroke-width="1" fill-opacity=".93"/>')
    else:
        hat(cx + 20, by - 3, SS * 1.1, 0)
        add(f'<polygon points="{cx+60},{by-7} {cx+90},{by-3} {cx+60},{by}" fill="{CARROT}"/>')
        for x in (-20, -12, 98, 104, 110): coal(cx + x, by - 3, 3.2)
        line(cx - 45, by - 2, cx + 8, by - 9, WOOD, 3); line(cx - 28, by - 4, cx - 38, by - 14, WOOD, 2)
text(40, 1095, "A figura mindig a hó tetején áll. Nyáron (a 92 napos évből kb. 30 nap) csak a kellékei hevernek a földön.", 16)

# place
MX, MZ, K = 1055, 775, 3.75
X = lambda x: MX + (x + 150) * K
Z = lambda z: MZ - (z - 35) * K
text(1320, 130, "Hely (észak fent)", 21, "middle")
add(f'<rect x="{X(-150)}" y="{Z(200):.1f}" width="{136*K:.1f}" height="{165*K:.1f}" fill="#e6dfc6" stroke="{INK}"/>')
shore = [(-150, 122), (-133, 121), (-122, 120), (-106, 120), (-95, 123), (-85, 125), (-76, 127), (-73, 133), (-71, 141), (-69, 150), (-69, 173), (-63, 175), (-50, 178), (-44, 184), (-38, 200)]
add('<polygon points="' + " ".join(f"{X(a):.1f},{Z(b):.1f}" for a, b in shore + [(-150, 200)]) + '" fill="#dfeaf1"/>')
add('<polygon points="' + " ".join(f"{X(a):.1f},{Z(b):.1f}" for a, b in [(-150, 147), (-70, 147), (-69, 173), (-63, 175), (-50, 178), (-44, 184), (-38, 200), (-150, 200)]) + '" fill="#8fb3c6"/>')
px, pz = -36.56, 50.83
def ray(b, d): return X(px + d * math.sin(math.radians(b))), Z(pz + d * math.cos(math.radians(b)))
a, b = ray(336, 104), ray(351, 126)
add(f'<polygon points="{X(px):.1f},{Z(pz):.1f} {a[0]:.1f},{a[1]:.1f} {b[0]:.1f},{b[1]:.1f}" fill="#f2c14e" fill-opacity=".45"/>')
for n, x, z, w, h, r in (("lakóház", -75, 92, 14, 10, 0), ("lakóház", -117, 92, 14, 10, 0), ("fogadó", -78, 115, 9, 18, 0), ("vásár-csarnok", -96, 106, 18, 10, 0), ("keresk.-ház", -115, 118, 9, 18, 0), ("csónakház", -44, 179.5, 9, 15, 30)):
    add(f'<g transform="rotate({r} {X(x):.1f} {Z(z):.1f})"><rect x="{X(x-w/2):.1f}" y="{Z(z+h/2):.1f}" width="{w*K:.1f}" height="{h*K:.1f}" fill="#9c5a42" stroke="{INK}"/></g>')
    text(X(x), Z(z - h / 2) + 15, n, 12.5, "middle")
text(X(-112), Z(162), "öböl", 20, "middle", 'font-style="italic"'); text(X(-112), Z(138), "kikötői jég", 15, "middle", 'font-style="italic"')
e = ray(340, 60); line(X(px), Z(pz), e[0], e[1], "#a3341f", 3)
f = ray(340, 66); l, r_ = ray(337.6, 59), ray(342.4, 59)
add(f'<polygon points="{f[0]:.1f},{f[1]:.1f} {l[0]:.1f},{l[1]:.1f} {r_[0]:.1f},{r_[1]:.1f}" fill="#a3341f"/>')
text(e[0] + 16, e[1] + 26, "340°", 17, "start", 'fill="#a3341f"')
add(f'<circle cx="{X(px):.1f}" cy="{Z(pz):.1f}" r="7" fill="#fff" stroke="#a3341f" stroke-width="3"/>')
text(X(px), Z(pz) + 26, "F9: x −36,6  z 50,8", 14.5, "middle")
line(X(-145), Z(41), X(-125), Z(41), INK, 2); text(X(-135), Z(41) - 7, "20 m", 13, "middle")
text(1055, 802, "Sárga: innen szabad a kilátás az öbölre (336–351°).", 15)
text(1055, 824, "Balrébb a lakóház és a fogadó takarna.", 15)
text(1055, 880, "Miből készül", 21)
for i, t in enumerate(("Test: 3 kissé egyenetlen hógolyó, a sziget saját hó-textúrájával", "Kalap: a játék saját alkatrésze, a mentett színekkel, a fejhez méretezve",
                       "Orr: a játék répája (csak a kinézete, nem felvehető)", "Szem, száj, gomb: kis fekete kövek", "Kar: két uszadékfa ág, a jobb oldali integet", "Szilárd: nem lehet átmenni rajta")):
    text(1055, 910 + i * 25, "• " + t, 15.5)
add('</svg>')
open(sys.argv[1], "w", encoding="utf-8").write("\n".join(o))
