using UnityEngine;

namespace LampOilIsland
{
    // The guest room's "rest until morning" sign, on the hall side of guest room door 2. The mod builds it itself, with the measures of
    // the game's own inn scroll. Only the parts' looks come from the game (parchment mesh, two materials, font): they are also used by the
    // menus of the game's main scene, so they are always loaded and no vanilla inn has to be. The game's own Tavern component does the
    // rest: price in the region's crown, payment, day log, sleeping until morning (Tavern.ClickSleepButton -> Sleep.FallAsleep).
    internal static partial class TradeHouse
    {
        private const float SignRawPrice = 75f;   // the game's usual inn price; shown = raw x the save's crown rate - reputation discount
        private const float SignHeight = 1.45f;   // the scroll's origin over the floor

        // returns a note for the build log
        private static string InnTavern(Transform island, float x, float z, Quaternion rot, float floor)
        {
            Mesh parchment = LoadedAsset<Mesh>("mission_list_UI_bg");
            Material paper = LoadedAsset<Material>("UI parchment");
            Material button = LoadedAsset<Material>("ui background 3 (button)");
            Font font = LoadedAsset<Font>("IMMORTAL");

            var root = new GameObject("Cape Mercy inn rest sign");
            root.SetActive(false);   // nothing wakes up before it is complete
            root.transform.SetParent(island, false);
            root.transform.localPosition = new Vector3(x, floor, z);
            root.transform.localRotation = rot;   // the house's own axes: x along the house, z to the front

            // the guest wall is at x = GuestX; door 2 is at z 1..2; the scroll faces the hall (+x)
            var menu = new GameObject("menu").transform;
            menu.SetParent(root.transform, false);
            menu.localPosition = new Vector3((float)InnPlan.GuestX + 0.12f, SignHeight, 1.5f);
            menu.localRotation = Quaternion.Euler(0f, 90f, 0f);
            menu.localScale = Vector3.one * 0.66f;

            var bg = new GameObject("parchment");
            bg.transform.SetParent(menu, false);
            bg.transform.localPosition = new Vector3(0.0953f, -0.122f, 0.5669f);
            bg.transform.localScale = new Vector3(1.76611f, 2.54751f, 3.84432f);
            bg.AddComponent<MeshFilter>().sharedMesh = parchment;
            bg.AddComponent<MeshRenderer>().sharedMaterial = paper;

            SignText(menu, font, "Rent a room until\nnext morning for\n\n\nFood and drink is\nincluded in the price.",
                     new Vector3(0.05f, 0.35f, 0.636f), new Vector3(0.01053f, 0.01197f, 0.01197f), TextAnchor.UpperCenter, 1f, FontStyle.Normal);
            TextMesh price = SignText(menu, font, "", new Vector3(0.05f, 0.146f, 0.636f), new Vector3(0.01096f, 0.0137f, 0.01245f),
                                      TextAnchor.UpperCenter, 1f, FontStyle.Bold);
            SignText(menu, font, "rest until\nmorning", new Vector3(0.06f, -0.3795f, 0.643f), new Vector3(0.01174f, 0.01305f, 0.01305f),
                     TextAnchor.MiddleCenter, 0.79f, FontStyle.Bold);

            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Quad);
            b.name = "rest button";
            UnityEngine.Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(menu, false);
            b.transform.localPosition = new Vector3(0.06f, -0.3795f, 0.643f);
            b.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            b.transform.localScale = new Vector3(0.67394f, 0.19735f, 0.72138f);
            if (button != null) b.GetComponent<MeshRenderer>().sharedMaterial = button;
            b.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, 0.01f);

            // the sign shows while the player is in the guest hall
            var zone = new GameObject("inn trigger") { layer = 2 };   // Ignore Raycast, like the game's
            zone.transform.SetParent(root.transform, false);
            float x0 = (float)InnPlan.GuestX, x1 = (float)InnPlan.KitchenX, half = (float)InnPlan.Wd / 2f;
            zone.transform.localPosition = new Vector3((x0 + x1) / 2f, 1.5f, 0f);
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(x1 - x0, 3.4f, 2f * half);
            zone.AddComponent<Rigidbody>().isKinematic = true;

            Tavern t = zone.AddComponent<Tavern>();
            t.rawPrice = SignRawPrice;
            t.region = PortRegion.medi;
            t.roomUI = menu.gameObject;
            t.text = price;
            b.AddComponent<GPButtonTavernSleep>().tavern = t;
            root.SetActive(true);

            string missing = (parchment == null ? " parchment mesh" : "") + (paper == null ? " parchment material" : "")
                             + (button == null ? " button material" : "") + (font == null ? " font" : "");
            float rate = CurrencyMarket.instance != null && CurrencyMarket.instance.currentPrices != null && CurrencyMarket.instance.currentPrices.Length > 2
                         ? CurrencyMarket.instance.currentPrices[2] : -1f;
            return "inn sign: built at guest room door 2, raw price " + SignRawPrice.ToString("F0") + ", crown rate " + rate.ToString("F3")
                   + (missing == "" ? "" : "; ERROR: not found in the game:" + missing);
        }

        private static TextMesh SignText(Transform menu, Font font, string text, Vector3 pos, Vector3 scale, TextAnchor anchor, float lineSpacing, FontStyle style)
        {
            var go = new GameObject("text");
            go.transform.SetParent(menu, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            go.transform.localScale = scale;
            var tm = go.AddComponent<TextMesh>();
            if (font != null)
            {
                tm.font = font;
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            tm.fontSize = 60;
            tm.characterSize = 1f;
            tm.lineSpacing = lineSpacing;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = style;
            tm.color = Color.black;
            tm.text = text;
            return tm;
        }

        // an asset the game has in memory, by its name
        private static T LoadedAsset<T>(string name) where T : UnityEngine.Object
        {
            foreach (T a in Resources.FindObjectsOfTypeAll<T>()) if (a != null && a.name == name) return a;
            return null;
        }
    }
}
