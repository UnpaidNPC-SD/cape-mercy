using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // The inn's coat pegs: two of the Inuit parkas hung by a thong, a pair of mukluks on the floor under them. x 0 = the board's middle,
    // y 0 = the floor, z 0 = the wall (+z into the room). The board and its pegs: InnDecorModels.CoatPegs. No Unity types
    // (tools/OutfitPreview "pegs" draws it).
    internal static partial class InuitOutfitGeom
    {
        internal const float PegY = 1.80f, PegX = 0.28f, PegOut = 0.215f;     // the board's middle; the two pegs at +-PegX; where the thong sits on a peg

        internal static List<OTri> BuildPegs()
        {
            _worn = Build(); _out = new List<OTri>(); _t = new List<OTri>(); _seed = 53; _part = OPart.Coat;
            HangCoat(new O3(-PegX, PegY + 0.03f, PegOut), 0f, 0.92f, 1.5f, null, true);
            HangCoat(new O3(PegX, PegY + 0.03f, PegOut), 0f, 0.88f, -2f, new[] { Hide, Seal, Pale, White, Red, Dark }, true);
            Boots(new O3(-0.17f, 0f, 0.19f), 4f, null);
            List<OTri> r = _out;
            _worn = null; _out = null; _t = null;
            return r;
        }
    }
}
