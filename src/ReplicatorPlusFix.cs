using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BUG_UIFix
{
    // DSPReplicatorPlus: its 1 ... 500 buttons count batches, while the count above the craft button (ReplicatorCountItems)
    // and the queue count items for a one-product recipe: with 224 shown (28 batches of 8) 50 and 100 stayed grey. There a
    // button now adds that many items, rounded up to whole batches (50 at 8 per batch adds 7 batches, 56), and is on when the
    // count reaches it. MAX is left alone (BUG_ModsPatch makes it add the real most).
    public static class ReplicatorPlusFix
    {
        public const string Guid = "Appun.DSP.plugin.DSPReplicatorPlus";
        static readonly int[] Amounts = { 500, 100, 50, 10, 5, 1 };
        static FieldInfo[] heads, ends;
        static FieldInfo headMaxField, endMaxField;
        static MethodInfo addEnd, addHead;

        public static string Apply(Harmony harmony)
        {
            if (!Plugin.Loaded(Guid)) return "not loaded, nothing to do";
            Type ui = AccessTools.TypeByName("DSPReplicatorPlus.UI").ThrowIfMissing("DSPReplicatorPlus.UI");
            Type patch = AccessTools.TypeByName("DSPReplicatorPlus.Patch").ThrowIfMissing("DSPReplicatorPlus.Patch");
            addEnd = AccessTools.Method(ui, "mechaForgeAddTask").ThrowIfMissing("UI.mechaForgeAddTask");
            addHead = AccessTools.Method(ui, "mechaForgeAddTaskHead").ThrowIfMissing("UI.mechaForgeAddTaskHead");
            heads = new FieldInfo[Amounts.Length];
            ends = new FieldInfo[Amounts.Length];
            headMaxField = AccessTools.Field(ui, "headMax");
            endMaxField = AccessTools.Field(ui, "endMax");
            var click = new HarmonyMethod(typeof(ReplicatorPlusFix), nameof(Click));
            for (int i = 0; i < Amounts.Length; i++)
            {
                heads[i] = AccessTools.Field(ui, "head" + Amounts[i]).ThrowIfMissing("UI.head" + Amounts[i]);
                ends[i] = AccessTools.Field(ui, "end" + Amounts[i]).ThrowIfMissing("UI.end" + Amounts[i]);
                harmony.Patch(AccessTools.Method(ui, "onClickHead" + Amounts[i]).ThrowIfMissing("UI.onClickHead" + Amounts[i]), prefix: click);
                harmony.Patch(AccessTools.Method(ui, "onClickEnd" + Amounts[i]).ThrowIfMissing("UI.onClickEnd" + Amounts[i]), prefix: click);
            }
            harmony.Patch(AccessTools.Method(patch, "UIReplicatorWindow_OnUpdate_Postfix").ThrowIfMissing("Patch.UIReplicatorWindow_OnUpdate_Postfix"),
                postfix: new HarmonyMethod(typeof(ReplicatorPlusFix), nameof(Enable)));
            return "amount buttons count items, as the count above them";
        }

        // Items per batch when the count is in items (one product), else 1 (the buttons stay in batches).
        public static int PerBatch(RecipeProto r) => r?.ResultCounts != null && r.ResultCounts.Length == 1 && r.ResultCounts[0] > 1 ? r.ResultCounts[0] : 1;
        public static int BatchesFor(int items, int perBatch) => (items + perBatch - 1) / perBatch;

        static int Per(UIReplicatorWindow window)
        {
            if (!ReplicatorCountFix.CountItems || window == null || GameMain.sandboxToolsEnabled && window.isInstantItem) return 1;  // ReplicatorPlus's own rules there
            return PerBatch(ReplicatorCountFix.Selected(window));
        }

        // onClickEnd500 / onClickHead50 ...: the amount is in the method name.
        static bool Click(MethodBase __originalMethod)
        {
            int per = Per(UIRoot.instance?.uiGame?.replicator);
            if (per <= 1) return true;
            string name = __originalMethod.Name;
            bool head = name.StartsWith("onClickHead");
            int items = int.Parse(name.Substring(head ? "onClickHead".Length : "onClickEnd".Length));
            (head ? addHead : addEnd).Invoke(null, new object[] { BatchesFor(items, per) });
            return false;
        }

        // Runs after ReplicatorPlus has set the buttons by batches; a static target, so the window is __0, not __instance.
        static void Enable(UIReplicatorWindow __0)
        {
            var recipe = ReplicatorCountFix.Selected(__0);
            bool multi = ReplicatorCountFix.MultiRecipeActive;
            int per = Per(__0);
            if (recipe == null || !recipe.Handcraft || (per <= 1 && !multi)) return;
            if (GameMain.sandboxToolsEnabled && __0.isInstantItem) return;
            if (GameMain.history != null && !GameMain.history.RecipeUnlocked(recipe.ID)) return;
            var forge = ReplicatorCountFix.Forge(__0);
            int enough = BatchesFor(Amounts[0], per);
            // DSPReplicatorPlus just updated its buttons from native MechaForge.PredictTaskCount(id, 999); reuse that as a zero-cost floor.
            int nativeFloor = 0;
            for (int i = 0; i < Amounts.Length; i++)
                if (IsOn(ends[i])) { nativeFloor = Amounts[i]; break; }
            if (nativeFloor == 0 && IsOn(endMaxField)) nativeFloor = 1;
            int endBatches = Batches(forge, recipe.ID, enough, false, multi, nativeFloor);
            bool hasExtra = forge?.extraItems?.items != null && forge.extraItems.items.Count > 0;
            bool hasQueue = forge?.tasks != null && forge.tasks.Count > 0;
            int headBatches = multi && endBatches > 0 && hasQueue && hasExtra
                ? Batches(forge, recipe.ID, enough, true, true, 0)
                : endBatches;
            if (endMaxField != null) Set(endMaxField, endBatches > 0);
            if (headMaxField != null) Set(headMaxField, headBatches > 0);
            for (int i = 0; i < Amounts.Length; i++)
            {
                Set(ends[i], (long)endBatches * per >= Amounts[i]);
                Set(heads[i], (long)headBatches * per >= Amounts[i]);
            }
        }

        static bool IsOn(FieldInfo field)
        {
            var button = field != null ? (field.GetValue(null) as GameObject)?.GetComponent<Button>() : null;
            return button != null && button.interactable;
        }

        static void Set(FieldInfo field, bool on)
        {
            var button = (field.GetValue(null) as GameObject)?.GetComponent<Button>();
            if (button != null) button.interactable = on;
        }

        // Batches the replicator can make, counted only up to what the largest button needs; a few times a second or immediately on queue change.
        struct BatchCache { public int Recipe, Enough, Floor, Frame, Value; public long Stamp; public bool Multi; }
        static BatchCache endCache = new BatchCache { Frame = int.MinValue, Stamp = long.MinValue };
        static BatchCache headCache = new BatchCache { Frame = int.MinValue, Stamp = long.MinValue };

        static int Batches(MechaForge forge, int recipeId, int enough, bool ignoreQueue, bool multi, int vanillaFloor)
        {
            if (forge == null) return 0;
            long stamp = ReplicatorCountFix.QueueStamp(forge);
            ref BatchCache c = ref (ignoreQueue ? ref headCache : ref endCache);
            if (recipeId != c.Recipe || enough != c.Enough || multi != c.Multi || vanillaFloor != c.Floor || stamp != c.Stamp || unchecked(Time.frameCount - c.Frame) >= ReplicatorCountFix.RefreshIntervalFrames)
            {
                c.Value = ReplicatorCountFix.PredictBatches(forge, recipeId, enough, ignoreQueue, vanillaFloor);
                c.Recipe = recipeId;
                c.Enough = enough;
                c.Floor = vanillaFloor;
                c.Multi = multi;
                c.Stamp = stamp;
                c.Frame = Time.frameCount;
            }
            return c.Value;
        }
    }
}
