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

        internal static void Link(Port ours)
        {
            Port[] dest = ours.GetDestinationPorts();
            if (dest == null) return;
            foreach (Port p in dest)
            {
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
        }

        // our current prices into the linked ports' books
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

        private static bool IsOurs(Port p, Port ours, int savedIdx)
        {
            if ((object)p == null || ReferenceEquals(p, ours)) return false;
            Port standIn;
            if (StandIns.TryGetValue(p.portIndex, out standIn) && ReferenceEquals(standIn, p))
                return p.portIndex == ours.portIndex || p.portIndex == savedIdx;
            return p == null && p.portIndex == ours.portIndex; // destroyed Unity object
        }

        internal static Port StandIn(int idx)
        {
            Port p;
            if (StandIns.TryGetValue(idx, out p) && p != null) return p;
            var go = new GameObject("Cape Mercy stand-in port " + idx);
            go.SetActive(false); // no Awake/Start: it must not register itself
            UnityEngine.Object.DontDestroyOnLoad(go);
            p = go.AddComponent<Port>();
            p.portIndex = idx;
            p.region = PortRegion.medi;
            p.alwaysUseWorldMap = true;
            AccessTools.Field(typeof(Port), "portName").SetValue(p, "Cape Mercy");
            StandIns[idx] = p;
            return p;
        }

        private static void SetDestinations(Port p, IslandMissionOffice office, Port[] list)
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(Port).GetField("destinationPorts", F).SetValue(p, list);
            typeof(IslandMissionOffice).GetField("destinationPorts", F).SetValue(office, list);
        }
    }

    // A saved mission from/to a port above 34 that is not there yet: stand-ins while the save's missions are built.
    // Filled at LoadNeeds (before Postal Expansion, which drops missions whose port is missing), removed at
    // MissionLog.LoadLog, right after the mission loop: the loops after it expect real ports only.
    internal static class MissionLoadStandIns
    {
        private static readonly List<int> Filled = new List<int>();

        internal static void Fill(SaveMissionData[] missions)
        {
            Remove();
            Port[] ports = Port.ports;
            if (missions == null || ports == null) return;
            foreach (SaveMissionData m in missions)
            {
                if (m == null) continue;
                Fill(ports, m.originPort);
                Fill(ports, m.destinationPort);
            }
            if (Filled.Count > 0) Plugin.Note("Cape Mercy: saved missions use a port that is not built yet, stand-in set.");
        }

        private static void Fill(Port[] ports, int idx)
        {
            if (idx < 34 || idx >= ports.Length || ports[idx] != null) return;
            ports[idx] = CapeMercyRoutes.StandIn(idx);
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
            if (save != null) MissionLoadStandIns.Fill(save.savedMissions);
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
