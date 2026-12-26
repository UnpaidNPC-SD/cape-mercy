using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // The inn's bar sells real items (user: "put the items the player can buy on the inn's counter"). It uses the game's own
    // shop parts (IL read 2026-12-14):
    //   - one ShopItemSpawner per slot of the two serving boards and per plate of food on the tables: it spawns an UNSOLD item of its prefab at its position (only
    //     while the player is within 500 m), and 120 s after the item was bought it spawns a new one;
    //   - one ShopArea (trigger box = the guest hall): items inside are "in the shop"; an unsold item carried out of it flies back;
    //   - one Shopkeeper (trigger box in front of the bar): an unsold item held inside it opens the game's buy window, the price is
    //     the item's value in the region's currency. Its Start needs the island hierarchy of a real island, so Start is skipped
    //     (patch below) and its fields (region, economy, shop) are set here once the Cape Mercy port exists.
    // The goods are InnFoodGoods / InnDrinkGoods (TradeHouse.InnProps.cs). Buying tested in the game 2026-12-15: works.
    internal static partial class TradeHouse
    {
        // the area (house frame): the whole guest hall, because food is also sold from the plates on the tables
        private const float ShopAreaX0 = -4.35f, ShopAreaX1 = 3.3f, ShopAreaZ0 = -4.25f, ShopAreaZ1 = 4.25f, ShopAreaY0 = 0.2f, ShopAreaY1 = 2.6f;
        // the keeper's trigger: round the innkeeper figure and over the bar top, so a guest can hold an item to him to sell it
        private const float KeeperX0 = 2.7f, KeeperX1 = 4.4f, KeeperZ0 = 0.9f, KeeperZ1 = 3.4f, KeeperY0 = 0.9f, KeeperY1 = 2.0f;
        private const float SpawnDrop = 0.06f;   // the item is spawned this high over the board and settles on the counter
        // Bottles are spawned with their origin at the middle (not the base), so they sank into the drink board.
        // Extra lift = about half the bottle's height (sizes from the game report: water 0.36 m, wine 0.53 m).
        private static float ItemLift(string key)
        {
            switch (key)
            {
                case "crab cakes": return -0.03f;
                case "wine": case "coco wine": return 0.21f;
                case "water bottle": return 0.12f;
                case "honey beer": return 0.10f;
                default: return 0f;
            }
        }

        internal sealed class InnKeeperMarker : MonoBehaviour { internal string label; internal bool closed; }

        // the spawners of the bar's goods (InnShopLink registers their items with the shop area, see below)
        private static readonly List<ShopItemSpawner> _innSpawners = new List<ShopItemSpawner>();

        // builds the shop parts under the house root; returns a short note
        private static string InnShop()
        {
            try
            {
                _innSpawners.Clear();
                var goods = new List<KeyValuePair<string, Vector3>>();
                for (int i = 0; i < FoodSlots && i < InnFoodGoods.Length; i++) goods.Add(new KeyValuePair<string, Vector3>(InnFoodGoods[i], InnFoodSlotLocal(i)));
                for (int i = 0; i < DrinkSlots && i < InnDrinkGoods.Length; i++) goods.Add(new KeyValuePair<string, Vector3>(InnDrinkGoods[i], InnDrinkSlotLocal(i)));

                string missing = ""; int n = 0;
                foreach (KeyValuePair<string, Vector3> g in goods)
                {
                    Kind k = InKind(g.Key);
                    if (k == null) { missing += (missing.Length > 0 ? ", " : "") + g.Key; continue; }
                    _innSpawners.Add(SaleSlot(k, g.Key, g.Value + new Vector3(0f, SpawnDrop + ItemLift(g.Key), 0f), Quaternion.identity));
                    n++;
                }

                foreach (PlateGood g in _innPlates)
                    _innSpawners.Add(SaleSlot(InKind(g.key), g.key, g.pos + new Vector3(0f, SpawnDrop + ItemLift(g.key), 0f), Quaternion.Euler(0f, g.yaw, 0f)));

                var ab = new Bounds(); ab.SetMinMax(new Vector3(ShopAreaX0, ShopAreaY0, ShopAreaZ0), new Vector3(ShopAreaX1, ShopAreaY1, ShopAreaZ1));
                var kb = new Bounds(); kb.SetMinMax(new Vector3(KeeperX0, KeeperY0, KeeperZ0), new Vector3(KeeperX1, KeeperY1, KeeperZ1));
                ShopCounter("inn", "Inn shop", ab, kb, InnKeeperLocal, _innSpawners);
                AddNpc("innkeeper", "zw_merch_fa", InnKeeperLocal, -90f, true);   // looks west, at the guests

                return "; shop: " + n + " goods on the bar boards, " + _innPlates.Count + " on the tables" + (missing.Length > 0 ? " (NOT FOUND: " + missing + ")" : "");
            }
            catch (System.Exception e)
            {
                Plugin.Note("ERROR: the inn shop was not created: " + e);
                return "; shop: FAILED (" + e.Message + ")";
            }
        }

        // ---- shared by the inn's bar and the market hall

        // one sale slot at pos / rot (house frame). The game keeps an UNSOLD item kinematic (ItemRigidbody.FixedUpdate), so it stays
        // exactly where and how the slot is turned: it may hang or lie tilted; it gets its physics when it is bought.
        private static ShopItemSpawner SaleSlot(Kind k, string key, Vector3 pos, Quaternion rot)
        {
            var sp = new GameObject("shop slot " + key);
            sp.SetActive(false);
            sp.transform.SetParent(_root, false);
            sp.transform.localPosition = pos;
            sp.transform.localRotation = rot;
            sp.AddComponent<MeshFilter>();
            sp.AddComponent<MeshRenderer>().enabled = false;   // the spawner's Start wants a Renderer (it switches it off)
            var spawner = sp.AddComponent<ShopItemSpawner>();
            spawner.itemPrefab = k.src;
            spawner.availableAtNight = true;
            spawner.priceMult = 1f;
            sp.SetActive(true);
            _allSlots.RemoveAll(o => o == null);
            _allSlots.Add(spawner);
            return spawner;
        }

        // the shop area (unsold items carried out of it fly back) and the keeper's trigger, both in the house frame.
        // seller = the keeper's feet: the game opens the buy / sell window at the Shopkeeper's own position (BuyItemUI.ActivateUI).
        private static GameObject ShopCounter(string name, string label, Bounds areaBox, Bounds keeperBox, Vector3 seller, List<ShopItemSpawner> spawners)
        {
            var area = new GameObject(name + " shop area");
            area.transform.SetParent(_root, false);
            area.layer = 2;
            var ab = area.AddComponent<BoxCollider>();
            ab.isTrigger = true;
            ab.center = areaBox.center; ab.size = areaBox.size;
            area.AddComponent<Rigidbody>().isKinematic = true;   // ShopArea.Awake wants it
            var shopArea = area.AddComponent<ShopArea>();
            // null on a component added by code: without it AddToShop throws and no item ever gets its shopArea
            if (shopArea.itemsForSale == null) shopArea.itemsForSale = new List<ShipItem>();
            shopArea.openAtNight = true;                          // no keeper figure to hide at night

            var keeper = new GameObject(name + " keeper");
            keeper.transform.SetParent(_root, false);
            keeper.transform.localPosition = seller;
            keeper.layer = 2;
            keeper.AddComponent<InnKeeperMarker>().label = label;
            var kb = keeper.AddComponent<BoxCollider>();
            kb.isTrigger = true;
            kb.center = keeperBox.center - seller; kb.size = keeperBox.size;
            var krb = keeper.AddComponent<Rigidbody>();
            krb.isKinematic = true; krb.useGravity = false;
            var link = keeper.AddComponent<InnShopLink>();
            link.area = shopArea; link.spawners = spawners; link.label = label;
            return keeper;
        }

        // waits until the Cape Mercy port and a game region exist, then makes the Shopkeeper and wires it to the shop area
        internal sealed class InnShopLink : MonoBehaviour
        {
            internal ShopArea area;
            internal List<ShopItemSpawner> spawners;
            internal string label;
            private float _next;
            private bool _linked, _loggedReg;

            // Buying in the game = hold an UNSOLD item and right-click: ShipItem.OnAltActivate uses item.shopArea, which the game sets
            // only when the item's collider enters the area's trigger (AddToShop). If that physics event is missed, the click does
            // nothing, so every spawned item is registered here directly (user: "can't buy from the counter").
            private void RegisterItems()
            {
                FieldInfo shopAreaField = AccessTools.Field(typeof(ShipItem), "shopArea");
                FieldInfo itemField = AccessTools.Field(typeof(ShopItemSpawner), "item");
                if (shopAreaField == null || itemField == null) return;
                area.itemsForSale.RemoveAll(o => o == null);       // goods removed while the player was far
                foreach (ShopItemSpawner sp in spawners)
                {
                    if (sp == null) continue;
                    var it = itemField.GetValue(sp) as ShipItem;
                    if (it == null || it.sold) continue;
                    BackToSlot(it, spawners, label);
                    if (shopAreaField.GetValue(it) != null) continue;
                    it.AddToShop(area);
                    if (!_loggedReg) { _loggedReg = true; Plugin.Note(label + ": registered '" + it.name + "' with the shop area by code (the trigger had not)."); }
                }
            }

            private void Update()
            {
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 2f;
                if (_linked)
                {
                    if (area != null) RegisterItems();
                    return;
                }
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
                Plugin.Note(label + " linked: the Shopkeeper uses the Cape Mercy economy and the region " + region.name + ".");
                _linked = true;   // stays alive: RegisterItems keeps the shop's items registered
            }
        }
    }

    // log every purchase attempt at the inn bar and in the market hall (so the next test shows in the log whether the click arrived and what happened)
    // A closed stall (NpcHours) sells nothing: the game's click on an item calls the keeper directly, trigger or not.
    [HarmonyPatch(typeof(Shopkeeper), "TryToSellItem")]
    internal static class InnBuyLogPatch
    {
        // HarmonyX runs the other mods' prefixes even after ours returned false, and EconomyOverhaul sells in its prefix:
        // so ours goes first and also takes the item away (they do nothing without one).
        [HarmonyPriority(Priority.First)]
        static bool Prefix(Shopkeeper __instance, ref ShipItem item)
        {
            var mark = __instance != null ? __instance.GetComponent<TradeHouse.InnKeeperMarker>() : null;
            if (mark != null)
            {
                Plugin.Note(mark.label + ": buy attempt for '" + (item != null ? item.name : "?") + "'" + (mark.closed ? " (closed)." : "."));
                if (mark.closed)
                {
                    item = null;
                    NotificationUi.instance.ShowNotification("The stall is closed");
                    return false;
                }
            }
            return true;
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
