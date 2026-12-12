// Cape Mercy map generator.
//
// Produces the island's FIXED map. Its shape is put together here from hand-given values (coastline,
// peaks, lakes, port); the "noise" only adds natural unevenness, and it is always the same.
// Output:
//   CapeMercy\cm_ground.bin    - height (m) and surface type for every grid point (the mod reads this)
//   CapeMercy\cm_preview.png   - preview map (coloured, shaded relief)
//
// Coordinates: x = east (m), z = north (m), the island's centre is the (0,0) point.

// Two modes:
//   - default: the hand-designed island (below: "the island's features");
//   - --heightmap <picture.png>: the island is made from a greyscale height map
//     (black = sea, white = highest point). This is the one in use now.

using System.IO.Compression;
using System.Text;

string outDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "CapeMercy"));
string? hmPath = null;
// ---- height map settings (can be overridden from the command line)
float HmMetersPerPixel = 0.55f;  // --mpp: 1 pixel of the picture is this many metres
float HmMaxHeight = 22f;         // --maxh: the highest point (m)
int HmBlur = 3;                  // --blur: smoothing strength (0 = none)
int HmThreshold = 10;            // --sea: a pixel darker than this = sea (0-255)
int[]? HmCrop = null;            // --crop x,y: cuts this part out of the picture's top right corner
const float HmGrid = 2f;         // the grid that goes into the mod (m)
float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
for (int a = 0; a < args.Length; a++)
{
    if (args[a] == "--heightmap" && a + 1 < args.Length) hmPath = args[++a];
    else if (args[a] == "--mpp" && a + 1 < args.Length) HmMetersPerPixel = F(args[++a]);
    else if (args[a] == "--maxh" && a + 1 < args.Length) HmMaxHeight = F(args[++a]);
    else if (args[a] == "--blur" && a + 1 < args.Length) HmBlur = int.Parse(args[++a]);
    else if (args[a] == "--sea" && a + 1 < args.Length) HmThreshold = int.Parse(args[++a]);
    else if (args[a] == "--crop" && a + 1 < args.Length) HmCrop = args[++a].Split(',').Select(int.Parse).ToArray();
    else outDir = args[a];
}
bool fromHm = hmPath != null;

float G = 4f;                          // grid (m)
float X0 = -2400f, X1 = 2400f;         // east-west extent
float Z0 = -1900f, Z1 = 1900f;         // north-south extent
int hmW = 0, hmH = 0; float hmCx = 0, hmCy = 0; float[] hmGray = Array.Empty<float>();
if (fromHm)
{
    var (w, hh, gray) = ReadPngGray(hmPath!);
    hmW = w; hmH = hh;
    // if needed: cutting out the top right corner (e.g. a piece of another island)
    if (HmCrop != null)
        for (int y = 0; y < hh; y++)
            for (int x = 0; x < w; x++)
                if (x >= HmCrop[0] && y < HmCrop[1]) gray[y * w + x] = 0;
    var hist = new int[256]; foreach (byte v in gray) hist[v]++;
    Console.WriteLine("Black background (0-15) pixels: " + string.Join(" ", Enumerable.Range(0, 16).Select(v => v + ":" + hist[v])));
    // the island's bounding rectangle -> its centre becomes (0,0)
    int bx0 = w, bx1 = 0, by0 = hh, by1 = 0;
    for (int y = 0; y < hh; y++)
        for (int x = 0; x < w; x++)
            if (gray[y * w + x] > HmThreshold) { bx0 = Math.Min(bx0, x); bx1 = Math.Max(bx1, x); by0 = Math.Min(by0, y); by1 = Math.Max(by1, y); }
    hmCx = (bx0 + bx1) / 2f; hmCy = (by0 + by1) / 2f;
    hmGray = gray.Select(v => (float)v).ToArray();
    // smoothing: the 256 steps of the 8-bit picture must not show as terraces (5x5 average repeated 3x)
    for (int pass = 0; pass < 3 && HmBlur > 0; pass++) hmGray = BoxBlur(hmGray, w, hh, HmBlur);
    G = HmGrid;
    const float margin = 60f; // sea floor round the island
    X0 = MathF.Floor(((bx0 - hmCx) * HmMetersPerPixel - margin) / G) * G;
    X1 = MathF.Ceiling(((bx1 - hmCx) * HmMetersPerPixel + margin) / G) * G;
    Z0 = MathF.Floor(((hmCy - by1) * HmMetersPerPixel - margin) / G) * G;
    Z1 = MathF.Ceiling(((hmCy - by0) * HmMetersPerPixel + margin) / G) * G;
    Console.WriteLine($"Height map: {w} x {hh} px, island on the picture: x {bx0}-{bx1}, y {by0}-{by1}; size {(bx1 - bx0) * HmMetersPerPixel:F0} x {(by1 - by0) * HmMetersPerPixel:F0} m");
}
int nx = (int)((X1 - X0) / G) + 1;
int nz = (int)((Z1 - Z0) / G) + 1;

// the height map's value (0..255) at a point, averaged between pixels
float HmSample(float x, float z)
{
    float px = hmCx + x / HmMetersPerPixel, py = hmCy - z / HmMetersPerPixel;
    int x0 = (int)MathF.Floor(px), y0 = (int)MathF.Floor(py);
    float fx = px - x0, fy = py - y0;
    float S(int xx, int yy) => (xx < 0 || yy < 0 || xx >= hmW || yy >= hmH) ? 0f : hmGray[yy * hmW + xx];
    float top = S(x0, y0) + (S(x0 + 1, y0) - S(x0, y0)) * fx;
    float bot = S(x0, y0 + 1) + (S(x0 + 1, y0 + 1) - S(x0, y0 + 1)) * fx;
    return top + (bot - top) * fy;
}

// surface types (the mod uses these too)
const byte SEA = 0, SHORE = 1, TUNDRA = 2, ROCK = 3, SNOW = 4, LAKE = 5, VILLAGE = 6;

var noise = new Noise(20261210);

// ---------------------------------------------------------------- the island's features

// Main body: ellipse, 3.6 x 2.8 km.
const float A = 1800f, B = 1400f;
// Cape Mercy: a rocky cape in the south-west; the lighthouse will stand on it.
(float x, float z) capeC = (-1650f, -1180f); const float capeA = 520f, capeB = 230f, capeRot = 37f;
// Port: a basin on the north shore, and the channel to the north (it will continue through the ice sheet).
(float x, float z) harbor = (150f, 1290f); const float harborR = 145f;
const float channelHalfW = 100f;           // 200 m wide channel
// The village's flat area south of the basin.
(float x, float z) village = (150f, 1040f); const float villageR = 230f; const float villageH = 5f;
// Lighthouse hill at the end of the cape.
(float x, float z) lighthouse = (-1980f, -1420f);

// Hill ridges: (x, z, height, length, width, direction in degrees). Elongated ridges, not cones.
// The highest point ~100 m.
var peaks = new (float x, float z, float h, float rl, float rw, float rot)[]
{
    ( 300f, -380f, 46f, 700f, 330f,  20f),   // main ridge, centre-south
    ( 520f, -250f, 22f, 260f, 180f, -30f),   // side peak of the main ridge
    (-950f,  380f, 40f, 520f, 260f, -35f),   // north-western ridge
    (-700f, -330f, 32f, 460f, 230f,  60f),   // western hill
    (1180f, -520f, 28f, 480f, 260f, -15f),   // south-eastern hill
    ( 820f,  640f, 17f, 420f, 220f,  35f),   // north-eastern hill above the port
    (-1980f,-1420f, 20f, 170f, 120f,  37f),  // the rocky end of the cape (lighthouse)
};

// Bays: (x, z, radius, depth) - round or elongated bays cut into the shore
var bays = new (float x, float z, float r, float depth)[]
{
    ( 1850f,  -80f, 420f, 0.42f),   // eastern bay
    ( -350f,-1480f, 380f, 0.36f),   // southern bay (next to the cape)
    (-1900f,  420f, 260f, 0.40f),   // western, narrow inlet
    ( 1250f, 1250f, 300f, 0.30f),   // north-eastern bay
    ( 900f, -1450f, 250f, 0.25f),   // small south-eastern bay
};
// Peninsulas, headlands: (x, z, radius, strength)
var points = new (float x, float z, float r, float depth)[]
{
    ( 1900f, -820f, 320f, 0.30f),   // south-eastern peninsula
    (-1200f, 1300f, 300f, 0.28f),   // north-western headland
    ( 1700f,  800f, 260f, 0.22f),   // eastern cape
};

// Frozen lakes: (x, z, radius)
var lakes = new (float x, float z, float r)[]
{
    (-280f,  420f, 120f),
    ( 520f,  130f,  90f),
    (-1320f, -120f, 80f),
    ( 950f, -1000f, 70f),
};

float Smooth(float e0, float e1, float v)
{
    float t = Math.Clamp((v - e0) / (e1 - e0), 0f, 1f);
    return t * t * (3f - 2f * t);
}

// "Landness": positive on land, negative on water; its size is roughly the distance from the shore / 1600 m.
float Landness(float x, float z)
{
    // natural, indented coastline: the coordinates are "twisted" with noise
    float wx = x + 260f * noise.Fbm(x / 1100f + 3.1f, z / 1100f - 1.7f, 3);
    float wz = z + 260f * noise.Fbm(x / 1100f - 5.3f, z / 1100f + 2.9f, 3);

    float main = 1f - MathF.Sqrt((wx / A) * (wx / A) + (wz / B) * (wz / B));

    // cape in the south-west (rotated ellipse)
    float rad = capeRot * MathF.PI / 180f;
    float dx = wx - capeC.x, dz = wz - capeC.z;
    float u = dx * MathF.Cos(rad) + dz * MathF.Sin(rad);
    float v = -dx * MathF.Sin(rad) + dz * MathF.Cos(rad);
    float cape = 1f - MathF.Sqrt((u / capeA) * (u / capeA) + (v / capeB) * (v / capeB));
    cape *= 0.5f; // the cape is narrower, its "depth" on a smaller scale

    // soft union, so the cape does not look "glued on"
    float k = 0.12f;
    float hm = Math.Clamp(0.5f + 0.5f * (cape - main) / k, 0f, 1f);
    float L = main + (cape - main) * hm + k * hm * (1f - hm);

    // bays and peninsulas: large, medium and tiny scale indentation; the west side is more indented
    float west = Smooth(200f, -1400f, x);
    L += 0.26f * noise.Fbm(x / 900f + 40f, z / 900f - 12f, 3);

    // hand-placed bays (x, z, radius, depth) and peninsulas
    foreach (var b in bays)
    {
        float bd = MathF.Sqrt((wx - b.x) * (wx - b.x) + (wz - b.z) * (wz - b.z)) / b.r;
        L -= b.depth * MathF.Exp(-bd * bd * 1.5f);
    }
    foreach (var pn in points)
    {
        float pd = MathF.Sqrt((wx - pn.x) * (wx - pn.x) + (wz - pn.z) * (wz - pn.z)) / pn.r;
        L += pn.depth * MathF.Exp(-pd * pd * 1.5f);
    }
    L += (0.06f + 0.07f * west) * noise.Fbm(x / 260f, z / 260f, 4);
    L += 0.025f * noise.Fbm(x / 90f + 7f, z / 90f, 2);

    // harbour basin (a little irregular, not a perfect circle)
    float hd = MathF.Sqrt((x - harbor.x) * (x - harbor.x) + (z - harbor.z) * (z - harbor.z));
    float hr = harborR * (1f + 0.18f * noise.Fbm(x / 120f + 50f, z / 120f, 2));
    L = MathF.Min(L, (hd - hr) / 1600f);
    // channel to the north from the basin (bending gently)
    float chX = harbor.x + 25f * MathF.Sin((z - harbor.z) / 300f);
    if (z > harbor.z)
        L = MathF.Min(L, (MathF.Abs(x - chX) - channelHalfW) / 1600f);
    return L;
}

// ---------------------------------------------------------------- height

var h = new float[nx * nz];
var mat = new byte[nx * nz];
var lakeMask = new bool[nx * nz];
var coastDist = new float[nx * nz];

if (fromHm)
{
    // 1) land where the picture is not black
    var val = new float[nx * nz];
    var isLand = new bool[nx * nz];
    for (int j = 0; j < nz; j++)
        for (int i = 0; i < nx; i++)
        {
            float v = HmSample(X0 + i * G, Z0 + j * G);
            val[j * nx + i] = v;
            isLand[j * nx + i] = v > HmThreshold;
        }
    // 2) distance from the shore (inwards on land, outwards at sea)
    float[] toSea = DistanceTo(isLand.Select(b => !b).ToArray(), nx, nz, G);
    float[] toLand = DistanceTo(isLand, nx, nz, G);
    // signed distance from the shore (+ on land, - at sea), smoothed so the coastline has no steps
    var sd = new float[nx * nz];
    for (int k = 0; k < nx * nz; k++)
        sd[k] = isLand[k] ? toSea[k] - G * 0.5f : -(toLand[k] - G * 0.5f);
    for (int pass = 0; pass < 2; pass++) sd = BoxBlur(sd, nx, nz, 2);
    for (int k = 0; k < nx * nz; k++)
    {
        float s = sd[k];
        coastDist[k] = s;
        if (s >= 0f)
        {
            // land: the map's height, but near the shore a gentle (about 6 degree) beach
            float y = (val[k] - HmThreshold) / (255f - HmThreshold) * HmMaxHeight;
            h[k] = MathF.Max(MathF.Min(y, 0.10f * s), 0.02f * s);
        }
        else
        {
            // sea: deepens steadily from the shore, to 18 m within about 120 m
            float d = -s;
            h[k] = -18f * (1f - MathF.Exp(-d * 0.12f / 18f));
        }
    }
}
else
for (int j = 0; j < nz; j++)
{
    float z = Z0 + j * G;
    for (int i = 0; i < nx; i++)
    {
        float x = X0 + i * G;
        float L = Landness(x, z);
        float dC = L * 1600f; // approximate distance from the shore (m)
        float y;
        if (dC <= 0f)
        {
            // sea: 20 m deep at 200 m from the shore
            float d = -dC;
            y = -1.5f - 18.5f * Smooth(0f, 200f, d);
            // harbour basin and channel: 10 m deep (for ships), smooth bottom
            float hd = MathF.Sqrt((x - harbor.x) * (x - harbor.x) + (z - harbor.z) * (z - harbor.z));
            if (hd < harborR + 20f || (z > harbor.z && MathF.Abs(x - harbor.x) < channelHalfW + 40f))
                y = MathF.Max(y, -10f) - 0f;
        }
        else
        {
            // steep, rocky shore in the west; gentle in the east
            float west = Smooth(-200f, -1300f, x);
            float rampW = 260f + (70f - 260f) * west;
            float ramp = Smooth(0f, rampW, dC);

            float plateau = 1f + 26f * ramp;                                   // tundra plateau ~27 m
            plateau += 9f * noise.Fbm(x / 700f + 11f, z / 700f, 3) * ramp;      // gentle undulation
            float hills = 0f;
            foreach (var p in peaks)
            {
                float pr = p.rot * MathF.PI / 180f;
                float px = x - p.x, pz = z - p.z;
                float pu = (px * MathF.Cos(pr) + pz * MathF.Sin(pr)) / p.rl;
                float pv = (-px * MathF.Sin(pr) + pz * MathF.Cos(pr)) / p.rw;
                hills += p.h * MathF.Exp(-(pu * pu + pv * pv) * 1.6f);
            }
            // rocky, ridged surface on the hills (strong ridge noise, so they are not cones)
            float ridge = noise.Ridged(x / 300f + 2f, z / 300f - 4f, 5);
            hills *= (0.45f + 1.1f * ridge) * 0.85f;
            y = plateau + hills * Smooth(0f, 120f, dC);
            y += 1.5f * noise.Fbm(x / 40f, z / 40f, 2) * ramp;                // small unevenness
            // on the shore it starts 0.5-2 m above the water
            y = MathF.Max(y, 0.6f + 1.5f * Smooth(0f, 30f, dC));
            if (west > 0.5f) y = MathF.Max(y, 0.6f + 18f * Smooth(0f, 50f, dC) * west); // cliff in the west
        }

        // the village's flat area
        float vd = MathF.Sqrt((x - village.x) * (x - village.x) + (z - village.z) * (z - village.z));
        if (dC > 0f && vd < villageR * 1.6f)
        {
            float w = Smooth(villageR * 1.6f, villageR, vd);
            y = y + (villageH - y) * w;
        }

        h[j * nx + i] = y;
        coastDist[j * nx + i] = dC;
    }
}

// frozen lakes: the basin's bottom is flat ice, below the lake's middle level
foreach (var lk in fromHm ? Array.Empty<(float x, float z, float r)>() : lakes)
{
    int ci = (int)((lk.x - X0) / G), cj = (int)((lk.z - Z0) / G);
    float level = h[cj * nx + ci] - 2.5f;
    int rr = (int)(lk.r * 1.6f / G) + 1;
    for (int j = Math.Max(0, cj - rr); j < Math.Min(nz, cj + rr); j++)
        for (int i = Math.Max(0, ci - rr); i < Math.Min(nx, ci + rr); i++)
        {
            float x = X0 + i * G, z = Z0 + j * G;
            float d = MathF.Sqrt((x - lk.x) * (x - lk.x) + (z - lk.z) * (z - lk.z));
            // irregular lake shore
            float edge = lk.r * (1f + 0.6f * noise.Fbm(x / 70f + 9f, z / 70f, 3));
            if (d < edge * 1.6f)
            {
                float w = Smooth(edge * 1.6f, edge, d);
                int k = j * nx + i;
                h[k] = h[k] + (level - h[k]) * w;
                if (d < edge) lakeMask[k] = true;
            }
        }
}

// ---------------------------------------------------------------- surface types

// Target shares on land: about 25% snow, 15% bare rock (on top of the steep parts), the rest tundra.
const float SnowShare = 0.25f, RockShare = 0.15f;
float ns = fromHm ? 0.3f : 1f;                     // patch size (smaller patches on a small island)
float hs = fromHm ? HmMaxHeight / 104f : 1f;       // height ratio
var snowyA = new float[nx * nz];
var rockyA = new float[nx * nz];
var slopeA = new float[nx * nz];
var landVals = new List<(float s, float r)>();
for (int pass = 0; pass < 2; pass++)
for (int j = 0; j < nz; j++)
    for (int i = 0; i < nx; i++)
    {
        int k = j * nx + i;
        float y = h[k];
        float x = X0 + i * G, z = Z0 + j * G;
        if (y <= (fromHm ? 0.05f : 0.3f) || lakeMask[k]) continue;
        if (pass == 0)
        {
            float sx0 = (h[j * nx + Math.Min(nx - 1, i + 1)] - h[j * nx + Math.Max(0, i - 1)]) / (2f * G);
            float sz0 = (h[Math.Min(nz - 1, j + 1) * nx + i] - h[Math.Max(0, j - 1) * nx + i]) / (2f * G);
            float sl = MathF.Sqrt(sx0 * sx0 + sz0 * sz0);
            float m1 = noise.Fbm(x / (260f * ns) + 20f, z / (260f * ns), 4);
            float m2 = noise.Fbm(x / (45f * ns) - 13f, z / (45f * ns), 3);
            float rr = noise.Ridged(x / (300f * ns) + 2f, z / (300f * ns) - 4f, 5);
            float nf = Math.Clamp(-sz0 / (sl + 0.05f), -1f, 1f) * Math.Min(1f, sl * 6f);
            slopeA[k] = sl;
            snowyA[k] = m1 + 0.35f * m2 + 0.25f * nf + y / (140f * hs);
            rockyA[k] = rr + 0.25f * m2 + sl * 0.8f;
            landVals.Add((snowyA[k], rockyA[k]));
        }
    }
var sortedS = landVals.Select(v => v.s).OrderBy(v => v).ToArray();
var sortedR = landVals.Select(v => v.r).OrderBy(v => v).ToArray();
float snowCut = sortedS[(int)(sortedS.Length * (1f - SnowShare))];
float rockCut = sortedR[(int)(sortedR.Length * (1f - RockShare))];

float maxH = 0f;
for (int j = 0; j < nz; j++)
    for (int i = 0; i < nx; i++)
    {
        int k = j * nx + i;
        float y = h[k];
        maxH = MathF.Max(maxH, y);
        float x = X0 + i * G, z = Z0 + j * G;
        if (y <= (fromHm ? 0.05f : 0.3f)) { mat[k] = SEA; continue; }
        if (lakeMask[k]) { mat[k] = LAKE; continue; }
        float vd = MathF.Sqrt((x - village.x) * (x - village.x) + (z - village.z) * (z - village.z));
        float n2 = noise.Fbm(x / (45f * ns) - 13f, z / (45f * ns), 3);
        float slope = slopeA[k];

        if (!fromHm && vd < villageR * (1f + 0.25f * n2) && y < 9f) mat[k] = VILLAGE;
        else if (coastDist[k] < (18f + 14f * n2) * (fromHm ? 0.4f : 1f) && y < 5f * hs) mat[k] = SHORE;     // gravel shore
        else if (slope > 0.6f + 0.15f * n2) mat[k] = ROCK;                     // steep: rock
        else if (snowyA[k] > snowCut && slope < 0.5f) mat[k] = SNOW;           // snow fields
        else if (rockyA[k] > rockCut) mat[k] = ROCK;                           // bare rocks
        else mat[k] = TUNDRA;
    }

// ---------------------------------------------------------------- output

Directory.CreateDirectory(outDir);

using (var fs = File.Create(Path.Combine(outDir, "cm_ground.bin")))
using (var bw = new BinaryWriter(fs))
{
    bw.Write(Encoding.ASCII.GetBytes("CMG1"));
    bw.Write(nx); bw.Write(nz); bw.Write(G); bw.Write(X0); bw.Write(Z0);
    foreach (float y in h) bw.Write(y);
    bw.Write(mat);
}

// preview: 1 pixel = 4 m, north at the top
var img = new byte[nx * nz * 3];
for (int j = 0; j < nz; j++)
    for (int i = 0; i < nx; i++)
    {
        int k = j * nx + i;
        float y = h[k];
        // shading for a north-western light
        float sx = (h[j * nx + Math.Min(nx - 1, i + 1)] - h[j * nx + Math.Max(0, i - 1)]) / (2f * G);
        float sz = (h[Math.Min(nz - 1, j + 1) * nx + i] - h[Math.Max(0, j - 1) * nx + i]) / (2f * G);
        float nlen = MathF.Sqrt(sx * sx + sz * sz + 1f);
        // stronger shading (3x), so the relief shows well on the preview
        float ex = sx * 3f, ez = sz * 3f; float el = MathF.Sqrt(ex * ex + ez * ez + 1f);
        float shade = Math.Clamp((ex * 0.6f - ez * 0.6f + 0.55f) / el * 1.3f + 0.15f, 0.3f, 1.25f);
        (float r, float g, float b) c = mat[k] switch
        {
            SEA => (30 + 40 * Smooth(-20, 0, y), 60 + 60 * Smooth(-20, 0, y), 95 + 70 * Smooth(-20, 0, y)),
            SHORE => (138, 128, 112),
            TUNDRA => (112, 110, 72),
            ROCK => (108, 106, 104),
            SNOW => (228, 232, 238),
            LAKE => (176, 205, 222),
            VILLAGE => (150, 120, 90),
            _ => (255, 0, 255)
        };
        if (mat[k] != SEA && mat[k] != LAKE) { c.r *= shade; c.g *= shade; c.b *= shade; }
        // contour lines every 20 m (every 10 m for a height map)
        float cs = fromHm ? 10f : 20f;
        if (y > 0.5f && mat[k] != LAKE)
        {
            float yl = h[j * nx + Math.Max(0, i - 1)], yd = h[Math.Max(0, j - 1) * nx + i];
            if ((int)(y / cs) != (int)(yl / cs) || (int)(y / cs) != (int)(yd / cs)) { c.r *= 0.75f; c.g *= 0.75f; c.b *= 0.75f; }
        }
        int row = nz - 1 - j; // the top of the picture is north
        int o = (row * nx + i) * 3;
        img[o] = (byte)Math.Clamp(c.r, 0, 255); img[o + 1] = (byte)Math.Clamp(c.g, 0, 255); img[o + 2] = (byte)Math.Clamp(c.b, 0, 255);
    }
// markers: port, lighthouse, peak
void Dot(float x, float z, byte r, byte g, byte b, int rad)
{
    int ci = (int)((x - X0) / G), cj = nz - 1 - (int)((z - Z0) / G);
    for (int dj = -rad; dj <= rad; dj++) for (int di = -rad; di <= rad; di++)
    {
        if (di * di + dj * dj > rad * rad) continue;
        int ii = ci + di, jj = cj + dj; if (ii < 0 || jj < 0 || ii >= nx || jj >= nz) continue;
        int o = (jj * nx + ii) * 3; img[o] = r; img[o + 1] = g; img[o + 2] = b;
    }
}
if (!fromHm)
{
    Dot(harbor.x, harbor.z, 230, 60, 40, 8);
    Dot(lighthouse.x, lighthouse.z, 255, 220, 0, 8);
}
int up = fromHm ? 2 : 1; // the small island's preview at double magnification
var big = new byte[nx * up * nz * up * 3];
for (int y = 0; y < nz * up; y++)
    for (int x = 0; x < nx * up; x++)
        Array.Copy(img, ((y / up) * nx + x / up) * 3, big, (y * nx * up + x) * 3, 3);
WritePng(Path.Combine(outDir, "cm_preview.png"), nx * up, nz * up, big);

int land = 0; int[] counts = new int[7];
foreach (byte m in mat) { counts[m]++; if (m != SEA) land++; }
Console.WriteLine($"Grid: {nx} x {nz} points ({G} m), land: {land * G * G / 1e6f:F2} km2, highest point: {maxH:F1} m");
Console.WriteLine($"Surface: shore {counts[SHORE] * G * G / 1e6f:F2}, tundra {counts[TUNDRA] * G * G / 1e6f:F2}, rock {counts[ROCK] * G * G / 1e6f:F2}, snow {counts[SNOW] * G * G / 1e6f:F2}, lake {counts[LAKE] * G * G / 1e6f:F2}, village {counts[VILLAGE] * G * G / 1e6f:F2} km2");
{
    int n = 0, s15 = 0, s30 = 0; float smax = 0;
    for (int k = 0; k < nx * nz; k++)
    {
        if (mat[k] == SEA) continue;
        float deg = MathF.Atan(slopeA[k]) * 180f / MathF.PI;
        n++; if (deg > 15) s15++; if (deg > 30) s30++; smax = MathF.Max(smax, deg);
    }
    Console.WriteLine($"Slopes on land: steeper than 15 degrees {100f * s15 / n:F1}%, steeper than 30 degrees {100f * s30 / n:F1}%, steepest {smax:F0} degrees");
}
Console.WriteLine("Done: " + outDir);

// ---------------------------------------------------------------- distance to the nearest "target" point (m)

static float[] DistanceTo(bool[] target, int nx, int nz, float g)
{
    // two-pass approximation (diagonal step = 1.414 cells)
    var d = new float[nx * nz];
    const float inf = 1e9f; float dg = g * 1.41421f;
    for (int k = 0; k < d.Length; k++) d[k] = target[k] ? 0f : inf;
    for (int j = 0; j < nz; j++)
        for (int i = 0; i < nx; i++)
        {
            int k = j * nx + i; float v = d[k];
            if (i > 0) v = MathF.Min(v, d[k - 1] + g);
            if (j > 0) v = MathF.Min(v, d[k - nx] + g);
            if (i > 0 && j > 0) v = MathF.Min(v, d[k - nx - 1] + dg);
            if (i < nx - 1 && j > 0) v = MathF.Min(v, d[k - nx + 1] + dg);
            d[k] = v;
        }
    for (int j = nz - 1; j >= 0; j--)
        for (int i = nx - 1; i >= 0; i--)
        {
            int k = j * nx + i; float v = d[k];
            if (i < nx - 1) v = MathF.Min(v, d[k + 1] + g);
            if (j < nz - 1) v = MathF.Min(v, d[k + nx] + g);
            if (i < nx - 1 && j < nz - 1) v = MathF.Min(v, d[k + nx + 1] + dg);
            if (i > 0 && j < nz - 1) v = MathF.Min(v, d[k + nx - 1] + dg);
            d[k] = v;
        }
    return d;
}

static float[] BoxBlur(float[] src, int w, int h, int r)
{
    var tmp = new float[src.Length]; var dst = new float[src.Length];
    for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float s = 0; int n = 0;
            for (int d = -r; d <= r; d++) { int xx = x + d; if (xx < 0 || xx >= w) continue; s += src[y * w + xx]; n++; }
            tmp[y * w + x] = s / n;
        }
    for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float s = 0; int n = 0;
            for (int d = -r; d <= r; d++) { int yy = y + d; if (yy < 0 || yy >= h) continue; s += tmp[yy * w + x]; n++; }
            dst[y * w + x] = s / n;
        }
    return dst;
}

// ---------------------------------------------------------------- PNG reader (8-bit, non-interlaced pictures)

static (int w, int h, byte[] gray) ReadPngGray(string path)
{
    byte[] b = File.ReadAllBytes(path);
    int Be(int o) => (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];
    int pos = 8, w = 0, h = 0, depth = 0, ct = 0;
    var idat = new MemoryStream();
    while (pos + 8 <= b.Length)
    {
        int len = Be(pos); string t = Encoding.ASCII.GetString(b, pos + 4, 4);
        if (t == "IHDR") { w = Be(pos + 8); h = Be(pos + 12); depth = b[pos + 16]; ct = b[pos + 17]; if (b[pos + 20] != 0) throw new Exception("interlaced PNG is not supported"); }
        else if (t == "IDAT") idat.Write(b, pos + 8, len);
        else if (t == "IEND") break;
        pos += 12 + len;
    }
    if (depth != 8) throw new Exception("only 8-bit PNG is supported, this is: " + depth);
    int ch = ct switch { 0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => throw new Exception("unsupported colour type: " + ct) };
    idat.Position = 0;
    var raw = new MemoryStream();
    using (var zs = new ZLibStream(idat, CompressionMode.Decompress)) zs.CopyTo(raw);
    byte[] d = raw.ToArray();
    int stride = w * ch; var cur = new byte[stride]; var prev = new byte[stride]; var gray = new byte[w * h];
    int p = 0;
    for (int y = 0; y < h; y++)
    {
        int f = d[p++]; Array.Copy(d, p, cur, 0, stride); p += stride;
        for (int i = 0; i < stride; i++)
        {
            int a = i >= ch ? cur[i - ch] : 0, up = prev[i], c = i >= ch ? prev[i - ch] : 0;
            int add = f switch
            {
                1 => a, 2 => up, 3 => (a + up) / 2,
                4 => Paeth(a, up, c),
                _ => 0
            };
            cur[i] = (byte)(cur[i] + add);
        }
        for (int x = 0; x < w; x++)
        {
            byte v = cur[x * ch];
            if (ch == 4 && cur[x * 4 + 3] == 0) v = 0;     // transparent = sea
            if (ch == 2 && cur[x * 2 + 1] == 0) v = 0;
            gray[y * w + x] = v;
        }
        (prev, cur) = (cur, prev);
    }
    return (w, h, gray);
}
static int Paeth(int a, int b, int c)
{
    int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
    return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
}

// ---------------------------------------------------------------- PNG writer (no external package)

static void WritePng(string path, int w, int hgt, byte[] rgb)
{
    using var ms = new MemoryStream();
    using (var z = new ZLibStream(ms, CompressionLevel.Optimal, true))
    {
        for (int y = 0; y < hgt; y++) { z.WriteByte(0); z.Write(rgb, y * w * 3, w * 3); }
    }
    using var f = File.Create(path);
    f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
    var ihdr = new byte[13];
    BE(ihdr, 0, w); BE(ihdr, 4, hgt); ihdr[8] = 8; ihdr[9] = 2;
    Chunk(f, "IHDR", ihdr);
    Chunk(f, "IDAT", ms.ToArray());
    Chunk(f, "IEND", Array.Empty<byte>());
}
static void BE(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }
static void Chunk(Stream s, string type, byte[] data)
{
    var len = new byte[4]; BE(len, 0, data.Length); s.Write(len);
    var td = new byte[4 + data.Length]; Encoding.ASCII.GetBytes(type).CopyTo(td, 0); data.CopyTo(td, 4);
    s.Write(td);
    var crc = new byte[4]; BE(crc, 0, (int)Crc(td)); s.Write(crc);
}
static uint Crc(byte[] d)
{
    uint c = 0xFFFFFFFF;
    foreach (byte b in d) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; }
    return c ^ 0xFFFFFFFF;
}

// ---------------------------------------------------------------- noise (always the same: fixed seed)

class Noise
{
    private readonly int[] p = new int[512];
    public Noise(int seed)
    {
        var r = new Random(seed);
        int[] q = Enumerable.Range(0, 256).ToArray();
        for (int i = 255; i > 0; i--) { int k = r.Next(i + 1); (q[i], q[k]) = (q[k], q[i]); }
        for (int i = 0; i < 512; i++) p[i] = q[i & 255];
    }
    static float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10);
    static float Grad(int h, float x, float y) { switch (h & 7) { case 0: return x + y; case 1: return -x + y; case 2: return x - y; case 3: return -x - y; case 4: return x; case 5: return -x; case 6: return y; default: return -y; } }
    public float Perlin(float x, float y)
    {
        int xi = (int)MathF.Floor(x) & 255, yi = (int)MathF.Floor(y) & 255;
        float xf = x - MathF.Floor(x), yf = y - MathF.Floor(y);
        float u = Fade(xf), v = Fade(yf);
        int aa = p[p[xi] + yi], ab = p[p[xi] + yi + 1], ba = p[p[xi + 1] + yi], bb = p[p[xi + 1] + yi + 1];
        float x1 = Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1, yf), u);
        float x2 = Lerp(Grad(ab, xf, yf - 1), Grad(bb, xf - 1, yf - 1), u);
        return Lerp(x1, x2, v) * 0.7f; // about -1..1
    }
    static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public float Fbm(float x, float y, int oct)
    {
        float s = 0, a = 1, n = 0;
        for (int i = 0; i < oct; i++) { s += a * Perlin(x, y); n += a; a *= 0.5f; x *= 2.03f; y *= 2.03f; }
        return s / n;
    }
    public float Ridged(float x, float y, int oct)
    {
        float s = 0, a = 1, n = 0;
        for (int i = 0; i < oct; i++) { s += a * (1f - MathF.Abs(Perlin(x, y))); n += a; a *= 0.5f; x *= 2.03f; y *= 2.03f; }
        return s / n; // about 0..1
    }
}
