using System.Collections.Generic;
using System.Linq;
using HometownStoreAccess.Core;
using HometownStoreAccess.Game;
using HometownStoreAccess.Speech;
using HometownStoreAccess.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HometownStoreAccess.Contexts
{
    /// <summary>End-of-day summary: customers, income and expense lines, totals, next day.</summary>
    internal sealed class SummaryContext : ScreenContext
    {
        public override string Id => "summary";
        public override int Priority => 70;
        public override bool ResetFocusOnEnter => true;

        private static SummaryPanel Panel => SceneCache.Get<SummaryPanel>();

        public override bool IsActive() => Panel != null && Panel.gameObject.activeInHierarchy;

        public override string Title() => TextCleaner.Join(", ", Loc.Get("ctx_summary"), UiUtil.Text(Panel.dayText));

        public override string Intro()
        {
            SummaryPanel p = Panel;
            return TextCleaner.Join(". ",
                Loc.Get("summary_customers", Clean(p.totalCustomerText), Clean(p.totalSatisfiedCustomerText)),
                Loc.Get("summary_income", UiUtil.Text(p.sellSumText)),
                Loc.Get("summary_expense", UiUtil.Text(p.expenseSumText)),
                Loc.Get("summary_total", UiUtil.Text(p.SumText)));
        }

        private static string Clean(TMP_Text t) => UiUtil.Text(t).TrimStart('x', '/', ' ');

        public override void Build(List<NavItem> items)
        {
            SummaryPanel p = Panel;
            if (p == null) return;
            string totals = Loc.Get("group_totals");
            items.Add(new TextItem(() => Loc.Get("summary_customers", Clean(p.totalCustomerText), Clean(p.totalSatisfiedCustomerText)), "cust") { Group = totals });
            items.Add(new TextItem(() => Loc.Get("summary_income", UiUtil.Text(p.sellSumText)), "inc") { Group = totals });
            items.Add(new TextItem(() => Loc.Get("summary_expense", UiUtil.Text(p.expenseSumText)), "exp") { Group = totals });
            items.Add(new TextItem(() => Loc.Get("summary_total", UiUtil.Text(p.SumText)), "tot") { Group = totals });
            AddBills(items, p.sellParent, Loc.Get("group_income"), "sell");
            AddBills(items, p.expenseParent, Loc.Get("group_expense"), "expense");
            string actions = Loc.Get("group_actions");
            UiScan.AddControl(items, p.nextDayButton, actions);
            UiScan.AddControl(items, p.closeButton, actions, () => Loc.Get("label_close"));
        }

        private static void AddBills(List<NavItem> items, Transform parent, string group, string key)
        {
            int n = 0;
            foreach (Transform t in parent)
            {
                var bill = t.GetComponent<Content_BillList>();
                if (bill == null || !t.gameObject.activeInHierarchy) continue;
                Content_BillList b = bill;
                // "Candy, x2, 4 baht" as "Candy: 2, 4 baht" (the "x" is read as a letter).
                items.Add(new TextItem(() =>
                {
                    string name = UiUtil.Text(b.textName);
                    string amount = UiUtil.Text(b.amount).TrimStart('x', ' ');
                    return TextCleaner.Join(", ", amount.Length > 0 ? Loc.Get("item_stack", name, amount) : name, UiUtil.Text(b.cost));
                }, key + n++) { Group = group });
            }
            if (n == 0) items.Add(new TextItem(Loc.Get("summary_none"), key + ":none") { Group = group });
        }

        public override string ReadAll() => Intro();

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_summary");
        }
    }

    /// <summary>Customer groups: popularity, budget, trust level, wanted items, favourite.</summary>
    internal sealed class CustomerPanelContext : ScreenContext
    {
        public override string Id => "customers";
        // Above the map (60): these open from the map's buttons too.
        public override int Priority => 61;
        public override bool ResetFocusOnEnter => true;

        private static CustomerPanel Panel => UIPanelManager.Instance != null ? UIPanelManager.Instance.customerPanel : null;

        public override bool IsActive() => Panel != null && Panel.gameObject.activeInHierarchy;
        public override string Title() => Panel != null && Panel.showEmployeePage ? Loc.Get("ctx_employees") : Loc.Get("label_customers");

        public override bool HandleInput()
        {
            return Input.ModInput.Down(KeyCode.Escape) && KeptOpen();
        }

        /// <summary>
        /// The tutorial keeps the panel open until its note is read (the game would open it again at once): says
        /// so and returns true. For Escape and for B on a controller.
        /// </summary>
        public static bool KeptOpen()
        {
            if (Panel == null || !Panel.gameObject.activeInHierarchy) return false;
            TutorialManager t = SceneCache.Get<TutorialManager>();
            if (t == null || !t.IsTutorial5Complete || t.IsTutorial5halfComplete || t.IsInstructionShown()) return false;
            InputGuard.HoldUntilReleased(KeyCode.Escape);
            SpeechService.Say(Hints.Add(Loc.Get("not_available_now"), "tg_next"), true);
            return true;
        }

        public override void Build(List<NavItem> items)
        {
            CustomerPanel p = Panel;
            if (p == null) return;
            if (p.showEmployeePage) BuildEmployees(items, p);
            else BuildCustomers(items, p);
            // The panel's pages (game 0.7.12): its tabs, after the list so the screen still opens on it.
            string pages = Loc.Get("group_pages");
            AddTab(items, p.customerTabButton, !p.showEmployeePage, pages);
            AddTab(items, p.employeeTabButton, p.showEmployeePage, pages);
            UiScan.AddControl(items, CloseButton(p), string.Empty, () => Loc.Get("label_close"));
        }

        private static void AddTab(List<NavItem> items, Button tab, bool selected, string group)
        {
            if (tab == null || !UiUtil.IsShown(tab.gameObject)) return;
            Button b = tab;
            items.Add(new ActionItem(() => UiUtil.LabelFor(b.gameObject), () =>
            {
                // The page name, then its first entry once the game has replaced the old page's rows
                // (and once the click is made: an opening panel locks its buttons for a moment).
                UiUtil.ClickThen(b.gameObject, () =>
                {
                    string pageTitle = Panel != null && Panel.showEmployeePage ? Loc.Get("ctx_employees") : Loc.Get("label_customers");
                    SpeechService.Say(TextCleaner.Join(", ", pageTitle, Loc.Get("state_selected")), true);
                    ContextManager cm = AccessibilityRoot.Instance.Contexts;
                    cm.AfterGameUpdate(() =>
                    {
                        cm.Refresh(false);
                        int target = cm.Items.Count > 1 && cm.Items[0] is HeadingItem ? 1 : 0;
                        if (cm.Items.Count > target)
                        {
                            cm.MoveToSilently(target);
                            cm.ForgetSection();
                            cm.AnnounceFocus(includeGroup: true, interrupt: false);
                        }
                    });
                });
            }, "tab:" + b.GetInstanceID())
            {
                Group = group,
                ValueFunc = () => selected ? Loc.Get("state_selected") : null,
                TargetObject = b.gameObject,
            });
        }

        /// <summary>The employees page: each employee with what the game shows, and its Working switch.</summary>
        private static void BuildEmployees(List<NavItem> items, CustomerPanel p)
        {
            if (p.contentEmployeeGroupParent != null)
            {
                foreach (Transform t in p.contentEmployeeGroupParent)
                {
                    var g = t.GetComponent<ContentEmployeeGroup>();
                    if (g == null || !t.gameObject.activeInHierarchy) continue;
                    ContentEmployeeGroup e = g;
                    // Keyed by the employee: the game builds the rows again shortly after the panel opens.
                    string id = e.employeeProfile != null && e.employeeProfile.employeeID != null ? e.employeeProfile.employeeID.name : e.GetInstanceID().ToString();
                    items.Add(new TextItem(() => TextCleaner.Join(", ", UiUtil.Text(e.nameText), UiUtil.Text(e.statsText), Holding(e.employeeProfile)), "emp:" + id, () => UiUtil.Text(e.descriptionText)));
                    Toggle working = e.workingToggle;
                    if (working != null && working.gameObject.activeInHierarchy)
                    {
                        // Its switch belongs to the row above (not counted on its own).
                        items.Add(new ActionItem(() => Loc.Get("fixed_working"), () =>
                        {
                            UiUtil.ClickThen(working.gameObject, () => SpeechService.Say(working.isOn ? Loc.Get("state_checked") : Loc.Get("state_unchecked"), true));
                        }, "emp:" + id + ":working")
                        {
                            PartOfPrevious = true,
                            ValueFunc = () => working.isOn ? Loc.Get("state_checked") : Loc.Get("state_unchecked"),
                            RoleFunc = () => Loc.Get("role_checkbox"),
                            EnabledFunc = () => working.IsInteractable(),
                            TargetObject = working.gameObject,
                        });
                    }
                }
            }
            if (p.noEmployeeText != null && p.noEmployeeText.activeInHierarchy)
            {
                var text = p.noEmployeeText.GetComponentInChildren<TMPro.TMP_Text>(true);
                UiScan.AddText(items, text);
            }
        }

        /// <summary>"Holding: Candy: 2, ..." for the goods an employee carries (the game shows their icons).</summary>
        private static string Holding(EmployeeProfile prof)
        {
            if (prof == null || prof.handItems == null || prof.handItems.Count == 0) return null;
            var parts = new List<string>();
            foreach (ItemSlotData slot in prof.handItems)
            {
                if (slot != null && slot.ID != null) parts.Add(GameText.Stack(slot));
            }
            return parts.Count == 0 ? null : Loc.Get("fixed_holding") + ": " + string.Join(", ", parts.ToArray());
        }

        private static void BuildCustomers(List<NavItem> items, CustomerPanel p)
        {
            foreach (Transform t in p.contentCustomerGroupParent)
            {
                var g = t.GetComponent<ContentCustomerGroup>();
                if (g == null || g.customerProfile == null || !t.gameObject.activeInHierarchy) continue;
                ContentCustomerGroup group = g;
                CustomerProfile prof = g.customerProfile;
                items.Add(new ActionItem(() => Describe(prof), () =>
                {
                    UiUtil.ClickThen(group.favoriteButton.gameObject, () =>
                        SpeechService.Say(prof.IsFavorite ? Loc.Get("favorite_on") : Loc.Get("favorite_off"), true));
                }, "cust:" + prof.customerID.name)
                {
                    DetailFunc = () => TextCleaner.Join(". ", GameText.Description(prof.customerID), Looks(group), Hints.Get("hint_favorite")),
                    ValueFunc = () => prof.IsFavorite ? Loc.Get("favorite") : null,
                });
            }
        }

        /// <summary>"Looks: 4": the row shows one picture of the customer for each look they come in.</summary>
        private static string Looks(ContentCustomerGroup row)
        {
            if (row == null || row.allSpriteCustomerParent == null) return null;
            int n = 0;
            foreach (Transform t in row.allSpriteCustomerParent)
            {
                if (t.gameObject.activeSelf && t.GetComponent<Image>() != null) n++;
            }
            return n > 0 ? Loc.Get("customer_looks", n) : null;
        }

        private static Button CloseButton(CustomerPanel p)
        {
            Transform t = p.transform.Find("CloseButton");
            return t != null ? t.GetComponent<Button>() : null;
        }

        internal static string Describe(CustomerProfile prof)
        {
            Customer c = prof.customerID;
            int maxLevel = c.levelUpData.Count;
            string trust = prof.trustLevel >= maxLevel ? Loc.Get("trust_max") :
                Loc.Get("trust_level", prof.trustLevel, prof.currentExp, c.levelUpData[prof.trustLevel].requiredExp);
            string needs = string.Join(", ", prof.currentPrimaryNeedItems.Where(i => i != null).Select(GameText.Name).ToArray());
            string storeReq = prof.trustLevel < maxLevel && c.levelUpData[prof.trustLevel].requiredStoreLevel > StoreManager.Instance.StoreLevel
                ? TextCleaner.Clean(LocalizationManager.GetString("CustomerPanel", "StoreLevelRequired")) : null;
            return TextCleaner.Join(", ", GameText.Name(c), prof.GetPopularityStatus(),
                Loc.Get("budget_range", prof.currentBudgetMinMax.x, prof.currentBudgetMinMax.y), trust, storeReq,
                needs.Length > 0 ? Loc.Get("customer_needs", needs) : null);
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get(Panel != null && Panel.showEmployeePage ? "help_employees" : "help_customers");
        }
    }

    /// <summary>Event journal: current or finished events with their tasks.</summary>
    internal sealed class JournalContext : ScreenContext
    {
        public override string Id => "journal";
        // Above the map (60): these open from the map's buttons too.
        public override int Priority => 62;
        public override bool ResetFocusOnEnter => true;

        private static EventJournalPanel Panel
        {
            get
            {
                UIPanelManager ui = UIPanelManager.Instance;
                if (ui != null && ui.eventJournalPanel != null) return ui.eventJournalPanel;
                return SceneCache.Get<EventJournalPanel>();
            }
        }

        public override bool IsActive() => Panel != null && Panel.gameObject.activeInHierarchy;

        public override string Title() => TextCleaner.Join(", ", Loc.Get("label_event_journal"), Panel.checkDoneJournals ? Loc.Get("journal_done") : Loc.Get("journal_in_progress"));

        public override void Build(List<NavItem> items)
        {
            EventJournalPanel p = Panel;
            if (p == null) return;
            int i = 0;
            // The panel lists the events shown to the player in the game's order: used to name an event
            // whose title is empty.
            EventJournalManager ej = EventJournalManager.Instance;
            List<Journal> shown = ej == null ? new List<Journal>()
                : (p.checkDoneJournals ? ej.DoneJournals : ej.CurrentJournals).Where(x => x != null && x.showToPlayer).ToList();
            foreach (Transform t in p.contentParent)
            {
                var j = t.GetComponent<Content_Journal>();
                if (j == null || !t.gameObject.activeInHierarchy) continue;
                string title = UiUtil.Text(j.titleEventJournalText);
                if (string.IsNullOrEmpty(title)) title = i < shown.Count ? GameText.Name(shown[i]) : Loc.Get("journal_untitled");
                var tasks = new List<string>();
                foreach (Content_TaskJournal task in j.ChildContent.GetComponentsInChildren<Content_TaskJournal>(false))
                {
                    // The game strikes through the tasks that are already done (an event in progress can
                    // have some done); in the finished events every task is done, so it is not repeated.
                    TMP_Text line = task.descriptionText;
                    string raw = line != null ? line.text : null;
                    bool done = JournalTasks.IsDone(raw) || (line != null && (line.fontStyle & FontStyles.Strikethrough) != 0);
                    string text = JournalTasks.Describe(raw, markDone: false);
                    if (text.Length == 0) continue;
                    tasks.Add(done && !p.checkDoneJournals ? Loc.Get("task_done", text) : text);
                }
                string group = title;
                // The event's heading says how many tasks it has; an event without tasks still gets a line.
                if (tasks.Count == 0) items.Add(new TextItem(() => Loc.Get("task_count", tasks.Count), "j" + i) { Group = group });
                int k = 0;
                foreach (string task in tasks) items.Add(new TextItem(task, "j" + i + "t" + k++) { Group = group });
                i++;
            }
            if (i == 0 && p.ongoingEventJournal != null && p.ongoingEventJournal.activeInHierarchy)
            {
                UiScan.AddText(items, p.ongoingEventJournal.GetComponent<TMP_Text>());
            }
            string actions = Loc.Get("group_actions");
            // The game's captions for these are Thai in every language. Only one shows at a time.
            if (p.eventInprogressButton != null && p.eventInprogressButton.gameObject.activeInHierarchy)
            {
                items.Add(new ActionItem(() => Loc.Get("label_show_view", Loc.Get("journal_in_progress")), () => SwitchView(0), "view") { Group = actions });
            }
            else if (p.eventDoneButton != null && p.eventDoneButton.gameObject.activeInHierarchy)
            {
                items.Add(new ActionItem(() => Loc.Get("label_show_view", Loc.Get("journal_done")), () => SwitchView(0), "view") { Group = actions });
            }
            Transform close = p.transform.Find("Close");
            if (close != null) UiScan.AddControl(items, close.GetComponent<Button>(), actions, () => Loc.Get("label_close"));
        }

        /// <summary>Ctrl+Up / Ctrl+Down: the journal's two views (events in progress, finished events).</summary>
        public override bool HandleInput()
        {
            if (!Input.ModInput.Ctrl || !(Input.ModInput.Down(KeyCode.UpArrow) || Input.ModInput.Down(KeyCode.DownArrow))) return false;
            return SwitchView(Input.ModInput.Down(KeyCode.DownArrow) ? 1 : -1);
        }

        /// <summary>
        /// Shows the other view, then reads its name and first event. The views go in the order events in
        /// progress, finished events: Ctrl+Down goes to the next, Ctrl+Up to the previous, round the ends
        /// only with "Wrap around" on; <paramref name="direction"/> 0 (Enter on the item) always switches.
        /// </summary>
        private bool SwitchView(int direction)
        {
            EventJournalPanel p = Panel;
            if (p == null) return false;
            Button b = p.eventInprogressButton != null && p.eventInprogressButton.gameObject.activeInHierarchy ? p.eventInprogressButton : p.eventDoneButton;
            if (b == null || !b.gameObject.activeInHierarchy) return false;
            // 0: events in progress, 1: finished events.
            int now = p.checkDoneJournals ? 1 : 0;
            bool wraps = direction != 0 && now + direction != 1 - now;
            if (wraps && !NavSettings.Wrap)
            {
                Audio.AudioCues.Play(Audio.Cue.Edge);
                SpeechService.Say(Title(), true);
                return true;
            }
            Audio.AudioCues.Play(wraps ? Audio.Cue.Wrap : Audio.Cue.Move);
            UiUtil.ClickThen(b.gameObject, () =>
            {
                SpeechService.Say(Title(), true);
                // The game puts the other view's events in now and removes the old ones at the end of the
                // frame: the first event is read once they are gone (its heading's name is said with it).
                ContextManager cm = AccessibilityRoot.Instance.Contexts;
                cm.AfterGameUpdate(() =>
                {
                    cm.Refresh(false);
                    cm.MoveToSilently(cm.Items.Count > 1 && cm.Items[0] is HeadingItem ? 1 : 0);
                    cm.ForgetSection();
                    cm.AnnounceFocus(includeGroup: true, interrupt: false);
                });
            });
            return true;
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_journal");
        }
    }

    /// <summary>Characters met so far.</summary>
    internal sealed class CharacterCollectionContext : ScreenContext
    {
        public override string Id => "characters";
        // Above the map (60): these open from the map's buttons too.
        public override int Priority => 67;
        public override bool ResetFocusOnEnter => true;

        private static CharacterCollectionPanel Panel
        {
            get
            {
                UIPanelManager ui = UIPanelManager.Instance;
                if (ui != null && ui.characterCollectionPanel != null) return ui.characterCollectionPanel;
                return SceneCache.Get<CharacterCollectionPanel>();
            }
        }

        public override bool IsActive() => Panel != null && Panel.gameObject.activeInHierarchy;
        public override string Title() => TextCleaner.Join(", ", Loc.Get("ctx_characters"), UiUtil.Text(Panel.progressCountText));

        public override void Build(List<NavItem> items)
        {
            CharacterCollectionPanel p = Panel;
            if (p == null) return;
            var entries = new List<Content_CharacterPortrait>();
            foreach (Transform t in p.contentParent)
            {
                var c = t.GetComponent<Content_CharacterPortrait>();
                if (c != null && t.gameObject.activeInHierarchy) entries.Add(c);
            }
            // While the game rebuilds the book, its old entries are still there for a frame: the new ones come last.
            int total = CharacterCollectionManager.Instance?.GetCollectibleCharacters()?.Count ?? entries.Count;
            if (total > 0 && entries.Count > total) entries.RemoveRange(0, entries.Count - total);
            int i = 0;
            foreach (Content_CharacterPortrait c in entries)
            {
                Content_CharacterPortrait portrait = c;
                int number = i + 1;
                items.Add(new TextItem(() =>
                {
                    string n = UiUtil.Text(portrait.nameText);
                    // Characters not met yet all look the same ("???"): say which one it is.
                    if (n == "???") return Loc.Get("character_numbered", number, Loc.Get("character_unknown"));
                    // A character the game has no name for: the name the conversations give them.
                    if (n.Length == 0) n = BookName(number - 1) ?? Loc.Get("character_number", number);
                    return TextCleaner.Join(", ", n, UiUtil.Text(portrait.descriptionText));
                }, "char" + i++));
            }
            Transform close = p.transform.Find("Close");
            if (close != null) UiScan.AddControl(items, close.GetComponent<Button>(), string.Empty, () => Loc.Get("label_close"));
        }

        /// <summary>The name the conversations give the book's entry at that place (the game has none for some).</summary>
        private static string BookName(int index)
        {
            try
            {
                List<CharacterPortrait> all = CharacterCollectionManager.Instance?.GetCollectibleCharacters();
                if (all == null || index < 0 || index >= all.Count || all[index] == null) return null;
                return DialogContext.NameForCharacter(PortraitFaces.CharacterKey(all[index].name), all[index].name);
            }
            catch (System.Exception e)
            {
                Log.Debug("Character book name: " + e.Message);
                return null;
            }
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_characters");
        }
    }

    /// <summary>The storage summary pop-up (all items in storage and on shelves).</summary>
    internal sealed class StorageSummaryContext : ScreenContext
    {
        public override string Id => "storage_summary";
        // Above the map (60): these open from the map's buttons too.
        public override int Priority => 66;
        public override bool ResetFocusOnEnter => true;

        private static StorageSummaryPanel Panel
        {
            get
            {
                foreach (StorageSummaryPanel p in SceneCache.All<StorageSummaryPanel>())
                {
                    if (p != null && p.panelRoot != null && p.panelRoot.activeInHierarchy) return p;
                }
                return null;
            }
        }

        public override bool IsActive() => Panel != null;
        public override string Title() => Loc.Get("ctx_storage_summary");

        private readonly CategoryFilter _filter = new CategoryFilter(
            o => o == CategoryCycle.All ? Loc.Get("cat_all_items") : TradeContext.CategoryLabel(o),
            i => i.Key != null && i.Key.StartsWith("stock:"));

        public override bool HandleInput()
        {
            // The game does not close this list on Escape (it opens the pause menu instead).
            if (Input.ModInput.Down(KeyCode.Escape) && CloseOpen()) return true;
            return _filter.HandleKeys();
        }

        /// <summary>Closes the open stock list; false when none is open.</summary>
        public static bool CloseOpen()
        {
            StorageSummaryPanel p = Panel;
            if (p == null) return false;
            InputGuard.HoldUntilReleased(KeyCode.Escape);
            // The tutorial keeps the list open until its note is read (the game would open it again at once).
            if (p.KeepOpen)
            {
                SpeechService.Say(Hints.Add(Loc.Get("not_available_now"), "tg_next"), true);
                return true;
            }
            int mark = Audio.AudioCues.GameSoundMark;
            p.Close();
            Audio.AudioCues.PlayUnlessGame(Audio.Cue.Close, mark);
            return true;
        }

        /// <summary>A closed screen starts again with every category; a popup on top keeps the choice.</summary>
        public override void OnExit()
        {
            if (!IsActive()) _filter.Cycle.Reset();
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_storage_summary");
        }

        public override void Build(List<NavItem> items)
        {
            StorageSummaryPanel p = Panel;
            if (p == null) return;
            ResourceManager rm = ResourceManager.Instance;
            Dictionary<Item, int> storage = rm.AllResourceInStorage();
            Dictionary<Item, int> shelves = rm.AllResourceOnSelf();
            // Since game 0.7.12 the list also counts the goods the delivery truck holds.
            Dictionary<Item, int> delivery = rm.delivery != null ? rm.delivery.SummaryItemDictionary() : new Dictionary<Item, int>();
            int Amount(Dictionary<Item, int> d, Item i) => d.TryGetValue(i, out int n) ? n : 0;
            var all = storage.Keys.Union(shelves.Keys).Union(delivery.Keys)
                .Where(i => i != null && Amount(storage, i) + Amount(shelves, i) + Amount(delivery, i) > 0)
                .OrderBy(GameText.Name).ToList();
            // The game's header ("All items: 42 (5 kinds)"), storage slots and delivery lines.
            int sum = all.Sum(i => Amount(storage, i) + Amount(shelves, i) + Amount(delivery, i));
            items.Add(new TextItem(() => HeaderLine(p, sum, all.Count), "stock_total"));
            if (p.slotsText != null && p.slotsText.gameObject.activeInHierarchy && UiUtil.Text(p.slotsText).Length > 0)
                items.Add(new TextItem(() => UiUtil.Text(p.slotsText), "stock_slots"));
            if (p.deliveryText != null && p.deliveryText.gameObject.activeInHierarchy && UiUtil.Text(p.deliveryText).Length > 0)
                items.Add(new TextItem(() => UiUtil.Text(p.deliveryText), "stock_delivery"));
            _filter.Prepare(all.Select(i => i.itemCategory.ToString()));
            if (_filter.Active) items.Add(_filter.Item(string.Empty));
            foreach (Item it in all)
            {
                if (!_filter.Matches(it.itemCategory.ToString())) continue;
                Item item = it;
                int inStorage = Amount(storage, item), onShelves = Amount(shelves, item), inDelivery = Amount(delivery, item);
                int total = inStorage + onShelves + inDelivery;
                items.Add(new TextItem(() => inDelivery > 0
                    ? Loc.Get("stock_line_delivery", GameText.Name(item), total, inStorage, onShelves, inDelivery)
                    : Loc.Get("stock_line", GameText.Name(item), total, inStorage, onShelves), "stock:" + item.name, () => TextCleaner.Join(". ", GameText.ItemDetails(item), RestockCheck.WhereOnShelves(item))));
            }
            items.Add(new ActionItem(() => Loc.Get("label_close"), () => CloseOpen(), "close") { OwnSound = true });
        }

        /// <summary>
        /// The game's own header ("All items: 42 (5 kinds)", "Nothing in stock"; the game refreshes it as
        /// the panel opens and twice a second), or the mod's words when it shows none.
        /// </summary>
        private static string HeaderLine(StorageSummaryPanel p, int total, int kinds)
        {
            string head = p.headerText != null ? UiUtil.Text(p.headerText) : string.Empty;
            if (head.Length > 0) return head;
            return kinds == 0 ? Loc.Get("nothing_in_stock") : Loc.Get("stock_total", total, kinds);
        }
    }

    /// <summary>Choose the look of a cashier counter.</summary>
    internal sealed class CashierSkinContext : ScreenContext
    {
        public override string Id => "cashier_skin";
        public override int Priority => 53;
        public override bool ResetFocusOnNewVisit => true;

        private static SelectCashierSkinPanel Panel => UIPanelManager.Instance != null ? UIPanelManager.Instance.selectCashierSkinPanel : null;

        public override bool IsActive() => Panel != null && Panel.gameObject.activeInHierarchy;
        public override string Title() => Loc.Get("ctx_cashier_skin");

        private static readonly System.Text.RegularExpressions.Regex TrailingNumber = new System.Text.RegularExpressions.Regex(@"_\d+$", System.Text.RegularExpressions.RegexOptions.Compiled);

        private static string SkinName(Sprite s)
        {
            if (s == null) return "?";
            string n = s.name.StartsWith("Cashier_") ? s.name.Substring(8) : s.name;
            n = TrailingNumber.Replace(n, string.Empty);
            // The game shows only pictures; the mod names a look after its file. Plain words (default,
            // cat, frozen) are translated; names of people stay as they are.
            string name = TextCleaner.HumanizeName(n);
            string key = "skin_" + name.ToLowerInvariant().Replace(' ', '_');
            return Loc.Has(Loc.Language, key) || Loc.Has(Loc.English, key) ? Loc.Get(key) : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name);
        }

        public override void Build(List<NavItem> items)
        {
            SelectCashierSkinPanel p = Panel;
            if (p == null) return;
            string skins = Loc.Get("group_skins");
            foreach (Transform t in p.parent)
            {
                var skin = t.GetComponent<SkinPrefab>();
                if (skin == null || !t.gameObject.activeInHierarchy) continue;
                SkinPrefab sp = skin;
                // (Choosing one only frames its picture: said here. Confirm puts it on the cashier.)
                items.Add(new ActionItem(() => SkinName(sp.skinImage.sprite), () => UiUtil.ClickThen(sp.button.gameObject, () =>
                {
                    if (p._selectedSprite == sp.skinImage.sprite) SpeechService.Say(Loc.Get("state_selected"), true);
                }), "skin:" + sp.GetInstanceID())
                {
                    Group = skins,
                    EnabledFunc = () => sp.button.IsInteractable(),
                    TargetObject = sp.button.gameObject,
                    ValueFunc = () => p._selectedSprite == sp.skinImage.sprite ? Loc.Get("state_selected") : null,
                });
            }
            string actions = Loc.Get("group_actions");
            items.Add(new TextItem(() => Loc.Get("skin_current", SkinName(p._selectedSprite)), "current") { Group = actions });
            UiScan.AddControl(items, p.selectSkinButton, actions, () => Loc.Get("label_confirm_skin"));
            UiScan.AddControl(items, p.closeButton, actions, () => Loc.Get("label_close"));
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_cashier_skin");
        }
    }

    /// <summary>Vehicle shop: current and next vehicle, upgrade price.</summary>
    internal sealed class VehicleContext : ScreenContext
    {
        public override string Id => "vehicle";
        public override int Priority => 63;
        public override bool ResetFocusOnNewVisit => true;

        private static VehiclePanel Panel => UIPanelManager.Instance != null ? UIPanelManager.Instance.vehiclePanel : null;

        public override bool IsActive() => Panel != null && Panel.gameObject.activeInHierarchy;
        public override string Title() => Loc.Get("ctx_vehicle");

        public override void Build(List<NavItem> items)
        {
            VehiclePanel p = Panel;
            if (p == null) return;
            LocationTradeManager lt = LocationTradeManager.Instance;
            items.Add(new TextItem(() => Loc.Get("vehicle_current", GameText.VehicleName(lt.currentVehicle), lt.GetMaxTravelPoint(lt.currentVehicle)), "cur"));
            if (lt.currentVehicle != Vehicle.Car)
            {
                Vehicle next = lt.GetNextVehicle(lt.currentVehicle);
                items.Add(new TextItem(() => Loc.Get("vehicle_next", GameText.VehicleName(next), lt.GetMaxTravelPoint(next)), "next"));
            }
            else
            {
                items.Add(new TextItem(Loc.Get("vehicle_best"), "best"));
            }
            UiScan.AddControl(items, p.upgradeButton, string.Empty, () => UiUtil.Text(p.upgradeButtonText));
            items.Add(new TextItem(() => GameText.Money(ResourceManager.Instance.cash), "cash"));
            Transform close = p.transform.Find("Close Button");
            if (close != null) UiScan.AddControl(items, close.GetComponent<Button>(), string.Empty, () => Loc.Get("label_close"));
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_vehicle");
        }
    }

    /// <summary>
    /// Lottery stand: scratch the hint card (done for you), pick a number, buy tickets, check the draw.
    /// </summary>
    internal sealed class LotteryContext : ScreenContext
    {
        public override string Id => "lottery";
        public override int Priority => 64;
        public override bool ResetFocusOnNewVisit => true;

        private static LotteryPanel Panel => UIPanelManager.Instance != null ? UIPanelManager.Instance.lotteryPanel : null;

        public override bool IsActive() => Panel != null && Panel.gameObject.activeInHierarchy;
        public override string Title() => Loc.Get("ctx_lottery");
        // The vendor's bubble shows only after a draw: its words are said when it is there.
        public override string Intro()
        {
            LotteryPanel p = Panel;
            return p != null && p.messageBubble != null && p.messageBubble.activeInHierarchy ? UiUtil.Text(p.vendorMessageText) : null;
        }

        private bool _resultShown;
        private bool _checked;

        public override void OnEnter()
        {
            LotteryPanel p = Panel;
            _resultShown = p != null && p.messageBubble != null && p.messageBubble.activeInHierarchy;
            _checked = p != null && p.isChecked;
        }

        /// <summary>"Check the results" draws for ~2.3 s, then reveals the winning number and vendor message.</summary>
        public override void Tick()
        {
            LotteryPanel p = Panel;
            if (p == null) return;
            bool shown = p.messageBubble != null && p.messageBubble.activeInHierarchy;
            if (p.isChecked && !_checked && !shown)
            {
                SpeechService.Say(Loc.Get("lottery_drawing"), true, MsgCategory.Events);
            }
            _checked = p.isChecked;
            if (shown && !_resultShown)
            {
                // RebuildTicketList calls Destroy() on the old Pending rows in the same frame it activates
                // messageBubble: wait for Unity to finish destroying them so tickets are not read twice.
                ContextManager cm = AccessibilityRoot.Instance.Contexts;
                cm.AfterGameUpdate(() =>
                {
                    LotteryPanel lp = Panel;
                    if (lp == null || !lp.gameObject.activeInHierarchy) return;
                    var parts = new List<string> { Loc.Get("lottery_winning", WinningNumber(lp)) };
                    TMP_Text bubble = lp.messageBubble != null ? lp.messageBubble.GetComponentInChildren<TMP_Text>() : null;
                    if (bubble != null) parts.Add(UiUtil.Text(bubble));
                    // (The winning ticket first: it could stand after many that lost.)
                    string won = lp.winningNumberValue.ToString("00");
                    foreach (LotteryTicketRow row in CurrentTicketRows(lp).OrderBy(r => UiUtil.Text(r.numberText).Contains(won) ? 0 : 1))
                    {
                        parts.Add(TextCleaner.Join(", ", UiUtil.Text(row.numberText), UiUtil.Text(row.statusText)));
                    }
                    parts.Add(Loc.Get("lottery_money", UiUtil.Text(lp.currentMoney)));
                    SpeechService.Say(TextCleaner.Join(". ", parts.ToArray()), true, MsgCategory.Events);
                    cm.Refresh(false);
                });
            }
            _resultShown = shown;
        }

        private static List<LotteryTicketRow> CurrentTicketRows(LotteryPanel p)
        {
            var rows = new List<LotteryTicketRow>();
            if (p == null || p.ticketListContent == null) return rows;
            foreach (Transform t in p.ticketListContent)
            {
                var row = t.GetComponent<LotteryTicketRow>();
                if (row != null && t.gameObject.activeInHierarchy) rows.Add(row);
            }
            int expected = p.boughtNumbers != null ? p.boughtNumbers.Count : rows.Count;
            if (expected >= 0 && rows.Count > expected) rows.RemoveRange(0, rows.Count - expected);
            return rows;
        }

        private static bool HasMatchingUnboughtNumber(LotteryPanel p)
        {
            if (p == null || p.boughtNumbers == null) return true;
            int min = p.hintIsMoreThan ? (p.hintBound + 1) : 0;
            int max = p.hintIsMoreThan ? 99 : (p.hintBound - 1);
            for (int i = min; i <= max; i++)
            {
                if (!p.boughtNumbers.Contains(i)) return true;
            }
            return false;
        }

        public override void Build(List<NavItem> items)
        {
            LotteryPanel p = Panel;
            if (p == null) return;
            string scratch = UiUtil.Text(p.scratchHeaderLabel);
            if (!p.isScratchOff)
            {
                items.Add(new ActionItem(() => Loc.Get("lottery_scratch"), () =>
                {
                    p.scratchArea.ForceReveal();
                    p.OnScratchComplete();
                    SpeechService.Say(UiUtil.Text(p.hintText), true);
                }, "scratch") { Group = scratch });
            }
            else
            {
                // (The card's own key: the hint was said when it was scratched, not again as a new entry.)
                items.Add(new TextItem(() => UiUtil.Text(p.hintText), "scratch") { Group = scratch });
            }
            if (p.buyPanel != null && p.buyPanel.activeInHierarchy)
            {
                string buy = UiUtil.Text(p.buyHeaderLabel);
                items.Add(new ActionItem(() => Loc.Get("lottery_number"), () => SpeechService.Say(Hints.On ? Loc.Get("hint_slider") : UiUtil.Text(p.selectNumberText), true), "number")
                {
                    Group = buy,
                    RoleFunc = () => Loc.Get("role_slider"),
                    ValueFunc = () => UiUtil.Text(p.selectNumberText),
                    DetailFunc = () => UiUtil.Text(p.selectHintLabel),
                    OnAdjust = (dir, large) =>
                    {
                        StepNumber(p, dir * (large ? 10 : 1));
                        return true;
                    },
                });
                // The game's -10 and +10 buttons next to the number (Shift with Left and Right does the
                // same; a controller has no Shift).
                foreach (int step in new[] { -10, 10 })
                {
                    Button b = step < 0 ? p.minus10Button : p.plus10Button;
                    if (b == null || !b.gameObject.activeInHierarchy) continue;
                    int s = step;
                    items.Add(new ActionItem(() => Loc.Get(s < 0 ? "step_minus_10" : "step_plus_10"), () => StepNumber(p, s), "number" + s)
                    {
                        Group = buy,
                        TargetObject = b.gameObject,
                        PartOfPrevious = true,
                    });
                }
                if (p.diceButton != null && p.diceButton.gameObject.activeInHierarchy)
                {
                    items.Add(new ActionItem(() => Loc.Get("lottery_random"), () =>
                    {
                        if (!HasMatchingUnboughtNumber(p))
                        {
                            Audio.AudioCues.Play(Audio.Cue.Edge);
                            SpeechService.Say(Loc.Get("lottery_dice_none"), true);
                            return;
                        }
                        UiUtil.ClickThen(p.diceButton.gameObject, () => SpeechService.Say(UiUtil.Text(p.selectNumberText), true));
                    }, "dice") { Group = buy, TargetObject = p.diceButton.gameObject });
                }
                if (p.buyButton != null && p.buyButton.gameObject.activeInHierarchy)
                {
                    items.Add(new ActionItem(() => UiUtil.Text(p.buyButtonLabel), () =>
                    {
                        string number = UiUtil.Text(p.selectNumberText);
                        string moneyBefore = UiUtil.Text(p.currentMoney);
                        // The ticket message says the money left.
                        EventAnnouncer.QuietCash(a => a < 0);
                        bool clicked = UiUtil.ClickThen(p.buyButton.gameObject, () =>
                        {
                            EventAnnouncer.ClearCashQuiet();
                            // Not enough money or already bought: the game shows a notice, which is read instead.
                            string moneyAfter = UiUtil.Text(p.currentMoney);
                            if (moneyAfter != moneyBefore) SpeechService.Say(Loc.Get("lottery_bought", number, moneyAfter), true, MsgCategory.Shop);
                        });
                        if (!clicked) EventAnnouncer.ClearCashQuiet();
                    }, "buy") { Group = buy, TargetObject = p.buyButton.gameObject, EnabledFunc = () => p.buyButton.interactable });
                }
                items.Add(new TextItem(() => Loc.Get("lottery_money", UiUtil.Text(p.currentMoney)), "money") { Group = buy });
            }
            if (p.checkPanel != null && p.checkPanel.activeInHierarchy)
            {
                string check = UiUtil.Text(p.checkHeaderLabel);
                items.Add(new TextItem(() => Loc.Get("lottery_winning", WinningNumber(p)), "winning") { Group = check });
                UiScan.AddControl(items, p.checkLotteryButton, check, () => UiUtil.Text(p.checkButtonLabel));
                string history = UiUtil.Text(p.historyHeaderLabel);
                int n = 0;
                foreach (LotteryTicketRow row in CurrentTicketRows(p))
                {
                    LotteryTicketRow r = row;
                    items.Add(new TextItem(() => TextCleaner.Join(", ", UiUtil.Text(r.numberText), UiUtil.Text(r.statusText)), "ticket" + n++) { Group = history });
                }
            }
            if (p.messageBubble != null && p.messageBubble.activeInHierarchy)
            {
                UiScan.AddText(items, p.messageBubble.GetComponentInChildren<TMP_Text>());
            }
            Transform close = p.transform.Find("Close Button");
            if (close != null) UiScan.AddControl(items, close.GetComponent<Button>(), string.Empty, () => Loc.Get("label_close"));
        }

        /// <summary>Changes the chosen number as the game's buttons do (00 to 99), with the edge sound at the ends.</summary>
        private static void StepNumber(LotteryPanel p, int step)
        {
            int before = p.currentSelectedNumber;
            p.ChangeSelectedNumber(step);
            if (p.currentSelectedNumber == before) Audio.AudioCues.Play(Audio.Cue.Edge);
            SpeechService.Say(UiUtil.Text(p.selectNumberText), true);
        }

        /// <summary>The winning number; "??" (the game's sign that today's draw has not happened) is said in words.</summary>
        private static string WinningNumber(LotteryPanel p)
        {
            string n = UiUtil.Text(p.winningNumberText);
            return n.Trim('?').Length == 0 ? Loc.Get("lottery_not_drawn") : n;
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_lottery");
        }
    }
}
