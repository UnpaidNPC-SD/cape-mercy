using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // No stars under a storm or thick snow clouds at Cape Mercy. The game fades the stars only by the sun, so they shine through the
    // gap between the horizon and the rim of the cloud deck, as if the sky were clear there. This lowers their alpha after the
    // game (and RealisticSkies, which draws its own stars, zodiacal light, planets and moon halo) has written it for the frame.
    [HarmonyPatch(typeof(Stars), "Update")]
    internal static class StarVeil
    {
        private const float FadeSeconds = 20f;
        private const float GreyFrom = 0.25f, GreyFull = 0.65f;       // CapeMercyClimateExperiment.SkyGrey

        /// <summary>0..1, eased: how much of the starlight is hidden now.</summary>
        internal static float Hidden { get; private set; }

        private sealed class Item { internal Renderer R; internal float Base, Written = float.NaN; }
        private static readonly List<Item> Items = new List<Item>();
        private static Renderer _gameStars;
        private static GameObject _modSky;
        private static bool _resolved, _touched;
        private static FieldInfo _fStars, _fPlanets, _fZodiac, _fHalo;

        private static float Target()
        {
            if (!GameState.playing || !CapeMercyEnv.PlayerInside()) return 0f;
            float k = Mathf.Max(CapeMercyClimateExperiment.StormNow, Mathf.InverseLerp(GreyFrom, GreyFull, CapeMercyClimateExperiment.SkyGrey));
            return k * (1f - CapeMercyAurora.ClearSky);
        }

        [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyAfter("com.kingcam16.realisticskies", "DogEggz.BetterStorm")]
        private static void Postfix(Renderer ___renderer)
        {
            try
            {
                Hidden = Mathf.MoveTowards(Hidden, Target(), Mathf.Max(0f, Time.deltaTime) / FadeSeconds);
                if (Hidden <= 0f && !_touched) return;
                Collect(___renderer);
                foreach (Item it in Items) Fade(it, 1f - Hidden);
                _touched = Hidden > 0f;                               // one last pass at 0 puts back what nobody rewrites
            }
            catch (Exception e) { Plugin.NoteOnce("ERROR hiding the stars: " + e); }
        }

        // Most of these are rewritten every frame, some only when a RealisticSkies option is on. An alpha that is not the one
        // written here last time is a fresh one; otherwise the remembered one is used, so nothing fades away for good.
        private static void Fade(Item it, float left)
        {
            if (it.R == null) return;
            Material m = it.R.material;
            if (!m.HasProperty("_Color")) return;
            Color c = m.color;
            if (!Mathf.Approximately(c.a, it.Written)) it.Base = c.a;
            c.a = it.Base * left;
            m.color = c;
            it.Written = m.color.a;
        }

        private static void Collect(Renderer gameStars)
        {
            Resolve();
            GameObject sky = Get(_fStars);
            if (Items.Count > 0 && gameStars == _gameStars && sky == _modSky) return;
            Items.Clear();
            _gameStars = gameStars; _modSky = sky;
            Add(gameStars);
            if (sky == null) return;
            Add(sky.GetComponent<MeshRenderer>());
            foreach (FieldInfo f in new[] { _fZodiac, _fHalo })
            {
                GameObject o = Get(f);
                if (o != null) Add(o.GetComponent<MeshRenderer>());
            }
            GameObject planets = Get(_fPlanets);
            if (planets != null)
                foreach (MeshRenderer r in planets.GetComponentsInChildren<MeshRenderer>(true)) Add(r);
            Plugin.Note("Star veil: " + Items.Count + " sky objects (RealisticSkies found).");
        }

        private static void Add(Renderer r)
        {
            if (r != null && !Items.Exists(x => x.R == r)) Items.Add(new Item { R = r });
        }

        private static GameObject Get(FieldInfo f) { return f != null && f.IsStatic ? f.GetValue(null) as GameObject : null; }

        // RealisticSkies is reached by name (no reference); without it only the game's own stars are faded.
        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.kingcam16.realisticskies")) return;
            Type sky = AccessTools.TypeByName("RealisticSkies.SkyboxManager"), moon = AccessTools.TypeByName("RealisticSkies.MoonPatch");
            if (sky != null) { _fStars = AccessTools.Field(sky, "starSkybox"); _fPlanets = AccessTools.Field(sky, "eclipticSkybox"); }
            if (moon != null) { _fZodiac = AccessTools.Field(moon, "Zodiac"); _fHalo = AccessTools.Field(moon, "moonHalo"); }
        }
    }
}
