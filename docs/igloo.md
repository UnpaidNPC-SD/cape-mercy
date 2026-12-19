# Igloo

- `Igloo.cs`: minimal closed igloo: 6 courses of flat-shaded block faces over a darker shell (the joints) and a short arched porch with a dark, recessed doorway. Not enterable. Switched off by default at the user's request.
- About 3.8 m wide and 2.1 m high; porch 1.2 m wide, 0.8 m beyond the dome. Colliders are two convex hulls (dome, porch), separate from the visible mesh.
- No vent model: `TradeHouse.ChimneySmoke` (shared effect) starts at the crown.
- Initial island-local position comes from the latest F9 report: x -92.6, z -366.6 m; entrance bearing 0 (north). The site is a steep rocky slope, so `Igloo.Build` flattens a 3.9 m pad with a 6.5 m blend. `IslandRocks.Place` reserves the surrounding area.
- `Igloo` developer settings live in `Dev.File` (`[Igloo]`): Enabled, X, Z, Bearing.
- Open: check the look, placement, smoke, colliders and terrain pad in a new save.
