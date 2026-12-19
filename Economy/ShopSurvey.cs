using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // READ-ONLY survey of what the game sells and which items exist. It changes nothing in the game.
    //
    // Writes BepInEx\CapeMercy_shop_survey.txt with
    //   1. the whole item list (PrefabsDirectory): index, name, ShipItem class, base value (price), mass
    //   2. every ShopItemSpawner / Shopkeeper / ShopArea that is loaded right now, with ALL its fields
    //      (so the shop stock and prices are visible even though we do not know the field names in advance).
    // Island scenes load only when the player is near, so the shop part lists only the loaded islands.
    // It runs once at start and again every time the survey key is pressed (default F9): sail or walk to
    // another harbour, press F9, and the file is rewritten with the shops that are loaded there.
    internal static class ShopSurvey
    {
        private const BindingFlags AllInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] ShopTypeNames = { "ShopItemSpawner", "Shopkeeper", "ShopArea" };
        private const int MaxListItems = 40;

        internal static ConfigEntry<KeyCode> CfgKey;

        internal static void BindConfig(ConfigFile f)
        {
            CfgKey = f.Bind("Test", "ShopSurveyKey", KeyCode.F9,
                "This key writes BepInEx\\CapeMercy_shop_survey.txt: all items and the shops loaded near the player (read-only).");
        }

        internal static void Tick()
        {
            if (CfgKey != null && Input.GetKeyDown(CfgKey.Value))
            {
                Plugin.Note(SnowSurface.Describe());
                Run("key pressed");
            }
        }

        internal static void Run(string why)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Cape Mercy - shop and item survey (read-only)");
                sb.AppendLine("Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "   trigger: " + why);
                sb.AppendLine("Press the survey key (default F9) in another harbour to list the shops loaded there.");
                sb.AppendLine();

                Dictionary<GameObject, int> indexOf = new Dictionary<GameObject, int>();
                ItemList(sb, indexOf);
                Shops(sb, indexOf);

                string path = Path.Combine(Paths.BepInExRootPath, "CapeMercy_shop_survey.txt");
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
                Plugin.Note("Shop survey written: " + path);
            }
            catch (Exception e)
            {
                Plugin.Note("ERROR in the shop survey: " + e);
            }
        }

        // ------------------------------------------------------------ 1. the item list

        private static void ItemList(StringBuilder sb, Dictionary<GameObject, int> indexOf)
        {
            sb.AppendLine("== ITEM LIST (PrefabsDirectory.directory)");
            PrefabsDirectory pd = PrefabsDirectory.instance;
            GameObject[] dir = pd != null ? pd.directory : null;
            if (dir == null) { sb.AppendLine("  the item list is not ready"); sb.AppendLine(); return; }
            sb.AppendLine("  index | name | class | value | mass");
            for (int i = 0; i < dir.Length; i++)
            {
                GameObject go = dir[i];
                if (go == null) continue;
                if (!indexOf.ContainsKey(go)) indexOf[go] = i;
                ShipItem si = go.GetComponent<ShipItem>();
                string cls = si != null ? si.GetType().Name : "(no ShipItem)";
                string val = si != null ? si.value.ToString() : "-";
                string mass = si != null ? si.mass.ToString("0.##") : "-";
                sb.AppendLine("  " + i + " | " + go.name + " | " + cls + " | " + val + " | " + mass);
            }
            sb.AppendLine();
        }

        // ------------------------------------------------------------ 2. the shops

        private static void Shops(StringBuilder sb, Dictionary<GameObject, int> indexOf)
        {
            sb.AppendLine("== SHOPS LOADED NOW (every field of every shop component)");
            Assembly asm = typeof(ShipItem).Assembly;
            foreach (string typeName in ShopTypeNames)
            {
                Type t = asm.GetType(typeName);
                if (t == null) { sb.AppendLine("-- " + typeName + ": type not found in the game"); continue; }
                UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(t);
                int shown = 0;
                foreach (UnityEngine.Object o in all)
                {
                    Component c = o as Component;
                    if (c == null || !c.gameObject.scene.IsValid()) continue; // skip prefabs / assets
                    shown++;
                    sb.AppendLine();
                    sb.AppendLine("-- " + typeName + " #" + shown + "  scene '" + c.gameObject.scene.name + "'  active="
                        + c.gameObject.activeInHierarchy + "  path: " + PathOf(c.transform));
                    foreach (FieldInfo f in Fields(t))
                    {
                        object v;
                        try { v = f.GetValue(c); } catch (Exception e) { v = "<error " + e.GetType().Name + ">"; }
                        sb.AppendLine("     " + f.Name + " = " + Describe(v, indexOf, 0));
                    }
                }
                if (shown == 0) sb.AppendLine("-- " + typeName + ": none loaded right now");
            }
            sb.AppendLine();
        }

        private static List<FieldInfo> Fields(Type t)
        {
            List<FieldInfo> list = new List<FieldInfo>();
            for (Type x = t; x != null && x != typeof(MonoBehaviour) && x != typeof(Behaviour) && x != typeof(Component); x = x.BaseType)
                list.AddRange(x.GetFields(AllInstance | BindingFlags.DeclaredOnly));
            return list;
        }

        private static string PathOf(Transform tr)
        {
            string s = tr.name;
            int guard = 0;
            while (tr.parent != null && guard++ < 12) { tr = tr.parent; s = tr.name + "/" + s; }
            return s;
        }

        // Short text for any field value: numbers, names, item names with their directory index and price, lists.
        private static string Describe(object v, Dictionary<GameObject, int> indexOf, int depth)
        {
            if (v == null) return "null";
            Type t = v.GetType();
            if (t.IsPrimitive || t.IsEnum || v is string || v is decimal) return v.ToString();
            if (v is Vector3 || v is Vector2 || v is Quaternion || v is Color) return v.ToString();

            UnityEngine.Object uo = v as UnityEngine.Object;
            if (uo != null)
            {
                GameObject go = uo as GameObject;
                if (go == null && uo is Component) go = ((Component)uo).gameObject;
                string s = uo.name + " (" + t.Name + ")";
                if (go != null)
                {
                    int idx;
                    if (indexOf.TryGetValue(go, out idx)) s += " item[" + idx + "]";
                    ShipItem si = go.GetComponent<ShipItem>();
                    if (si != null) s += " value=" + si.value;
                }
                return s;
            }

            IEnumerable en = v as IEnumerable;
            if (en != null && depth < 2)
            {
                List<string> parts = new List<string>();
                int n = 0;
                foreach (object o in en)
                {
                    if (n++ >= MaxListItems) { parts.Add("..."); break; }
                    parts.Add(Describe(o, indexOf, depth + 1));
                }
                return "[" + n + "] { " + string.Join("; ", parts.ToArray()) + " }";
            }

            // a plain class or struct (for example one shop slot): print its own fields
            if (depth < 2 && !t.IsPrimitive)
            {
                List<string> parts = new List<string>();
                foreach (FieldInfo f in t.GetFields(AllInstance))
                {
                    object fv;
                    try { fv = f.GetValue(v); } catch { continue; }
                    parts.Add(f.Name + "=" + Describe(fv, indexOf, depth + 1));
                }
                if (parts.Count > 0) return t.Name + "{ " + string.Join(", ", parts.ToArray()) + " }";
            }
            return t.Name;
        }
    }
}
