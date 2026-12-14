using System;
using HarmonyLib;
using UnityEngine;

namespace BUG_UIFix
{
    internal static class StationTipFix
    {
        public static string Apply(Harmony harmony)
        {
            if (!Plugin.Loaded(StarmapFilterFix.Guid)) return "not loaded";
            var panel = Plugin.FindType("UXAssist.Patches.Logistics.RealtimeLogisticsInfoPanel");
            var root = panel?.GetField("_stationTipsRoot", AccessTools.all);
            var hide = panel?.GetMethod("HideAndRecycleStationTips", AccessTools.all);
            if (root == null || !root.IsStatic || root.FieldType != typeof(GameObject) || hide == null || !hide.IsStatic)
                return "station tip implementation changed, skipped";
            harmony.Patch(hide, prefix: new HarmonyMethod(typeof(StationTipFix), nameof(ClearDestroyedRoot)));
            return "skip destroyed station tip roots during cleanup";
        }

        // UXAssist checks CLR null. Normalize a destroyed Unity wrapper so its original
        // cleanup still recycles tips and clears the cached transport.
        static void ClearDestroyedRoot(ref GameObject ____stationTipsRoot)
        {
            if (____stationTipsRoot == null) ____stationTipsRoot = null;
        }
    }
}
