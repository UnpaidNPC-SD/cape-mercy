# Igloo

- `Igloo.cs`: three minimal closed igloos, each 6 courses of flat-shaded block faces over a darker shell (the joints) and a short arched porch with a dark, recessed doorway. Not enterable. On by default.
- About 3.8 m wide and 2.1 m high; porch 1.2 m wide, 0.8 m beyond the dome. Colliders are two convex hulls (dome, porch), separate from the visible mesh.
- No vent model: `TradeHouse.ChimneySmoke` (shared effect) starts at the crown.
- Place: the user's F9 spot x -895.7, z -809.3 m on the inner ice sheet is the group centre; dome centres 6 m from it at 216, 336 and 96 deg, porches facing the centre. Built after the ice; heights are layer-14 raycasts. One snow shovel for the group.
- `Igloo` developer settings live in `Dev.File` (`[Igloo]`): Enabled, X, Z, Bearing.
- Verified in game: the group's place at the F9 spot, the spacing between the three domes, the look, the roof smoke and the colliders.
- Open: nothing; tune the spacing or bearing only on request.
