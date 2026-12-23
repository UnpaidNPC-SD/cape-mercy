using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LampOilIsland
{
    // Figures must fade in the distance fog like the land around them. Two shaders that reach our figures were packed by other mods
    // WITHOUT the fog variants, so the figure stays a black dot in the fog (docs/fittings.md, "Fog"):
    //  - "Standard" in Realistic Skies' bundle (its rs_merchant_* figures: the template of Point Randy): GameStandard() replaces it;
    //  - "SailwindPlayerModel/PatternedBody" (patterned clothes of our NPCs): beyond the first haze the figure wears the game's own shader.
    internal sealed class NpcFog : MonoBehaviour
    {
        private const float Out = 0.03f, Back = 0.02f;   // share of fog on the figure: plain clothes above, patterns again below

        private Renderer[] _parts;
        private Material _near, _far;
        private bool _isFar;

        internal static void Add(GameObject body, IEnumerable<Renderer> parts, Material near, Material far)
        {
            var f = body.AddComponent<NpcFog>();
            f._parts = parts.ToArray(); f._near = near; f._far = far;
        }

        private void Update()
        {
            Camera cam = Camera.main;
            if (cam == null || _parts == null) return;
            float fog = Amount((cam.transform.position - transform.position).magnitude);
            bool far = fog > (_isFar ? Back : Out);
            if (far == _isFar) return;
            _isFar = far;
            foreach (Renderer r in _parts) if (r != null) r.sharedMaterial = far ? _far : _near;
        }

        private void OnDestroy()
        {
            if (_far != null) Destroy(_far);
        }

        // how much of a thing at this distance the fog hides now, 0..1
        private static float Amount(float metres)
        {
            if (!RenderSettings.fog) return 0f;
            float d = RenderSettings.fogDensity * metres;
            switch (RenderSettings.fogMode)
            {
                case FogMode.Linear: return Mathf.InverseLerp(RenderSettings.fogStartDistance, RenderSettings.fogEndDistance, metres);
                case FogMode.Exponential: return 1f - Mathf.Exp(-d);
                default: return 1f - Mathf.Exp(-d * d);
            }
        }

        // materials of the game itself that use its Standard shader
        private static readonly HashSet<string> GameMaterials = new HashSet<string>
        {
            "Mat_CratesAndBarrelsVol1_01", "brushed_steel", "dhow_medium_paint", "medi_small_paint", "buildings_A2_paint", "buildings_A_paint",
            "buildings_E_paint", "buildings_M_paint", "fishing_rod_paint", "furniture_paint", "food raw", "food cooked"
        };

        // The game's own Standard shader. Not Shader.Find: several shaders of that name are loaded (each mod's bundle can bring one), so it
        // is the one that most of the game's materials use. Null if none is loaded.
        internal static Shader GameStandard(out string found)
        {
            var best = Resources.FindObjectsOfTypeAll<Material>()
                .Where(m => m != null && m.shader != null && m.shader.name == "Standard" && GameMaterials.Contains(m.name))
                .GroupBy(m => m.shader)
                .Select(g => new { g.Key, Names = g.Select(m => m.name).Distinct().Count() })
                .OrderByDescending(g => g.Names).ToList();
            found = string.Join("/", best.Select(g => g.Names.ToString()).ToArray()) + " of " + GameMaterials.Count + " game materials";
            return best.Count == 0 ? null : best[0].Key;
        }
    }
}
