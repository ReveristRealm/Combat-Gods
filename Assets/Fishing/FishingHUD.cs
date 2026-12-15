using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace CombatGods
{
    /// <summary>
    /// Placeholder fishing UI in the same oak-and-parchment style as the bell hint:
    /// a prompt line, plus tension and reel bars while a fish is on the line.
    /// Person 4 can replace it; turn it off with FishingSpot's showPlaceholderUI.
    /// </summary>
    public sealed class FishingHUD : MonoBehaviour
    {
        static FishingHUD instance;
        static bool TogglePressed(Keyboard keyboard) => keyboard != null &&
            keyboard.tKey.wasPressedThisFrame && !keyboard.leftShiftKey.isPressed && !keyboard.rightShiftKey.isPressed;

        public static bool CapturesUse => instance && MiniGameZone.Active == null &&
            Time.timeScale > 0f && !PauseMenuManager.IsPaused &&
            (instance.inventoryOpen || instance.toggleFrame == Time.frameCount ||
             (instance.inventory.activeSelf && TogglePressed(Keyboard.current)));

        int toggleFrame = -1, selectedIndex, catchesShown;
        float shortcutRemaining, eatFeedbackUntil;
        string eatFeedback, pickupNotice;
        TextMeshProUGUI shortcutText;
        bool showedShortcut;
        GameObject inventoryShortcut;

        GameObject panel, bars;
        TextMeshProUGUI label, inventoryTitle, inventoryItems, inventoryHint;
        GameObject inventory, inventoryDetails;
        RectTransform detailsRect;
        bool inventoryOpen;
        int inventoryVersion = -1, inventoryPage, weaponVersion = -1;
        readonly List<KeyValuePair<(string Name, float Heal), int>> foodRows = new List<KeyValuePair<(string Name, float Heal), int>>();
        // Owned swords precede food, regardless of which pickup was found first.
        static int WeaponRows => PlayerWeapons.InventoryCount;
        const int ItemsPerPage = 5;
        readonly Dictionary<(string Name, float Heal), int> stacks =
            new Dictionary<(string, float), int>();
        readonly StringBuilder itemText = new StringBuilder();
        ExplorerPlayer inventoryPlayer;
        RectTransform tensionFill, progressFill;
        Image tensionImage;
        FishingSpot[] spots = new FishingSpot[0];
        float nextSearch, messageUntil;
        string lastMessage = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= EnsureForGameplayScene;
            SceneManager.sceneLoaded += EnsureForGameplayScene;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureForFirstScene() => EnsureForGameplayScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        static void EnsureForGameplayScene(Scene scene, LoadSceneMode mode)
        {
            if (!instance && FindAnyObjectByType<ExplorerPlayer>()) Ensure();
        }

        public static void Ensure()
        {
            if (instance) return;
            var host = new GameObject("Fishing HUD");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<FishingHUD>();
        }

        public static void NotifyFoodStored(string item)
        {
            Ensure();
            instance.pickupNotice = item + " stored  ·  T: Inventory";
            instance.shortcutRemaining = 3f;
        }

        void Awake() => Build();

        void Update()
        {
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                spots = FindObjectsByType<FishingSpot>();
            }

            UpdateInventory();
            string text = null;
            bool showBars = false;
            FishingSpot active = MiniGameZone.Active as FishingSpot;

            if (active)
            {
                text = active.Message;
                if (active.CanChooseCatch && FishingLog.StoredFish > 0)
                    text += "  |  E: Eat  /  Wait: Keep";
                showBars = active.CurrentPhase == FishingSpot.Phase.Reeling;
                if (showBars)
                {
                    SetFill(tensionFill, active.Tension);
                    SetFill(progressFill, active.Progress);
                    tensionImage.color = Color.Lerp(new Color(0.35f, 0.55f, 0.25f), new Color(0.75f, 0.15f, 0.1f), active.Tension);
                }
                if (active.CurrentPhase == FishingSpot.Phase.Waiting && string.IsNullOrEmpty(text))
                    text = "Wait for a bite...";
                if (active.CurrentPhase != FishingSpot.Phase.Showing && !string.IsNullOrEmpty(text))
                    text += "      (Q to stop)";
                lastMessage = active.Message;
                messageUntil = Time.unscaledTime + 2.5f;
            }
            else
            {
                // Keep the last result ("Snap! The line broke.") up for a moment after the run ends.
                if (Time.unscaledTime < messageUntil && !string.IsNullOrEmpty(lastMessage))
                    text = lastMessage;
                else
                    foreach (FishingSpot s in spots)
                        if (s && s.isActiveAndEnabled && s.PlayerInRange()) { text = s.IdlePrompt; break; }
            }

            bool show = !string.IsNullOrEmpty(text) && Time.timeScale > 0f;
            if (panel.activeSelf != show) panel.SetActive(show);
            if (show) label.text = text;
            if (bars.activeSelf != (show && showBars)) bars.SetActive(show && showBars);
        }

        void UpdateInventory()
        {
            if (!inventoryPlayer || !inventoryPlayer.isActiveAndEnabled)
                inventoryPlayer = FindAnyObjectByType<ExplorerPlayer>();
            var health = inventoryPlayer ? inventoryPlayer.GetComponent<Health>() : null;
            bool show = health && !health.IsDead && Time.timeScale > 0f && !PauseMenuManager.IsPaused;
            if (inventory.activeSelf != show) inventory.SetActive(show);
            if (!show) return;

            var keyboard = Keyboard.current;
            bool busy = MiniGameZone.Active != null;
            if (busy) inventoryOpen = false;
            bool toggled = !busy && TogglePressed(keyboard);
            if (toggled)
            {
                inventoryOpen = !inventoryOpen;
                toggleFrame = Time.frameCount;
                eatFeedbackUntil = 0f;
            }

            bool hintReady = !busy && !inventoryOpen && Application.isFocused &&
                Cursor.lockState == CursorLockMode.Locked && inventory.activeInHierarchy;
            if (hintReady && (!showedShortcut || FishingLog.Total > catchesShown))
            {
                showedShortcut = true;
                catchesShown = FishingLog.Total;
                shortcutRemaining = 3f;
            }
            bool showShortcut = hintReady && shortcutRemaining > 0f;
            if (inventoryShortcut.activeSelf != showShortcut) inventoryShortcut.SetActive(showShortcut);
            if (showShortcut)
            {
                shortcutText.text = pickupNotice ?? "Press T to open Inventory";
                shortcutRemaining -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                if (shortcutRemaining <= 0f) pickupNotice = null;
            }
            inventoryDetails.SetActive(inventoryOpen);
            if (!inventoryOpen) return;

            bool changed = inventoryVersion != FishingLog.InventoryVersion || weaponVersion != PlayerWeapons.Version;
            if (changed)
            {
                inventoryVersion = FishingLog.InventoryVersion;
                weaponVersion = PlayerWeapons.Version;
                FishingLog.GetInventory(stacks);
                foodRows.Clear();
                foodRows.AddRange(stacks);
            }
            int weaponRows = WeaponRows;

            int oldIndex = selectedIndex;
            if (keyboard != null)
            {
                if (keyboard.upArrowKey.wasPressedThisFrame) selectedIndex--;
                if (keyboard.downArrowKey.wasPressedThisFrame) selectedIndex++;
            }
            selectedIndex = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, weaponRows + foodRows.Count - 1));
            if (changed || oldIndex != selectedIndex || toggled)
            {
                inventoryPage = selectedIndex / ItemsPerPage;
                itemText.Clear();
                int rows = 0;
                for (int index = inventoryPage * ItemsPerPage; index < weaponRows + foodRows.Count && rows < ItemsPerPage; index++)
                {
                    if (rows++ > 0) itemText.AppendLine();
                    itemText.Append(index == selectedIndex ? "▶ " : "    ");
                    if (index < weaponRows)
                    {
                        var weapon = PlayerWeapons.InventoryWeapon(index);
                        itemText.Append(PlayerWeapons.Name(weapon)).Append(weapon == PlayerWeapons.Weapon.Oblivion
                            ? "  ·  +30% damage, normal speed" : weapon == PlayerWeapons.Weapon.GreatBlade
                            ? "  ·  heavy, longer reach" : "  ·  fast");
                        if (weapon == PlayerWeapons.Equipped) itemText.Append("  ·  Equipped");
                        continue;
                    }
                    var entry = foodRows[index - weaponRows];
                    itemText.Append(entry.Key.Name).Append(" ×").Append(entry.Value)
                            .Append("  ·  Restores ").Append(entry.Key.Heal.ToString("0.#")).Append(" HP");
                }
                if (rows == 0) itemText.Append("Nothing stored yet");
                inventoryItems.text = itemText.ToString();
                detailsRect.sizeDelta = new Vector2(detailsRect.sizeDelta.x, 106f + 33f * Mathf.Max(1, rows));
            }

            if (!toggled && keyboard != null && keyboard.eKey.wasPressedThisFrame && selectedIndex < weaponRows)
            {
                var weapon = PlayerWeapons.InventoryWeapon(selectedIndex);
                eatFeedback = PlayerWeapons.TryEquip(weapon)
                    ? "Equipped " + PlayerWeapons.Name(weapon) + "."
                    : "Finish your current action before switching weapons.";
                eatFeedbackUntil = Time.unscaledTime + 2.5f;
            }
            else if (!toggled && keyboard != null && keyboard.eKey.wasPressedThisFrame)
            {
                eatFeedback = "Nothing to eat yet";
                eatFeedbackUntil = Time.unscaledTime + 2.5f;
                int index = weaponRows;
                foreach (var entry in foodRows)
                {
                    if (index++ != selectedIndex) continue;
                    if (health.Current >= health.maxHealth)
                    {
                        eatFeedback = $"Already at full health. Kept {entry.Key.Name}.";
                        break;
                    }

                    float before = health.Current;
                    eatFeedback = FishingLog.TryEatStack(health, entry.Key)
                        ? $"Ate {entry.Key.Name}. Restored {health.Current - before:0.#} HP."
                        : $"Kept {entry.Key.Name}.";
                    break;
                }
            }

            string hint = Time.unscaledTime < eatFeedbackUntil ? eatFeedback :
                          weaponRows > 0 && FishingLog.StoredFood == 0 ? "↑ ↓ Select  ·  E Equip" :
                          weaponRows > 0 ? "↑ ↓ Select  ·  E Equip or Eat" :
                          FishingLog.StoredFood == 0 ? "Pick apples or catch fish to store food" :
                          "↑ ↓ Select  ·  E Eat";
            if (inventoryHint.text != hint || changed || oldIndex != selectedIndex || toggled)
            {
                inventoryHint.text = hint;
                float itemsWidth = inventoryItems.GetPreferredValues(inventoryItems.text, 10000f, 0f).x;
                float hintWidth = inventoryHint.GetPreferredValues(hint, 10000f, 0f).x;
                detailsRect.sizeDelta = new Vector2(Mathf.Max(230f, Mathf.Ceil(Mathf.Max(itemsWidth, hintWidth)) + 42f),
                    detailsRect.sizeDelta.y);
            }
        }

        static void SetFill(RectTransform fill, float value) => fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6;
            canvas.pixelPerfect = true;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            panel = NewImage("Fishing Panel", transform, new Color(0.27f, 0.17f, 0.09f, 0.95f));
            var frame = (RectTransform)panel.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0f);
            frame.anchoredPosition = new Vector2(0f, 170f);
            frame.sizeDelta = new Vector2(980f, 84f);
            var inset = (RectTransform)NewImage("Parchment", frame, new Color(0.93f, 0.85f, 0.66f, 0.97f)).transform;
            Stretch(inset, 6f);

            label = NewText("Prompt", inset, 34, TextAlignmentOptions.Center, new Color(0.24f, 0.14f, 0.06f));

            bars = new GameObject("Bars", typeof(RectTransform));
            var barsRect = (RectTransform)bars.transform;
            barsRect.SetParent(frame, false);
            barsRect.anchorMin = new Vector2(0f, 1f);
            barsRect.anchorMax = new Vector2(1f, 1f);
            barsRect.pivot = new Vector2(0.5f, 0f);
            barsRect.anchoredPosition = new Vector2(0f, 10f);
            barsRect.sizeDelta = new Vector2(0f, 64f);
            tensionFill = Bar("Line Tension", barsRect, 34f, out tensionImage);
            progressFill = Bar("Reel", barsRect, 0f, out Image reelImage);
            reelImage.color = new Color(0.25f, 0.5f, 0.75f);

            var edge = new Color(0.49f, 0.32f, 0.16f, 1f);
            var backing = new Color(0.12f, 0.08f, 0.055f, 0.99f);
            var cream = new Color(1f, 0.94f, 0.79f);
            inventory = NewImage("Inventory", transform, edge);
            var slot = (RectTransform)inventory.transform;
            slot.anchorMin = slot.anchorMax = slot.pivot = Vector2.zero;
            slot.anchoredPosition = new Vector2(28f, 26f);
            var slotInset = (RectTransform)NewImage("Inventory Backing", slot, backing).transform;
            Stretch(slotInset, 3f);
            inventoryTitle = NewText("Inventory Title", slotInset, 30, TextAlignmentOptions.MidlineLeft, cream);
            Stretch(inventoryTitle.rectTransform, 14f);
            inventoryTitle.textWrappingMode = TextWrappingModes.NoWrap;
            inventoryTitle.text = "Inventory";
            float titleWidth = inventoryTitle.GetPreferredValues(inventoryTitle.text, 10000f, 0f).x;
            slot.sizeDelta = new Vector2(Mathf.Max(215f, Mathf.Ceil(titleWidth) + 40f), 56f);
            inventoryShortcut = NewImage("Inventory Shortcut", slot, backing);
            var shortcutRect = (RectTransform)inventoryShortcut.transform;
            shortcutRect.anchorMin = shortcutRect.anchorMax = shortcutRect.pivot = Vector2.zero;
            shortcutRect.anchoredPosition = new Vector2(0f, 64f);
            shortcutText = NewText("Shortcut Label", shortcutRect, 22, TextAlignmentOptions.Center, cream);
            shortcutText.textWrappingMode = TextWrappingModes.NoWrap;
            shortcutText.text = "Press T to open Inventory";
            float shortcutWidth = shortcutText.GetPreferredValues(shortcutText.text, 10000f, 0f).x;
            shortcutRect.sizeDelta = new Vector2(Mathf.Max(240f, Mathf.Ceil(shortcutWidth) + 28f), 41f);
            inventoryShortcut.SetActive(false);

            inventoryDetails = NewImage("Inventory Contents", slot, edge);
            detailsRect = (RectTransform)inventoryDetails.transform;
            detailsRect.anchorMin = detailsRect.anchorMax = detailsRect.pivot = Vector2.zero;
            detailsRect.anchoredPosition = new Vector2(0f, 64f);
            var body = (RectTransform)NewImage("Contents Backing", detailsRect, backing).transform;
            Stretch(body, 3f);
            inventoryItems = NewText("Item List", body, 28, TextAlignmentOptions.TopLeft, cream);
            inventoryItems.richText = false;
            inventoryItems.rectTransform.offsetMin = new Vector2(15f, 60f);
            inventoryItems.rectTransform.offsetMax = new Vector2(-15f, -14f);
            inventoryHint = NewText("Item Controls", body, 24, TextAlignmentOptions.BottomLeft, new Color(0.94f, 0.79f, 0.55f));
            inventoryHint.richText = false;
            inventoryHint.rectTransform.offsetMin = new Vector2(15f, 12f);
            inventoryHint.rectTransform.offsetMax = new Vector2(-15f, -12f);
            inventoryDetails.SetActive(false);
            inventory.SetActive(false);

            bars.SetActive(false);
            panel.SetActive(false);
        }

        static RectTransform Bar(string title, RectTransform parent, float y, out Image fillImage)
        {
            var back = (RectTransform)NewImage(title, parent, new Color(0.27f, 0.17f, 0.09f, 0.95f)).transform;
            back.anchorMin = new Vector2(0f, 0f);
            back.anchorMax = new Vector2(1f, 0f);
            back.pivot = new Vector2(0.5f, 0f);
            back.anchoredPosition = new Vector2(0f, y);
            back.sizeDelta = new Vector2(0f, 26f);

            var fillGo = NewImage("Fill", back, Color.white);
            fillImage = fillGo.GetComponent<Image>();
            var fill = (RectTransform)fillGo.transform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = new Vector2(4f, 4f);
            fill.offsetMax = new Vector2(-4f, -4f);

            NewText(title + " Label", back, 21, TextAlignmentOptions.Center, new Color(0.98f, 0.94f, 0.85f)).text = title;
            return fill;
        }

        static TextMeshProUGUI NewText(string title, Transform parent, float size, TextAlignmentOptions alignment, Color color)
        {
            var text = new GameObject(title, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            var font = GameUIFont.Tmp;
            if (font) text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.margin = new Vector4(4f, 1f, 4f, 1f);
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            Stretch(text.rectTransform, 0f);
            return text;
        }

        static GameObject NewImage(string objectName, Transform parent, Color color)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return go;
        }

        static void Stretch(RectTransform rect, float margin)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
        }
    }
}
