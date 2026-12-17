using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace BUG_UIFix
{
    // UniverseGenTweaks adds four slider rows to the new game screen and moves the rows below once, by a fixed 144.
    // GenesisBook and DSP_Battle add/move rows of their own, so rows ended up on top of each other, and the Dark Fog detail
    // button (a sibling, not a child, of its row) stayed behind. Every frame all visible setting rows are stacked from the
    // star count row down, by their real rect edges, at least 10 units apart; hidden rows take no space. From our local 1.2.14.
    public static class UniverseGenTweaksFix
    {
        public const string Guid = "org.soardev.universegentweaks";
        static readonly string[] UgtRows = { "min-dist", "min-step", "max-step", "flatten" };

        static RectTransform starCountRow;
        static Transform settingsParent, darkFogRow, detailButton, fastStartRow, astralButton, propertyRow, propertyText;
        static Vector3 rowOrigin, detailOffset;
        static Transform[] rows;
        static float[] topBuf, bottomBuf, yBuf;
        static bool[] visibleBuf;

        public static string Apply(Harmony harmony)
        {
            if (!Plugin.Loaded(Guid)) return "not loaded, nothing to do";
            if (Plugin.HasMember(AccessTools.TypeByName("UniverseGenTweaks.MoreSettings"), "_settingRows")) return "already contains this fix, skipped";
            harmony.Patch(AccessTools.Method(typeof(UIGalaxySelect), "_OnCreate"), prefix: new HarmonyMethod(typeof(UniverseGenTweaksFix), nameof(BeforeCreate)) { priority = Priority.First });
            harmony.Patch(AccessTools.Method(typeof(UIGalaxySelect), "_OnOpen"), postfix: new HarmonyMethod(typeof(UniverseGenTweaksFix), nameof(Opened)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(UIGalaxySelect), "_OnUpdate"), postfix: new HarmonyMethod(typeof(UniverseGenTweaksFix), nameof(Update)) { priority = Priority.Last });
            return "new game setting rows no longer overlap";
        }

        // Before UGT's own _OnCreate postfix moves anything.
        static void BeforeCreate(UIGalaxySelect __instance)
        {
            starCountRow = (RectTransform)__instance.starCountSlider.transform.parent;
            settingsParent = starCountRow.parent;
            rowOrigin = starCountRow.localPosition;
            darkFogRow = __instance.darkFogToggle.transform.parent;
            detailButton = __instance.darkFogDetailBtn.transform;
            detailOffset = darkFogRow.InverseTransformPoint(detailButton.position);
        }

        // Collected on every open: other mods create their rows late.
        static void Opened(UIGalaxySelect __instance)
        {
            if (settingsParent == null) return;
            var list = new List<Transform>();
            foreach (string name in UgtRows)
            {
                Transform row = settingsParent.Find(name);
                if (row != null) list.Add(row);
            }
            list.Add(__instance.resourceMultiplierSlider.transform.parent);
            list.Add(__instance.sandboxToggle.transform.parent);
            list.Add(__instance.damageEnvToggle.transform.parent);  // game 0.10.36 rows: vegetation damage, environment hazards
            list.Add(__instance.envDamageToggle.transform.parent);
            foreach (Transform child in settingsParent) if (child.name == "fast-start-mode") list.Add(child);  // GenesisBook and DSP_Battle
            list.Add(darkFogRow);
            foreach (Transform child in settingsParent) if (child.name == "void-invasion-toggle") list.Add(child);
            list.Add(__instance.addrText.transform.parent);
            propertyText = __instance.propertyMultiplierText.transform;
            propertyRow = settingsParent.Find("property-multiplier") ?? propertyText;  // the row, so its tip button moves too
            list.Add(propertyRow);
            rows = list.ToArray();
            fastStartRow = null;
            foreach (Transform child in settingsParent) if (child.name == "fast-start-mode" && child.gameObject.activeSelf) { fastStartRow = child; break; }
            astralButton = null;  // Astral may create or re-place it after this postfix
            Update();
        }

        static void Update()
        {
            if (rows == null || starCountRow == null || !starCountRow.gameObject.activeSelf) return;
            int len = rows.Length;
            if (topBuf == null || topBuf.Length != len)
            {
                topBuf = new float[len];
                bottomBuf = new float[len];
                visibleBuf = new bool[len];
                yBuf = new float[len];
            }
            for (int i = 0; i < len; i++)
            {
                var row = rows[i] as RectTransform;
                visibleBuf[i] = row != null && row.gameObject.activeSelf;
                if (!visibleBuf[i]) continue;
                topBuf[i] = row.rect.yMax;
                bottomBuf[i] = row.rect.yMin;
            }
            Layout(rowOrigin.y, starCountRow.rect.yMin, topBuf, bottomBuf, visibleBuf, yBuf);
            for (int i = 0; i < len; i++)
                if (visibleBuf[i]) rows[i].position = settingsParent.TransformPoint(new Vector3(rowOrigin.x, yBuf[i], rowOrigin.z));
            if (propertyRow != propertyText && propertyRow != null && propertyText != null && propertyRow.gameObject.activeSelf)
            {
                propertyText.position = propertyRow.position;  // the text sits far off its row's origin; keep it on the row line
                // and level with the row's tip button (their pivots differ)
                if (propertyRow.Find("tip-button") is RectTransform tipButton && propertyText is RectTransform text)
                    propertyText.position += new Vector3(0f, tipButton.TransformPoint(tipButton.rect.center).y - text.TransformPoint(text.rect.center).y, 0f);
            }
            if (detailButton != null && darkFogRow != null && !detailButton.IsChildOf(darkFogRow))
                detailButton.position = darkFogRow.TransformPoint(detailOffset);
            // Astral places its difficulty button once, 56 above the Fast Start row; it sits in that row, right of its "?" button.
            if (astralButton == null && fastStartRow != null && settingsParent.Find("astral-difficulty") is RectTransform button)
            {
                astralButton = button;
                button.sizeDelta = new Vector2(240f, 32f);
                if (button.Find("caption") is RectTransform caption) caption.sizeDelta = new Vector2(230f, 32f);
            }
            var tip = fastStartRow != null ? fastStartRow.Find("tip-button") as RectTransform : null;
            if (astralButton != null && tip != null)
                astralButton.position = tip.TransformPoint(new Vector3(tip.rect.xMax + 16f, tip.rect.center.y, 0f));
        }

        // Each visible row goes at least 36 below the previous one, and its top at least 10 below the previous bottom.
        public static void Layout(float originY, float originBottom, float[] top, float[] bottom, bool[] visible, float[] positions)
        {
            float previousY = originY, previousBottom = originBottom;
            for (int i = 0; i < top.Length; i++)
            {
                if (!visible[i]) continue;
                float y = Mathf.Min(previousY - 36f, previousY + previousBottom - 10f - top[i]);
                positions[i] = y;
                previousY = y;
                previousBottom = bottom[i];
            }
        }
    }
}
