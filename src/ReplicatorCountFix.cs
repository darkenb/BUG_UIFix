using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BUG_UIFix
{
    // The game's replicator: the number above the craft button counts batches, while a recipe can make several items per
    // batch (for example x8). It now counts the items the queue would make: 285 batches of 8 show 2280.
    public static class ReplicatorCountFix
    {
        public static string Apply(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(UIReplicatorWindow), "_OnUpdate").ThrowIfMissing("UIReplicatorWindow._OnUpdate"),
                postfix: new HarmonyMethod(typeof(ReplicatorCountFix), nameof(Postfix)));
            return "craftable count shows items, not batches";
        }

        internal static readonly AccessTools.FieldRef<UIReplicatorWindow, RecipeProto> Selected = AccessTools.FieldRefAccess<UIReplicatorWindow, RecipeProto>("selectedRecipe");
        internal static readonly AccessTools.FieldRef<UIReplicatorWindow, MechaForge> Forge = AccessTools.FieldRefAccess<UIReplicatorWindow, MechaForge>("mechaForge");

        // The game writes the text every update, so scaling it here never scales twice.
        static void Postfix(UIReplicatorWindow __instance)
        {
            var recipe = Selected(__instance);
            var text = __instance.currPredictCountText;
            if (recipe == null || text == null) return;
            bool instant = GameMain.sandboxToolsEnabled && __instance.isInstantItem;
            int vanillaFloor = !instant ? ParseVanillaFloor(text.text) : 0;
            bool vanillaCraftable = !instant && (vanillaFloor > 0 || (__instance.okButton?.button != null && __instance.okButton.button.interactable));
            bool multi = !instant && MultiRecipeActive && recipe.Handcraft && vanillaFloor > 0
                && GameMain.history != null && GameMain.history.RecipeUnlocked(recipe.ID);
            if (multi)
                text.text = Most(Forge(__instance), recipe.ID, NoLimit ? MostBatches : 1000, !NoLimit, true, vanillaFloor);
            else if (NoLimit && !instant && text.text.StartsWith(">"))
                text.text = Most(Forge(__instance), recipe.ID, MostBatches, false, false, vanillaFloor);
            // Same rule as the game's queue: items for a one-product recipe, batches when it makes several products.
            if (CountItems && recipe.ResultCounts != null && recipe.ResultCounts.Length == 1) text.text = Items(text.text, recipe.ResultCounts[0]);
            Widen(__instance, text);
            if (InventoryCounts) Stock(__instance, recipe, Forge(__instance), vanillaCraftable);
        }

        public static int ParseVanillaFloor(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            bool more = s[0] == '>';
            if (!int.TryParse(more ? s.Substring(1) : s, out int n) || n <= 0) return 0;
            return more ? (n < int.MaxValue ? n + 1 : int.MaxValue) : n;
        }

        // Switches in the config file (Plugin): each part of this fix can be turned off on its own.
        public static bool CountItems = true, NoLimit = true, InventoryCounts = true, MultiRecipeCount = true;

        delegate int PredictBatchesFn(MechaForge forge, int recipeId, int cap, bool ignoreQueue);
        delegate int PredictItemFn(MechaForge forge, int recipeId, int itemId, int cap);
        delegate bool PredictInputDisplayFn(MechaForge forge, int recipeId, int[] outCounts, bool[] outEnough);
        delegate bool BoolGetter();
        static bool chainApiChecked;
        static PredictBatchesFn predictTotalBatches;
        static PredictItemFn predictTotalItem;
        static PredictInputDisplayFn predictInputDisplay;
        static BoolGetter modsPatchMultiActive;
        static System.Reflection.FieldInfo chainQueueSeqField;
        internal const int RefreshIntervalFrames = 20;

        static void ResolveChainApi()
        {
            if (chainApiChecked) return;
            chainApiChecked = true;
            try
            {
                var chainType = Plugin.FindType("BasicModPack.ChainRecipes");
                if (chainType != null)
                {
                    var mb = chainType.GetMethod("PredictTotalBatches", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                        null, new[] { typeof(MechaForge), typeof(int), typeof(int), typeof(bool) }, null);
                    if (mb != null) predictTotalBatches = (PredictBatchesFn)System.Delegate.CreateDelegate(typeof(PredictBatchesFn), mb, false);
                    var mi = chainType.GetMethod("PredictTotalItem", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                        null, new[] { typeof(MechaForge), typeof(int), typeof(int), typeof(int) }, null);
                    if (mi != null) predictTotalItem = (PredictItemFn)System.Delegate.CreateDelegate(typeof(PredictItemFn), mi, false);
                    var md = chainType.GetMethod("PredictInputDisplay", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                        null, new[] { typeof(MechaForge), typeof(int), typeof(int[]), typeof(bool[]) }, null);
                    if (md != null) predictInputDisplay = (PredictInputDisplayFn)System.Delegate.CreateDelegate(typeof(PredictInputDisplayFn), md, false);
                    chainQueueSeqField = chainType.GetField("QueueChangeSeq", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                }
                var mpType = Plugin.FindType("ModsPatch.ReplicatorPlusFixes");
                var activeProp = mpType?.GetProperty("MultiRecipeActive", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (activeProp?.GetGetMethod(false) != null)
                    modsPatchMultiActive = (BoolGetter)System.Delegate.CreateDelegate(typeof(BoolGetter), activeProp.GetGetMethod(false), false);
            }
            catch (System.Exception)
            {
                predictTotalBatches = null;
                predictTotalItem = null;
                predictInputDisplay = null;
                modsPatchMultiActive = null;
                chainQueueSeqField = null;
            }
        }

        internal static bool MultiRecipeActive
        {
            get
            {
                if (!MultiRecipeCount) return false;
                ResolveChainApi();
                if (predictTotalBatches == null || modsPatchMultiActive == null) return false;
                try { return modsPatchMultiActive(); }
                catch (System.Exception) { return false; }
            }
        }

        internal static int PredictBatches(MechaForge forge, int recipeId, int cap, bool ignoreQueue = false, int vanillaFloor = 0)
        {
            if (forge == null || cap <= 0) return 0;
            int floor = System.Math.Min(System.Math.Max(0, vanillaFloor), cap);
            int multiTotal = -1;
            if (MultiRecipeActive)
            {
                try
                {
                    multiTotal = predictTotalBatches(forge, recipeId, cap, ignoreQueue);
                    if (multiTotal >= 0)
                    {
                        int clamped = System.Math.Min(multiTotal, cap);
                        // Trust the multi-round simulation unless native MechaForge already proved more is craftable
                        // (e.g. an unlocked 0-input/self-input recipe under all-handcraft, budget cap, or a 3rd-party hook).
                        bool canIgnoreFloor = ignoreQueue && forge.tasks != null && forge.tasks.Count > 0;
                        if (canIgnoreFloor || clamped >= floor) return clamped;
                    }
                }
                catch (System.Exception) { multiTotal = -1; }
            }
            var marks = forge.bottleneckItems != null ? new System.Collections.Generic.HashSet<int>(forge.bottleneckItems) : null;  // the trials add shortage marks
            try
            {
                int native = cap == 1
                    ? (forge.TryAddTask(recipeId, 1) ? 1 : 0)
                    : System.Math.Min(forge.PredictTaskCount(recipeId, cap - 1), cap);
                int best = System.Math.Max(native, multiTotal > 0 ? System.Math.Min(multiTotal, cap) : 0);
                bool enforceFloor = !ignoreQueue || forge.tasks == null || forge.tasks.Count == 0;
                return enforceFloor ? System.Math.Max(best, floor) : best;
            }
            finally
            {
                if (marks != null)
                {
                    forge.bottleneckItems.Clear();
                    forge.bottleneckItems.UnionWith(marks);
                }
            }
        }

        public static string FormatMost(int batches, bool clamp999) =>
            clamp999 && batches > 999 ? ">999" : System.Math.Max(0, batches).ToString();

        // Each input in the recipe tree shows what one batch takes (135); how many the inventory holds was nowhere, so
        // "148 craftable" could not be checked. The inventory count is written under each input, red below one batch.
        static readonly AccessTools.FieldRef<UIReplicatorWindow, System.Collections.Generic.List<UIButton>> Inputs =
            AccessTools.FieldRefAccess<UIReplicatorWindow, System.Collections.Generic.List<UIButton>>("treeDownList");
        static readonly System.Collections.Generic.Dictionary<UIButton, Text> stocks = new System.Collections.Generic.Dictionary<UIButton, Text>();
        static readonly System.Collections.Generic.List<UIButton> deadButtons = new System.Collections.Generic.List<UIButton>();
        static readonly Color Enough = new Color(0.75f, 0.75f, 0.75f, 0.9f), Short = new Color(1f, 0.4f, 0.35f, 0.95f);

        static void Stock(UIReplicatorWindow window, RecipeProto recipe, MechaForge forge, bool vanillaCraftable)
        {
            var buttons = Inputs(window);
            var package = GameMain.mainPlayer?.package;
            if (buttons == null || package == null || recipe.Items == null) return;
            long stamp = QueueStamp(forge);
            bool multi = MultiRecipeActive;
            if (recipe.ID != stockRecipe || stamp != stockStamp || multi != stockMulti || vanillaCraftable != stockCraftable || unchecked(Time.frameCount - stockFrame) >= RefreshIntervalFrames)
            {
                chained.Clear();
                jointValid = false;
                if (forge != null && recipe.Items.Length > 0 && recipe.ItemCounts != null)
                {
                    ResolveChainApi();
                    if (predictInputDisplay != null)
                    {
                        int n = System.Math.Min(recipe.Items.Length, recipe.ItemCounts.Length);
                        if (jointCounts == null || jointCounts.Length < n)
                        {
                            jointCounts = new int[n];
                            jointEnough = new bool[n];
                        }
                        try { jointValid = predictInputDisplay(forge, recipe.ID, jointCounts, jointEnough); }
                        catch (System.Exception) { jointValid = false; }
                        jointLen = jointValid ? n : 0;
                    }
                }
                stockRecipe = recipe.ID;
                stockStamp = stamp;
                stockMulti = multi;
                stockCraftable = vanillaCraftable;
                stockFrame = Time.frameCount;
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                var button = buttons[i];
                if (button == null || !button.gameObject.activeSelf || button.transitions == null || button.transitions.Length < 3) continue;
                if (!(button.transitions[2].target is Text need)) continue;
                if (!stocks.TryGetValue(button, out var have) || have == null)
                {
                    if (stocks.Count > 64)
                    {
                        deadButtons.Clear();
                        foreach (var kv in stocks) if (kv.Key == null || kv.Value == null) deadButtons.Add(kv.Key);
                        for (int d = 0; d < deadButtons.Count; d++) stocks.Remove(deadButtons[d]);
                        deadButtons.Clear();
                    }
                    stocks[button] = have = NewStock(need, button);
                }
                bool shown = i < recipe.Items.Length && need.enabled;
                if (have.gameObject.activeSelf != shown) have.gameObject.SetActive(shown);
                if (!shown) continue;
                int item = recipe.Items[i];
                int count;
                bool enough;
                if (jointValid && i < jointLen)
                {
                    count = jointCounts[i];
                    enough = jointEnough[i];
                }
                else
                {
                    if (!chained.TryGetValue(item, out count)) chained[item] = count = Obtainable(forge, package, recipe.ID, item);
                    enough = count >= recipe.ItemCounts[i];
                }
                if (vanillaCraftable && !enough && i < recipe.ItemCounts.Length)
                {
                    int req = recipe.ItemCounts[i];
                    if (count < req)
                    {
                        if (!chained.TryGetValue(item, out int nativeCount)) chained[item] = nativeCount = ObtainableNative(forge, package, item);
                        count = System.Math.Max(count, System.Math.Max(nativeCount, req));
                    }
                    enough = true;
                }
                have.text = count.ToString("#,0");
                have.color = enough ? Enough : Short;
            }
        }

        // The queue makes a missing input from its handcraft recipe (chain production), so an input counts what the inventory
        // holds, active logistics delivery slots (when DeliverySlotsTweaks lets the replicator draw from them), the queue's
        // positive leftovers, and what that chain can make from them: 0 coal dust with 2 craftable shows 2.
        static readonly System.Collections.Generic.Dictionary<int, int> chained = new System.Collections.Generic.Dictionary<int, int>();
        static int[] jointCounts;
        static bool[] jointEnough;
        static int jointLen;
        static bool jointValid;
        static int stockRecipe, stockFrame = int.MinValue;
        static long stockStamp = long.MinValue;
        static bool stockMulti, stockCraftable;
        static bool deliveryChecked;
        static BepInEx.Configuration.ConfigEntry<bool> useLogisticSlots;
        static bool deliveryModLoaded;

        static bool UsesDeliverySlots()
        {
            if (!deliveryChecked)
            {
                deliveryChecked = true;
                try
                {
                    deliveryModLoaded = Plugin.Loaded("starfi5h.plugin.DeliverySlotsTweaks");
                    if (deliveryModLoaded)
                    {
                        var t = Plugin.FindType("DeliverySlotsTweaks.Plugin");
                        useLogisticSlots = t?.GetField("UseLogisticSlots", AccessTools.all)?.GetValue(null) as BepInEx.Configuration.ConfigEntry<bool>;
                    }
                }
                catch (System.Exception) { deliveryModLoaded = false; useLogisticSlots = null; }
            }
            return deliveryModLoaded && (useLogisticSlots == null || useLogisticSlots.Value);
        }

        internal static long QueueStamp(MechaForge forge)
        {
            int seq = 0;
            if (chainQueueSeqField != null)
            {
                try { seq = (int)chainQueueSeqField.GetValue(null); } catch (System.Exception) { }
            }
            if (forge?.tasks == null) return seq;
            int n = forge.tasks.Count;
            long h = ((long)seq * 397L) ^ n;
            // Structural stamp only: ignore active tasks[0].count tick-downs during ongoing crafting so the periodic
            // refresh interval isn't bypassed on every completed item (explicit AddTask calls bump QueueChangeSeq).
            if (n > 0)
            {
                var first = forge.tasks[0];
                var last = forge.tasks[n - 1];
                if (first != null) h = h * 397L ^ first.recipeId;
                if (last != null) h = h * 397L ^ last.recipeId;
            }
            if (forge.extraItems?.items != null) h = h * 397L ^ forge.extraItems.items.Count;
            return h;
        }

        static long DeliveryCount(Player player, int item)
        {
            if (!UsesDeliverySlots()) return 0;
            var delivery = player?.deliveryPackage;
            if (delivery == null || !delivery.unlocked || delivery.grids == null) return 0;
            long sum = 0;
            for (int i = 0; i < delivery.grids.Length; i++)
                if (delivery.IsGridActive(i) && delivery.grids[i].itemId == item && delivery.grids[i].count > 0)
                    sum += delivery.grids[i].count;
            return sum;
        }

        public static long DirectStock(int packageCount, long deliveryCount, int extraCount) =>
            System.Math.Max(0L, packageCount) + System.Math.Max(0L, deliveryCount) + System.Math.Max(0L, extraCount);

        static int Obtainable(MechaForge forge, StorageComponent package, int recipeId, int item)
        {
            if (forge != null && MultiRecipeActive && predictTotalItem != null)
            {
                try
                {
                    int total = predictTotalItem(forge, recipeId, item, int.MaxValue);
                    if (total >= 0) return total;
                }
                catch (System.Exception) { }
            }
            return ObtainableNative(forge, package, item);
        }

        static int ObtainableNative(MechaForge forge, StorageComponent package, int item)
        {
            long have = DirectStock(package.GetItemCount(item), DeliveryCount(forge?.player ?? GameMain.mainPlayer, item), forge?.extraItems?.GetCount(item) ?? 0);
            var proto = LDB.items.Select(item);
            var craft = proto?.handcraft;
            int perBatch = proto != null ? proto.handcraftProductCount : 0;
            if (forge != null && craft != null && perBatch > 0 && GameMain.history != null && GameMain.history.RecipeUnlocked(craft.ID))
            {
                var marks = forge.bottleneckItems != null ? new System.Collections.Generic.HashSet<int>(forge.bottleneckItems) : null;  // the trials add shortage marks
                try
                {
                    have += (long)System.Math.Min(forge.PredictTaskCount(craft.ID, MostBatches - 1), MostBatches) * perBatch;
                }
                finally
                {
                    if (marks != null)
                    {
                        forge.bottleneckItems.Clear();
                        forge.bottleneckItems.UnionWith(marks);
                    }
                }
            }
            return (int)System.Math.Min(have, int.MaxValue);
        }

        // A copy of the batch count, centred under the input's icon: clear of that count (bottom right of the icon) and of
        // the row of items made from this recipe's product (above the recipe).
        const string StockName = "bug-inventory-count";
        static Text NewStock(Text need, UIButton button)
        {
            // The game makes further input buttons by copying the first one, ours included: reuse that copy, not a second text.
            var copied = button.transform.Find(StockName)?.GetComponent<Text>();
            if (copied != null) return copied;
            var text = Object.Instantiate(need, button.transform);
            text.name = StockName;
            text.material = null;  // the copied value material makes bright text glow
            text.raycastTarget = false;
            text.alignment = TextAnchor.UpperCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, 1f);  // midway between the icon and the window's bottom edge (seen in game)
            return text;
        }

        // The game stops counting at ">999" batches; the real most is shown, up to MostBatches. BUG_ModsPatch makes
        // ReplicatorPlus's MAX buttons add this same number (across sequential alternative recipes when enabled).
        public const int MostBatches = 99999;
        static int cachedRecipe, cachedCap, cachedFloor, cachedFrame = int.MinValue;
        static long cachedStamp = long.MinValue;
        static bool cachedClamp, cachedMulti;
        static string cached;
        static string Most(MechaForge forge, int recipeId, int cap, bool clamp999, bool multi, int vanillaFloor)
        {
            if (forge == null) return ">999";
            // Refreshed a few times a second, and invalidated immediately when the queue, recipe, mode or vanilla floor changes.
            long stamp = QueueStamp(forge);
            if (recipeId != cachedRecipe || cap != cachedCap || clamp999 != cachedClamp || multi != cachedMulti || vanillaFloor != cachedFloor || stamp != cachedStamp || unchecked(Time.frameCount - cachedFrame) >= RefreshIntervalFrames)
            {
                cached = FormatMost(PredictBatches(forge, recipeId, cap, false, vanillaFloor), clamp999);
                cachedRecipe = recipeId;
                cachedCap = cap;
                cachedFloor = vanillaFloor;
                cachedClamp = clamp999;
                cachedMulti = multi;
                cachedStamp = stamp;
                cachedFrame = Time.frameCount;
            }
            return cached;
        }

        // The frame is sized for the game's longest count, ">999"; a longer number widens it, centred, instead of spilling out.
        // The frame is the count text plus the fixed-width pictures of its group at least half the text's width (its backdrop).
        static RectTransform[] frames;
        static Vector2[] sizes, places;
        static float room = -1f;
        static void Widen(UIReplicatorWindow window, Text text)
        {
            var rect = text.rectTransform;
            if (room < 0f || frames == null || frames.Length == 0 || frames[0] == null || frames[0] != rect)
            {
                var list = new System.Collections.Generic.List<RectTransform> { rect };
                var group = window.currPredictGroup != null ? window.currPredictGroup.transform : rect.parent;
                foreach (var g in group.GetComponentsInChildren<Graphic>(true))
                {
                    var r = g.rectTransform;
                    if (r != rect && r.anchorMin.x == r.anchorMax.x && r.rect.width >= rect.rect.width * 0.5f) list.Add(r);
                }
                frames = list.ToArray();
                sizes = System.Array.ConvertAll(frames, r => r.sizeDelta);
                places = System.Array.ConvertAll(frames, r => r.anchoredPosition);
                room = Width(text, ">999");
                Plugin.Log.LogInfo("Replicator count frame: " + string.Join(", ", System.Array.ConvertAll(frames, r => r.name + " " + r.rect.width.ToString("0"))) + "; room " + room.ToString("0"));
            }
            float extra = Extra(room, Width(text, text.text));
            for (int i = 0; i < frames.Length; i++)
            {
                var r = frames[i];
                if (r == null) continue;
                var size = new Vector2(sizes[i].x + extra, sizes[i].y);
                if (r.sizeDelta == size) continue;
                r.sizeDelta = size;
                r.anchoredPosition = new Vector2(places[i].x + extra * (r.pivot.x - 0.5f), places[i].y);
            }
        }

        static float Width(Text text, string s)
        {
            var settings = text.GetGenerationSettings(Vector2.zero);
            settings.scaleFactor = 1f;
            return text.cachedTextGeneratorForLayout.GetPreferredWidth(s, settings);
        }

        public static float Extra(float room, float need) => need > room ? (float)System.Math.Ceiling(need - room) : 0f;

        // "285" with 8 per batch -> "2280"; ">999" -> ">7992"; empty or unreadable stays as it is.
        public static string Items(string batches, int perBatch)
        {
            if (perBatch <= 1 || string.IsNullOrEmpty(batches)) return batches;
            bool more = batches[0] == '>';
            if (!long.TryParse(more ? batches.Substring(1) : batches, out long n)) return batches;
            return (more ? ">" : "") + (n * perBatch);
        }
    }
}
