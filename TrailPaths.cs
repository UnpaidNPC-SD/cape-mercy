using System;
using System.Collections.Generic;
using System.Globalization;

namespace LampOilIsland
{
    // CLIMATE AND SEASONS: TRODDEN PATHS (pure C#, no Unity: also compiled by tools\SnowPreview).
    //
    // A trail = a list of waypoints (island metres). Between two waypoints the route is FOUND on the map (A* on the
    // 2 m grid, 8 directions): it avoids steep slopes (cost grows with the slope squared), rock, the sea and the
    // frozen lakes, and the houses' yards (blocked(x, z), given by the game). The grid route is then smoothed
    // (Chaikin) and kept as a polyline. Spec: "x,z; x,z; ..." for one trail, trails separated by "|".
    // Users: CapeMercySnow (summer: a trodden earth strip on the ground), SnowSurface (winter: the snow is packed down
    // to a few cm and shows trodden snow), IslandRocks (no stones on the path).
    internal static class TrailPaths
    {
        // the village paths, door to door (island metres; each door node is just outside the steps, door positions worked out
        // from the house plans: house-local -> island with the same turn as Quaternion.Euler(0, yaw, 0)).
        //   Dwelling 1 door (-117, 99.5), dwelling 2 door (-75, 99.5), trading house front door (-106.5, 113.25) / barn door
        //   (-106.5, 122.25) / back door (-122.5, 123.5; the ground ends at z ~119 there, the lane starts at -122, 117.5), market hall front (-96, 115.5), inn front (-86.25, 115) / kitchen
        //   door (-70.25, 120.75), whale station land side (-181, 146), boathouse side door (-43.2, 172.3), lighthouse door
        //   (-164.2, -57.4: Lighthouse X2 -167, Z2 -68, DoorBearing2 15, 11 m out = just outside its block circle).
        // Trails: 1 the main way dwelling 1 -> trading house -> market hall -> inn; 2 dwelling 2 -> inn; 3 the village street in
        // front of the dwellings; 4 the lane behind the trading house (fish house, back door) -> dwelling 1; 5 the barn door ->
        // market hall; 6 the lane -> whale station; 7 inn back door -> dwelling 2; 8 inn back door -> boathouse; 9 dwelling 1 ->
        // lighthouse.
        internal const string DefaultSpec =
            "-117,99.5; -106.5,113.25; -96,115.5; -86.25,115"
            + "|-75,99.5; -86.25,115"
            + "|-117,99.5; -98,98.5; -82,98.5; -75,99.5"
            + "|-122,117.5; -122.5,108; -117,99.5"
            + "|-122,117.5; -181,146"
            + "|-70.25,120.75; -75,99.5"
            + "|-70.25,120.75; -43.2,172.3"
            + "|-117,99.5; -164.2,-57.4";
        internal static float WidthM = 1.4f;     // full-strength width
        internal static float EdgeM = 0.8f;      // soft edge on each side
        internal static readonly List<List<float[]>> Lines = new List<List<float[]>>();   // points {x, z}
        internal static bool Ready { get; private set; }
        internal static string Report = "";

        private const float Cell = 8f;
        private static Dictionary<long, List<int>> _grid;
        private static List<float[]> _segs;     // {ax, az, bx, bz}

        internal static void Reset() { Lines.Clear(); Ready = false; _grid = null; _segs = null; Report = ""; }

        internal static string Ensure(string spec, int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat,
                                      Func<float, float, bool> blocked)
        {
            if (Ready) return Report;
            Reset();
            var sb = new System.Text.StringBuilder();
            float[] cost = null;
            if (!string.IsNullOrEmpty(spec))
            {
                // the step cost of every cell, worked out ONCE for all legs (the yards test is the slow part)
                cost = new float[nx * nz];
                for (int k = 0; k < cost.Length; k++)
                {
                    byte m = mat[k];
                    if (m == SnowMap.SEA || m == SnowMap.LAKE) { cost[k] = float.PositiveInfinity; continue; }
                    float c = 1f;
                    if (m == SnowMap.ROCK) c += 2f;
                    if (blocked != null && blocked(x0 + (k % nx) * g, z0 + (k / nx) * g)) c += 12f;
                    cost[k] = c;
                }
            }
            if (!string.IsNullOrEmpty(spec))
                foreach (string trail in spec.Split('|'))
                {
                    var pts = new List<float[]>();
                    foreach (string p in trail.Split(';'))
                    {
                        string[] xz = p.Split(',');
                        float x, z;
                        if (xz.Length == 2 && float.TryParse(xz[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                            && float.TryParse(xz[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out z))
                            pts.Add(new[] { x, z });
                    }
                    if (pts.Count < 2) continue;
                    var line = new List<float[]>();
                    for (int k = 0; k + 1 < pts.Count; k++)
                    {
                        List<float[]> leg = Route(pts[k], pts[k + 1], nx, nz, g, x0, z0, h, cost);
                        if (leg == null) { sb.Append("no route from " + Fmt(pts[k]) + " to " + Fmt(pts[k + 1]) + "; "); leg = new List<float[]> { pts[k], pts[k + 1] }; }
                        if (line.Count > 0) leg.RemoveAt(0);
                        line.AddRange(leg);
                    }
                    line = Chaikin(line, 3);
                    Lines.Add(line);
                    float len = 0f, climb = 0f;
                    for (int k = 1; k < line.Count; k++) len += Dist(line[k - 1], line[k]);
                    for (int k = 1; k < line.Count; k++) climb += Math.Max(0f, HeightAt(line[k][0], line[k][1], nx, nz, g, x0, z0, h) - HeightAt(line[k - 1][0], line[k - 1][1], nx, nz, g, x0, z0, h));
                    sb.Append("trail " + Lines.Count + ": " + len.ToString("0") + " m, climbs " + climb.ToString("0.0") + " m; ");
                }
            BuildGrid();
            Ready = true;
            Report = Lines.Count == 0 ? "no trails" : sb.ToString().TrimEnd(' ', ';');
            return Report;
        }

        /// <summary>Distance to the nearest trail (large when none is near).</summary>
        internal static float Distance(float x, float z)
        {
            if (_grid == null) return float.MaxValue;
            List<int> l;
            if (!_grid.TryGetValue(Key((int)Math.Floor(x / Cell), (int)Math.Floor(z / Cell)), out l)) return float.MaxValue;
            float best = float.MaxValue;
            foreach (int i in l)
            {
                float[] s = _segs[i];
                float dx = s[2] - s[0], dz = s[3] - s[1], l2 = dx * dx + dz * dz;
                float t = l2 > 1e-9f ? Math.Max(0f, Math.Min(1f, ((x - s[0]) * dx + (z - s[1]) * dz) / l2)) : 0f;
                float ex = s[0] + t * dx - x, ez = s[1] + t * dz - z;
                float d = (float)Math.Sqrt(ex * ex + ez * ez);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>1 on the path, 0 off it, smooth over the edge.</summary>
        internal static float Weight(float x, float z)
        {
            float d = Distance(x, z);
            float t = (d - WidthM * 0.5f) / EdgeM;
            if (t <= 0f) return 1f;
            if (t >= 1f) return 0f;
            t = 1f - t;
            return t * t * (3f - 2f * t);
        }

        // ---------------------------------------------------------------- route finding

        private static List<float[]> Route(float[] a, float[] b, int nx, int nz, float g, float x0, float z0, float[] h, float[] cost)
        {
            int ai = Clamp((int)Math.Round((a[0] - x0) / g), nx), aj = Clamp((int)Math.Round((a[1] - z0) / g), nz);
            int bi = Clamp((int)Math.Round((b[0] - x0) / g), nx), bj = Clamp((int)Math.Round((b[1] - z0) / g), nz);
            int n = nx * nz, start = aj * nx + ai, goal = bj * nx + bi;
            float startCost = cost[start], goalCost = cost[goal];
            cost[start] = 1f; cost[goal] = 1f;      // a waypoint on the shore may sit on a sea cell: it stays the end of the leg
            var dist = new float[n]; var from = new int[n];
            for (int k = 0; k < n; k++) { dist[k] = float.PositiveInfinity; from[k] = -1; }
            var open = new MinHeap();
            dist[start] = 0f; open.Push(start, Heur(start, goal, nx, g));
            int[] di = { 1, -1, 0, 0, 1, 1, -1, -1 }, dj = { 0, 0, 1, -1, 1, -1, 1, -1 };
            var closed = new bool[n];
            while (open.Count > 0)
            {
                int cur = open.Pop();
                if (cur == goal) break;
                if (closed[cur]) continue;
                closed[cur] = true;
                int ci = cur % nx, cj = cur / nx;
                for (int d = 0; d < 8; d++)
                {
                    int ni = ci + di[d], nj = cj + dj[d];
                    if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) continue;
                    int nk = nj * nx + ni;
                    if (closed[nk] || float.IsInfinity(cost[nk])) continue;
                    float run = d < 4 ? g : g * 1.41421f;
                    float slope = Math.Abs(h[nk] - h[cur]) / run;
                    float step = run * (0.5f * (cost[cur] + cost[nk])) * (1f + 30f * slope * slope);
                    float nd = dist[cur] + step;
                    if (nd < dist[nk]) { dist[nk] = nd; from[nk] = cur; open.Push(nk, nd + Heur(nk, goal, nx, g)); }
                }
            }
            cost[start] = startCost; cost[goal] = goalCost;
            if (from[goal] < 0 && goal != start) return null;
            var cells = new List<int>();
            for (int c = goal; c >= 0; c = from[c]) cells.Add(c);
            cells.Reverse();
            var pts = new List<float[]> { a };
            for (int q = 1; q + 1 < cells.Count; q++) pts.Add(new[] { x0 + (cells[q] % nx) * g, z0 + (cells[q] / nx) * g });
            pts.Add(b);
            return pts;
        }

        private static float Heur(int k, int goal, int nx, float g)
        {
            float dx = (k % nx - goal % nx) * g, dz = (k / nx - goal / nx) * g;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static List<float[]> Chaikin(List<float[]> p, int iter)
        {
            for (int it = 0; it < iter; it++)
            {
                if (p.Count < 3) return p;
                var q = new List<float[]> { p[0] };
                for (int k = 0; k + 1 < p.Count; k++)
                {
                    float[] a = p[k], b = p[k + 1];
                    q.Add(new[] { 0.75f * a[0] + 0.25f * b[0], 0.75f * a[1] + 0.25f * b[1] });
                    q.Add(new[] { 0.25f * a[0] + 0.75f * b[0], 0.25f * a[1] + 0.75f * b[1] });
                }
                q.Add(p[p.Count - 1]);
                p = q;
            }
            return p;
        }

        private static void BuildGrid()
        {
            _grid = new Dictionary<long, List<int>>(); _segs = new List<float[]>();
            float reach = WidthM * 0.5f + EdgeM + 2f;
            foreach (List<float[]> line in Lines)
                for (int k = 0; k + 1 < line.Count; k++)
                {
                    float[] a = line[k], b = line[k + 1];
                    int idx = _segs.Count; _segs.Add(new[] { a[0], a[1], b[0], b[1] });
                    int i0 = (int)Math.Floor((Math.Min(a[0], b[0]) - reach) / Cell), i1 = (int)Math.Floor((Math.Max(a[0], b[0]) + reach) / Cell);
                    int j0 = (int)Math.Floor((Math.Min(a[1], b[1]) - reach) / Cell), j1 = (int)Math.Floor((Math.Max(a[1], b[1]) + reach) / Cell);
                    for (int j = j0; j <= j1; j++)
                        for (int i = i0; i <= i1; i++)
                        {
                            List<int> l; long key = Key(i, j);
                            if (!_grid.TryGetValue(key, out l)) { l = new List<int>(); _grid[key] = l; }
                            l.Add(idx);
                        }
                }
        }

        internal static float HeightAt(float x, float z, int nx, int nz, float g, float x0, float z0, float[] h)
        {
            float gx = Math.Max(0f, Math.Min(nx - 1.001f, (x - x0) / g)), gz = Math.Max(0f, Math.Min(nz - 1.001f, (z - z0) / g));
            int i0 = (int)gx, j0 = (int)gz; float fx = gx - i0, fz = gz - j0;
            float a = h[j0 * nx + i0], b = h[j0 * nx + i0 + 1], c = h[(j0 + 1) * nx + i0], d = h[(j0 + 1) * nx + i0 + 1];
            return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fz;
        }

        private static long Key(int i, int j) { return ((long)i << 32) ^ (uint)j; }
        private static int Clamp(int v, int n) { return v < 0 ? 0 : v >= n ? n - 1 : v; }
        private static float Dist(float[] a, float[] b) { float dx = a[0] - b[0], dz = a[1] - b[1]; return (float)Math.Sqrt(dx * dx + dz * dz); }
        private static string Fmt(float[] p) { return p[0].ToString("0.#", CultureInfo.InvariantCulture) + "," + p[1].ToString("0.#", CultureInfo.InvariantCulture); }

        private sealed class MinHeap
        {
            private readonly List<int> _k = new List<int>(); private readonly List<float> _p = new List<float>();
            public int Count { get { return _k.Count; } }
            public void Push(int k, float p)
            {
                _k.Add(k); _p.Add(p);
                int i = _k.Count - 1;
                while (i > 0) { int par = (i - 1) / 2; if (_p[par] <= _p[i]) break; Swap(i, par); i = par; }
            }
            public int Pop()
            {
                int top = _k[0]; int last = _k.Count - 1;
                _k[0] = _k[last]; _p[0] = _p[last]; _k.RemoveAt(last); _p.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, m = i;
                    if (l < _k.Count && _p[l] < _p[m]) m = l;
                    if (r < _k.Count && _p[r] < _p[m]) m = r;
                    if (m == i) break;
                    Swap(i, m); i = m;
                }
                return top;
            }
            private void Swap(int a, int b) { int tk = _k[a]; _k[a] = _k[b]; _k[b] = tk; float tp = _p[a]; _p[a] = _p[b]; _p[b] = tp; }
        }
    }
}
