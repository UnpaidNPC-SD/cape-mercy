using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using PsychoticLab;
using UnityEngine;

namespace LampOilIsland
{
    // The looks of our NPCs, put together by the user in the Character screen of the mod "Sailwind Player Model" and copied here in
    // that mod's own words (BepInEx/config/com.diamondminer99.playermodel.outfits.txt). They are built from the game's own parts, so
    // that mod is not needed; only the woven patterns (stripes, chevrons) are drawn by its shader, and without it stay one colour.
    // Changed by the user's wish: only the fish worker wears gloves (gloves=1 is the bare hand).
    // A number = the n-th part of its list; one more than the game has = our Inuit piece (as InuitWearable offers it).
    internal static class NpcLooks
    {
        private static readonly Dictionary<string, string> Looks = new Dictionary<string, string>
        {
            { "innkeeper",   // the user's "Innkeeper"
                "gender=2;head=1;hair=33;eyebrow=5;facialhair=18;headgear=0;torso=10;hips=15;legs=21;hood=0;face=0;back=0;shoulders=0;elbows=0;" +
                "knees=0;belt=1;gloves=1;c_skin=1;c_hair=9;c_primary=5;c_secondary=5;c_leather=6;c_metal=1;stubble=2;facialhair_none=1;" +
                "torso.c_secondary=721E23;hips.c_primary=CCB284;hips.c_secondary=CCB284;hips.c_leather=9E724C;legs.c_primary=721E23;" +
                "legs.c_secondary=CCB284;legs.c_leather=9E724C;c_secondary_pat=stripes,128,DBB497;torso.c_secondary_pat=stripes,128,000000;" +
                "legs.c_secondary_pat=none,128,DBB497" },
            { "trader",   // the user's "Harbormaster"
                "gender=1;head=5;hair=19;eyebrow=4;facialhair=1;headgear=0;torso=30;hips=5;legs=21;hood=9;face=0;back=15;shoulders=0;elbows=0;" +
                "knees=0;belt=0;gloves=1;c_skin=2;c_hair=11;c_primary=5;c_secondary=5;c_leather=6;c_metal=1;stubble=2;facialhair_none=1;" +
                "torso.c_primary=EAE5D8;torso.c_secondary=473323;torso.c_leather=9E724C;hips.c_primary=A8845B;hips.c_secondary=725138;" +
                "hips.c_leather=9E724C;legs.c_primary=725138;legs.c_secondary=A8845B;legs.c_leather=9E724C;hood.c_primary=FFFFFF;" +
                "hood.c_leather=BDB2A8;hood.c_metal=BABABA;gloves.c_primary=CCB284;gloves.c_leather=9E724C;c_secondary_pat=stripes,128,DBB497;" +
                "torso.c_secondary_pat=none,128,000000;hips.c_secondary_pat=none,128,DBB497;legs.c_secondary_pat=none,128,DBB497;" +
                "hood.c_primary_pat=none,128,DBD3CD;hood.c_secondary_pat=none,128,DBB497;gloves.c_secondary_pat=none,128,DBB497" },
            { "fish worker",   // the user's "Fisher"
                "gender=1;head=5;hair=19;eyebrow=4;facialhair=10;headgear=0;torso=30;hips=30;legs=21;hood=14;face=0;back=0;shoulders=0;elbows=0;" +
                "knees=0;belt=12;gloves=19;c_skin=1;c_hair=6;c_primary=5;c_secondary=5;c_leather=6;c_metal=1;stubble=2;facialhair_none=1;" +
                "torso.c_primary=725138;torso.c_secondary=A8845B;torso.c_leather=9E724C;hips.c_primary=A8845B;hips.c_secondary=725138;" +
                "hips.c_leather=9E724C;legs.c_primary=725138;legs.c_secondary=A8845B;legs.c_leather=9E724C;hood.c_primary=725138;" +
                "hood.c_leather=7A3828;hood.c_metal=BABABA;gloves.c_primary=CCB284;gloves.c_leather=9E724C;c_secondary_pat=stripes,128,DBB497;" +
                "torso.c_secondary_pat=none,128,000000;hips.c_secondary_pat=none,128,DBB497;legs.c_secondary_pat=none,128,DBB497;" +
                "hood.c_primary_pat=none,128,DBD3CD;hood.c_secondary_pat=none,128,DBB497;gloves.c_secondary_pat=none,128,DBB497" },
            { "market fish",   // the user's "Fish-Merch"
                "gender=2;head=5;hair=21;eyebrow=5;facialhair=10;headgear=0;torso=31;hips=30;legs=21;hood=0;face=0;back=0;shoulders=0;elbows=0;" +
                "knees=0;belt=0;gloves=1;c_skin=3;c_hair=2;c_primary=5;c_secondary=5;c_leather=6;c_metal=1;stubble=2;facialhair_none=1;" +
                "torso.c_primary=CCB284;torso.c_secondary=725138;torso.c_leather=9E724C;torso.c_metal=C6CCD1;hips.c_primary=A8845B;" +
                "hips.c_secondary=CCB284;hips.c_leather=473021;hips.c_metal=C6CCD1;legs.c_primary=725138;legs.c_secondary=B64582;" +
                "legs.c_leather=9E724C;legs.c_metal=C6CCD1;hood.c_primary=CCB284;hood.c_leather=7A3828;hood.c_metal=BABABA;gloves.c_primary=CCB284;" +
                "gloves.c_leather=9E724C;c_secondary_pat=stripes,128,DBB497;torso.c_secondary_pat=chevron,0,E56F98;" +
                "hips.c_secondary_pat=none,128,DBB497;legs.c_secondary_pat=none,128,DBB497;hood.c_primary_pat=none,128,DBD3CD;" +
                "gloves.c_secondary_pat=none,128,DBB497" },
            { "market tools",   // the user's "Middle-Merch"
                "gender=1;head=7;hair=27;eyebrow=5;facialhair=10;headgear=0;torso=8;hips=5;legs=20;hood=0;face=0;back=0;shoulders=0;elbows=0;" +
                "knees=0;belt=0;gloves=1;c_skin=1;c_hair=7;c_primary=5;c_secondary=5;c_leather=6;c_metal=1;stubble=2;facialhair_none=1;" +
                "torso.c_primary=A8845B;torso.c_secondary=721E23;torso.c_leather=9E724C;torso.c_metal=C6CCD1;hips.c_primary=A8845B;" +
                "hips.c_secondary=CCB284;hips.c_leather=473021;hips.c_metal=C6CCD1;legs.c_primary=EAE5D8;legs.c_secondary=473323;" +
                "legs.c_leather=6B4933;legs.c_metal=C6CCD1;hood.c_primary=CCB284;hood.c_leather=7A3828;hood.c_metal=BABABA;gloves.c_primary=CCB284;" +
                "gloves.c_leather=9E724C;c_secondary_pat=stripes,128,DBB497;torso.c_secondary_pat=none,128,000000;" +
                "hips.c_secondary_pat=none,128,DBB497;legs.c_secondary_pat=none,128,DBB497;hood.c_primary_pat=none,128,DBD3CD;" +
                "gloves.c_secondary_pat=none,128,DBB497" },
            { "market light",   // the user's "Item-Merch"
                "gender=1;head=5;hair=23;eyebrow=4;facialhair=10;headgear=0;torso=31;hips=30;legs=21;hood=0;face=0;back=0;shoulders=0;elbows=0;" +
                "knees=0;belt=0;gloves=1;c_skin=1;c_hair=9;c_primary=5;c_secondary=5;c_leather=6;c_metal=1;stubble=2;facialhair_none=1;" +
                "torso.c_primary=A8845B;torso.c_secondary=721E23;torso.c_leather=9E724C;torso.c_metal=C6CCD1;hips.c_primary=A8845B;" +
                "hips.c_secondary=CCB284;hips.c_leather=473021;hips.c_metal=C6CCD1;legs.c_primary=EAE5D8;legs.c_secondary=473323;" +
                "legs.c_leather=6B4933;legs.c_metal=C6CCD1;hood.c_primary=CCB284;hood.c_leather=7A3828;hood.c_metal=BABABA;gloves.c_primary=CCB284;" +
                "gloves.c_leather=9E724C;c_secondary_pat=stripes,128,DBB497;torso.c_secondary_pat=none,128,000000;" +
                "hips.c_secondary_pat=none,128,DBB497;legs.c_secondary_pat=none,128,DBB497;hood.c_primary_pat=none,128,DBD3CD;" +
                "gloves.c_secondary_pat=none,128,DBB497" },
            { "snowman hat",   // the user's "Snowman Hat": only the hat, no body (Landmarks/Snowman.cs)
                "gender=1;head=0;hair=0;eyebrow=0;facialhair=0;headgear=9;torso=0;hips=0;legs=0;hood=0;face=0;back=0;shoulders=0;elbows=0;" +
                "knees=0;belt=0;gloves=0;c_skin=2;c_hair=2;c_primary=6;c_secondary=5;c_leather=6;c_metal=1;facialhair_none=1;" +
                "c_secondary_pat=stripes,128,DBB497" },
        };

        // part groups of the game's modular character; {0} = Male or Female
        private static readonly Dictionary<string, string[]> Groups = new Dictionary<string, string[]>
        {
            { "head", new[] { "{0}_Head_All_Elements" } }, { "eyebrow", new[] { "{0}_01_Eyebrows" } }, { "facialhair", new[] { "Male_02_FacialHair" } },
            { "hair", new[] { "All_01_Hair" } }, { "headgear", new[] { "HeadCoverings_Base_Hair" } }, { "hood", new[] { "HeadCoverings_No_Hair" } },
            { "face", new[] { "HeadCoverings_No_FacialHair" } }, { "torso", new[] { "{0}_03_Torso" } }, { "hips", new[] { "{0}_10_Hips" } },
            { "legs", new[] { "{0}_11_Leg_Right", "{0}_12_Leg_Left" } }, { "gloves", new[] { "{0}_08_Hand_Right", "{0}_09_Hand_Left" } },
            { "back", new[] { "All_04_Back_Attachment" } }, { "belt", new[] { "All_09_Hips_Attachment" } },
            { "shoulders", new[] { "All_05_Shoulder_Attachment_Right", "All_06_Shoulder_Attachment_Left" } },
            { "elbows", new[] { "All_07_Elbow_Attachment_Right", "All_08_Elbow_Attachment_Left" } },
            { "knees", new[] { "All_10_Knee_Attachement_Right", "All_11_Knee_Attachement_Left" } }
        };
        private static readonly string[] Arms = { "{0}_04_Arm_Upper_Right", "{0}_05_Arm_Upper_Left", "{0}_06_Arm_Lower_Right", "{0}_07_Arm_Lower_Left" };

        // our own pieces, for the numbers after the game's last one
        private static readonly Dictionary<string, OPart[]> Inuit = new Dictionary<string, OPart[]>
        {
            { "hood", new[] { OPart.Hood } }, { "torso", new[] { OPart.Coat, OPart.SleeveR, OPart.SleeveL } }, { "hips", new[] { OPart.Trousers } },
            { "legs", new[] { OPart.BootR, OPart.BootL } }, { "gloves", new[] { OPart.MittenR, OPart.MittenL } }
        };

        // that mod's numbered colours, 1 = the first
        private static readonly Dictionary<string, string[]> Palette = new Dictionary<string, string[]>
        {
            { "c_skin", new[] { ".96 .84 .74", "1 .8 .68", ".9 .72 .58", ".8 .62 .46", ".72 .55 .4", ".58 .4 .28", ".42 .28 .18", ".28 .18 .12" } },
            { "c_hair", new[] { ".1 .09 .08", ".22 .15 .1", ".36 .24 .15", ".45 .28 .16", ".52 .24 .14", ".62 .22 .12", ".75 .4 .18", ".8 .65 .4", ".89 .78 .55", ".9 .86 .75", ".58 .58 .58", ".88 .88 .86" } },
            { "cloth", new[] { ".92 .9 .85", ".9 .84 .68", ".8 .7 .52", ".66 .52 .36", ".45 .32 .22", ".28 .2 .14", ".7 .18 .16", ".45 .12 .14", ".85 .45 .15", ".8 .65 .2", ".25 .5 .25", ".4 .42 .22", ".18 .48 .48", ".49 .7 .83", ".25 .42 .7", ".14 .2 .36", ".42 .25 .5", ".55 .55 .55", ".25 .25 .27", ".1 .1 .11" } },
            { "c_leather", new[] { ".62 .45 .3", ".42 .29 .2", ".28 .19 .13", ".48 .22 .16", ".12 .11 .1", ".4 .38 .36", ".36 .36 .24" } },
            { "c_metal", new[] { ".63 .62 .56", ".45 .46 .48", ".6 .42 .25", ".72 .58 .28", ".85 .68 .25", ".78 .8 .82", ".2 .2 .22" } }
        };
        private static readonly string[] Painted = { "c_primary", "c_secondary", "c_leather", "c_metal" };

        internal static bool Has(string label) { return Looks.ContainsKey(label); }

        // True if the number of a slot means our Inuit coat: thick sleeves need more room
        internal static bool ThickSleeves(string label) { return Num(Read(label), "torso") > 29; }

        // one of the game's figures that still carries every part (the "port dudes" of the ocean scene, always loaded); a switched-off one
        // first: it stands as it was made, not in the middle of a breath
        internal static GameObject Source()
        {
            return Resources.FindObjectsOfTypeAll<CharacterCustomizer>()
                .Where(c => c.name.StartsWith("Modular NPC", StringComparison.Ordinal) && c.gameObject.scene.IsValid() && Material(c) != null)
                .Where(c => { float s = c.transform.lossyScale.y; return s > 0.9f && s < 1.1f && Full(c.transform); })
                .OrderBy(c => c.gameObject.activeInHierarchy ? 1 : 0).Select(c => c.gameObject).FirstOrDefault();
        }

        private static bool Full(Transform body)
        {
            Transform m = Find(body, "Male_03_Torso"), f = Find(body, "Female_03_Torso");
            return m != null && f != null && m.childCount == 29 && f.childCount == 29 && Straight(body, "_L") && Straight(body, "_R");
        }

        // some of them sit in a tavern or stand with a foot forward
        private static bool Straight(Transform body, string side)
        {
            Transform hip = Find(body, "UpperLeg" + side), ankle = Find(body, "Ankle" + side);
            return hip != null && ankle != null && body.InverseTransformDirection((hip.position - ankle.position).normalized).y > 0.99f;
        }

        private static Material Material(CharacterCustomizer c)
        {
            if (c.mat != null) return c.mat;
            SkinnedMeshRenderer r = c.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x => x.sharedMaterial != null && x.name.StartsWith("Chr_", StringComparison.Ordinal));
            return r == null ? null : r.sharedMaterial;
        }

        // body = a copy of Source(), arms already lowered. Returns what was done, for the log.
        internal static string Dress(Transform body, string label)
        {
            Dictionary<string, string> look = Read(label);
            CharacterCustomizer c = body.GetComponent<CharacterCustomizer>();
            string sex = Num(look, "gender") == 2 ? "Female" : "Male";
            var worn = new Dictionary<GameObject, string>();   // part -> its row (the colours go by rows)
            var right = new HashSet<GameObject>();   // by the group: the game's leg parts are named the wrong way round
            string missing = "";
            var mat = new Material(Material(c)) { name = "cape mercy npc " + label };
            bool hood = Num(look, "hood") > 0;
            bool coat = false;

            foreach (KeyValuePair<string, string[]> g in Groups)
            {
                int n = Num(look, g.Key);
                if (n <= 0 || g.Key == "facialhair" && (sex == "Female" || Num(look, "face") > 0) || hood && (g.Key == "hair" || g.Key == "headgear")) continue;
                List<GameObject> first = Parts(body, g.Value[0], sex);
                if (n > first.Count && Inuit.ContainsKey(g.Key))
                {
                    if (g.Key == "torso") coat = true;
                    IEnumerable<OPart> pieces = Inuit[g.Key];
                    if (g.Key == "torso" && n > first.Count + 1) pieces = pieces.Concat(new[] { OPart.HoodDown });   // the second coat: hood pushed back
                    foreach (OPart p in pieces)
                    {
                        string bones;
                        SkinnedMeshRenderer r = InuitOutfit.Hang(body, "Chr_CapeMercy_Inuit_" + p, t => t.part == p, InuitWearable.Cell, mat, out bones);
                        if (r == null) missing += " " + p + " (bones" + bones + ")"; else { worn[r.gameObject] = g.Key; if (p.ToString().EndsWith("R", StringComparison.Ordinal)) right.Add(r.gameObject); }
                    }
                    continue;
                }
                foreach (string name in g.Value)
                {
                    List<GameObject> l = Parts(body, name, sex);
                    if (l.Count == 0) missing += " " + g.Key; else { GameObject part = l[(n - 1) % l.Count]; worn[part] = g.Key; if (name.EndsWith("Right", StringComparison.Ordinal)) right.Add(part); }
                }
            }
            if (coat && Num(look, "gloves") <= Parts(body, Groups["gloves"][0], sex).Count)   // no long mitten: the bare forearm (the first) fills the sleeve
                foreach (string name in Arms.Skip(2))
                {
                    List<GameObject> l = Parts(body, name, sex);
                    if (l.Count == 0) missing += " forearm"; else { worn[l[0]] = "torso"; if (name.EndsWith("Right", StringComparison.Ordinal)) right.Add(l[0]); }
                }
            if (!coat && Num(look, "torso") > 0)   // the arms go with the torso, by its number, counted round
                foreach (string name in Arms)
                {
                    List<GameObject> l = Parts(body, name, sex);
                    if (l.Count == 0) missing += " arm"; else { GameObject part = l[(Num(look, "torso") - 1) % l.Count]; worn[part] = "torso"; if (name.EndsWith("Right", StringComparison.Ordinal)) right.Add(part); }
                }

            // colours for the whole figure, then those of single rows
            var whole = new MaterialPropertyBlock();
            Color skin, hair;
            if (Colour(look, "", "c_skin", out skin)) { Put(mat, "_Color_Skin", skin); Put(mat, "_Color_Scar", new Color(skin.r * 0.95f, skin.g * 0.72f, skin.b * 0.66f)); }
            else skin = mat.HasProperty("_Color_Skin") ? mat.GetColor("_Color_Skin") : Color.white;
            if (Colour(look, "", "c_hair", out hair))
            {
                Put(mat, "_Color_Hair", hair);
                int shaved = Num(look, "stubble");
                Color stubble = Color.Lerp(hair, skin, 0.5f);
                Put(mat, "_Color_Stubble", shaved >= 2 ? skin : shaved == 1 ? Color.Lerp(stubble, skin, 0.6f) : stubble);
            }
            Color col;
            foreach (string k in Painted) if (Colour(look, "", k, out col)) Paint(k, col, (n, v) => Put(mat, n, v));

            foreach (SkinnedMeshRenderer r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string row;
                if (!worn.TryGetValue(r.gameObject, out row)) { UnityEngine.Object.DestroyImmediate(r.gameObject); continue; }
                r.sharedMaterial = mat;
                r.enabled = true;
                for (Transform t = r.transform; t != null && t != body; t = t.parent) t.gameObject.SetActive(true);
                bool any = false;
                whole.Clear();
                foreach (string k in Painted)
                    if (Colour(look, row + ".", k, out col)) { any = true; Paint(k, col, (n, v) => { if (mat.HasProperty(n)) whole.SetColor(n, new Color(v.r, v.g, v.b, mat.GetColor(n).a)); }); }
                r.SetPropertyBlock(any ? whole : null);
            }
            var plain = new Material(mat);   // same colours in the game's shader: the pattern shader has no fog
            string pat = Patterns(c, worn, right, mat, Looks[label], sex == "Female");
            if (mat.shader != plain.shader)
            {
                NpcFog.Add(body.gameObject, worn.Keys.Select(g => (Renderer)g.GetComponent<SkinnedMeshRenderer>()).Where(r => r != null), mat, plain);
                pat += ", in fog " + plain.shader.name;
            }
            else UnityEngine.Object.Destroy(plain);
            return "own look: " + worn.Count + " parts" + (missing.Length > 0 ? ", MISSING:" + missing : "") + ", patterns: " + pat;
        }

        // The patterns are that mod's work: it gets the figure as if it were one of its own bodies (part lists, material, look).
        private static string Patterns(CharacterCustomizer c, Dictionary<GameObject, string> worn, HashSet<GameObject> rights, Material mat, string look, bool female)
        {
            if (!Chainloader.PluginInfos.ContainsKey(InuitWearable.PlayerModelGuid)) return "none (no Player Model mod)";
            try
            {
                Type type = AccessTools.TypeByName("SailwindPlayerModel.PlayerAppearance");
                MethodInfo read = AccessTools.Method(type, "Deserialize", new[] { typeof(string) }), shade = AccessTools.Method(type, "ApplyPatternShader"),
                    paint = AccessTools.Method(type, "ApplyPartColors");
                if (read == null || shade == null || paint == null) return "none (this version of the Player Model mod is not known)";
                Func<string, Func<GameObject, bool>, List<GameObject>> of = (row, want) => worn.Where(w => w.Value == row && want(w.Key)).Select(w => w.Key).ToList();
                Func<GameObject, bool> all = g => true;
                Func<GameObject, string, bool> has = (g, s) => g.name.IndexOf(s, StringComparison.Ordinal) >= 0;
                Func<GameObject, bool> right = rights.Contains;
                Func<GameObject, bool> arm = g => has(g, "Arm") || has(g, "Sleeve");
                var none = new List<GameObject>();
                var o = new CharacterObjectGroups
                {
                    headAllElements = of("head", all), headNoElements = none, eyebrow = of("eyebrow", all), facialHair = of("facialhair", all),
                    torso = of("torso", g => !arm(g)),
                    arm_Upper_Right = of("torso", g => arm(g) && !has(g, "Lower") && right(g)), arm_Upper_Left = of("torso", g => arm(g) && !has(g, "Lower") && !right(g)),
                    arm_Lower_Right = of("torso", g => has(g, "ArmLower") && right(g)), arm_Lower_Left = of("torso", g => has(g, "ArmLower") && !right(g)),
                    hand_Right = of("gloves", right), hand_Left = of("gloves", g => !right(g)), hips = of("hips", all),
                    leg_Right = of("legs", right), leg_Left = of("legs", g => !right(g))
                };
                c.isFemale = female;
                c.male = o; c.female = o;
                c.allGender = new CharacterObjectListsAllGender
                {
                    all_Hair = of("hair", all), all_Head_Attachment = none, headCoverings_Base_Hair = of("headgear", all), headCoverings_No_FacialHair = of("face", all),
                    headCoverings_No_Hair = of("hood", all), chest_Attachment = none, back_Attachment = of("back", all),
                    shoulder_Attachment_Right = of("shoulders", right), shoulder_Attachment_Left = of("shoulders", g => !right(g)),
                    elbow_Attachment_Right = of("elbows", right), elbow_Attachment_Left = of("elbows", g => !right(g)), hips_Attachment = of("belt", all),
                    knee_Attachement_Right = of("knees", right), knee_Attachement_Left = of("knees", g => !right(g)), elf_Ear = none
                };
                c.enabledObjects = worn.Keys.ToList();
                c.mat = mat;
                object its = read.Invoke(null, new object[] { look });
                shade.Invoke(its, new object[] { c, mat, new Material(mat) });
                paint.Invoke(its, new object[] { c });
                return "by the Player Model mod (" + mat.shader.name + ")";
            }
            catch (Exception e) { return "FAILED (" + (e.InnerException ?? e).Message + ")"; }
        }

        private static void Paint(string slot, Color v, Action<string, Color> put)
        {
            Func<float, Color> k = f => new Color(Mathf.Clamp01(v.r * f), Mathf.Clamp01(v.g * f), Mathf.Clamp01(v.b * f));
            if (slot == "c_primary") put("_Color_Primary", v);
            else if (slot == "c_secondary") put("_Color_Secondary", v);
            else if (slot == "c_leather") { put("_Color_Leather_Primary", v); put("_Color_Leather_Secondary", k(1.2f)); }
            else { put("_Color_Metal_Primary", v); put("_Color_Metal_Secondary", k(0.8f)); put("_Color_Metal_Dark", k(0.45f)); }
        }

        private static void Put(Material m, string name, Color v)
        {
            if (m.HasProperty(name)) m.SetColor(name, new Color(v.r, v.g, v.b, m.GetColor(name).a));
        }

        // row = "" for the whole figure (a palette number, or free: key_rgb), "torso." etc. for one row (free only)
        private static bool Colour(Dictionary<string, string> look, string row, string key, out Color c)
        {
            c = Color.white;
            string hex;
            if (look.TryGetValue(row + key + (row.Length == 0 ? "_rgb" : ""), out hex)) return ColorUtility.TryParseHtmlString("#" + hex, out c);
            if (row.Length > 0) return false;
            int n = Num(look, key);
            string[] p = Palette[key == "c_primary" || key == "c_secondary" ? "cloth" : key];
            if (n < 1 || n > p.Length) return false;
            float[] v = p[n - 1].Split(' ').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            c = new Color(v[0], v[1], v[2]);
            return true;
        }

        private static Dictionary<string, string> Read(string label)
        {
            var d = new Dictionary<string, string>();
            foreach (string p in Looks[label].Split(';')) { int i = p.IndexOf('='); if (i > 0) d[p.Substring(0, i)] = p.Substring(i + 1); }
            return d;
        }

        private static int Num(Dictionary<string, string> look, string key)
        {
            string s; int n;
            return look.TryGetValue(key, out s) && int.TryParse(s, out n) ? n : 0;
        }

        private static List<GameObject> Parts(Transform body, string group, string sex)
        {
            var l = new List<GameObject>();
            Transform g = Find(body, string.Format(group, sex));
            if (g == null) return l;
            foreach (Transform t in g)
            {
                SkinnedMeshRenderer r = t.GetComponent<SkinnedMeshRenderer>();
                if (r != null && r.sharedMesh != null && r.sharedMesh.vertexCount > 0) l.Add(t.gameObject);
            }
            return l;
        }

        private static Transform Find(Transform body, string name) { return body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name); }
    }
}
