# Igloo

- `Igloo.cs`: minimal closed igloo: 6 courses of flat-shaded block faces over a darker shell (the joints) and a short arched porch with a dark, recessed doorway. Not enterable. On by default.
- About 3.8 m wide and 2.1 m high; porch 1.2 m wide, 0.8 m beyond the dome. Colliders are two convex hulls (dome, porch), separate from the visible mesh.
- No vent model: `TradeHouse.ChimneySmoke` (shared effect) starts at the crown.
- Place: the user's map mark (rajzok/easter_egg_helyek.png), x -884, z -756 m on the inner ice sheet, entrance bearing 50 (towards the island). Built after the ice; the height is a layer-14 raycast.
- `Igloo` developer settings live in `Dev.File` (`[Igloo]`): Enabled, X, Z, Bearing.
- Open: check the look, smoke and colliders in a new save. The map calls the mark an igloo group; only one is built.
