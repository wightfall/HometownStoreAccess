using System.Collections.Generic;
using System.Linq;
using HometownStoreAccess.Audio;
using HometownStoreAccess.Core;
using HometownStoreAccess.Game;
using HometownStoreAccess.Speech;
using HometownStoreAccess.UI;
using UnityEngine;
using UnityEngine.UI;

namespace HometownStoreAccess.Contexts
{
    /// <summary>Moving items between two inventories, with spoken results.</summary>
    internal static class Transfer
    {
        public enum Amount { Stack, Half, One }

        public static void Move(ItemSlotData slot, Inventory from, Inventory to, string toName, Amount amount)
        {
            if (slot == null || slot.ID == null || from == null || to == null) return;
            if (slot.currentAmount <= 0)
            {
                // A slot locked to its kind of goods stays when empty: the game ignores a click on it.
                SpeechService.Say(Loc.Get("state_empty"), true);
                return;
            }
            int n;
            switch (amount)
            {
                case Amount.Half: n = slot.currentAmount / 2; break;
                case Amount.One: n = 1; break;
                default: n = slot.currentAmount; break;
            }
            if (n <= 0)
            {
                SpeechService.Say(Loc.Get("transfer_too_few"), true);
                return;
            }
            if (!to.IsItemsStoreAbleSilent(slot.ID))
            {
                AudioCues.Play(Cue.Error);
                SpeechService.Say(Loc.Get("transfer_not_storable", GameText.Name(slot.ID), toName), true);
                return;
            }
            int before = CountOf(to, slot.ID);
            var data = amount == Amount.Stack ? slot : new ItemSlotData(slot.ID, n);
            bool ok = ResourceManager.Instance.TransferUnitToFillStack(data, from, to);
            int moved = CountOf(to, slot.ID) - before;
            if (ok && moved > 0)
            {
                SpeechService.Say(Loc.Get("transfer_done", GameText.Name(slot.ID), moved, toName), true);
            }
            // On failure the game shows its own notification (e.g. slot limit reached), which is read out.
            AccessibilityRoot.Instance.Contexts.AnnounceFocusIfChanged();
        }

        public static int CountOf(Inventory inv, Item item)
        {
            int n = 0;
            foreach (ItemSlotData s in inv.ItemList)
            {
                if (s.ID == item) n += s.currentAmount;
            }
            return n;
        }

        /// <summary>One list entry per stack in an inventory (only the stacks <paramref name="include"/> accepts).</summary>
        /// <param name="lockable">
        /// The game shows a lock button on each slot (a shelf's slots while the storage is open, game
        /// 0.7.12): a locked slot keeps its kind of goods when it empties, for Give all and Take all.
        /// Each slot is then followed by its lock, a check box.
        /// </param>
        public static void AddStacks(List<NavItem> items, Inventory inv, Inventory target, string group, string targetName, string keyPrefix, System.Func<Item, bool> include = null, bool lockable = false)
        {
            if (inv == null) return;
            if (inv.ItemList.Count == 0)
            {
                items.Add(new TextItem(Loc.Get("state_empty"), keyPrefix + ":empty") { Group = group });
                return;
            }
            var seen = new Dictionary<Item, int>();
            int shown = 0;
            foreach (ItemSlotData s in inv.ItemList.ToList())
            {
                ItemSlotData slot = s;
                if (slot.ID == null || (include != null && !include(slot.ID))) continue;
                shown++;
                seen.TryGetValue(slot.ID, out int k);
                seen[slot.ID] = k + 1;
                var item = new ActionItem(() => GameText.Stack(slot), () => Move(slot, inv, target, targetName, Amount.Stack), keyPrefix + ":" + slot.ID.name + ":" + k)
                {
                    Group = group,
                    DetailFunc = () => TextCleaner.Join(". ", GameText.ItemDetails(slot.ID), Hints.Get("hint_transfer", targetName)),
                    OnActivateAlt = () => Move(slot, inv, target, targetName, Amount.Half),
                    OnActivateThird = () => Move(slot, inv, target, targetName, Amount.One),
                };
                if (target != null && !target.IsItemsStoreAbleSilent(slot.ID)) item.ValueFunc = () => Loc.Get("transfer_cannot_go", targetName);
                items.Add(item);
                if (lockable) items.Add(LockItem(inv, slot, group, keyPrefix + ":lock:" + slot.ID.name + ":" + k));
            }
            if (shown == 0) items.Add(new TextItem(Loc.Get("category_empty"), keyPrefix + ":none") { Group = group });
        }

        /// <summary>
        /// The game's "move everything" button, which says what it moved (a sighted player sees the goods
        /// go across). When nothing moved, the game's own notice (no room...) is read, else "nothing moved".
        /// </summary>
        public static void AddAll(List<NavItem> items, Button button, Inventory to, string toName, string group, System.Func<string> label)
        {
            if (button == null || to == null || !UiUtil.IsShown(button.gameObject)) return;
            items.Add(new ActionItem(label, () =>
            {
                Dictionary<Item, int> before = GameText.Summary(to);
                UiUtil.ClickThen(button.gameObject, () =>
                {
                    var moved = new List<string>();
                    foreach (KeyValuePair<Item, int> kv in GameText.Summary(to))
                    {
                        before.TryGetValue(kv.Key, out int was);
                        if (kv.Key != null && kv.Value > was) moved.Add(Loc.Get("item_stack", GameText.Name(kv.Key), kv.Value - was));
                    }
                    if (moved.Count > 0) SpeechService.Say(Loc.Get("transfer_all_done", toName, string.Join(", ", moved.ToArray())), true);
                    else SpeechService.Say(Loc.Get("transfer_nothing"), true);
                    AccessibilityRoot.Instance.Contexts.AnnounceFocusIfChanged();
                });
            }, "all:" + button.GetInstanceID())
            {
                Group = group,
                EnabledFunc = () => button.IsInteractable(),
                TargetObject = button.gameObject,
            });
        }

        /// <summary>The lock of one slot, as the game's lock button: Enter locks or unlocks it.</summary>
        private static NavItem LockItem(Inventory inv, ItemSlotData slot, string group, string key)
        {
            return new ActionItem(() => Loc.Get("label_slot_lock", GameText.Name(slot.ID)), () =>
            {
                if (!inv.ItemList.Contains(slot)) return;
                inv.SetSlotLocked(slot, !slot.isLocked);
                SpeechService.Say(slot.isLocked ? Loc.Get("state_checked") : Loc.Get("state_unchecked"), true);
                // An empty slot that is unlocked goes away: the focus moves on.
                AccessibilityRoot.Instance.Contexts.AnnounceFocusIfChanged();
            }, key)
            {
                Group = group,
                PartOfPrevious = true,
                ValueFunc = () => slot.isLocked ? Loc.Get("state_checked") : Loc.Get("state_unchecked"),
                RoleFunc = () => Loc.Get("role_checkbox"),
                DetailFunc = () => Hints.Get("hint_slot_lock"),
            };
        }

        public static IEnumerable<string> Categories(Inventory inv)
        {
            if (inv == null) yield break;
            foreach (ItemSlotData s in inv.ItemList)
            {
                if (s.ID != null) yield return s.ID.itemCategory.ToString();
            }
        }
    }

    /// <summary>
    /// A shelf, the delivery truck or the storage, opened together with the storage (or delivery) panel.
    /// Two inventories side by side; Enter moves a stack across, Shift+Enter half, Ctrl+Enter one item.
    /// </summary>
    internal sealed class ShelfTransferContext : ScreenContext
    {
        public override string Id => "shelf";
        public override int Priority => 54;
        public override bool ResetFocusOnNewVisit => true;
        public override bool SaysLostFocus => true;

        private static ShelfPanel Target => UIPanelManager.Instance != null ? UIPanelManager.Instance._refShelfPanel : null;
        private static ShelfPanel Source => UIPanelManager.Instance != null ? UIPanelManager.Instance._refTransferPanel : null;

        public override bool IsActive()
        {
            UIPanelManager ui = UIPanelManager.Instance;
            if (ui == null || (ui._refManufacturePanel != null && ui._refManufacturePanel.gameObject.activeInHierarchy)) return false;
            ShelfPanel t = Target;
            return t != null && t.gameObject.activeInHierarchy;
        }

        private static string NameOf(ShelfPanel p)
        {
            if (p == null) return string.Empty;
            if (p._refShelfObject != null) return GameText.Name(p._refShelfObject.ID);
            return UiUtil.Text(p.shelfNameText);
        }

        public override string Title() => NameOf(Target);

        private readonly CategoryFilter _filter = new CategoryFilter(
            o => o == CategoryCycle.All ? Loc.Get("cat_all_items") : TradeContext.CategoryLabel(o),
            i => i.Key != null && (i.Key.StartsWith("t:") || i.Key.StartsWith("s:") || i.Key.StartsWith("hold:"))
                && !i.Key.EndsWith(":none") && !i.Key.EndsWith(":empty"));

        public override bool HandleInput() => (Input.ModInput.Down(KeyCode.Escape) && KeptOpen()) || _filter.HandleKeys();

        /// <summary>
        /// True (and said) while the tutorial holds the shelf open: closed, the game would open it again at once.
        /// </summary>
        public static bool KeptOpen()
        {
            TutorialManager t = SceneCache.Get<TutorialManager>();
            if (t == null || !t.IsTutorial2Complete || t.IsTutorial3finalComplete) return false;
            InputGuard.HoldUntilReleased(KeyCode.Escape);
            string no = Loc.Get("not_available_now");
            SpeechService.Say(TutorialBox.Waiting ? Hints.Add(no, "tg_next") : no, true);
            return true;
        }

        /// <summary>A closed screen starts again with every category; a popup on top keeps the choice.</summary>
        public override void OnExit()
        {
            if (!IsActive()) _filter.Cycle.Reset();
        }

        public override void Build(List<NavItem> items)
        {
            ShelfPanel t = Target;
            ShelfPanel s = Source;
            if (t == null) return;
            bool withSource = s != null && s.gameObject.activeInHierarchy;
            var categories = new List<string>(Transfer.Categories(t._refInventory));
            if (withSource) categories.AddRange(Transfer.Categories(s._refInventory));
            if (t._refShelfObject != null) categories.AddRange(t._refShelfObject.ShelfID.storeAbleItems.Where(i => i != null).Select(i => i.itemCategory.ToString()));
            _filter.Prepare(categories);
            if (_filter.Active) items.Add(_filter.Item(string.Empty));
            System.Func<Item, bool> include = i => _filter.Matches(i.itemCategory.ToString());

            string tName = NameOf(t);
            string sName = s != null ? NameOf(s) : string.Empty;
            string tGroup = TextCleaner.Join(", ", tName, GameText.Slots(t._refInventory));
            // As the game: slot locks on a shelf while goods can be moved to it.
            bool lockable = t._refShelfObject != null && t._refInventoryToTransfer != null;
            Transfer.AddStacks(items, t._refInventory, t._refInventoryToTransfer, tGroup, sName, "t", include, lockable);
            if (withSource)
            {
                string sGroup = TextCleaner.Join(", ", sName, GameText.Slots(s._refInventory));
                Transfer.AddStacks(items, s._refInventory, s._refInventoryToTransfer, sGroup, tName, "s", include);
                string actions = Loc.Get("group_actions");
                Transfer.AddAll(items, s.giveAllButton, t._refInventory, tName, actions, () => Loc.Get("label_give_all", sName, tName));
                Transfer.AddAll(items, s.takeAllButton, s._refInventory, sName, actions, () => Loc.Get("label_take_all", tName, sName));
            }
            if (UiScan.AddControl(items, t.closeButton, Loc.Get("group_actions"), () => Loc.Get("label_close")) is ButtonItem close) close.Refuses = KeptOpen;
            if (t._refShelfObject != null)
            {
                string canHold = Loc.Get("group_can_hold");
                foreach (Item it in t._refShelfObject.ShelfID.storeAbleItems)
                {
                    if (it == null || !include(it)) continue;
                    Item captured = it;
                    items.Add(new TextItem(() => TextCleaner.Join(", ", GameText.Name(captured), Loc.Get("in_storage_count", Transfer.CountOf(ResourceManager.Instance.storage, captured))), "hold:" + it.name, () => GameText.ItemDetails(captured)) { Group = canHold });
                }
            }
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_shelf");
        }
    }

    /// <summary>A machine: recipe, daily limit, progress, input and output, plus the storage panel.</summary>
    internal sealed class ManufactureContext : ScreenContext
    {
        public override string Id => "manufacture";
        public override int Priority => 55;
        // Whether the recipe chooser was open at the last rebuild, and whether it has just closed.
        private bool _chooserOpen, _chooserClosed;
        public override bool ResetFocusOnNewVisit => true;
        // (Not for the recipe chooser, whose opening and closing is said.)
        public override bool SaysLostFocus => !_chooserOpen && !_chooserClosed;

        private static ManufacturePanel Panel => UIPanelManager.Instance != null ? UIPanelManager.Instance._refManufacturePanel : null;
        private static ShelfPanel Storage => UIPanelManager.Instance != null ? UIPanelManager.Instance._refTransferPanel : null;

        public override bool IsActive()
        {
            ManufacturePanel p = Panel;
            return p != null && p.gameObject.activeInHierarchy;
        }

        public override string Title()
        {
            ManufacturePanel p = Panel;
            return p?._refManufactureObject != null ? GameText.Name(p._refManufactureObject.ID) : Loc.Get("ctx_manufacture");
        }

        public override void Build(List<NavItem> items)
        {
            ManufacturePanel p = Panel;
            if (p == null || p._refManufactureObject == null) return;
            ManufactureObject m = p._refManufactureObject;
            ShelfPanel storage = Storage;
            string storageName = storage != null ? UiUtil.Text(storage.shelfNameText) : string.Empty;
            string machine = GameText.Name(m.ID);

            bool chooser = p.allCraftRecipePanel != null && p.allCraftRecipePanel.activeInHierarchy;
            _chooserClosed = _chooserOpen && !chooser;
            _chooserOpen = chooser;
            if (chooser)
            {
                string g = Loc.Get("group_choose_recipe");
                var recipes = new List<CraftingRecipe> { null };
                recipes.AddRange(m.ManufactureID.craftingRecipe);
                foreach (CraftingRecipe r in recipes)
                {
                    CraftingRecipe recipe = r;
                    // Each card also shows the cost of a whole day at the recipe's daily maximum.
                    items.Add(new ActionItem(() => recipe == null ? Loc.Get("recipe_none")
                        : TextCleaner.Join(". ", GameText.RecipeSummary(recipe), Loc.Get("limit_cost", recipe.costMoneyPerTime * recipe.outputLimitPerDay)), () =>
                    {
                        m.SelectRecipe(recipe);
                        p.CloseAllCraftRecipePanel();
                        p.Refresh();
                        // The recipe decides what the machine takes: since 0.8.1 the game redraws the storage's half too.
                        if (Storage != null) Storage.Refresh();
                        SpeechService.Say(Loc.Get("recipe_selected", GameText.Name(recipe)), true);
                    }, "recipe:" + (recipe != null ? recipe.name : "none")) { Group = g, ValueFunc = () => m.currentRecipe == recipe ? Loc.Get("state_selected") : null });
                }
                UiScan.AddControl(items, OwnCloseButton(p.allCraftRecipePanel.transform), g, () => Loc.Get("label_close"));
                return;
            }

            string recipeGroup = Loc.Get("group_recipe");
            // The recipe card also shows the day's total cost (cost each time x the daily limit).
            items.Add(new TextItem(() => m.currentRecipe == null ? GameText.RecipeSummary(null)
                : TextCleaner.Join(". ", GameText.RecipeSummary(m.currentRecipe), Loc.Get("limit_cost", m.currentRecipe.costMoneyPerTime * m.playerLimitTime)), "cur_recipe") { Group = recipeGroup });
            UiScan.AddControl(items, p.openAllCraftRecipeButton, recipeGroup, () => Loc.Get("label_change_recipe"));
            if (m.currentRecipe != null)
            {
                System.Func<int, bool, bool> adjustLimit = null;
                items.Add(new ActionItem(() => Loc.Get("label_daily_limit"), null, "limit")
                {
                    Group = recipeGroup,
                    ValueFunc = () => GameControl.Instance.CurrentGamePhase == GamePhase.Noon
                        ? Loc.Get("manufacture_progress", m.todayDoneTime, m.playerLimitTime)
                        : Loc.Get("limit_value", m.playerLimitTime, m.currentRecipe.outputLimitPerDay),
                    DetailFunc = () => TextCleaner.Join(" ", Loc.Get("limit_cost", m.currentRecipe.costMoneyPerTime * m.playerLimitTime), Hints.Get("hint_limit")),
                    OnAdjust = (dir, large) =>
                    {
                        Button b = dir > 0 ? (large ? p.addPlayerLimitMax : p.addPlayerLimit) : (large ? p.removePlayerLimitMin : p.removePlayerLimit);
                        int step = dir * (large ? 10 : 1);
                        int before = m.playerLimitTime;
                        bool spoken = false;
                        System.Action said = () =>
                        {
                            if (spoken || m.currentRecipe == null) return;
                            spoken = true;
                            if (m.playerLimitTime == before) AudioCues.Play(Cue.Edge);
                            // The game pops up its warning when the step goes past the recipe's daily
                            // limit (its own test, on the value before the change): said with the value.
                            // The warning stays up a moment, so a step down after it does not say it again.
                            bool warned = before + step > m.currentRecipe.outputLimitPerDay;
                            string warning = warned && p.warningReachLimit != null && p.warningReachLimit.gameObject.activeInHierarchy ? UiUtil.Text(p.warningReachLimit) : null;
                            SpeechService.Say(TextCleaner.Join(". ", Loc.Get("limit_value", m.playerLimitTime, m.currentRecipe.outputLimitPerDay), warning,
                                Loc.Get("limit_cost", m.currentRecipe.costMoneyPerTime * m.playerLimitTime)), true);
                        };
                        // (The click waits while the screen is still opening: the value is said after it.
                        // A button that is not there: the value as it is, with the edge sound.)
                        if (b == null || !UiUtil.ClickThen(b.gameObject, said)) said();
                        return true;
                    },
                });
                adjustLimit = ((ActionItem)items[items.Count - 1]).OnAdjust;
                // The game's -10 and +10 buttons (Shift with Left and Right does the same; a controller
                // has no Shift).
                foreach (Button tenButton in new[] { p.removePlayerLimitMin, p.addPlayerLimitMax })
                {
                    if (tenButton == null || !tenButton.gameObject.activeInHierarchy) continue;
                    int dir = tenButton == p.addPlayerLimitMax ? 1 : -1;
                    items.Add(new ActionItem(() => Loc.Get(dir < 0 ? "step_minus_10" : "step_plus_10"), () => adjustLimit(dir, true), "limit" + (dir < 0 ? "-10" : "+10"))
                    {
                        Group = recipeGroup,
                        TargetObject = tenButton.gameObject,
                        PartOfPrevious = true,
                    });
                }
                if (p.currentCraftRecipeSlider != null && p.currentCraftRecipeSlider.gameObject.activeInHierarchy)
                {
                    Slider sl = p.currentCraftRecipeSlider;
                    items.Add(new TextItem(() => Loc.Get("craft_progress", UiUtil.Percent(sl)), "progress") { Group = recipeGroup });
                }
            }

            string inGroup = TextCleaner.Join(", ", Loc.Get("group_input"), GameText.Slots(m.InputInventory));
            Transfer.AddStacks(items, m.InputInventory, p._refInventoryToTransfer, inGroup, storageName, "in");
            string outGroup = TextCleaner.Join(", ", Loc.Get("group_output"), GameText.Slots(m.OutputInventory));
            Transfer.AddStacks(items, m.OutputInventory, p._refInventoryToTransfer, outGroup, storageName, "out");

            if (storage != null && storage.gameObject.activeInHierarchy)
            {
                string sGroup = TextCleaner.Join(", ", storageName, GameText.Slots(storage._refInventory));
                Transfer.AddStacks(items, storage._refInventory, storage._refInventoryToTransfer, sGroup, machine, "st");
                string actions = Loc.Get("group_actions");
                Transfer.AddAll(items, storage.giveAllButton, m.InputInventory, machine, actions, () => Loc.Get("label_give_all", storageName, machine));
                Transfer.AddAll(items, storage.takeAllButton, storage._refInventory, storageName, actions, () => Loc.Get("label_take_all", machine, storageName));
            }
            UiScan.AddControl(items, OwnCloseButton(p.transform), Loc.Get("group_actions"), () => Loc.Get("label_close"));
        }

        /// <summary>
        /// The close button the machine's screen and its recipe list each have. (The panel's own field for it
        /// names a button that is hidden while the machine's screen is in use.)
        /// </summary>
        private static Button OwnCloseButton(Transform panel)
        {
            Transform close = panel.Find("CloseButton");
            return close != null ? close.GetComponent<Button>() : null;
        }

        /// <summary>When the recipe list opens, start on the recipe the machine uses now.</summary>
        public override string PreferredFocusKey()
        {
            ManufacturePanel p = Panel;
            if (p == null || p._refManufactureObject == null || p.allCraftRecipePanel == null) return null;
            // The chooser just closed (a recipe was chosen): back on Change recipe.
            if (!p.allCraftRecipePanel.activeInHierarchy) return _chooserClosed && p.openAllCraftRecipeButton != null ? "btn:" + p.openAllCraftRecipeButton.GetInstanceID() : null;
            CraftingRecipe current = p._refManufactureObject.currentRecipe;
            return "recipe:" + (current != null ? current.name : "none");
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_manufacture");
        }
    }
}
