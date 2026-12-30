using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BUG_UIFix
{
    // BlueprintTweaks stacks its panels under the game's in the blueprint details. It does not count the row the game has since
    // added for its "prepare materials" button, so the next panel covered the last components; its own panels keep the height of
    // one row, so their divider lines ran through the rows below; and longer translations of the hints on the right were cut off.
    public static class BlueprintTweaksFix
    {
        public const string Guid = "org.kremnev8.plugin.BlueprintTweaks";
        const float Margin = 12f;
        static Type panelType;
        static System.Reflection.MethodInfo size;

        public static string Apply(Harmony harmony)
        {
            if (!Plugin.Loaded(Guid)) return "not loaded, nothing to do";
            panelType = Plugin.FindType("BlueprintTweaks.UIBlueprintPanel").ThrowIfMissing("BlueprintTweaks.UIBlueprintPanel");
            size = AccessTools.PropertyGetter(panelType, "verticalSize").ThrowIfMissing("UIBlueprintPanel.verticalSize");
            Type components = Plugin.FindType("BlueprintTweaks.UIBPComponentPanel").ThrowIfMissing("BlueprintTweaks.UIBPComponentPanel");
            harmony.Patch(AccessTools.PropertyGetter(components, "verticalSize").ThrowIfMissing("UIBPComponentPanel.verticalSize"),
                postfix: new HarmonyMethod(typeof(BlueprintTweaksFix), nameof(ComponentsSize)));
            harmony.Patch(AccessTools.Method(typeof(UIBlueprintInspector), "Refresh").ThrowIfMissing("UIBlueprintInspector.Refresh"),
                postfix: new HarmonyMethod(typeof(BlueprintTweaksFix), nameof(AfterRefresh)) { priority = Priority.Last, after = new[] { Guid } });
            return "blueprint details: no overlapping rows, whole hints";
        }

        // The game sets the group to its real height just before.
        static void ComponentsSize(object __instance, ref int __result)
        {
            if (AccessTools.Field(panelType, "inspector").GetValue(__instance) is UIBlueprintInspector inspector && inspector.group2 != null)
                __result = Math.Max(__result, Mathf.RoundToInt(inspector.group2.sizeDelta.y));
        }

        static void AfterRefresh(UIBlueprintInspector __instance)
        {
            try
            {
                Transform pane = __instance.group2.parent;
                foreach (Transform child in pane)
                {
                    var panel = (RectTransform)child;
                    Component own = panel.GetComponent(panelType);
                    if (own != null && panel.Find("div") != null) panel.sizeDelta = new Vector2(panel.sizeDelta.x, (int)size.Invoke(own, null));
                    if (own != null || panel == __instance.group2 || panel == __instance.group4) FitHints(panel);
                }
            }
            catch (Exception error) { Plugin.Log.LogError("Blueprint details left as they are: " + error); }
        }

        // A hint is pinned to the right; it may reach left up to the texts on its row.
        static void FitHints(RectTransform panel)
        {
            foreach (Transform child in panel)
            {
                var hint = child.GetComponent<Text>();
                if (hint == null || hint.rectTransform.anchorMin.x != 1f) continue;
                float left = Margin;
                foreach (Transform other in panel)
                {
                    var text = other.GetComponent<Text>();
                    if (text == null || !text.isActiveAndEnabled || text.rectTransform.anchorMax.x != 0f || Math.Abs(text.rectTransform.anchoredPosition.y - hint.rectTransform.anchoredPosition.y) > 12f) continue;
                    left = Math.Max(left, text.rectTransform.anchoredPosition.x + Math.Min(text.preferredWidth, text.rectTransform.rect.width));
                }
                hint.resizeTextForBestFit = false;
                float wanted = Mathf.Ceil(hint.preferredWidth) + 4f, room = panel.rect.width + hint.rectTransform.anchoredPosition.x - left - 10f;
                if (room < 40f) continue;
                hint.alignment = Right(hint.alignment);
                hint.rectTransform.sizeDelta = new Vector2(Math.Min(wanted, room), hint.rectTransform.sizeDelta.y);
                hint.horizontalOverflow = wanted > room ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
                if (wanted <= room) continue;
                hint.verticalOverflow = VerticalWrapMode.Truncate;
                hint.resizeTextForBestFit = true;
                hint.resizeTextMinSize = 8;
                hint.resizeTextMaxSize = hint.fontSize;
            }
        }

        public static TextAnchor Right(TextAnchor anchor) => (TextAnchor)((int)anchor / 3 * 3 + 2);
    }
}
