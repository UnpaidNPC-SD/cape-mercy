# Igloo

- `Igloo.cs`: retained closed decorative building made from eight staggered courses of ice blocks. It is not enterable; the dark arched entrance is a facade with a solid backing collider. Currently switched off in-game by default at the user's request.
- Main dome follows the attached drawing: about 3.8 m wide and 2.1 m high. A small dark spot at the crown represents the 0.15–0.25 m roof vent.
- The vent is the origin of `TradeHouse.ChimneySmoke`, using the shared default zigzag smoke effect. Other code does not implement a separate smoke system.
- Initial island-local position comes from the latest F9 report: x -92.6, z -366.6 m; entrance bearing 0 (north). The site is a steep rocky slope, so `Igloo.Build` flattens a 3.9 m pad with a 6.5 m blend. `IslandRocks.Place` reserves the surrounding area.
- `Igloo` developer settings live in `Dev.File` (`[Igloo]`): Enabled, X, Z, Bearing.
- Open: check the placement, smoke at the vent, and terrain pad in a new save.
