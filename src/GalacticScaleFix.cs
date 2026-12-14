using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace BUG_UIFix
{
    // Galactic Scale replaces UIPlanetDetail.SetResCount to make room for its "Planetary Radius" row, with the offsets of an
    // older game (-90 / 210). The game now uses -106 / 226 with at least 46 for the rows, so the orbit group sat 16 units
    // inside the last resource row. This postfix runs after GS's prefix and lays out like the game, plus 20 for the radius row.
    public static class GalacticScaleFix
    {
        public const string Guid = "dsp.galactic-scale.2";

        public static string Apply(Harmony harmony)
        {
            if (!Plugin.Loaded(Guid)) return "not loaded, nothing to do";
            // Galactic Scale 2.80.9 sets resourcesTabHeight and the game's spacing in its own prefix, so the layout fix is skipped.
            Type detail = Plugin.FindType("GalacticScale.PatchOnUIPlanetDetail");
            MethodInfo gsLayout = detail == null ? null : AccessTools.Method(detail, "SetResCount");
            bool gsLaysOut = gsLayout != null && gsLayout.GetParameters().Any(p => p.Name == "___resourcesTabHeight");
            string panel = gsLaysOut ? "planet panel layout skipped (Galactic Scale already fixes it)" : "planet panel layout fixed";
            if (!gsLaysOut)
                harmony.Patch(AccessTools.Method(typeof(UIPlanetDetail), "SetResCount"), postfix: new HarmonyMethod(typeof(GalacticScaleFix), nameof(SetResCount)) { priority = Priority.Last });
            // First: before GS's own postfix adds the slider listener back, so setting the value does not regenerate.
            harmony.Patch(AccessTools.Method(typeof(UIGalaxySelect), "UpdateUIDisplay"), postfix: new HarmonyMethod(typeof(GalacticScaleFix), nameof(ShowRequestedStarCount)) { priority = Priority.First });
            return panel + "; star count includes companions";
        }

        // GS sets the star count slider to the galaxy's primary stars after each preview, but its generator counts binary
        // companions in the star count. A slider dropped at 64 jumped back to 64 minus the binaries (and the next drag
        // started from there). The slider shows the generated star count, which is what was asked for, like the vanilla game.
        private static void ShowRequestedStarCount(UIGalaxySelect __instance, GalaxyData galaxy)
        {
            if (galaxy?.stars == null || galaxy.starCount <= 0) return;
            __instance.starCountSlider.SetValueWithoutNotify(galaxy.starCount);
            __instance.starCountText.text = galaxy.starCount.ToString();
        }

        // The game re-applies resourcesTabHeight to the panel every frame (tabs, 0.10.35); GS's prefix never sets it, so the
        // panel and its background shrank to a black strip at the top.
        private static void SetResCount(int count, RectTransform ___rectTrans, RectTransform ___paramGroup, ref int ___resourcesTabHeight)
        {
            Vector2 size, position;
            Layout(count, out size.y, out position.y);
            ___resourcesTabHeight = (int)size.y;
            ___rectTrans.sizeDelta = new Vector2(___rectTrans.sizeDelta.x, size.y);
            ___paramGroup.anchoredPosition = new Vector2(___paramGroup.anchoredPosition.x, position.y);
        }

        // Panel height and orbit group position for `count` resource rows (pure, checked in check.cs).
        public static void Layout(int count, out float height, out float paramY)
        {
            int rows = Mathf.Max(count * 20, 46);
            height = 226 + rows + 20f;
            paramY = -106 - rows;
        }
    }
}
