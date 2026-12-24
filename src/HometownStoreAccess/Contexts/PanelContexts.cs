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
        // (The toolbar may be right under it, on the button that is "Open shop" in the morning.)
        public override bool GuardsEnterOnExit => true;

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
                    items.Add(new TextItem(() => TextCleaner.Join(", ", UiUtil.Text(e.nameText), Holding(e.employeeProfile)), "emp:" + id, () => UiUtil.Text(e.descriptionText)));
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
            foreach (ContentCustomerGroup g in Cards(p))
            {
                CustomerProfile prof = g.customerProfile;
                // (The game makes all the cards again when a favourite changes: always the card there now.)
                ContentCustomerGroup Card() => Cards(p).FirstOrDefault(c => c.customerProfile == prof);
                items.Add(new ActionItem(() => Describe(prof), () =>
                {
                    GameObject Star() => Card()?.favoriteButton?.gameObject;
                    UiUtil.ClickThen(Star(), () =>
                        SpeechService.Say(prof.IsFavorite ? Loc.Get("favorite_on") : Loc.Get("favorite_off"), true), Star);
                }, "cust:" + prof.customerID.name)
                {
                    DetailFunc = () => TextCleaner.Join(". ", GameText.Description(prof.customerID), Looks(Card()), Hints.Get("hint_favorite")),
                    ValueFunc = () => prof.IsFavorite ? Loc.Get("favorite") : null,
                });
            }
        }

        /// <summary>The customers' cards in reading order (since game 0.8.2 they stand two to a row).</summary>
        internal static IEnumerable<ContentCustomerGroup> Cards(CustomerPanel p) =>
            p.contentCustomerGroupParent.GetComponentsInChildren<ContentCustomerGroup>(false)
                .Where(g => g.customerProfile != null && g.customerProfile.customerID != null);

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
            Dictionary<Item, int> delivery = rm.delivery != null ? GameText.Summary(rm.delivery) : new Dictionary<Item, int>();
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
    /// Lottery stand (game 0.8.2): pay once a day, pick one of nine numbered tickets, and the winning number is drawn.
    /// </summary>
    internal sealed class LotteryContext : ScreenContext
    {
        public override string Id => "lottery";
        public override int Priority => 64;
        public override bool ResetFocusOnNewVisit => true;

        private static LuckyDrawPanel Panel => UIPanelManager.Instance != null ? UIPanelManager.Instance.luckyDrawPanel : null;

        public override bool IsActive() => Panel != null && Panel.gameObject.activeInHierarchy;
        public override string Title() => Loc.Get("ctx_lottery");

        /// <summary>After the day's draw: how it went, and the vendor's words, which the game shows only then.</summary>
        public override string Intro()
        {
            LuckyDrawPanel p = Panel;
            return p != null && Drawn(p) ? TextCleaner.Join(". ", UiUtil.Text(p.resultText), UiUtil.Text(p.messageText)) : null;
        }

        private bool _drawing;

        public override void OnEnter()
        {
            LuckyDrawPanel p = Panel;
            _drawing = p != null && p.isDrawing;
        }

        /// <summary>Picking a ticket turns the number wheels for about 2.4 s; then the result is shown.</summary>
        public override void Tick()
        {
            LuckyDrawPanel p = Panel;
            if (p == null || p.isDrawing == _drawing) return;
            _drawing = p.isDrawing;
            if (_drawing)
            {
                SpeechService.Say(Loc.Get("lottery_drawing"), true, MsgCategory.Events);
            }
            else if (p.hasPicked)
            {
                SpeechService.Say(TextCleaner.Join(". ",
                    Loc.Get("lottery_winning", WinningNumber(p)),
                    UiUtil.Text(p.resultText),
                    Loc.Get("lottery_money", UiUtil.Text(p.currentMoneyText)),
                    UiUtil.Text(p.messageText)), true, MsgCategory.Events);
            }
        }

        /// <summary>Closed while the wheels turned: the prize, which was not said at the pick, is in the money shown now.</summary>
        public override void OnExit()
        {
            LuckyDrawPanel p = Panel;
            if (!_drawing || p == null || IsActive()) return;
            _drawing = false;
            if (Plugin.Settings.AnnounceCashChanges.Value && p.hasPicked && p.pickedIndex == p.winningIndex)
            {
                SpeechService.Say(Loc.Get("cash_plus", p.Setting.reward, ResourceManager.Instance.cash), false, MsgCategory.Sales);
            }
        }

        /// <summary>The result is on screen (the prize is paid as the ticket is picked, before the wheels stop).</summary>
        private static bool Drawn(LuckyDrawPanel p) => p.hasPicked && !p.isDrawing;

        public override void Build(List<NavItem> items)
        {
            LuckyDrawPanel p = Panel;
            if (p == null) return;
            string booth = UiUtil.Text(p.ticketHeaderLabel);
            // (Until the day's price is paid, the nine tickets are locked and show only question marks.)
            for (int i = 0; p.hasPaid && i < p.tickets.Length; i++) items.Add(Ticket(p, i, booth));
            items.Add(new ActionItem(() => UiUtil.Text(p.buyButtonLabel), () => Buy(p), "buy")
            {
                Group = booth,
                TargetObject = p.buyButton.gameObject,
                EnabledFunc = () => p.buyButton.interactable,
            });
            items.Add(new TextItem(() => Loc.Get("lottery_money", UiUtil.Text(p.currentMoneyText)), "money") { Group = booth });

            string draw = UiUtil.Text(p.drawHeaderLabel);
            items.Add(new TextItem(() => Loc.Get("lottery_winning", WinningNumber(p)), "winning") { Group = draw });
            items.Add(new TextItem(() => p.isDrawing ? Loc.Get("lottery_drawing")
                : Drawn(p) ? UiUtil.Text(p.resultText)
                : Loc.Get("lottery_prize", UiUtil.Text(p.resultText)), "result") { Group = draw });
            if (p.messageBubble.activeInHierarchy) UiScan.AddText(items, p.messageText);
            Transform close = p.transform.Find("Close Button");
            if (close != null) UiScan.AddControl(items, close.GetComponent<Button>(), string.Empty, () => Loc.Get("label_close"));
        }

        private static NavItem Ticket(LuckyDrawPanel p, int index, string group)
        {
            LuckyDrawTicket t = p.tickets[index];
            string key = "ticket" + index;
            if (p.hasPicked) return new TextItem(() => TextCleaner.Join(", ", UiUtil.Text(t.numberText), Marks(p, index)), key) { Group = group };
            return new ActionItem(() => UiUtil.Text(t.numberText), () =>
            {
                // (The prize money: see LuckyDrawPickPatch.)
                UiUtil.Click(t.Button.gameObject);
            }, key) { Group = group, TargetObject = t.Button.gameObject, EnabledFunc = () => t.Button.interactable };
        }

        /// <summary>The frames the game draws round the ticket you picked and the one that won.</summary>
        private static string Marks(LuckyDrawPanel p, int index) => TextCleaner.Join(", ",
            index == p.pickedIndex ? Loc.Get("lottery_picked") : null,
            Drawn(p) && index == p.winningIndex ? Loc.Get("lottery_winner") : null);

        private static void Buy(LuckyDrawPanel p)
        {
            UiUtil.ClickThen(p.buyButton.gameObject, () =>
            {
                // Not enough money: the game shows a notice, which is read instead.
                if (!p.hasPaid) return;
                SpeechService.Say(Loc.Get("lottery_money", UiUtil.Text(p.currentMoneyText)), true, MsgCategory.Shop);
                ContextManager cm = AccessibilityRoot.Instance.Contexts;
                cm.AfterGameUpdate(() =>
                {
                    // On to the tickets, which now show their numbers.
                    cm.Refresh(false);
                    int first = cm.Items.ToList().FindIndex(x => x.Key == "ticket0");
                    if (first < 0) return;
                    cm.MoveToSilently(first);
                    cm.ForgetSection();
                    cm.AnnounceFocus(includeGroup: true, interrupt: false);
                });
            });
        }

        /// <summary>The number on the wheels; until the draw is over (the game shows "???"), that in words.</summary>
        private static string WinningNumber(LuckyDrawPanel p) =>
            Drawn(p) ? string.Concat(p.wheelTexts.Select(w => UiUtil.Text(w)).ToArray()) : Loc.Get("lottery_not_drawn");

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_lottery");
        }
    }
}
