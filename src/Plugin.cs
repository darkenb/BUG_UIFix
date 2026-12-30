using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using System.Reflection;

[assembly: AssemblyVersion("1.1.20.0")]
[assembly: AssemblyFileVersion("1.1.20.0")]
[assembly: AssemblyTitle("BUG_UIFix")]

namespace BUG_UIFix
{
    // UI fixes for other mods (and one in the game itself: the replicator count), applied with Harmony. Each fix runs only when its mod is loaded and does not already
    // contain the fix; a missing mod or a changed member only skips that fix (logged), the others still apply.
    [BepInPlugin(Guid, "BUG_UIFix", "1.1.20")]
    [BepInDependency("bug.dsp.modspatch", BepInDependency.DependencyFlags.SoftDependency)]  // optional logic half and BigInventory screen limit
    [BepInDependency("bug.dsp.basicmodpack", BepInDependency.DependencyFlags.SoftDependency)]  // optional multi-round chain recipe simulation
    [BepInDependency(AllPlanetInfoFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(GalacticScaleFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(StarmapFilterFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(PlanetFinderFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(MultifunctionFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(LaserClearingFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(BigInventoryFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(UniverseGenTweaksFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(MechaDronesTweaksFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ReplicatorPlusFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(RebindBuildBarFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(StatsUITweaksFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(PickerTabsFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(AstralBuildPagesFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(BlueprintTweaksFix.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "bug.dsp.uifix";
        internal static ManualLogSource Log;
        internal static Plugin Instance;
        private readonly List<Harmony> harmonies = new List<Harmony>();

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            // One switch per fix, in the config file (Gale's config editor shows them under "Fixes").
            ReplicatorCountFix.CountItems = Fix("ReplicatorCountItems", "Replicator: the count above the craft button is in items for a one-product recipe (285 batches of 8 show 2280), as the queue counts.");
            ReplicatorCountFix.NoLimit = Fix("ReplicatorCountNoLimit", "Replicator: the count above the craft button shows the real most instead of stopping at >999 (BUG_ModsPatch's MAX buttons add this number either way).");
            ReplicatorCountFix.InventoryCounts = Fix("ReplicatorInventoryCounts", "Replicator: each input in the recipe tree shows how many of it you can get (inventory plus what chain production can make), under its icon; red below one batch.");
            ReplicatorCountFix.MultiRecipeCount = Fix("ReplicatorMultiRecipeCount", "Replicator: show craftable total, input stock and DSPReplicatorPlus button states across sequential alternative chain recipes and leftover byproducts (when BUG_BasicModPack and BUG_ModsPatch MultiRecipeChain are active).");
            if (ReplicatorCountFix.CountItems || ReplicatorCountFix.NoLimit || ReplicatorCountFix.InventoryCounts || ReplicatorCountFix.MultiRecipeCount) Run("Replicator", h => ReplicatorCountFix.Apply(h));
            if (ReplicatorCountFix.CountItems || ReplicatorCountFix.MultiRecipeCount) Run("DSPReplicatorPlus", h => ReplicatorPlusFix.Apply(h));  // its buttons follow the count's unit and multi-recipe total
            if (Fix("WindowOrder", "A clicked building's window opens in front of the inventory that opens with it.")) Run("Window order", h => WindowOrderFix.Apply(h));
            if (Fix("TipNames", "Item and recipe tips: a name too long for its line gets a smaller font instead of running over the line below.")) Run("Tip names", h => TipTitleFix.Apply(h));
            if (Fix("TechTreeNames", "Tech tree: a name wider than the gap to the next node gets a smaller font.")) Run("Tech tree names", h => TechTitleFix.Apply(h));
            if (Fix("NewGameTypedValues", "New game screen: a text box at the end of the star count slider (and UniverseGenTweaks' sliders) to type the value.")) Run("New game screen", h => NewGameInputFix.Apply(h));
            if (Fix("DSPAllPlanetInfo", "DSPAllPlanetInfo: the Interstellar Logistics window stays on screen, can be dragged and folded, fits its rows and lists big stations over several pages."))
            {
                Run("DSPAllPlanetInfo", h => AllPlanetInfoFix.Apply(h, Config));
                Run("DSPAllPlanetInfo rows", h => AllPlanetInfoRowsFix.Apply(h));
            }
            if (Fix("GalacticScale", "Galactic Scale: planet panel spacing and background, the new galaxy shown after a setting change, the star count slider keeps its value.")) Run("Galactic Scale", h => GalacticScaleFix.Apply(h));
            if (Fix("UXAssistStationTips", "Ignore a destroyed UXAssist station tooltip root during cleanup."))
                Run("UXAssistStationTips", StationTipFix.Apply);
            if (Fix("UXAssistStarmapFilter", "UXAssist: the open starmap filter is drawn above the other starmap panels.")) Run("UXAssist", h => StarmapFilterFix.Apply(h));
            if (Fix("PlanetFinderButtons", "PlanetFinder: filter buttons for every vein, liquid and gas in the loaded game, wrapping onto more rows.")) Run("PlanetFinder", h => PlanetFinderFix.Apply(h));
            if (Fix("MultifunctionInventoryButton", "Multifunction: the inventory button shows the inventory size and the screen limit.")) Run("Multifunction", h => MultifunctionFix.Apply(h));
            if (Fix("LaserClearingButton", "LaserClearing: the toggle button keeps its tooltip and colour after the UI is rebuilt.")) Run("LaserClearing", h => LaserClearingFix.Apply(h));
            if (Fix("BigInventoryWindowsFit", "DSPBigInventory: inventory, assembler and miner windows are scaled to fit the screen.")) Run("DSPBigInventory", h => BigInventoryFix.Apply(h));
            if (Fix("UniverseGenTweaksRows", "UniverseGenTweaks: new game setting rows are stacked without overlapping.")) Run("UniverseGenTweaks", h => UniverseGenTweaksFix.Apply(h));
            if (Fix("RebindBuildBarResetButton", "Rebind Build Bar: the reset button above the build bar no longer covers the first slot's item count or Galactic Scale's brush size buttons (20x to 1x).")) Run("Rebind Build Bar", h => RebindBuildBarFix.Apply(h));
            if (Fix("StatsUITweaksToolbar", "StatsUITweaks: the statistics toolbar with its Display /s, Extend Graph, time slider, planet search, locate button and the search field's magnifier is 10% smaller and centred as one group in the band under the header, 10 units from the window's right edge, instead of reaching into the header and past the right edge.")) Run("StatsUITweaks", h => StatsUITweaksFix.Apply(h));
            if (Fix("PickerTabs", "Item and recipe pickers: tabs of other mods that do not fit on one row go on several instead of running past the window's edge; tabs without items are hidden in the item picker.")) Run("Picker tabs", h => PickerTabsFix.Apply(h));
            if (Fix("AstralBuildPages", "Astral: the \"More buildings\" button is a slot of the build tray, right of the last building, instead of a bar over its upper edge.")) Run("Astral", h => AstralBuildPagesFix.Apply(h));
            if (Fix("BlueprintTweaksPanels", "BlueprintTweaks: the panels in the blueprint details no longer overlap, and the hints on their right are shown whole.")) Run("BlueprintTweaks", h => BlueprintTweaksFix.Apply(h));
            if (Fix("MechaDronesTweaksSpeed", "MechaDronesTweaks: the mecha window and tech tree show the modded drone speed.")) Run("MechaDronesTweaks", h => MechaDronesTweaksFix.Apply(h));
        }

        private bool quitting;
        private void OnApplicationQuit() => quitting = true;

        private void OnDestroy()
        {
            for (int i = harmonies.Count - 1; i >= 0; i--)
            {
                // UXAssist.OnDestroy can run after this plugin during application shutdown.
                if (quitting && harmonies[i].Id == Guid + ".uxassiststationtips") continue;
                try { harmonies[i].UnpatchSelf(); }
                catch (Exception) { }
            }
            harmonies.Clear();
        }

        // The fixes patch the game while it loads, so a changed switch takes effect after restarting the game.
        private bool Fix(string key, string description)
        {
            bool on = Config.Bind("Fixes", key, true, description + " Takes effect after restarting the game.").Value;
            if (!on) Log.LogInfo(key + ": off in the config");
            return on;
        }

        private void Run(string mod, Func<Harmony, string> apply)
        {
            var harmony = new Harmony(Guid + "." + mod.Replace(' ', '_').ToLowerInvariant());
            try
            {
                Log.LogInfo(mod + ": " + apply(harmony));
                harmonies.Add(harmony);
            }
            catch (Exception error)
            {
                try { harmony.UnpatchSelf(); }
                catch (Exception) { }
                Log.LogError(mod + " fix skipped, the mod is left as it is: " + error);
            }
        }

        internal static bool Loaded(string guid) => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(guid);

        // "Already fixed?" lookups: unlike AccessTools these write no "Could not find" warning when the member is absent,
        // which is the normal case.
        internal static Type FindType(string name)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(name, false);
                if (type != null) return type;
            }
            return null;
        }

        internal static bool HasMember(Type type, string name) => type != null && type.GetMember(name, AccessTools.all).Length > 0;
    }
}
