using System.Collections.Generic;
using System.Linq;
using HometownStoreAccess.Audio;
using HometownStoreAccess.Core;
using HometownStoreAccess.Game;
using HometownStoreAccess.Input;
using HometownStoreAccess.Speech;
using HometownStoreAccess.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HometownStoreAccess.Contexts
{
    /// <summary>
    /// The shop view with no panel open: a cursor moves along the shop floor. Left/Right step one cell,
    /// Up/Down jump between buildings, Enter opens the building, Tab switches to the toolbar.
    /// </summary>
    internal sealed class FloorContext : ScreenContext
    {
        public static bool ToolbarOpen;

        public override string Id => "floor";
        public override int Priority => 10;
        public override bool UsesListNavigation => false;

        public override bool IsActive()
        {
            GameControl gc = GameControl.Instance;
            return gc != null && !ToolbarOpen && gc.CurrentGameplayMode == GameplayMode.Default && BuildingSystem.Instance != null;
        }

        public override string Title() => Loc.Get("ctx_shop", GameText.Phase());

        public override string Intro()
        {
            FloorCursor.Refresh();
            return FloorCursor.Describe();
        }

        public override void Build(List<NavItem> items) { }

        public override bool HandleInput() => FloorKeys.Handle(allowOpen: true);

        public override string ReadAll()
        {
            FloorCursor.Refresh();
            var parts = new List<string> { GameText.Phase(), GameText.Money(ResourceManager.Instance.cash) };
            foreach (BuildingObject b in BuildingSystem.Instance.allBuildings) parts.Add(GameText.BuildingSummary(b));
            return TextCleaner.Join(". ", parts.ToArray());
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_floor");
        }
    }

    /// <summary>Floor cursor keys shared by the shop view and build mode.</summary>
    internal static class FloorKeys
    {
        public static bool Handle(bool allowOpen)
        {
            bool ctrl = ModInput.Ctrl;
            if (ModInput.Down(KeyCode.LeftArrow))
            {
                if (ctrl ? FloorCursor.JumpToPointOfInterest(-1) : FloorCursor.Step(-1)) AfterMove();
                return true;
            }
            if (ModInput.Down(KeyCode.RightArrow))
            {
                if (ctrl ? FloorCursor.JumpToPointOfInterest(1) : FloorCursor.Step(1)) AfterMove();
                return true;
            }
            if (ModInput.Down(KeyCode.UpArrow))
            {
                if (ctrl) FloorScanner.ChangeCategory(-1);
                else FloorScanner.Step(-1);
                return true;
            }
            if (ModInput.Down(KeyCode.DownArrow))
            {
                if (ctrl) FloorScanner.ChangeCategory(1);
                else FloorScanner.Step(1);
                return true;
            }
            if (ModInput.Down(KeyCode.Home)) { FloorCursor.JumpToEnd(-1); AfterMove(); return true; }
            if (ModInput.Down(KeyCode.End)) { FloorCursor.JumpToEnd(1); AfterMove(); return true; }
            if (ModInput.Down(KeyCode.PageUp)) { if (FloorCursor.ChangeRow(1)) AfterRowChange(); return true; }
            if (ModInput.Down(KeyCode.PageDown)) { if (FloorCursor.ChangeRow(-1)) AfterRowChange(); return true; }
            if (ModInput.Down(KeyCode.I))
            {
                FloorCursor.Refresh();
                BuildingObject b = FloorCursor.Building;
                string text;
                if (Placement.Active) text = Placement.DescribeSpot();
                else if (FloorCursor.OnDelivery) text = TextCleaner.Join(". ", Loc.Get("delivery_truck"), Loc.Get("contents", GameText.Contents(ResourceManager.Instance.delivery)));
                else if (b != null) text = GameText.BuildingDetails(b);
                else text = FloorCursor.Describe();
                // The scanner went to a customer or an employee: first that person (who may have walked on
                // since), then what stands in the cell.
                Component person = Placement.Active ? null : FloorScanner.PersonAtScan();
                string first = person is EmployeeObject worker ? GameText.EmployeeDetails(worker) : person is CustomerObject visitor ? CustomerInfo.Describe(visitor, true) : null;
                text = TextCleaner.Join(". ", first, text, CustomerInfo.AtCursor(person as CustomerObject));
                if (FloorCursor.Row != null)
                {
                    foreach (EmployeeObject emp in FloorCursor.Floor.EmployeesAt(FloorCursor.Row, FloorCursor.X))
                    {
                        if (emp != person) text = TextCleaner.Join(". ", text, GameText.EmployeeDetails(emp));
                    }
                }
                SpeechService.Say(text, true);
                return true;
            }
            if (allowOpen && (ModInput.Down(KeyCode.Return) || ModInput.Down(KeyCode.KeypadEnter)))
            {
                FloorCursor.Refresh();
                if (FloorCursor.OnDelivery) GameActions.OpenDelivery(FloorCursor.Floor.Delivery);
                else if (FloorCursor.Building != null) GameActions.OpenBuilding(FloorCursor.Building);
                else SpeechService.Say(Loc.Get("nothing_to_open"), true);
                return true;
            }
            if (allowOpen && ModInput.Down(KeyCode.Tab))
            {
                FloorContext.ToolbarOpen = true;
                return true;
            }
            return false;
        }

        private static void AfterMove()
        {
            if (Placement.Active) Placement.Moved();
            else FloorCursor.Announce();
        }

        /// <summary>Another row (a shop with two rows): which one first ("Back room"), then the cell.</summary>
        private static void AfterRowChange()
        {
            string row = StoreFloor.RowName(FloorCursor.Row);
            if (Placement.Active) Placement.Moved(row);
            else SpeechService.Say(TextCleaner.Join(", ", row, FloorCursor.Describe()), true);
        }
    }

    /// <summary>The HUD buttons as a list (Tab from the shop floor).</summary>
    internal sealed class ToolbarContext : ScreenContext
    {
        public override string Id => "toolbar";
        public override int Priority => 11;

        public override bool IsActive()
        {
            GameControl gc = GameControl.Instance;
            if (gc == null || !FloorContext.ToolbarOpen) return false;
            if (gc.CurrentGameplayMode != GameplayMode.Default)
            {
                FloorContext.ToolbarOpen = false;
                return false;
            }
            return true;
        }

        public override string Title() => Hints.Add(Loc.Get("ctx_toolbar_title"), "hint_toolbar");

        public override void Build(List<NavItem> items)
        {
            UIPanelManager ui = UIPanelManager.Instance;
            if (ui == null) return;
            items.Add(new TextItem(StatusText.Short, "status"));
            var added = new HashSet<Selectable>();
            void Add(Selectable s, System.Func<string> label = null)
            {
                if (s == null || added.Contains(s) || !UiUtil.IsShown(s.gameObject)) return;
                added.Add(s);
                items.Add(new ButtonItem(s, label) { Refuses = Input.GameKeys.MapInTheWay });
            }
            Add(ui.nextPhase, NextPhaseLabel);
            Add(ui.skipDayButton);
            PhaseMaininterface hud = StatusText.Hud();
            if (hud != null)
            {
                // The game disables the button of the current speed; say "current" rather than "unavailable".
                foreach (Button b in new[] { hud._PauseButton, hud._X1Button, hud._X2Button, hud._X3Button })
                {
                    if (b == null || added.Contains(b) || !UiUtil.IsShown(b.gameObject)) continue;
                    added.Add(b);
                    Button speed = b;
                    items.Add(new ActionItem(() => UiUtil.LabelFor(speed.gameObject), () =>
                    {
                        // Outside opening hours the buttons can be pressed, but the game keeps its normal speed.
                        bool open = GameControl.Instance != null && GameControl.Instance.CurrentGamePhase == GamePhase.Noon;
                        if (open && speed.IsInteractable()) UiUtil.Click(speed.gameObject);
                        else if (StatusText.IsCurrentSpeed(speed, hud)) Speech.SpeechService.Say(Loc.Get("state_current"), true);
                        else
                        {
                            // The button is still marked from before closing time, but time runs at normal speed.
                            AudioCues.Play(Cue.Error);
                            Speech.SpeechService.Say(Loc.Get("pause_only_open"), true);
                        }
                    }, "speed:" + speed.name)
                    {
                        // From the real game speed: once the shop has closed the game runs at normal speed
                        // but leaves the old speed button marked.
                        ValueFunc = () => StatusText.IsCurrentSpeed(speed, hud) ? Loc.Get("state_current") : null,
                        TargetObject = speed.gameObject,
                    });
                }
            }
            if (ui.mainInterface != null)
            {
                foreach (GameObject root in ui.mainInterface)
                {
                    if (root == null || !root.activeInHierarchy) continue;
                    var tmp = new List<NavItem>();
                    UiScan.Add(tmp, root);
                    foreach (NavItem i in tmp)
                    {
                        var sel = i.Target != null ? i.Target.GetComponent<Selectable>() : null;
                        if (sel == null || added.Contains(sel)) continue;
                        if (sel is Toggle && sel.transform.parent != null && sel.transform.parent.GetComponent<MessageBoxPanel>() != null)
                        {
                            added.Add(sel);
                            items.Add(new ToggleItem((Toggle)sel, () => Loc.Get("label_customer_messages")));
                            continue;
                        }
                        added.Add(sel);
                        // (Build mode would open unseen under a map that is on its way.)
                        if (i is ButtonItem button && sel.name == "BuildButton") button.Refuses = Input.GameKeys.MapInTheWay;
                        items.Add(i);
                    }
                }
            }
            // The tutorial moves the button it teaches into its highlight layer, outside the HUD: still list it.
            GameObject highlighted = TutorialBox.HighlightLayer;
            if (highlighted != null)
            {
                var taught = new List<NavItem>();
                UiScan.Add(taught, highlighted);
                foreach (NavItem i in taught)
                {
                    var sel = i.Target != null ? i.Target.GetComponent<Selectable>() : null;
                    if (sel != null && added.Add(sel)) items.Add(i);
                }
            }
            // (With a controller this is the only way into build mode.)
            Transform build = Input.GameKeys.FindHudButton("BuildButton");
            Add(build != null ? build.GetComponent<Button>() : null, () => Loc.Get("label_build_mode"));
        }

        public static string NextPhaseLabel()
        {
            GameControl gc = GameControl.Instance;
            if (gc == null) return Loc.Get("label_next_phase");
            switch (gc.CurrentGamePhase)
            {
                case GamePhase.Morning: return Loc.Get("label_open_shop");
                case GamePhase.Noon: return GameText.ShopClosed(TimeControl.Instance) ? Loc.Get("label_go_to_map") : Loc.Get("label_shop_open_wait");
                case GamePhase.Evening: return Loc.Get("label_open_map");
                default: return Loc.Get("label_next_phase");
            }
        }

        public override bool HandleInput()
        {
            if (ModInput.Down(KeyCode.Tab) && !ModInput.Shift)
            {
                FloorContext.ToolbarOpen = false;
                return true;
            }
            return false;
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_toolbar");
        }
    }

    /// <summary>
    /// Build mode: the blueprint list plus the floor cursor for placing, moving and picking up buildings.
    /// Tab switches between the list and the floor. While a building is being placed the arrows move it.
    /// </summary>
    internal sealed class BuildContext : ScreenContext
    {
        private bool _floorMode;
        private GameplayMode _lastMode = GameplayMode.Default;
        private bool _hadTemp;
        // The blueprint being placed: the list comes back to it afterwards (the game takes it out of
        // the list while it is placed and puts it back at the end when placing is cancelled).
        private string _placingKey;
        private readonly CategoryFilter _filter = new CategoryFilter(
            o => o == Core.CategoryCycle.All ? Loc.Get("cat_all_blueprints") : TradeContext.CategoryLabel(o),
            i => i.Key != null && i.Key.StartsWith("bp:"));

        public override string Id => "build";
        public override int Priority => 40;
        public override bool UsesListNavigation => !_floorMode && !Placement.Active;

        private GameObject _cachedPanelGo;
        private BuildingPanel _cachedPanel;

        private BuildingPanel Panel
        {
            get
            {
                GameObject go = UIPanelManager.Instance != null ? UIPanelManager.Instance.buildingPanelGameObject : null;
                if (go == null) return null;
                if (go != _cachedPanelGo || _cachedPanel == null)
                {
                    _cachedPanelGo = go;
                    _cachedPanel = go.GetComponent<BuildingPanel>();
                }
                return _cachedPanel;
            }
        }

        public override bool IsActive()
        {
            bool open = IsOpen();
            // Build mode has closed: the next visit starts in the list. While it is only covered (the question
            // about a building that holds goods, the key list), the player stays where they were.
            if (!open) _floorMode = false;
            return open;
        }

        private static bool IsOpen()
        {
            GameControl gc = GameControl.Instance;
            if (gc == null) return false;
            if (gc.CurrentGameplayMode != GameplayMode.Default) return true;
            GameObject go = UIPanelManager.Instance != null ? UIPanelManager.Instance.buildingPanelGameObject : null;
            return go != null && go.activeInHierarchy;
        }

        public override void OnExit()
        {
            if (!IsActive()) _filter.Cycle.Reset();
        }

        public override void OnEnter()
        {
            _lastMode = GameControl.Instance.CurrentGameplayMode;
            // Placing ended while another screen was on top: back in the list, as when it ends here.
            if (_hadTemp && !Placement.Active && _lastMode == GameplayMode.BuildMode) _floorMode = false;
            _hadTemp = Placement.Active;
            if (_hadTemp) _held = Placement.Temp;
            FloorCursor.Refresh();
        }

        // The building in hand, and whether it is a new one: what became of it is read from it afterwards.
        private BuildingObject _held;
        private bool _heldIsNew;

        /// <summary>The building that was in hand stands somewhere new (the mouse placed it).</summary>
        private bool PlacedByMouse()
        {
            if (_held == null || !_held.IsBuild || !BuildingSystem.Instance.allBuildings.Contains(_held)) return false;
            if (_heldIsNew) return true;
            Vector3 before = (Vector3)GameControl.Instance.beforeMovePosition + new Vector3(_held.ID.sizeX - 1, 0f, 0f);
            return ((Vector2)(_held.transform.position - before)).sqrMagnitude > 0.01f;
        }

        public override string Title() => TextCleaner.Join(". ", Loc.Get("ctx_build"), ModeName());

        /// <summary>Back on the shop floor (a question about the building there was answered): where the cursor is.</summary>
        public override string Intro() => _floorMode && !Placement.Active ? FloorCursor.Describe() : null;

        private static string ModeName()
        {
            switch (GameControl.Instance.CurrentGameplayMode)
            {
                case GameplayMode.MoveMode: return Loc.Get("mode_move");
                case GameplayMode.PickupMode: return Loc.Get("mode_pickup");
                default: return Loc.Get("mode_build");
            }
        }

        public override void Tick()
        {
            GameplayMode mode = GameControl.Instance.CurrentGameplayMode;
            if (mode != _lastMode)
            {
                _lastMode = mode;
                if (mode != GameplayMode.Default)
                {
                    if (mode == GameplayMode.MoveMode || mode == GameplayMode.PickupMode) _floorMode = true;
                    // Starting to place or lift a building already announces itself.
                    if (!Placement.Active)
                    {
                        SpeechService.Say(ModeName(), true);
                        if (_floorMode)
                        {
                            FloorCursor.Refresh();
                            SpeechService.Say(FloorCursor.Describe(), false);
                        }
                    }
                }
            }
            bool temp = Placement.Active;
            if (temp)
            {
                _held = Placement.Temp;
                _heldIsNew = mode == GameplayMode.BuildMode;
            }
            if (_hadTemp && !temp)
            {
                if (Time.unscaledTime - Placement.PlacedAt <= 0.5f)
                {
                    // The mod placed it, and has said so.
                }
                else if (PlacedByMouse())
                {
                    SpeechService.Say(Loc.Get("placed", GameText.Name(_held.ID)), true);
                    Vector3Int cell = BuildingSystem.Instance.GetCellPositionOnGrid(_held.transform.position - new Vector3(_held.ID.sizeX - 1, 0f, 0f));
                    FloorCursor.Refresh();
                    FloorCursor.SetPosition(cell.x, cell.y);
                }
                else
                {
                    // Escape (the game's own key) cancelled placing or moving: nothing changed.
                    SpeechService.Say(Loc.Get("place_cancelled"), true);
                    if (Placement.LiftedFrom.HasValue)
                    {
                        // The building stands where it was: the cursor goes back to it, so that the next key
                        // (Delete, Enter) is not for whatever is at the spot that was only being looked at.
                        FloorCursor.SetPosition(Placement.LiftedFrom.Value.X, Placement.LiftedFrom.Value.Y);
                        FloorCursor.Refresh();
                        SpeechService.Say(FloorCursor.Describe(), false);
                    }
                }
                Placement.LiftedFrom = null;
                _held = null;
            }
            if (_hadTemp && !temp && mode == GameplayMode.BuildMode)
            {
                // The ghost was placed or cancelled: back to the blueprint list, on the blueprint just
                // used, or the one next to it when that was the last of it (said once, below).
                _floorMode = false;
                ContextManager cm = AccessibilityRoot.Instance.Contexts;
                cm.DropFocusAnnouncement();
                cm.Refresh(false);
                int at = -1;
                for (int i = 0; i < cm.Items.Count && at < 0; i++)
                {
                    if (_placingKey != null && cm.Items[i].Key == _placingKey) at = i;
                }
                bool onBlueprint = cm.Focused?.Key != null && cm.Focused.Key.StartsWith("bp:");
                for (int i = 0; i < cm.Items.Count && at < 0 && !onBlueprint; i++)
                {
                    if (cm.Items[i].Key != null && cm.Items[i].Key.StartsWith("bp:")) at = i;
                }
                if (at >= 0) cm.MoveToSilently(at);
                cm.AnnounceFocus(includeGroup: true, interrupt: false);
            }
            _hadTemp = temp;
        }

        public override void Build(List<NavItem> items)
        {
            BuildingSystem bs = BuildingSystem.Instance;
            string bp = Loc.Get("group_blueprints");
            List<BuildingBlueprint> blueprints = bs.currentBlueprint.Where(x => x != null && x.Id != null).ToList();
            _filter.Prepare(blueprints.Select(x => KindOf(x.Id)));
            if (_filter.Active) items.Add(_filter.Item(bp));
            foreach (BuildingBlueprint blueprint in blueprints)
            {
                Building b = blueprint.Id;
                if (!_filter.Matches(KindOf(b))) continue;
                items.Add(new ActionItem(() => Loc.Get("blueprint_entry", GameText.Name(b), BlueprintAmount(b)), () =>
                {
                    if (GameActions.StartPlacing(b))
                    {
                        _floorMode = true;
                        _placingKey = "bp:" + b.name;
                    }
                }, "bp:" + b.name)
                {
                    Group = bp,
                    DetailFunc = () => BlueprintDetails(b),
                    // (The game does not buy a cash register back.)
                    OnActivateAlt = b is Cashier ? (System.Action)null : () => GameActions.SellBlueprint(b),
                });
            }
            if (blueprints.Count == 0)
            {
                // The game's own warning while no blueprint is left (also right after placing or selling
                // the last one), in the section the blueprints were in.
                items.Add(new TextItem(() => Hints.Add(TextCleaner.Clean(LocalizationManager.GetString("BuildingPanel", "warningNotHaveSelf")), "hint_no_blueprints"), "no_blueprints") { Group = bp });
            }
            BuildingPanel p = Panel;
            if (p == null) return;
            string tools = Loc.Get("group_build_tools");
            UiScan.AddControl(items, p._moveButton, tools, () => Loc.Get("label_move_mode"));
            UiScan.AddControl(items, p._PickupButton, tools, () => Loc.Get("label_pickup_mode"));
            Transform close = p.transform.Find("Close Panel");
            if (close != null) UiScan.AddControl(items, close.GetComponent<Button>(), tools);
        }

        /// <summary>What a building is, like the game's own build tags (its buildingCategory is the goods it holds).</summary>
        private static string KindOf(Building b)
        {
            if (b is Manufacture) return "Manufacture";
            if (b is Storage) return "Storage";
            if (b is Cashier) return "Cashier";
            if (b is Shelf) return "Shelf";
            return "Decorate";
        }

        private static int BlueprintAmount(Building b)
        {
            BuildingBlueprint bp = BuildingSystem.Instance.currentBlueprint.FirstOrDefault(x => x.Id == b);
            return bp != null ? bp.amount : 0;
        }

        // The game colours each blueprint card by its goods category: said with the details.
        private static string BlueprintDetails(Building b) => TextCleaner.Join(". ", GameText.BuildingInfo(b),
            Loc.Get("building_category", TradeContext.CategoryLabel(b.buildingCategory.ToString())), b is Cashier ? null : Hints.Get("hint_blueprint"));

        /// <summary>
        /// True when a name in the build list starts with B (then B is a letter jump there). Every blueprint
        /// counts, not only those the chosen category shows, so B does not change meaning with the category.
        /// </summary>
        private static bool ListHasNameStartingWithB()
        {
            var names = new List<string>();
            BuildingSystem bs = BuildingSystem.Instance;
            if (bs != null)
            {
                foreach (BuildingBlueprint bp in bs.currentBlueprint)
                {
                    if (bp != null && bp.Id != null) names.Add(GameText.Name(bp.Id));
                }
            }
            foreach (NavItem i in AccessibilityRoot.Instance.Contexts.Items)
            {
                // (A section's heading is not an entry: letters never jump to it.)
                if (i is HeadingItem) continue;
                try { names.Add(i.Label()); } catch { }
            }
            foreach (string raw in names)
            {
                string l = TextCleaner.Clean(raw);
                int start = 0;
                while (start < l.Length && !char.IsLetterOrDigit(l[start])) start++;
                if (start < l.Length && (l[start] == 'b' || l[start] == 'B')) return true;
            }
            return false;
        }

        public override bool HandleInput()
        {
            bool placing = Placement.Active;
            // B closes build mode, as on the shop floor. The key itself is checked (a Thai keyboard layout
            // types no "b"); when a name in the list starts with B, B stays a letter jump (Ctrl+B closes).
            if (!placing && ModInput.Down(KeyCode.B) && !ModInput.Ctrl && !ModInput.Alt && !ListHasNameStartingWithB()
                && Input.GameKeys.CloseBuildMode()) return true;
            if (!placing && !_floorMode && _filter.HandleKeys()) return true;
            if (!placing && ModInput.Down(KeyCode.Tab))
            {
                _floorMode = !_floorMode;
                if (_floorMode)
                {
                    FloorCursor.Refresh();
                    SpeechService.Say(TextCleaner.Join(". ", Loc.Get("build_floor"), FloorCursor.Describe()), true);
                }
                else
                {
                    // The section the focus is in (it may be on a tool), then the entry.
                    AccessibilityRoot.Instance.Contexts.ForgetSection();
                    AccessibilityRoot.Instance.Contexts.AnnounceFocus(includeGroup: true, interrupt: true);
                }
                return true;
            }
            if (ModInput.Down(KeyCode.M) && !placing && (_floorMode || ModInput.Ctrl))
            {
                UiUtil.Click(Panel?._moveButton?.gameObject);
                return true;
            }
            if (!_floorMode && !placing) return false;

            if (FloorKeys.Handle(allowOpen: false)) return true;
            if (ModInput.Down(KeyCode.Return) || ModInput.Down(KeyCode.KeypadEnter))
            {
                if (placing)
                {
                    Placement.TryPlace();
                    return true;
                }
                FloorCursor.Refresh();
                BuildingObject b = FloorCursor.Building;
                if (b == null)
                {
                    SpeechService.Say(Loc.Get("build_nothing_here"), true);
                    return true;
                }
                if (GameControl.Instance.CurrentGameplayMode == GameplayMode.PickupMode) GameActions.PickUp(b);
                else GameActions.StartMoving(b);
                return true;
            }
            if (ModInput.Down(KeyCode.Delete) || ModInput.Down(KeyCode.Backspace))
            {
                if (placing)
                {
                    AudioCues.Play(Cue.Error);
                    SpeechService.Say(Loc.Get("not_available_now"), true);
                    return true;
                }
                FloorCursor.Refresh();
                BuildingObject b = FloorCursor.Building;
                if (b == null) SpeechService.Say(Loc.Get("build_nothing_here"), true);
                else GameActions.PickUp(b);
                return true;
            }
            return true;
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_build");
        }
    }

    /// <summary>Summaries of customers in the shop.</summary>
    internal static class CustomerInfo
    {
        /// <summary>The customers in the shop from left to right.</summary>
        public static List<CustomerObject> All() => InOrderOfArrival().OrderBy(c => c.transform.position.x).ToList();

        /// <summary>The customers in the shop in the order they came in.</summary>
        public static List<CustomerObject> InOrderOfArrival()
        {
            var list = new List<CustomerObject>();
            if (CustomerSpawnSystem.Instance == null) return list;
            foreach (CustomerObject c in CustomerSpawnSystem.Instance.customerOnScreen)
            {
                if (c != null) list.Add(c);
            }
            return list;
        }

        public static string Describe(CustomerObject c, bool relativeToCursor)
        {
            var parts = new List<string> { GameText.CustomerName(c), GameText.CustomerState(c) };
            if (c.NeedItems != null && c.NeedItems.Count > 0 && c.currentCustomerState == global::CustomerState.TakeProduct)
            {
                parts.Add(Loc.Get("customer_wants", string.Join(", ", c.NeedItems.Select(kv => Loc.Get("item_stack", GameText.Name(kv.Key), kv.Value)).ToArray())));
            }
            if (c.inventoryBasket != null && c.inventoryBasket.ItemList.Count > 0)
            {
                parts.Add(Loc.Get("customer_basket", GameText.Contents(c.inventoryBasket)));
            }
            if (relativeToCursor && BuildingSystem.Instance != null)
            {
                int cx = StoreFloor.CellXOf(c.transform.position);
                int d = cx - FloorCursor.X;
                // In a shop with two rows, a customer on the other row: which row, after the distance.
                FloorRow row = FloorCursor.Floor.RowOfWorld(c.transform.position);
                bool otherRow = FloorCursor.Floor.Rows.Count > 1 && row != null && row != FloorCursor.Row;
                parts.Add(d == 0 && !otherRow ? Loc.Get("here") : d < 0 ? Loc.Get("cells_left", -d) : d > 0 ? Loc.Get("cells_right", d) : null);
                if (otherRow) parts.Add(StoreFloor.RowName(row));
            }
            return TextCleaner.Join(", ", parts.ToArray());
        }

        public static string Summary()
        {
            List<CustomerObject> all = All();
            if (all.Count == 0) return Loc.Get("no_customers");
            var parts = new List<string> { Loc.Get("customer_count", all.Count) };
            foreach (CustomerObject c in all) parts.Add(Describe(c, true));
            return TextCleaner.Join(". ", parts.ToArray());
        }

        public static string AtCursor(CustomerObject except = null)
        {
            var parts = new List<string>();
            foreach (CustomerObject c in FloorCursor.Floor.CustomersAt(FloorCursor.Row, FloorCursor.X))
            {
                if (c != except) parts.Add(Describe(c, false));
            }
            return parts.Count == 0 ? string.Empty : TextCleaner.Join(". ", parts.ToArray());
        }
    }

    /// <summary>Phase, day, time, money, shop level and weather in one line.</summary>
    internal static class StatusText
    {
        public static string Short()
        {
            var parts = new List<string>();
            TimeControl tc = TimeControl.Instance;
            if (tc != null) parts.Add(Loc.Get("day_n", tc.DayPlayerPlay));
            parts.Add(GameText.Phase());
            if (GameControl.Instance != null && GameControl.Instance.CurrentGamePhase == GamePhase.Noon && tc != null)
            {
                // Once the shop has closed the phase says so; before that, the customers left or the time.
                if (!GameText.ShopClosed(tc))
                {
                    if (tc.ReachedRushTime()) parts.Add(Loc.Get("time_closing_customers", CustomerSpawnSystem.Instance.customerOnScreen.Count));
                    else
                    {
                        int pct = tc.maxTickTimeDaylight > 0 ? Mathf.Clamp(Mathf.RoundToInt(100f * tc.TickTimeGame / tc.maxTickTimeDaylight), 0, 100) : 0;
                        parts.Add(Loc.Get("time_percent", pct));
                    }
                }
                parts.Add(SpeedText());
            }
            if (GameControl.Instance != null && GameControl.Instance.CurrentGamePhase == GamePhase.Evening && LocationTradeManager.Instance != null)
            {
                LocationTradeManager lt = LocationTradeManager.Instance;
                parts.Add(Loc.Get("travel_status", lt.currentTravelPoint, lt.maxTravelPoint, GameText.VehicleName(lt.currentVehicle)));
            }
            if (ResourceManager.Instance != null) parts.Add(GameText.Money(ResourceManager.Instance.cash));
            // The game shows the shop's level only through its size; customers' trust needs it.
            if (StoreManager.Instance != null) parts.Add(Loc.Get("status_shop_level", StoreManager.Instance.StoreLevel + 1));
            // Rain and fog are only seen on the screen (game 0.7.12).
            WeatherManager wm = GameText.Weather();
            if (wm != null) parts.Add(Loc.Get("weather_now", GameText.WeatherText(wm)));
            return TextCleaner.Join(", ", parts.ToArray());
        }

        /// <summary>The bar with the money, the time of day and the speed buttons that is on the screen, or null (the game has several).</summary>
        public static PhaseMaininterface Hud()
        {
            UIPanelManager ui = UIPanelManager.Instance;
            if (ui == null || ui.mainInterface == null) return null;
            foreach (GameObject root in ui.mainInterface)
            {
                if (root == null || !root.activeInHierarchy) continue;
                foreach (PhaseMaininterface h in root.GetComponentsInChildren<PhaseMaininterface>()) return h;
            }
            return null;
        }

        /// <summary>True when this speed button is the speed the game runs at now.</summary>
        public static bool IsCurrentSpeed(Button b, PhaseMaininterface hud)
        {
            TimeControl tc = TimeControl.Instance;
            if (b == null || hud == null || tc == null) return false;
            float s = Time.timeScale;
            if (b == hud._PauseButton) return s == 0f;
            if (b == hud._X1Button) return Mathf.Approximately(s, tc.X1TimeScale);
            if (b == hud._X2Button) return Mathf.Approximately(s, tc.X2TimeScale);
            if (b == hud._X3Button) return Mathf.Approximately(s, tc.X3TimeScale);
            return false;
        }

        public static string SpeedText()
        {
            float s = Time.timeScale;
            TimeControl tc = TimeControl.Instance;
            if (s == 0f) return Loc.Get("speed_paused");
            if (tc == null) return string.Empty;
            if (Mathf.Approximately(s, tc.X1TimeScale)) return Loc.Get("speed_x1");
            if (Mathf.Approximately(s, tc.X2TimeScale)) return Loc.Get("speed_x2");
            if (Mathf.Approximately(s, tc.X3TimeScale)) return Loc.Get("speed_x3");
            return Loc.Get("speed_other", s.ToString("0.#"));
        }
    }
}
