# Changelog

## 1.1.20

- Item and recipe pickers: when the tabs of all mods do not fit on one row, they go on several rows instead of running past the window's edge. Tabs with nothing to pick are hidden in the item picker. Switch: `PickerTabs`.
- Astral: the "More buildings" button is a slot of the build tray, right of the last building, with an arrow and the page number; it lay over the tray's upper edge. Ctrl+Tab turns the page. Switch: `AstralBuildPages`.
- Rebind Build Bar: the reset button also keeps clear of Galactic Scale's brush size buttons (20x to 1x), in line with the slots. Switch: `RebindBuildBarResetButton`.
- BlueprintTweaks: in the blueprint details, the recipe list no longer covers the last components, divider lines no longer run through the rows, and the hints on the right are shown whole. Switch: `BlueprintTweaksPanels`.

## 1.1.19

- StatsUITweaks: the time slider, planet search and locate button no longer shrink and drift out of place a little more with every statistics tab change.
- StatsUITweaks: the item filter's tag lines up with the search field when it appears while the window is open.

## 1.1.18

- StatsUITweaks: the statistics toolbar with its Display /s, Extend Graph, time slider, planet search, locate button and the search field's magnifier is 10% smaller and centred as one group in the band under the header, 10 units from the window's right edge, instead of reaching into the header and past the right edge.

## 1.1.17

- New game screen: the game's new Vegetation Damage and Environmental Hazards rows are stacked with the other setting rows instead of drawn over the Dark Fog rows.
- The metadata multiplier's tip button moves with its row instead of staying among the toggles.
- Astral's difficulty button sits in the Fast Start row, right of its tip button.

## 1.1.16

- Prevent a NullReferenceException when UXAssist 1.6.5 hides a destroyed station panel during shutdown.
- Galactic Scale 2.81.7 restores the galaxy view itself. Removed the preview reset patch and kept the total star count display for binary systems.

## 1.1.14

- **Multifunction**: updated test target to `4.0.9` (the `"背包"` inventory button label transpiler remains unchanged).
- Replicator shared-stock input counts: binds `BasicModPack.ChainRecipes.PredictInputDisplay` so recipe inputs allocate direct carried stock across all siblings before counting chained inputs — fixing cases where shared ingredients caused every input to show grey (e.g. `3 / 994 / 2`) while the Craft button stayed disabled. Also floors displayed batch counts and `DSPReplicatorPlus` buttons (including `headMax` / `endMax`) against native `MechaForge.PredictTaskCount` so an enabled Craft button can never display a `0` badge or false red input count.
- Replicator multi-recipe totals: added `[Fixes] ReplicatorMultiRecipeCount` (`true` by default). When `BUG_BasicModPack` (`1.2.3+`) and `BUG_ModsPatch` (`1.0.11+`, `[ReplicatorPlus] MultiRecipeChain`) are active, the craftable count above the Craft button, the obtainable count under each input icon, and `DSPReplicatorPlus` amount buttons (`1..500`, including 1-per-batch recipes, evaluated separately for `to end` vs `to head` without trailing queue leftovers) now reflect the full sequential multi-round total across all unlocked alternative chain recipes and leftover byproducts (bound quietly via cached delegates with graceful single-round fallback).
- Replicator input counts: include active unlocked logistics delivery slots (`player.deliveryPackage`) when `DeliverySlotsTweaks` (`UseLogisticSlots`) is enabled, fixing red `0` counts shown for craftable items stored in delivery slots (e.g. Optical Grating Crystal, Hydrogen).
- Replicator counts (`Stock`, `Most`, and `DSPReplicatorPlus` button states): clamp negative `extraItems`, capture `handcraftProductCount` before running `PredictTaskCount`, restore `bottleneckItems` in `try/finally`, and refresh the cached counts immediately when the forge queue changes, but not for every item a running craft completes.
- LaserClearing: use a Unity lifetime check when detecting a destroyed toggle button after UI rebuilds.
- Tech tree / item tips / replicator stock caches: prune only destroyed Unity objects instead of clearing live nodes' original font sizes.
- Replicator: rebuild cached predict-frame rects after UI rebuild, guard null `MechaForge` / `bottleneckItems`, and use 64-bit multiplication in `Items` to avoid overflow.
- DSPAllPlanetInfo rows: clear row 0 when `factory == null`, enable `names[1]` on planets with zero interstellar stations (including PLS-only planets), look ahead before showing the Next button to avoid empty trailing pages, and use a Unity null check for `infoWindow`.
- New game slider input: reject `NaN`, `Infinity`, and float-overflow values in `Parse`.
- Galactic Scale: update `starCountSlider` via `SetValueWithoutNotify` instead of removing the listener.
- UXAssist starmap filter: prevent duplicate backdrop/event subscriptions on repeated init and keep sorting order below the escape menu canvas.
- UniverseGenTweaks: reuse layout scratch arrays across frames.
- Plugin: make `bug.dsp.modspatch` a runtime `SoftDependency`, give each fix its own `Harmony` instance with rollback on error, and unpatch cleanly in `OnDestroy()`. Quiet `Plugin.FindType` lookup in `MultifunctionFix.ScreenLimit`.

## 1.1.11

- Galactic Scale: 2.80.9 fixes the planet details panel layout itself. The panel fix now checks for that and is skipped when Galactic Scale already has it; it still applies to older Galactic Scale versions. The new game screen fixes are unchanged.
- Rebind Build Bar: the reset button above the build bar no longer covers the first slot's item count; it sits just left of the slots. Switch: `RebindBuildBarResetButton`.

## 1.1.9

- DSPReplicatorPlus: for a recipe that makes several of one item, the 1 ... 500 buttons count items, as the count above them does; they counted batches, so with 224 shown (28 batches of 8) 50 and 100 stayed off. A button adds that many items rounded up to whole batches (50 at 8 per batch adds 56). Follows the ReplicatorCountItems switch.

## 1.1.8

- Multifunction: the frame rate no longer drops while its Player panel is open. The inventory button looked up DSPBigInventory on every frame, which is slow when that mod is not a local build.

## 1.1.7

- Replicator: the count under each input includes what chain production can make of it from the inventory; an input the replicator makes along the way showed a red 0.

## 1.1.6

- Window order: a clicked building's window, the replicator (F) and the mecha panel (C) open in front of the inventory that opens with them; the inventory used to cover them. Clicking a window still brings it to the front.
- Every fix can be turned off on its own: section `Fixes` of the config file (Gale's config editor), all on by default.

## 1.1.5

- Replicator: for a recipe with several products the count above the craft button is batches again, as in the queue. It was multiplied by the first product only (for example ">2997" for 999 batches of 3 + 2).
- Replicator: the count no longer stops at ">999"; it shows the real most, up to 99999 batches, the number the MAX buttons of DSPReplicatorPlus now add (with BUG_ModsPatch 1.0.3).
- Replicator: each input in the recipe tree shows how many the inventory holds, under its icon; red when it is less than one batch.
- Item and recipe tips: a name too long for its line gets a smaller font instead of running over the line below.

## 1.1.4

- The "already fixed?" checks no longer write "Could not find" warnings to the log.

## 1.1.3

- Game replicator: the craftable count above the craft button counts items, not batches (a recipe that makes 8 per batch showed an eighth); a longer number widens its frame.
- Game tech tree: a long tech name (They Come From Void's upgrades) gets a smaller font instead of running into the next node's name.

## 1.1.2

- New game screen: the value boxes are small and sit at the right end of each slider; the number on the slider handle is shown again.

## 1.1.1

- New game screen: the star count and UniverseGenTweaks slider values can be typed in, kept within the slider limits.
- Galactic Scale: the star count slider no longer jumps back to a lower number after a drag (it showed only primary stars).

## 1.1.0

- Now requires BUG_ModsPatch.
- Galactic Scale: a new galaxy made from the new game screen is shown in the galaxy view, without the old system's panels.
- UXAssist: the open starmap filter is drawn above every other starmap panel, also those of other mods.
- Galactic Scale: the planet panel keeps its full background; on game 0.10.35 it shrank to a black strip above the planet name.

- DSPAllPlanetInfo: stations with more slots than a page continue on the next page; slots of removed items no longer break the list.
- PlanetFinder: resource filter buttons for every vein, liquid and gas in the loaded game, wrapping onto more rows.
- Multifunction: the inventory button shows the inventory size and the screen limit.
- LaserClearing: the toggle button keeps its tooltip and colour after the UI is rebuilt.
- DSPBigInventory: inventory, assembler and miner windows are scaled to fit the screen.
- UniverseGenTweaks: new game setting rows no longer overlap.
- MechaDronesTweaks: the mecha window and tech tree show the modded drone speed.

## 1.0.1

- UXAssist: closing the starmap while its filter is open puts the Planet Shield panel back in its place.

## 1.0.0

- DSPAllPlanetInfo: the Interstellar Logistics window no longer opens over the planet panel and lists stations again with the automatic UI scale; it is draggable, foldable, 600 units high by default, as wide as its rows, remembers its place and state, and the leftover tabs and buttons of the copied planet panel are gone.
- Galactic Scale: the planet panel's orbit group no longer overlaps the last resource row.
- UXAssist: the open starmap filter is drawn above the Planet Shield panel, with a solid background behind the planet type list.
