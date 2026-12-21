using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // PREPARATION IN THE MAIN MENU: the slow sums of the island (painted pictures, ground layers, stones, snow edges) are
    // worked out on background threads while the menu is up. NOTHING is put into the scene here: the island is still placed
    // by Island.Build at the same moment and in the same order as before, it only finds the results ready.
    //  - Take(key, make): the prepared result, or (not registered, failed, not begun yet) make() at once, as without this.
    //  - The results never depend on the save (only on the map file and Dev.File values).
    //  - `Steps` run one after the other on ONE thread, in the order they were added: a later one may use what an earlier
    //    one left in static fields (TrailPaths). When the main thread takes a step over, that thread stops, so two steps
    //    never run at the same time.
    // Everything except the work itself is main thread only.
    internal static class MenuPrep
    {
        internal struct Pixels { internal Color32[] Px; internal int W, H; }

        private sealed class Job
        {
            internal Func<object> Make;
            internal object Result;
            internal Exception Error;
            internal int State;                                   // 0 = waiting, 1 = taken by a thread
            internal readonly ManualResetEvent Done = new ManualResetEvent(false);

            internal bool Claim() { return Interlocked.CompareExchange(ref State, 1, 0) == 0; }
            internal void Run()
            {
                try { Result = Make(); }
                catch (Exception e) { Error = e; }
                Make = null;
                Done.Set();
            }
        }

        private sealed class Picture
        {
            internal string Key, File;
            internal bool Linear, Late, Dropped;
            internal Func<Color32[], int, int, Pixels> Work;
            internal volatile byte[] Bytes;
            internal volatile bool Failed;
            internal Job Job;                                     // set once decoded
        }

        private static ConfigEntry<bool> _cfgOn;
        private static readonly Dictionary<string, Job> _steps = new Dictionary<string, Job>();
        private static readonly List<Job> _order = new List<Job>();
        private static readonly Dictionary<string, Picture> _pictures = new Dictionary<string, Picture>();
        private static readonly Queue<Picture> _queue = new Queue<Picture>();
        private static Picture _reading;
        private static bool _said;
        private static float _t0, _closeAt = -1f;
        private static int _nPictures;
        private static bool _closed;                             // everything used: nothing is kept any more
        private static int _used, _waited;
        private static long _waitMs, _nowMs;
        private static readonly List<string> _now = new List<string>();

        internal static bool On { get { return _cfgOn != null && _cfgOn.Value; } }

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgOn = cfg.Bind("Loading", "PrepareInMenu", true,
                "Works out the slow parts of Cape Mercy in the background while you are in the main menu, so a game starts with a "
                + "shorter freeze. Off = everything is worked out when the game starts, as before. Takes effect at the next start of the game.");
        }

        // ------------------------------------------------------------ registering

        internal static void AddStep(string key, Func<object> make)
        {
            var j = new Job { Make = make };
            _steps[key] = j; _order.Add(j);
        }

        internal static void AddPicture(string key, string file, bool linear, bool late, Func<Color32[], int, int, Pixels> work)
        {
            if (file == null || _pictures.ContainsKey(key)) return;
            var p = new Picture { Key = key, File = file, Linear = linear, Late = late, Work = work };
            _pictures[key] = p; _queue.Enqueue(p);
        }

        internal static void Start()
        {
            _t0 = Time.realtimeSinceStartup;
            _nPictures = _pictures.Count;
            Job[] order = _order.ToArray();
            var t = new Thread(() =>
            {
                foreach (Job j in order)
                {
                    if (!j.Claim()) return;                       // the main thread went ahead: it does the rest
                    j.Run();
                }
            });
            t.IsBackground = true;
            t.Priority = System.Threading.ThreadPriority.BelowNormal;
            t.Name = "Cape Mercy preparation";
            t.Start();
        }

        // ------------------------------------------------------------ every frame: one picture is read, decoded, handed on

        internal static void Tick()
        {
            if (_closeAt >= 0f && Time.realtimeSinceStartup > _closeAt) { _closeAt = -1f; Drop(true); _closed = true; }
            if (_reading == null && _queue.Count > 0)
            {
                Picture p = _queue.Dequeue();
                if (p.Job != null || p.Dropped) return;           // was needed earlier: done already
                if (Busy() >= Mathf.Clamp(SystemInfo.processorCount - 2, 1, 4)) { _queue.Enqueue(p); return; }
                _reading = p;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try { p.Bytes = File.ReadAllBytes(p.File); } catch (Exception) { p.Failed = true; }
                });
                return;
            }
            if (_reading != null)
            {
                Picture p = _reading;
                if (p.Job != null || p.Failed || p.Dropped) { _reading = null; return; }   // failed: LoadColor / LoadNormal tries it itself
                if (p.Bytes == null) return;
                _reading = null;
                try { Decode(p, p.Bytes); }
                catch (Exception e) { Plugin.Note("Menu preparation: " + Path.GetFileName(p.File) + " was not decoded: " + e.Message); return; }
                Job j = p.Job;
                ThreadPool.QueueUserWorkItem(_ => { if (j.Claim()) j.Run(); });
                return;
            }
            if (_said || _order.Count == 0) return;
            foreach (Job j in _order) if (!j.Done.WaitOne(0)) return;
            if (Busy() > 0) return;
            _said = true;
            Plugin.Note("Menu preparation ready: " + _nPictures + " pictures and " + _order.Count + " steps, "
                + (Time.realtimeSinceStartup - _t0).ToString("0.0") + " s after its start" + (GameState.playing ? " (the game had already started)." : "."));
            _order.Clear();
        }

        private static int Busy()
        {
            int n = 0;
            foreach (Picture p in _pictures.Values) if (p.Job != null && !p.Job.Done.WaitOne(0)) n++;
            return n;
        }

        private static void Decode(Picture p, byte[] bytes)
        {
            var tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false, p.Linear);
            Color32[] raw; int w, h;
            try { tmp.LoadImage(bytes); raw = tmp.GetPixels32(); w = tmp.width; h = tmp.height; }
            finally { UnityEngine.Object.Destroy(tmp); p.Bytes = null; }
            Func<Color32[], int, int, Pixels> work = p.Work;
            p.Job = new Job { Make = () => work(raw, w, h) };
        }

        // ------------------------------------------------------------ taking the results

        internal static T Take<T>(string key, Func<T> make)
        {
            Job j;
            if (!_steps.TryGetValue(key, out j)) return Now(key, make);
            _steps.Remove(key);
            object r = Finish(key, j);
            return j.Error == null ? (T)r : Now(key, make);
        }

        internal static Pixels TakePicture(string key, string file, bool linear, Func<Color32[], int, int, Pixels> work)
        {
            Picture p;
            if (!_pictures.TryGetValue(key, out p))
            {
                // kept too: some pictures are asked for more than once
                p = new Picture { Key = key, File = file, Linear = linear, Work = work };
                if (!_closed) _pictures[key] = p;
            }
            if (p.Job == null)
            {
                Decode(p, File.ReadAllBytes(file));
                Job mine = p.Job; mine.Claim();
                Now(Path.GetFileName(file), () => { mine.Run(); return 0; });
                if (mine.Error != null) { _pictures.Remove(key); throw mine.Error; }
                return (Pixels)mine.Result;
            }
            object r = Finish(Path.GetFileName(file), p.Job);
            if (p.Job.Error != null) { Exception e = p.Job.Error; _pictures.Remove(key); throw e; }
            return (Pixels)r;
        }

        private static object Finish(string name, Job j)
        {
            if (j.Claim()) { Now(name, () => { j.Run(); return 0; }); }
            else
            {
                if (!j.Done.WaitOne(0))
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    j.Done.WaitOne();
                    _waited++; _waitMs += sw.ElapsedMilliseconds;
                }
                _used++;
            }
            if (j.Error != null) Plugin.Note("Menu preparation of '" + name + "' failed: " + j.Error);
            return j.Result;
        }

        private static T Now<T>(string name, Func<T> make)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            T r = make();
            _now.Add(name); _nowMs += sw.ElapsedMilliseconds;
            return r;
        }

        /// <summary>What was found ready since the last call, for the log.</summary>
        internal static string Report()
        {
            string s = _used + " result(s) ready from the menu" + (_waited > 0 ? " (" + _waited + " waited for, " + _waitMs + " ms)" : "")
                + ", " + _now.Count + " worked out now" + (_now.Count > 0 ? " (" + _nowMs + " ms: " + string.Join(", ", _now.ToArray()) + ")" : "");
            _used = _waited = 0; _waitMs = _nowMs = 0; _now.Clear();
            return s;
        }

        /// <summary>The island is built: its pictures are let go (the late ones, for the snow surface and the ice, stay).</summary>
        internal static void IslandDone() { Drop(false); }

        /// <summary>The ice is built too: all is let go a minute later (the snow surface may still be on its way).</summary>
        internal static void IceDone() { if (!_closed && _closeAt < 0f) _closeAt = Time.realtimeSinceStartup + 60f; }

        private static void Drop(bool late)
        {
            var gone = new List<Picture>();
            foreach (Picture p in _pictures.Values) if (late || !p.Late) gone.Add(p);
            foreach (Picture p in gone) { p.Dropped = true; _pictures.Remove(p.Key); }
            if (late) _steps.Clear();
        }
    }

    // times of the parts of one build, for the log: "heights 120, pictures 300 ms"
    internal sealed class Laps
    {
        private readonly System.Diagnostics.Stopwatch _sw = System.Diagnostics.Stopwatch.StartNew();
        private readonly System.Text.StringBuilder _sb = new System.Text.StringBuilder();
        internal void Mark(string what)
        {
            _sb.Append(_sb.Length > 0 ? ", " : "").Append(what).Append(' ').Append(_sw.ElapsedMilliseconds);
            _sw.Restart();
        }
        public override string ToString() { return "parts: " + _sb + " ms"; }
    }
}
