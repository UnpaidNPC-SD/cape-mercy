namespace LampOilIsland
{
    // ==========================================================================================
    //  THE BUILDING RULES - every threshold of the building validator and every module size of
    //  the rule-based houses is HERE, in one place. Change a number, rebuild, and both the game
    //  and the offline checker (tools\BuildingCheck) use it.
    //  Pure C# (no Unity), so tools\BuildingCheck can compile it too.
    // ==========================================================================================
    internal static class BuildingRules
    {
        // ---------------------------------------------------------------- the grid
        public const double Grid = 0.25;              // plan sizes, wall axes, opening edges and heights are multiples of this (m)
        public const double GridTol = 0.001;          // how far a value may be from the grid

        // ---------------------------------------------------------------- validator thresholds
        public const double ContactTol = 0.05;        // FLOATING: a part touches nothing (no part, no ground) within this distance
        public const double GapMin = 0.02;            // GAP: two neighbouring parts are further apart than this ...
        public const double GapMax = 0.15;            // ... but closer than this (further = not neighbours)
        public const double OverlapMax = 0.10;        // OVERLAP: two parts push into each other deeper than this

        public const double ChimneyAboveRoofMin = 0.6;   // CHIMNEY: the top is this much above the roof surface at the chimney ...
        public const double ChimneyAboveRoofMax = 1.0;   // ... and at most this much
        public const int ChimneysPerHouseMax = 2;        // CHIMNEY: at most this many per house; and only over a stove/hearth
        public const double ChimneyOverStoveTol = 0.10;  // CHIMNEY: its middle must be over the stove's top, with this margin

        public const double MinPier = 0.5;            // OPENING: wall left between an opening and a corner / another opening / a joining wall
        public const double MinLintel = 0.25;         // OPENING: wall left above an opening, up to the wall plate
        public const double MinWindowSill = 0.5;      // OPENING: a window's lower edge is at least this high above the floor

        public const double FoundationEmbedMin = 0.10;   // GROUND: the plinth's lower edge is at least this deep under the terrain
        public const double FloorClearMin = 0.15;        // GROUND: the floor is at least this high above the terrain (else it sinks into the snow)
        public const double FloorClearMax = 1.50;        // GROUND: ... and at most this high (else it stands on stilts)
        public const double SinkTol = 0.05;              // SUNK: a part that is not a foundation may reach this deep into the ground
        public const double PileEmbedMin = 0.30;         // GROUND: a pile goes this deep into the ground / sea floor

        public const double StepRiseMax = 0.22;       // STEPS: highest riser (also the last one, onto the ground)
        public const double StepRiseTol = 0.02;       // STEPS: risers of one stair may differ this much

        public const double GroundSample = 0.5;       // how densely the ground under a part is sampled (m)
        public const double NeighbourReach = 0.30;    // pairs further apart than this (box to box) are not compared at all

        // ---------------------------------------------------------------- module sizes (rule-based houses)
        public const double WallT = 0.2;              // wall thickness
        public const double FloorT = 0.1;             // floor boards (the floor top is the house's y = 0)
        public const double PlinthLedge = 0.125;      // the stone plinth sticks out this much round the walls
        public const double PlinthDepth = 0.30;       // the plinth goes this deep under the LOWEST ground of its footprint
        public const double FrameW = 0.08;            // window / door frame width
        public const double SillOut = 0.06;           // a window sill sticks out of the wall this much
        public const double LeafT = 0.05;             // door leaf thickness
        public const double SwingGap = 0.01;          // a swing door's leaf is this much smaller than its opening, on every side
        public const double SwingTol = 0.01;          // SWING: a swinging leaf may brush a part by at most this much
        public const double CornerBoard = 0.2;        // corner boards: width ...
        public const double CornerBoardT = 0.025;     // ... and thickness
        public const double RoofT = 0.16;             // roof slab thickness
        public const double EaveOver = 0.5;           // the roof overhangs the long walls this much (horizontal)
        public const double GableOver = 0.4;          // ... and the gable ends this much
        public const double BargeH = 0.2, BargeT = 0.05;      // barge boards under the gable edges of the roof
        public const double FasciaH = 0.12, FasciaT = 0.03;   // fascia board at the eaves (below the slab)
        public const double RidgeCapW = 0.24, RidgeCapH = 0.12;
        public const double BeamH = 0.2, BeamW = 0.2;         // beams and posts (porch, trusses)
        public const double LedgerT = 0.15;           // the ledger beam on a wall that carries a lean-to (shed) porch roof
        public const double StepTread = 0.3;          // step depth
        public const double StepEmbed = 0.10;         // a step block goes this deep under the ground below it
        public const double SiteDrop = 0.35;          // the ground round a house is lowered to the floor minus this
        public const double SiteBlend = 5.0;          // ... blending back to the natural ground over this many metres
        public const double ChimneyAbove = 0.8;       // a chimney is built this high above the roof (inside the rule's range)
        public const double ChimneySize = 0.6;        // chimney cross-section
        public const double LampDrop = 0.16;          // lamp hook length under a beam / bracket arm (> GapMax: the lantern clears the GAP rule)
        public const double BracketReach = 0.35;      // wall lamp bracket: how far the arm reaches out from the wall
        public const double LanternW = 0.35, LanternH = 0.56, LanternD = 0.28;   // the game's 'lantern M big' (width along the wall / beam)
    }
}
