using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // Missions TO Cape Mercy. Every game port that Cape Mercy sends missions to also gets Cape Mercy as a destination
    // (port.destinationPorts + its mission office's copy), and its market gets our price report (GenerateMissions skips
    // a destination without one). Also keeps saves with such missions loadable: SaveLoadManager builds the saved
    // missions BEFORE our port exists, and Mission's constructor needs the destination port.
    internal static class CapeMercyRoutes
    {
        private static readonly List<Port> Linked = new List<Port>();
        // stand-ins for ports that did not exist yet while a save was loading, by port index
        internal static readonly Dictionary<int, Port> StandIns = new Dictionary<int, Port>();

        private static Port _ours;
        internal static bool IsCapeMercy(Port p) { return (object)_ours != null && ReferenceEquals(p, _ours); }

        internal static void Link(Port ours)
        {
            _ours = ours;
            Port[] dest = ours.GetDestinationPorts();
            if (dest == null) return;
            // every game port with a mission office (all regions), not only our own destinations
            foreach (Port p in Port.ports)
            {
                if ((object)p == ours) continue;
                if (p == null || p.portIndex >= 34) continue;
                var office = p.GetComponent<IslandMissionOffice>();
                Port[] d = p.GetDestinationPorts();
                if (office == null || d == null) continue;
                var list = new List<Port>();
                foreach (Port x in d)
                    if ((object)x != null && x.portIndex != ours.portIndex) list.Add(x); // drops a stale Cape Mercy
                list.Add(ours);
                SetDestinations(p, office, list.ToArray());
                Linked.Add(p);
            }
            Plugin.Note("Cape Mercy: " + Linked.Count + " ports can now send missions here.");
            LinkBoats(ours, dest);
            LogDistances(ours, dest);
        }

        // daily check: how many missions TO Cape Mercy each linked port offers now, and on which page (5 per page).
        // Every GenerateMissions call builds the port's whole list, so one port per frame (StepMissionLog) keeps the
        // day change smooth.
        private static Port _logOurs;
        private static int _logNext = -1, _logNone;
        private static System.Text.StringBuilder _logSb;

        internal static void LogMissionsHere(Port ours)
        {
            _logOurs = ours;
            _logNext = 0;
            _logNone = 0;
            _logSb = new System.Text.StringBuilder("Cape Mercy missions offered here by:");
            LogOwnMissions(ours);
        }

        // the goods missions Cape Mercy's own office offers, by destination
        private static void LogOwnMissions(Port ours)
        {
            var office = ours.GetComponent<IslandMissionOffice>();
            if (office == null) return;
            GameObject mail = PrefabsDirectory.instance.GetGood(51) != null ? PrefabsDirectory.instance.GetGood(51).gameObject : null;
            var sb = new System.Text.StringBuilder("Cape Mercy offers goods missions to:");
            int n = 0;
            foreach (bool world in new[] { false, true })
                for (int page = 0; page < 12; page++)
                {
                    Mission[] ms;
                    try { ms = office.GenerateMissions(page, world); } catch (Exception) { break; }
                    if (ms == null || ms.Length == 0 || ms[0] == null) break;
                    foreach (Mission m in ms)
                        if (m != null && m.goodPrefab != mail)
                        {
                            var item = m.goodPrefab.GetComponent<ShipItem>();
                            sb.Append(' ').Append(m.destinationPort.GetPortName()).Append(' ').Append(m.goodCount).Append(" x ")
                              .Append(item != null ? item.name : m.goodPrefab.name).Append(" pay ").Append(m.totalPrice)
                              .Append(" (").Append(m.destinationPort.region)
                              .Append(", page ").Append(page + 1).Append("),");
                            n++;
                        }
                }
            Plugin.Note(n > 0 ? sb.ToString().TrimEnd(',') : "Cape Mercy offers no goods mission today.");
        }

        internal static void StepMissionLog()
        {
            if (_logNext < 0) return;
            Port ours = _logOurs;
            if ((object)ours == null || ours == null || _logNext >= Linked.Count)
            {
                if (ours != null) Plugin.Note(_logSb.ToString().TrimEnd(',') + "; none from " + _logNone + " ports.");
                _logNext = -1; _logOurs = null; _logSb = null;
                return;
            }
            Port p = Linked[_logNext++];
            var sb = _logSb;
            {
                var office = p != null ? p.GetComponent<IslandMissionOffice>() : null;
                if (office == null) return;
                int n = 0, first = -1, goods = 0;
                GameObject mail = PrefabsDirectory.instance.GetGood(51) != null ? PrefabsDirectory.instance.GetGood(51).gameObject : null;
                foreach (bool world in new[] { false, true })
                    for (int page = 0; page < 12; page++)
                    {
                        Mission[] ms;
                        try { ms = office.GenerateMissions(page, world); } catch (Exception) { break; }
                        if (ms == null || ms.Length == 0 || ms[0] == null) break;
                        foreach (Mission m in ms)
                            if (m != null && ReferenceEquals(m.destinationPort, ours))
                            {
                                n++; if (first < 0) first = page + 1;
                                if (m.goodPrefab != mail) goods++;
                            }
                    }
                if (n == 0) { _logNone++; return; }
                sb.Append(' ').Append(p.GetPortName()).Append(' ').Append(n).Append(" (page ").Append(first).Append(", goods ").Append(goods)
                  .Append(goods == 0 ? GoodsGap(p, office, ours) : "").Append("),");
            }
        }

        // why no goods mission: the game wants (our sell price - their price) * count > distance * missionDistanceFee
        private static string GoodsGap(Port p, IslandMissionOffice office, Port ours)
        {
            try
            {
                const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
                var wh = typeof(IslandMissionOffice).GetField("goodsInWarehouse", F).GetValue(office) as int[];
                IslandMarket m = p.GetComponent<IslandMarket>();
                PriceReport r = m.knownPrices.Length > ours.portIndex ? m.knownPrices[ours.portIndex] : null;
                if (wh == null || r == null) return " no report";
                float fee = Mission.GetDistance(p, ours) * DebugMarketTracker.instance.missionDistanceFee;
                float best = float.MinValue; int bestGood = 0;
                var seen = new HashSet<int>();
                foreach (int g in wh)
                {
                    if (g <= 0 || !seen.Add(g) || g >= r.sellPrices.Length) continue;
                    int cnt = 0; foreach (int x in wh) if (x == g) cnt++;
                    float gain = (r.sellPrices[g] - m.GetGoodPrice(g)) * (float)cnt;
                    if (gain > best) { best = gain; bestGood = g; }
                }
                ShipItem it = bestGood > 0 ? PrefabsDirectory.instance.GetGood(bestGood) : null;
                return " | fee " + Mathf.RoundToInt(fee) + ", best " + (it != null ? it.name : "-") + " " + Mathf.RoundToInt(best) + " (report day " + r.day + ")";
            }
            catch (Exception e) { return " gap error " + e.GetType().Name; }
        }

        // game rule (PlayerReputation.GetMaxDistance): a mission needs distance <= the limit of the ORIGIN region's rep level
        private static readonly float[] RepDistance = { 96.45f, 514.4f, 964.5f, 1286f, 1446.75f, 1768.25f, 1929f, 2250.5f };
        internal static float MaxMissionDistance { get { return RepDistance[RepDistance.Length - 1]; } }

        private static void LogDistances(Port ours, Port[] dest)
        {
            var sb = new System.Text.StringBuilder("Cape Mercy mission distances (needed rep level):");
            foreach (Port p in dest)
            {
                if (p == null) continue;
                float d = Mission.GetDistance(ours, p);
                int lvl = 0;
                while (lvl < RepDistance.Length && d > RepDistance[lvl]) lvl++;
                sb.Append(' ').Append(p.GetPortName()).Append(' ').Append(Mathf.RoundToInt(d)).Append(" (").Append(lvl).Append("),");
            }
            Plugin.Note(sb.ToString().TrimEnd(','));
        }

        // Trader boats are invisible, timer-driven traders (TraderBoat). Every boat that already serves one of our
        // destination ports also gets Cape Mercy on its route: it brings goods and other ports' price reports.
        private static readonly List<TraderBoat> Boats = new List<TraderBoat>();

        private static void LinkBoats(Port ours, Port[] dest)
        {
            var market = ours.GetComponent<IslandMarket>();
            if (market == null) return;
            var near = new HashSet<Port>(dest);
            foreach (TraderBoat b in UnityEngine.Object.FindObjectsOfType<TraderBoat>())
            {
                if (b == null || b.destinations == null) continue;
                bool serves = false, has = false;
                foreach (IslandMarket m in b.destinations)
                {
                    if (m == null) continue;
                    if (m == market) has = true;
                    else if (near.Contains(m.GetPort())) serves = true;
                }
                if (!serves || has) continue;
                var list = new List<IslandMarket>(b.destinations);
                list.RemoveAll(m => m == null || m.GetPortIndex() == ours.portIndex); // a stale Cape Mercy
                list.Add(market);
                b.destinations = list.ToArray();
                if (b.carriedPriceReports != null && b.carriedPriceReports.Length <= ours.portIndex)
                {
                    var longer = new PriceReport[ours.portIndex + 1];
                    Array.Copy(b.carriedPriceReports, longer, b.carriedPriceReports.Length);
                    b.carriedPriceReports = longer;
                }
                Boats.Add(b);
            }
            Plugin.Note("Cape Mercy: " + Boats.Count + " trader boats now call here.");
        }

        internal static void Unlink(Port ours)
        {
            foreach (Port p in Linked)
            {
                if (p == null) continue;
                var office = p.GetComponent<IslandMissionOffice>();
                Port[] d = p.GetDestinationPorts();
                if (office == null || d == null) continue;
                var list = new List<Port>(d);
                list.RemoveAll(x => ReferenceEquals(x, ours));
                SetDestinations(p, office, list.ToArray());
            }
            Linked.Clear();
            foreach (TraderBoat b in Boats)
                if (b != null && b.destinations != null)
                {
                    var list = new List<IslandMarket>(b.destinations);
                    list.RemoveAll(m => m != null && ReferenceEquals(m.GetPort(), ours));
                    b.destinations = list.ToArray();
                }
            Boats.Clear();
        }

        // our current prices into the linked ports' books, only where none is known yet
        internal static void SendReports(IslandMarket ours, int idx)
        {
            if (Linked.Count == 0 || ours == null || idx < 0) return;
            ours.UpdateSelfPriceReportForPlayer();
            var reports = new PriceReport[idx + 1];
            reports[idx] = ours.knownPrices[idx];
            foreach (Port p in Linked)
            {
                IslandMarket m = p != null ? p.GetComponent<IslandMarket>() : null;
                if (m == null || m.knownPrices == null) continue;
                if (m.knownPrices.Length <= idx)
                {
                    var longer = new PriceReport[idx + 1];
                    Array.Copy(m.knownPrices, longer, m.knownPrices.Length);
                    m.knownPrices = longer;
                }
                // only a first report: later ones come with the trader boats, so their age shows like other ports'
                if (m.knownPrices[idx] != null && m.knownPrices[idx].approved) continue;
                m.ReceivePriceReports(reports);
            }
        }

        // the loaded missions get the real port instead of the stand-in (or of a taken-down Cape Mercy)
        internal static void Relink(Port ours, int savedIdx)
        {
            Mission[] missions = PlayerMissions.missions;
            if (missions == null) return;
            foreach (Mission m in missions)
            {
                if (m == null) continue;
                if (IsOurs(m.originPort, ours, savedIdx)) m.originPort = ours;
                if (IsOurs(m.destinationPort, ours, savedIdx)) m.destinationPort = ours;
            }
        }

        // Missions of another mod's port that was not built yet either: its stand-in goes as soon as that port stands.
        internal static void RelinkOthers(Port ours)
        {
            if (StandIns.Count == 0 || PlayerMissions.missions == null) return;
            foreach (Mission m in PlayerMissions.missions)
            {
                if (m == null) continue;
                m.originPort = RealPort(m.originPort, ours);
                m.destinationPort = RealPort(m.destinationPort, ours);
            }
        }

        private static Port RealPort(Port p, Port ours)
        {
            Port standIn;
            if ((object)p == null || !StandIns.TryGetValue(p.portIndex, out standIn) || !ReferenceEquals(standIn, p)) return p;
            Port real = p.portIndex < Port.ports.Length ? Port.ports[p.portIndex] : null;
            return real != null && !ReferenceEquals(real, ours) && !ReferenceEquals(real, standIn) ? real : p;
        }

        private static bool IsOurs(Port p, Port ours, int savedIdx)
        {
            if ((object)p == null || ReferenceEquals(p, ours)) return false;
            Port standIn;
            if (StandIns.TryGetValue(p.portIndex, out standIn) && ReferenceEquals(standIn, p))
                return p.portIndex == (savedIdx >= 0 ? savedIdx : ours.portIndex);
            return p == null && p.portIndex == ours.portIndex; // destroyed Unity object
        }

        internal static Port StandIn(int idx, bool isOurs)
        {
            Port p;
            string label = isOurs ? "Cape Mercy" : "Unknown port";   // another mod's port
            if (StandIns.TryGetValue(idx, out p) && p != null)
            {
                AccessTools.Field(typeof(Port), "portName").SetValue(p, label);
                return p;
            }
            var go = new GameObject("Cape Mercy stand-in port " + idx);
            go.SetActive(false); // no Awake/Start: it must not register itself
            UnityEngine.Object.DontDestroyOnLoad(go);
            p = go.AddComponent<Port>();
            p.portIndex = idx;
            p.region = PortRegion.medi;
            p.alwaysUseWorldMap = true;
            AccessTools.Field(typeof(Port), "portName").SetValue(p, label);
            StandIns[idx] = p;
            return p;
        }

        internal static void SetDestinations(Port p, IslandMissionOffice office, Port[] list)
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(Port).GetField("destinationPorts", F).SetValue(p, list);
            typeof(IslandMissionOffice).GetField("destinationPorts", F).SetValue(office, list);
        }
    }

    // The harbour master's trigger takes everything tagged "Good" to be a mission good. Anything else (seen: 5 errors each
    // time the island was built, the thing unknown) is left alone and named in the log.
    [HarmonyPatch(typeof(PortDude), "OnTriggerEnter")]
    internal static class PortDudeTriggerPatch
    {
        static bool Prefix(Collider other)
        {
            if (other == null) return false;
            if (other.CompareTag("Player") || !other.CompareTag("Good") || other.GetComponent<Good>() != null) return true;
            Plugin.NoteOnce("Harbour master: '" + other.name + "' is tagged Good but is no good, left alone.");
            return false;
        }

        static Exception Finalizer(Exception __exception, PortDude __instance, Collider other)
        {
            if (__exception != null)
            {
                Good good = other != null ? other.GetComponent<Good>() : null;
                Plugin.NoteOnce("Harbour master '" + (__instance != null ? __instance.name : "?") + "' could not take '"
                    + (other != null ? other.name : "?") + "' (mission " + (good != null ? good.GetMissionIndex().ToString() : "-")
                    + "): " + __exception);
            }
            return null;
        }
    }

    // A saved mission from/to a port above 34 that is not there yet: stand-ins while the save's missions are built.
    // Filled at LoadNeeds (before Postal Expansion, which drops missions whose port is missing), removed at
    // MissionLog.LoadLog, right after the mission loop: the loops after it expect real ports only.
    internal static class MissionLoadStandIns
    {
        private static readonly List<int> Filled = new List<int>();

        internal static void Fill(SaveMissionData[] missions, int ourIdx)
        {
            Remove();
            Port[] ports = Port.ports;
            if (missions == null || ports == null) return;
            foreach (SaveMissionData m in missions)
            {
                if (m == null) continue;
                Fill(ports, m.originPort, ourIdx);
                Fill(ports, m.destinationPort, ourIdx);
            }
            if (Filled.Count > 0) Plugin.Note("Cape Mercy: saved missions use a port that is not built yet, stand-in set.");
        }

        private static void Fill(Port[] ports, int idx, int ourIdx)
        {
            if (idx < 34 || idx >= ports.Length || ports[idx] != null) return;
            ports[idx] = CapeMercyRoutes.StandIn(idx, ourIdx < 0 || idx == ourIdx);
            Filled.Add(idx);
        }

        internal static void Remove()
        {
            foreach (int i in Filled) Port.ports[i] = null;
            Filled.Clear();
        }
    }

    [HarmonyPatch(typeof(SaveLoadManager), "LoadNeeds")]
    internal static class MissionLoadStartPatch
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(SaveContainer save)
        {
            if (save == null) return;
            try { MissionLoadStandIns.Fill(save.savedMissions, CapeMercyPort.SavedIndex(save.modData)); }
            catch (Exception e) { Plugin.Note("ERROR in the saved missions' stand-in ports: " + e); }
        }
    }

    // A trader boat's saved place may be a port that is not there: ours, while a save loads (built only afterwards), or for
    // good if the mod was removed. The game's LoadData then throws and the whole load stops. So Cape Mercy's number is
    // neither written into a save nor accepted from one: the boat waits at a port of its own route instead.
    internal static class TraderBoatPlaces
    {
        internal static bool Exists(int i)
        {
            return Port.ports != null && i >= 0 && i < Port.ports.Length && Port.ports[i] != null && Port.ports[i].GetComponent<IslandMarket>() != null;
        }

        /// <summary>True if something was changed.</summary>
        internal static bool Repair(TraderBoat boat, ref TraderBoatData data, Predicate<int> ok)
        {
            bool last = ok(data.lastIslandMarket);
            bool now = (data.currentDestination < 0 || ok(data.currentDestination)) && (data.currentIslandMarket < 0 || ok(data.currentIslandMarket));
            if (last && now) return false;
            if (!last)
            {
                int home = -1;
                if (boat.destinations != null)
                    foreach (IslandMarket m in boat.destinations)
                    {
                        Port p = m != null ? m.GetPort() : null;
                        if (p != null && ok(p.portIndex)) { home = p.portIndex; break; }
                    }
                for (int i = 0; home < 0 && Port.ports != null && i < Port.ports.Length; i++) if (ok(i)) home = i;
                if (home < 0) return false;
                data.lastIslandMarket = home;
            }
            if (!now)
            {
                data.currentDestination = -1;
                data.currentIslandMarket = data.lastIslandMarket; // waits there, then trades on normally
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(TraderBoat), "LoadData")]
    internal static class TraderBoatLoadPatch
    {
        static void Prefix(TraderBoat __instance, ref TraderBoatData data)
        {
            try
            {
                if (TraderBoatPlaces.Repair(__instance, ref data, TraderBoatPlaces.Exists))
                    Plugin.Note("Cape Mercy: a saved trader boat was moved to port " + data.lastIslandMarket + ".");
            }
            catch (Exception e) { Plugin.NoteOnce("ERROR in a saved trader boat's place: " + e); }
        }
    }

    [HarmonyPatch(typeof(TraderBoat), "GetData")]
    internal static class TraderBoatSavePatch
    {
        static void Postfix(TraderBoat __instance, ref TraderBoatData __result)
        {
            try { TraderBoatPlaces.Repair(__instance, ref __result, i => TraderBoatPlaces.Exists(i) && !CapeMercyRoutes.IsCapeMercy(Port.ports[i])); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in saving a trader boat's place: " + e); }
        }
    }

    [HarmonyPatch(typeof(MissionLog), "LoadLog")]
    internal static class MissionLoadEndPatch
    {
        static void Prefix() { MissionLoadStandIns.Remove(); }
    }

    // safety net if the load dies half way
    [HarmonyPatch(typeof(SaveLoadManager), "LoadGame")]
    internal static class MissionLoadGamePatch
    {
        static Exception Finalizer(Exception __exception)
        {
            MissionLoadStandIns.Remove();
            return __exception;
        }
    }
}
