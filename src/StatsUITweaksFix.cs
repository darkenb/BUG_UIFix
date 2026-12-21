using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BUG_UIFix
{
    // StatsUITweaks puts its Display /s and Extend Graph boxes, time slider and planet search above the statistics
    // toolbar and its locate button right of the planet list. Since the game's dashboard header the band is thin, so the
    // extras reach into the header and the locate button past the right edge. The toolbar (search, sort, time, planet,
    // each carrying its extras as children, plus the search field's magnifier) moves as one group: 10% smaller, centred
    // in the band on the favourite stars' line, 10 units from the window's right edge.
    public static class StatsUITweaksFix
    {
        public const string Guid = "starfi5h.plugin.StatsUITweaks";
        public const float LeftShift = 11f, Scale = 0.9f, RightGap = 10f;
        sealed class Home { internal Vector2 Position; internal Vector3 Scale; }
        static readonly Dictionary<RectTransform, Home> homes = new Dictionary<RectTransform, Home>();

        public static string Apply(Harmony harmony)
        {
            if (!Plugin.Loaded(Guid)) return "not loaded, nothing to do";
            Patch(harmony);
            return "toolbar centred in its band";
        }

        public static void Patch(Harmony harmony)
        {
            var after = new[] { Guid };
            harmony.Patch(AccessTools.Method(typeof(UIStatisticsWindow), "_OnOpen").ThrowIfMissing("UIStatisticsWindow._OnOpen"),
                postfix: new HarmonyMethod(typeof(StatsUITweaksFix), nameof(Arrange)) { after = after, priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(UIStatisticsWindow), "OnTabButtonClick").ThrowIfMissing("UIStatisticsWindow.OnTabButtonClick"),
                prefix: new HarmonyMethod(typeof(StatsUITweaksFix), nameof(GoHome)),
                postfix: new HarmonyMethod(typeof(StatsUITweaksFix), nameof(Arrange)) { after = after, priority = Priority.Last });
        }

        // StatsUITweaks has one slider, planet search and locate button and moves them to the new tab's boxes keeping their
        // world position and size. Taken from a shrunk box they shrink and drift further on every tab change, so every box
        // is back at its own place and size before that happens.
        static void GoHome()
        {
            foreach (var pair in homes)
                if (pair.Key != null) { pair.Key.anchoredPosition = pair.Value.Position; pair.Key.localScale = pair.Value.Scale; }
        }

        static void Arrange(UIStatisticsWindow __instance)
        {
            try
            {
                Transform space = __instance.transform;
                var roots = new List<RectTransform>();
                var input = __instance.productNameInputField != null ? __instance.productNameInputField.transform as RectTransform : null;
                if (input != null && input.gameObject.activeInHierarchy) roots.Add(input);
                foreach (var name in new[] { "sortBox", "timeBox", "astroBox" })
                    if (Traverse.Create(__instance).Field(name).GetValue() is Component box && box.gameObject.activeInHierarchy &&
                        box.transform is RectTransform rt && !roots.Contains(rt)) roots.Add(rt);
                if (roots.Count == 0) return;

                GoHome();
                // The search field's magnifier is its sibling, not its child: take along whatever sits inside the field.
                if (input != null && input.parent != null && roots.Contains(input))
                {
                    Rect field = Bounds(space, input);
                    foreach (Transform child in input.parent)
                        if (child is RectTransform rt && rt != input && !roots.Contains(rt) && rt.gameObject.activeInHierarchy &&
                            field.Contains(Bounds(space, rt).center)) roots.Add(rt);
                    // The item filter's tag can appear in the field while the window is open.
                    var tag = __instance.filterTagRt;
                    if (tag != null && tag.parent == input.parent && !roots.Contains(tag)) roots.Add(tag);
                }
                foreach (var rt in roots)
                    if (!homes.ContainsKey(rt)) homes[rt] = new Home { Position = rt.anchoredPosition, Scale = rt.localScale };

                float lineMin = float.MaxValue, lineMax = float.MinValue, starsRight = float.MinValue;
                for (int i = 1; i <= 6; i++)
                    if (Traverse.Create(__instance).Field("favoriteFilter" + i).GetValue() is Component star && star.transform is RectTransform s)
                    {
                        Rect r = Bounds(space, s);
                        lineMin = Math.Min(lineMin, r.yMin); lineMax = Math.Max(lineMax, r.yMax); starsRight = Math.Max(starsRight, r.xMax);
                    }
                if (lineMin == float.MaxValue) return;

                float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
                foreach (var rt in roots)
                {
                    if (!rt.gameObject.activeInHierarchy) continue;
                    Rect r = Visible(space, rt);
                    xMin = Math.Min(xMin, r.xMin); xMax = Math.Max(xMax, r.xMax);
                    yMin = Math.Min(yMin, r.yMin); yMax = Math.Max(yMax, r.yMax);
                }
                // The list's right edge is the window's inner edge.
                float edge = float.MinValue;
                foreach (var name in new[] { "scrollViewportRect", "scrollVbarRect" })
                    if (Traverse.Create(__instance).Field(name).GetValue() is RectTransform list) edge = Math.Max(edge, Bounds(space, list).xMax);
                // Shrink about the group's left middle, centre it on the stars' line and set it RightGap from the inner edge.
                var origin = new Vector3(xMin, (yMin + yMax) / 2f, 0f);
                float left = GroupLeft(starsRight, edge, (xMax - xMin) * Scale);
                var target = new Vector3(float.IsNaN(left) ? xMin - LeftShift : left, (lineMin + lineMax) / 2f, 0f);
                foreach (var rt in roots)
                {
                    Vector3 local = space.InverseTransformPoint(rt.position);
                    rt.localScale = homes[rt].Scale * Scale;
                    rt.position = space.TransformPoint(target + (local - origin) * Scale);
                }
            }
            catch (Exception error) { Plugin.Log.LogError("StatsUITweaks toolbar left as it is: " + error); }
        }

        // Left edge that puts a group RightGap from the right edge; NaN when it would reach the left edge.
        public static float GroupLeft(float leftEdge, float rightEdge, float width) =>
            leftEdge == float.MinValue || rightEdge == float.MinValue || rightEdge - RightGap - width <= leftEdge ? float.NaN : rightEdge - RightGap - width;

        // What is drawn, children included: a text by its glyphs (not its often much taller box), other graphics by their rects.
        static Rect Visible(Transform space, RectTransform root)
        {
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            foreach (var g in root.GetComponentsInChildren<Graphic>())
            {
                if (!g.enabled || g.color.a <= 0f) continue;
                Rect r = g.rectTransform.rect;
                if (r.width <= 0f || r.height <= 0f) continue;
                if (g is Text t)
                {
                    if (string.IsNullOrEmpty(t.text)) continue;
                    float w = Math.Min(r.width, t.preferredWidth), h = Math.Min(r.height, t.preferredHeight);
                    int a = (int)t.alignment;
                    r = new Rect(r.xMin + (r.width - w) * (a % 3) / 2f, r.yMax - h - (r.height - h) * (a / 3) / 2f, w, h);
                }
                foreach (var c in new[] { new Vector3(r.xMin, r.yMin), new Vector3(r.xMax, r.yMax), new Vector3(r.xMin, r.yMax), new Vector3(r.xMax, r.yMin) })
                {
                    Vector3 p = space.InverseTransformPoint(g.rectTransform.TransformPoint(c));
                    xMin = Math.Min(xMin, p.x); xMax = Math.Max(xMax, p.x);
                    yMin = Math.Min(yMin, p.y); yMax = Math.Max(yMax, p.y);
                }
            }
            return xMin == float.MaxValue ? Bounds(space, root) : Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        static Rect Bounds(Transform space, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            foreach (Vector3 corner in corners)
            {
                Vector3 p = space.InverseTransformPoint(corner);
                xMin = Math.Min(xMin, p.x); xMax = Math.Max(xMax, p.x);
                yMin = Math.Min(yMin, p.y); yMax = Math.Max(yMax, p.y);
            }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }
    }
}
