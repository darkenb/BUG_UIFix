using System;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BUG_UIFix
{
    // Astral: its "More buildings 1 / 2" bar lies half over the upper edge of the build tray, in a colour of its own. A copy of
    // the tray's own slot, right of the last building, takes its place: an arrow, the page where the others show their count,
    // and the words as its tip. Astral's bar stays as the slot's invisible parent, so Astral still shows, hides and turns it.
    public static class AstralBuildPagesFix
    {
        public const string Guid = "com.jose.modjose.genesistest";
        const string BarName = "astral-build-pages", SlotName = "uifix-page-slot";
        const float Gap = 8f;
        const int Slots = 10;  // the game's building slots, childButtons 1 to 10
        static Sprite arrow;

        public static string Apply(Harmony harmony)
        {
            if (!Plugin.Loaded(Guid)) return "not loaded, nothing to do";
            harmony.Patch(AccessTools.Method(typeof(UIBuildMenu), "SetCurrentCategory").ThrowIfMissing("UIBuildMenu.SetCurrentCategory"),
                postfix: new HarmonyMethod(typeof(AstralBuildPagesFix), nameof(AfterCategory)) { priority = Priority.Last, after = new[] { Guid } });
            harmony.Patch(AccessTools.Method(typeof(VFInput), "OnUpdate").ThrowIfMissing("VFInput.OnUpdate"),
                postfix: new HarmonyMethod(typeof(AstralBuildPagesFix), nameof(AfterInput)));
            return "building page button is a slot of the build tray, Ctrl+Tab turns the page";
        }

        static void AfterInput()
        {
            if (!Input.GetKeyDown(KeyCode.Tab) || !VFInput.control || VFInput.shift || VFInput.alt || !VFInput.inScreen || !VFInput.readyToBuild || VFInput.inputing) return;
            UIBuildMenu menu = UIRoot.instance?.uiGame?.buildMenu;
            if (menu == null || !menu.childGroup.activeInHierarchy) return;
            Transform bar = menu.childGroup.transform.Find(BarName);
            if (bar == null || !bar.gameObject.activeSelf) return;
            // The game reads Tab without looking at Ctrl: it would also change the style of the building in hand.
            VFInput.axis_button.down[Array.IndexOf(VFInput.simple_buttons, KeyCode.Tab)] = false;
            bar.GetComponent<Button>().onClick.Invoke();
            VFAudio.Create("ui-click-0", null, Vector3.zero, true);
        }

        static void AfterCategory(UIBuildMenu __instance)
        {
            try
            {
                Transform group = __instance.childGroup.transform;
                var bar = group.Find(BarName) as RectTransform;
                if (bar == null || !bar.gameObject.activeSelf) return;
                var corners = new Vector3[4];
                UIButton last = null;
                float right = float.MinValue;
                for (int i = 1; i <= Slots && i < __instance.childButtons.Length; i++)
                {
                    if (__instance.childButtons[i] == null) continue;
                    ((RectTransform)__instance.childButtons[i].transform).GetWorldCorners(corners);
                    float x = group.InverseTransformPoint(corners[2]).x;
                    if (x > right) { right = x; last = __instance.childButtons[i]; }
                }
                if (last == null) return;
                Transform found = bar.Find(SlotName);
                UIButton slot = found != null ? found.GetComponent<UIButton>() : NewSlot(last, bar);

                bar.pivot = new Vector2(0f, 0.5f);
                bar.sizeDelta = ((RectTransform)last.transform).sizeDelta;
                ((RectTransform)last.transform).GetWorldCorners(corners);
                float middle = (group.InverseTransformPoint(corners[0]).y + group.InverseTransformPoint(corners[1]).y) / 2f;
                bar.position = group.TransformPoint(new Vector3(right + Gap, middle, 0f));

                var label = bar.Find("caption").GetComponent<Text>();
                bar.GetComponent<Image>().enabled = label.enabled = false;
                Split(label.text, out string words, out string page);
                slot.transform.Find("count").GetComponent<Text>().text = page.Replace(" ", "");
                Transform icon = slot.transform.Find("icon");
                Vector3 scale = icon.localScale;
                scale.x = Math.Abs(scale.x) * (IsLast(page) ? -1f : 1f);  // Astral goes from the last page back to the first
                icon.localScale = scale;
                slot.tips.tipTitle = (words + "  " + page).Trim();
                slot.tips.tipText = "Ctrl + Tab";
                slot.UpdateTip();
            }
            catch (Exception error) { Plugin.Log.LogError("Astral building page button left as it is: " + error); }
        }

        static UIButton NewSlot(UIButton model, RectTransform bar)
        {
            UIButton slot = UnityEngine.Object.Instantiate(model, bar, false);
            slot.name = SlotName;
            var rect = (RectTransform)slot.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            slot.button.onClick = new Button.ButtonClickedEvent();  // the copy would still pick the model's building
            slot.button.onClick.AddListener(bar.GetComponent<Button>().onClick.Invoke);
            slot.eventReceiver = null;
            slot.button.interactable = true;
            slot.highlighted = false;
            slot.tips = new UIButton.TipSettings { corner = 8, delay = 0.2f, width = 220, type = UIButton.ItemTipType.None };

            var icon = rect.Find("icon").GetComponent<Image>();
            if (arrow == null) arrow = NewArrow();
            icon.enabled = true;
            icon.sprite = arrow;
            icon.material = null;
            icon.color = new Color(1f, 1f, 1f, 0.8f);
            foreach (UIButton.Transition look in slot.transitions.Where(t => t.target == icon))
            {
                look.normalColor = icon.color;
                look.mouseoverColor = Color.white;
                look.pressedColor = new Color(1f, 1f, 1f, 0.6f);
            }
            rect.Find("text").GetComponent<Text>().text = "";
            rect.Find("count").GetComponent<Text>().color = new Color(0.3821f, 0.8455f, 1f, 0.7843f);  // the model's is red while its building is locked
            slot.gameObject.SetActive(true);
            return slot;
        }

        static Sprite NewArrow()
        {
            const int size = 80;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Arrow((x + 0.5f) / size, (y + 0.5f) / size, size)));
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        }

        // Opacity of a ">" with round ends at a point of the unit square, its edge one pixel soft.
        public static float Arrow(float x, float y, int size)
        {
            const float tipX = 0.62f, legX = -0.22f, legY = 0.24f, half = 0.05f;
            float px = x - tipX, py = Math.Abs(y - 0.5f);
            float along = Math.Max(0f, Math.Min(1f, (px * legX + py * legY) / (legX * legX + legY * legY)));
            float dx = px - along * legX, dy = py - along * legY;
            return Math.Max(0f, Math.Min(1f, (half - (float)Math.Sqrt(dx * dx + dy * dy)) * size + 0.5f));
        }

        public static bool IsLast(string page)
        {
            string[] parts = page.Split('/');
            return parts.Length == 2 && parts[0].Trim() == parts[1].Trim();
        }

        // "More buildings  1 / 2  >" into the words and the page. Any other text is all words.
        public static void Split(string text, out string words, out string page)
        {
            Match m = Regex.Match(text ?? "", @"^(.*?\S)\s+(\d+ / \d+)\s+\S$");
            words = m.Success ? m.Groups[1].Value : text ?? "";
            page = m.Success ? m.Groups[2].Value : "";
        }
    }
}
