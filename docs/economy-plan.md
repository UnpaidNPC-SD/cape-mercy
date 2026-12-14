# Cape Mercy island economy: PLAN (2026-12-14, nothing built yet)

## Findings from the last game log / report
- Cape Mercy lamp oil stock was 0.3 barrels at load ("from the save, day 1") and 0.495 later. The player's price report says
  buy 0 (= nothing for sale below 1 barrel). So lamp oil cannot be bought because the STOCK is ~0, not because the price is wrong.
  The 30-barrel start only applies when the save has no "CapeMercy.Port" entry; this save has one.
  Open question: who drained it (player bought it all earlier? an old Write? test production?). Check first.
- Mission board: CapeMercyPort.Make sets `producedGoodPrefabs = new GameObject[0]`. Hypothesis: the copied
  IslandMissionOffice makes missions from the port's produced goods, so it has nothing to offer. Other possible causes:
  mission arrays/save sized for 34 ports, nobody sends missions TO slot 34, the office only fills on a new day.
  The log says the office was created (warehouse 160, max goods 6, destinations ok), so the board exists but stays empty.
- Other ports have production[45] = -0.5 and stock about -13: they WANT lamp oil (price ~17.8k vs Cape Mercy ~11.9k). Good margin.
- Tamarack (other mod) is the reference: "made 40 / 24 a day, using 8 a day of each of 24 supplies", start stock +60 / -20.

## Step 1: make what exists work (small, do first)
1. Dump the game's trade goods list (index, name, base price) into the report once: we need the exact good indexes for
   north fish, trout, logs, lumber, fruit, iron (not the single food items in shop-items.md).
2. Lamp oil: log stock at load and on every buy/sell; find who drains it. Make the start robust: if saved stock < 5 on day <= 2
   treat it as a new start (30). Keep production, raise the soft cap so stock does not stall.
3. Missions: fill `producedGoodPrefabs` with the prefabs of our export goods (PrefabsDirectory by good index); log what
   IslandMissionOffice generates on a new day; if the arrays are 34-long, patch/extend them like LongerBooks does.

## Step 2: the economy table (all in one place: a `CapeMercyGoods` table, one row per good)
Sign convention from the game: production > 0 = made per day, < 0 = used per day; start stock < 0 = shortage (price high).

EXPORT (the island makes): lamp oil, north fish, trout
| good | made/day | start stock | note |
|---|---|---|---|
| lamp oil | 3 | 30 | main export, cheapest here |
| north fish | 4 | 25 | fish house + whale station already on the island |
| trout | 4 | 25 | cheap bulk, low margin, fills the hold |

IMPORT (the island needs; negative production, negative start stock so the player sells here at a premium):
| group | goods | used/day | start stock |
|---|---|---|---|
| building / heat | logs, lumber | -1.5 each | -20 |
| metal | iron | -1 | -15 |
| fruit / veg | the trade-good fruit crates (oranges, apples, bananas, ...) | -0.7 each | -15 |
| staples | grain/rice, flour, salt, sugar, oil-free cooking basics | -0.7 | -15 |
| comfort | tea, coffee, wine/rum/beer | -0.5 | -10 |
| ship stores | rope, sailcloth, tools, if they exist as trade goods | -0.4 | -10 |
Rule of thumb: everything an arctic village needs and cannot grow. Do NOT consume lamp oil or fish here.
Numbers are a first guess: tune after one in-game week (target: a 1-barrel-per-day trade is profitable, never infinite).

## Step 3: tuning knobs and safety
- Config section [Economy]: one multiplier for production and one for consumption; every row in a cfg-readable table is overkill, keep the table in code.
- pricePerGoodMult / wealthMult stay copied from an Aestrin port; add a remote-island premium (~+10 %) only if trade is not worth the long trip.
- Check the Economy Overhaul price cap (Tamarack answers it) so lamp oil at 12000 is not clamped.
- Stock save: extend the existing "CapeMercy.Port" string (already stores all goods by index); bump format "1" -> "2" only if needed.
- Items 820-825 are not touched.

## Step 4: trade routes and missions (later)
- Other Aestrin ports send missions TO Cape Mercy (delivery of logs/iron/fruit) and Cape Mercy sends oil/fish out.
- Needs: destination lists of the other ports extended with slot 34 (Port.destinationPorts), mission arrays checked for index 34.

## Test list (new save)
1. Cape Mercy ledger shows lamp oil buy price and stock >= 25; buying a barrel works, it appears in the warehouse room.
2. Selling logs / iron / fruit at Cape Mercy pays a premium; the price falls as stock rises.
3. Mission scroll lists at least a few missions after one new day; one can be taken and delivered.
4. After 3 game days the stock of north fish / trout / oil grows, imports shrink further without going to nonsense values.
