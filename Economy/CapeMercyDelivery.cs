using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace LampOilIsland
{
    // The office hands its few warehouse goods out in order of pay per km, so far-away Cape Mercy came last and its
    // goods missions were pruned (only mail was left). Here the best Cape Mercy goods mission gets its goods first;
    // then the list goes back into the game's order. Cape Mercy's own office: the game's rules in the Vanilla economy model,
    // in Legacy the far regions get a share of its goods (ShareOut).
    // Any error leaves the game's behaviour.
    [HarmonyPatch]
    internal static class CapeMercyDeliveryPatch
    {
        private const int MailGood = 51;
        private static bool _failed;

        static bool Prepare()
        {
            bool found = AccessTools.Method(typeof(IslandMissionOffice), "PruneNoSupplyMissions") != null;
            if (!found) Plugin.Note("Cape Mercy: PruneNoSupplyMissions not found: no reserved delivery.");
            return found;
        }

        static MethodBase TargetMethod() { return AccessTools.Method(typeof(IslandMissionOffice), "PruneNoSupplyMissions"); }

        static void Prefix(IslandMissionOffice __instance, List<Mission> __0)
        {
            if (__0 == null) return;
            try
            {
                if (CapeMercyRoutes.IsCapeMercy(__instance.GetComponent<Port>()))
                {
                    if (FarDeliveryPatch.Legacy) ShareOut(__0, __instance.GetData());
                    return;
                }
                if (CapeMercyPort.CfgReserveDelivery == null || !CapeMercyPort.CfgReserveDelivery.Value) return;
                // the list is already sorted, best paying first
                int i = __0.FindIndex(m => IsGoods(m) && CapeMercyRoutes.IsCapeMercy(m.destinationPort));
                if (i <= 0) return;
                Mission ours = __0[i];
                __0.RemoveAt(i);
                __0.Insert(0, ours);
            }
            catch (Exception e) { Fail(e); }
        }

        private static bool IsGoods(Mission m) { return m != null && m.destinationPort != null && GoodOf(m) != MailGood; }

        private static int GoodOf(Mission m) { return PrefabsDirectory.ItemToGoodIndex(m.goodPrefab.GetComponent<SaveablePrefab>().prefabIndex); }

        // By pay per km the near ports would take every barrel. So of each good a quarter of the warehouse (at least 1) goes to
        // the best mission of each far region first, the rest in the game's order. A mission that gets fewer goods is paid
        // for those only (the game's own pruning would leave the full pay).
        private static void ShareOut(List<Mission> list, int[] warehouse)
        {
            if (warehouse == null) return;
            var stock = new Dictionary<int, int>();
            foreach (int g in warehouse) { int n; stock.TryGetValue(g, out n); stock[g] = n + 1; }
            var left = new Dictionary<int, int>(stock);
            var far = new List<Mission>();
            var served = new HashSet<string>();
            foreach (Mission m in list)
            {
                if (!IsGoods(m) || m.destinationPort.region == PortRegion.medi) continue;
                int g = GoodOf(m), all;
                if (!stock.TryGetValue(g, out all) || left[g] <= 0 || !served.Add(g + "/" + m.destinationPort.region)) continue;
                Resize(m, Math.Min(left[g], Math.Max(1, all / 4)));
                left[g] -= m.goodCount;
                far.Add(m);
            }
            foreach (Mission m in list)
            {
                if (!IsGoods(m) || far.Contains(m)) continue;
                int g = GoodOf(m), n;
                if (!left.TryGetValue(g, out n) || n <= 0) continue;   // the game takes it off the list
                Resize(m, n);
                left[g] = n - m.goodCount;
            }
            list.RemoveAll(far.Contains);
            list.InsertRange(0, far);
        }

        // fewer goods: the pay for the distance stays, the pay for the goods shrinks with their number
        private static void Resize(Mission m, int count)
        {
            if (count >= m.goodCount || count <= 0) return;
            float trip = m.distance * DebugMarketTracker.instance.missionDistanceFee * DebugMarketTracker.instance.missionFinalMult;
            float pay = trip + (m.totalPrice - trip) * count / m.goodCount;
            m.goodCount = count;
            m.totalPrice = (int)Math.Round(pay) / count * count;
            m.pricePerKm = m.totalPrice / m.distance;
        }

        static void Postfix(List<Mission> __result)
        {
            try { if (__result != null) __result.Sort((a, b) => b.pricePerKm.CompareTo(a.pricePerKm)); }
            catch (Exception e) { Fail(e); }
        }

        private static void Fail(Exception e)
        {
            if (_failed) return;
            _failed = true;
            Plugin.Note("ERROR in the reserved delivery to Cape Mercy: " + e);
        }
    }

    // Legacy economy model: goods missions to and from Cape Mercy at any distance, whatever the player's reputation. The game
    // limits a mission's distance by the reputation in the origin's region, so the far regions offered nothing.
    // Only goods to or from Cape Mercy: mail, other destinations and the reputation some goods need keep the game's rules.
    [HarmonyPatch]
    internal static class FarDeliveryPatch
    {
        private static bool _ours;   // the last distance asked for in GenerateMissions was to or from Cape Mercy

        internal static bool Legacy { get { return CapeMercyPort.CfgModel != null && CapeMercyPort.CfgModel.Value == CapeMercyPort.EconomyModel.Legacy; } }

        static bool Prepare() { return AccessTools.Method(typeof(IslandMissionOffice), "GenerateMissions") != null; }

        static MethodBase TargetMethod() { return AccessTools.Method(typeof(IslandMissionOffice), "GenerateMissions"); }

        // the goods check is "GetDistance(origin, port) > GetMaxDistance(region)", the first use of the limit; the second is mail
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            MethodInfo dist = AccessTools.Method(typeof(Mission), "GetDistance", new[] { typeof(Port), typeof(Port) });
            MethodInfo max = AccessTools.Method(typeof(PlayerReputation), "GetMaxDistance", new[] { typeof(PortRegion) });
            int atMax = max == null ? -1 : code.FindIndex(x => x.opcode == OpCodes.Call && Equals(x.operand, max));
            int atDist = dist == null || atMax < 0 ? -1 : code.FindLastIndex(atMax, x => x.opcode == OpCodes.Call && Equals(x.operand, dist));
            if (atDist < 0)
            {
                Plugin.Note("Cape Mercy: the mission distance check was not found: far ports keep the game's limit.");
                return code;
            }
            code[atDist].operand = AccessTools.Method(typeof(FarDeliveryPatch), "Distance");
            code[atMax].operand = AccessTools.Method(typeof(FarDeliveryPatch), "MaxDistance");
            return code;
        }

        private static float Distance(Port from, Port to)
        {
            _ours = CapeMercyRoutes.IsCapeMercy(to) || CapeMercyRoutes.IsCapeMercy(from);
            return Mission.GetDistance(from, to);
        }

        private static float MaxDistance(PortRegion region)
        {
            return _ours && Legacy ? float.MaxValue : PlayerReputation.GetMaxDistance(region);
        }
    }
}
