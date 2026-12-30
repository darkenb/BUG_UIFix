using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BUG_UIFix
{
    // Item and recipe pickers: CommonAPI puts the tabs of all mods on one row, and with many mods the row runs past the window's
    // right edge. When they do not fit, the tabs go on two or more even rows and the window grows by as much while it is open.
    // It also puts every tab in both pickers; those with nothing to pick (recipe tabs in the item picker) are hidden there.
    public static class PickerTabsFix
    {
        public const string Guid = "dsp.common-api.CommonAPI";
        const float Pitch = 70f, MaxPitch = 120f, RowHeight = 80f, FirstRow = 75f, Side = 20f;
        static readonly Dictionary<RectTransform, Vector2> tabPlaces = new Dictionary<RectTransform, Vector2>();
        static readonly List<GameObject> hiddenTabs = new List<GameObject>();
        static readonly AccessTools.FieldRef<UIItemPicker, int> openType = AccessTools.FieldRefAccess<UIItemPicker, int>("currentType");
        static readonly AccessTools.FieldRef<UIItemPicker, ItemProto[]> shownItems = AccessTools.FieldRefAccess<UIItemPicker, ItemProto[]>("protoArray");
        static Action<UIItemPicker> refresh;
        static Action<UIItemPicker, int> select;
        static RectTransform frame, grid;
        static Vector2 frameSize, gridPlace, gridSize;
        static Type tabType;

        public static string Apply(Harmony harmony)
        {
            if (!Plugin.Loaded(Guid)) return "CommonAPI not loaded, nothing to do";
            tabType = Plugin.FindType("CommonAPI.Systems.UITabButton").ThrowIfMissing("CommonAPI.Systems.UITabButton");
            refresh = AccessTools.MethodDelegate<Action<UIItemPicker>>(AccessTools.Method(typeof(UIItemPicker), "RefreshIcons").ThrowIfMissing("UIItemPicker.RefreshIcons"));
            select = AccessTools.MethodDelegate<Action<UIItemPicker, int>>(AccessTools.Method(typeof(UIItemPicker), "OnTypeButtonClick").ThrowIfMissing("UIItemPicker.OnTypeButtonClick"));
            foreach (Type picker in new[] { typeof(UIItemPicker), typeof(UIRecipePicker) })
            {
                harmony.Patch(AccessTools.Method(picker, "_OnOpen").ThrowIfMissing(picker.Name + "._OnOpen"),
                    postfix: new HarmonyMethod(typeof(PickerTabsFix), nameof(AfterOpen)) { priority = Priority.Last, after = new[] { AstralBuildPagesFix.Guid, Guid } });
                harmony.Patch(AccessTools.Method(picker, "_OnClose").ThrowIfMissing(picker.Name + "._OnClose"),
                    postfix: new HarmonyMethod(typeof(PickerTabsFix), nameof(AfterClose)));
            }
            return "tabs that do not fit on one row go on several, empty item tabs are hidden";
        }

        static void AfterOpen(ManualBehaviour __instance)
        {
            try
            {
                AfterClose();
                var items = __instance as UIItemPicker;
                var recipes = __instance as UIRecipePicker;
                if (items?.onReturn?.Method.DeclaringType?.Namespace == "SupplyDrop") return;  // arranges the tabs itself
                RectTransform panel = items != null ? items.pickerTrans : recipes.pickerTrans;
                UIButton[] first = items != null ? new[] { items.typeButton1, items.typeButton2 } : new[] { recipes.typeButton1, recipes.typeButton2 };
                List<RectTransform> tabs = first.Select(b => (RectTransform)b.transform)
                    .Concat(panel.GetComponentsInChildren(tabType, true).Select(c => (RectTransform)c.transform))
                    .Where(t => t.gameObject.activeSelf).Distinct()
                    .OrderBy(t => panel.InverseTransformPoint(t.TransformPoint(t.rect.center)).x).ToList();
                if (items != null) HideEmpty(items, tabs);
                int fit = Math.Max(1, (int)((panel.rect.width - 2 * Side) / Pitch));
                int rows = (tabs.Count + fit - 1) / fit;
                var content = __instance.transform.Find("content") as RectTransform;
                if ((rows < 2 && hiddenTabs.Count == 0) || content == null) return;

                frame = panel;
                frameSize = panel.sizeDelta;
                grid = content;
                gridPlace = content.anchoredPosition;
                gridSize = content.sizeDelta;
                float extra = RowHeight * (rows - 1), height = content.rect.height;
                float below = panel.rect.yMax - panel.InverseTransformPoint(content.position).y;
                panel.sizeDelta += new Vector2(0f, extra);
                content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                content.position += panel.TransformVector(new Vector3(0f, panel.rect.yMax - below - extra - panel.InverseTransformPoint(content.position).y, 0f));
                int longest = (tabs.Count + rows - 1) / rows;
                float pitch = Spread(panel.rect.width, longest);
                for (int i = 0; i < tabs.Count; i++)
                {
                    RectTransform tab = tabs[i];
                    tabPlaces[tab] = tab.anchoredPosition;
                    int row = Row(i, tabs.Count, rows, out int column, out int inRow);
                    var center = new Vector3(panel.rect.xMin + Side + (column + (longest - inRow + 1) * 0.5f) * pitch, panel.rect.yMax - FirstRow - RowHeight * row, 0f);
                    tab.position += panel.TransformPoint(center) - tab.TransformPoint(tab.rect.center);
                }
                Plugin.Instance.StartCoroutine(KeepOnScreen(panel));  // the caller places the window after opening it
            }
            catch (Exception error) { Plugin.Log.LogError("Picker tabs left as they are: " + error); }
        }

        // Fills every tab once, as a click on it would, so the filters and larger grids of other mods count too.
        static void HideEmpty(UIItemPicker picker, List<RectTransform> tabs)
        {
            int TypeOf(RectTransform tab) => tab == picker.typeButton1.transform ? 1 : tab == picker.typeButton2.transform ? 2
                : (int)AccessTools.Field(tabType, "tabIndex").GetValue(tab.GetComponent(tabType));
            int open = openType(picker);
            var empty = new List<RectTransform>();
            foreach (RectTransform tab in tabs)
            {
                openType(picker) = TypeOf(tab);
                refresh(picker);
                if (shownItems(picker).All(item => item == null)) empty.Add(tab);
            }
            if (empty.Count == tabs.Count) empty.Clear();
            tabs.RemoveAll(empty.Contains);
            select(picker, empty.Any(tab => TypeOf(tab) == open) ? TypeOf(tabs[0]) : open);
            foreach (RectTransform tab in empty)
            {
                tab.gameObject.SetActive(false);
                hiddenTabs.Add(tab.gameObject);
            }
        }

        // The longest row fills the window's width, the other rows keep its spacing; a few tabs stay together on the left.
        public static float Spread(float width, int longest) => Math.Max(Pitch, Math.Min(MaxPitch, (width - 2 * Side) / longest));

        // Even rows, the longer ones on top.
        public static int Row(int index, int count, int rows, out int column, out int inRow)
        {
            int Start(int r) => (r * count + rows - 1) / rows;
            int row = 0;
            while (Start(row + 1) <= index) row++;
            column = index - Start(row);
            inRow = Start(row + 1) - Start(row);
            return row;
        }

        static IEnumerator KeepOnScreen(RectTransform panel)
        {
            yield return null;
            if (panel == null || frame != panel) yield break;
            var screen = panel.GetComponentInParent<Canvas>()?.rootCanvas?.transform as RectTransform;
            if (screen == null) yield break;
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            float lift = screen.rect.yMin + 8f - screen.InverseTransformPoint(corners[0]).y;
            float room = screen.rect.yMax - 8f - screen.InverseTransformPoint(corners[1]).y;
            lift = Math.Min(lift, room);
            if (lift > 0f) panel.position += screen.TransformVector(new Vector3(0f, lift, 0f));
        }

        static void AfterClose()
        {
            if (frame != null) frame.sizeDelta = frameSize;
            if (grid != null) { grid.sizeDelta = gridSize; grid.anchoredPosition = gridPlace; }
            foreach (KeyValuePair<RectTransform, Vector2> tab in tabPlaces) if (tab.Key != null) tab.Key.anchoredPosition = tab.Value;
            tabPlaces.Clear();
            foreach (GameObject tab in hiddenTabs) if (tab != null) tab.SetActive(true);
            hiddenTabs.Clear();
            frame = grid = null;
        }
    }
}
