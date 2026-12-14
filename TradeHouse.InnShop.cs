using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // The inn's bar sells real items (user: "put the items the player can buy on the inn's counter"). It uses the game's own
    // shop parts (IL read 2026-12-14):
    //   - one ShopItemSpawner per slot of the two serving boards: it spawns an UNSOLD item of its prefab at its position (only
    //     while the player is within 500 m), and 120 s after the item was bought it spawns a new one;
    //   - one ShopArea (trigger box over the boards): items inside are "in the shop"; an unsold item carried out of it flies back;
    //   - one Shopkeeper (trigger box in front of the bar): an unsold item held inside it opens the game's buy window, the price is
    //     the item's value in the region's currency. Its Start needs the island hierarchy of a real island, so Start is skipped
    //     (patch below) and its fields (region, economy, shop) are set here once the Cape Mercy port exists.
    // The goods are InnFoodGoods / InnDrinkGoods (TradeHouse.InnProps.cs). Not tested in the game yet.
    internal static partial class TradeHouse
    {
        // the area (house frame): the boards plus the guests' reach over the bar top
        private const float ShopAreaX0 = 1.9f, ShopAreaX1 = 3.3f, ShopAreaZ0 = 1.5f, ShopAreaZ1 = 4.2f, ShopAreaY0 = 0.9f, ShopAreaY1 = 2.0f;
        // the keeper's trigger: behind the bar on its north side (the innkeeper's pocket, x 3.25..4.65), along the bar's front
        private const float KeeperX0 = 3.3f, KeeperX1 = 4.4f, KeeperZ0 = 0.9f, KeeperZ1 = 3.4f;
        private const float SpawnDrop = 0.06f;   // the item is spawned this high over the board and settles on the counter

        internal sealed class InnKeeperMarker : MonoBehaviour { }

        // builds the shop parts under the house root; returns a short note
        private static string InnShop()
        {
            try
            {
                var goods = new List<KeyValuePair<string, Vector3>>();
                for (int i = 0; i < FoodSlots && i < InnFoodGoods.Length; i++) goods.Add(new KeyValuePair<string, Vector3>(InnFoodGoods[i], InnFoodSlotLocal(i)));
                for (int i = 0; i < DrinkSlots && i < InnDrinkGoods.Length; i++) goods.Add(new KeyValuePair<string, Vector3>(InnDrinkGoods[i], InnDrinkSlotLocal(i)));

                string missing = ""; int n = 0;
                foreach (KeyValuePair<string, Vector3> g in goods)
                {
                    Kind k = InKind(g.Key);
                    if (k == null) { missing += (missing.Length > 0 ? ", " : "") + g.Key; continue; }
                    var sp = new GameObject("shop slot " + g.Key);
                    sp.SetActive(false);
                    sp.transform.SetParent(_root, false);
                    sp.transform.localPosition = g.Value + new Vector3(0f, SpawnDrop, 0f);
                    sp.transform.localRotation = Quaternion.identity;
                    sp.AddComponent<MeshFilter>();
                    sp.AddComponent<MeshRenderer>().enabled = false;   // the spawner's Start wants a Renderer (it switches it off)
                    var spawner = sp.AddComponent<ShopItemSpawner>();
                    spawner.itemPrefab = k.src;
                    spawner.availableAtNight = true;
                    spawner.priceMult = 1f;
                    sp.SetActive(true);
                    n++;
                }

                var area = new GameObject("inn shop area");
                area.transform.SetParent(_root, false);
                area.layer = 2;
                var ab = area.AddComponent<BoxCollider>();
                ab.isTrigger = true;
                ab.center = new Vector3((ShopAreaX0 + ShopAreaX1) * 0.5f, (ShopAreaY0 + ShopAreaY1) * 0.5f, (ShopAreaZ0 + ShopAreaZ1) * 0.5f);
                ab.size = new Vector3(ShopAreaX1 - ShopAreaX0, ShopAreaY1 - ShopAreaY0, ShopAreaZ1 - ShopAreaZ0);
                area.AddComponent<Rigidbody>().isKinematic = true;   // ShopArea.Awake wants it
                var shopArea = area.AddComponent<ShopArea>();
                shopArea.openAtNight = true;                          // no keeper figure to hide at night

                var keeper = new GameObject("inn keeper");
                keeper.transform.SetParent(_root, false);
                keeper.layer = 2;
                keeper.AddComponent<InnKeeperMarker>();
                var kb = keeper.AddComponent<BoxCollider>();
                kb.isTrigger = true;
                kb.center = new Vector3((KeeperX0 + KeeperX1) * 0.5f, (ShopAreaY0 + ShopAreaY1) * 0.5f, (KeeperZ0 + KeeperZ1) * 0.5f);
                kb.size = new Vector3(KeeperX1 - KeeperX0, ShopAreaY1 - ShopAreaY0, KeeperZ1 - KeeperZ0);
                var krb = keeper.AddComponent<Rigidbody>();
                krb.isKinematic = true; krb.useGravity = false;
                keeper.AddComponent<InnShopLink>().area = shopArea;

                string figure = InnKeeperFigure();
                return figure + "; shop: " + n + " goods on the bar boards" + (missing.Length > 0 ? " (NOT FOUND: " + missing + ")" : "");
            }
            catch (System.Exception e)
            {
                Plugin.Note("ERROR: the inn shop was not created: " + e);
                return "; shop: FAILED (" + e.Message + ")";
            }
        }

        // the innkeeper figure: a copy of the game's own shopkeeper model, standing behind the bar in the keeper zone, turned to the guests.
        // It is a plain look (no trigger, not solid). The model is taken from a shopkeeper the game has loaded; if none is in memory, nothing is placed.
        private static string InnKeeperFigure()
        {
            if (_cfgInnKeeperNpc == null || !_cfgInnKeeperNpc.Value) return "; innkeeper: off";
            try
            {
                GameObject src = null;
                foreach (Shopkeeper sk in Resources.FindObjectsOfTypeAll<Shopkeeper>())
                {
                    if (sk == null || sk.gameObject.GetComponent<InnKeeperMarker>() != null) continue;
                    if (Looks(sk.gameObject).Count > 0) { src = sk.gameObject; break; }
                }
                if (src == null) return "; innkeeper: no shopkeeper model in memory";
                Bounds b;
                if (!VisualBounds(src, out b)) return "; innkeeper: model has no bounds";
                var kind = new Kind { src = src, b = b, name = src.name };
                Vector3 pos = new Vector3((KeeperX0 + KeeperX1) * 0.5f + 0.25f, 0f, (KeeperZ0 + KeeperZ1) * 0.5f);
                Quaternion rot = Quaternion.Euler(0f, _cfgInnKeeperTurn.Value, 0f);
                PropAt(kind, rot, pos, false, false);
                return "; innkeeper: copied '" + src.name + "' behind the bar";
            }
            catch (System.Exception e)
            {
                Plugin.Note("ERROR: the innkeeper was not placed: " + e);
                return "; innkeeper: FAILED (" + e.Message + ")";
            }
        }

        // waits until the Cape Mercy port and a game region exist, then makes the Shopkeeper and wires it to the shop area
        internal sealed class InnShopLink : MonoBehaviour
        {
            internal ShopArea area;
            private float _next;

            private void Update()
            {
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 2f;
                IslandEconomy eco = CapeMercyPort.EconomyOrNull;
                if (eco == null || area == null) return;
                Region region = null;
                foreach (Region r in Resources.FindObjectsOfTypeAll<Region>())
                    if (r != null && r.gameObject.scene.IsValid() && r.portRegion == PortRegion.medi) { region = r; break; }
                if (region == null) return;
                var sk = gameObject.AddComponent<Shopkeeper>();   // Start is skipped (ShopkeeperStartPatch)
                AccessTools.Field(typeof(Shopkeeper), "parentRegion").SetValue(sk, region);
                AccessTools.Field(typeof(Shopkeeper), "economy").SetValue(sk, eco);
                AccessTools.Field(typeof(Shopkeeper), "homePos").SetValue(sk, transform);
                AccessTools.Field(typeof(Shopkeeper), "shop").SetValue(sk, area);
                AccessTools.Field(typeof(ShopArea), "keeper").SetValue(area, sk);
                Plugin.Note("Inn shop linked: the Shopkeeper uses the Cape Mercy economy and the region " + region.name + ".");
                Destroy(this);
            }
        }
    }

    // The game's Shopkeeper.Start reads the island hierarchy of a real island; ours is wired by InnShopLink instead.
    [HarmonyPatch(typeof(Shopkeeper), "Start")]
    internal static class InnKeeperStartPatch
    {
        static bool Prefix(Shopkeeper __instance)
        {
            return __instance.GetComponent<TradeHouse.InnKeeperMarker>() == null;
        }
    }
}
