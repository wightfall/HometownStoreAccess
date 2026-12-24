using System.Collections.Generic;
using System.Linq;
using Asset.Scripts.Map;
using HometownStoreAccess.Audio;
using HometownStoreAccess.Core;
using HometownStoreAccess.Game;
using HometownStoreAccess.Input;
using HometownStoreAccess.Speech;
using HometownStoreAccess.UI;
using UnityEngine;
using UnityEngine.UI;

namespace HometownStoreAccess.Contexts
{
    /// <summary>
    /// The evening travel map. Places are listed with distance and direction; Enter shows a place's
    /// details and focuses its Travel button. W toggles walk mode, where the arrow keys move your
    /// token one tile at a time along the roads.
    /// </summary>
    internal sealed class MapContext : ScreenContext
    {
        private bool _walkMode;
        // Enter was pressed in walk mode: done once the step that is under way has ended.
        private bool _visit;
        private int _lastIndex = -1;
        private bool _wasMoving;
        private string _lastInfoKey;
        private Content_Map _lastMap;
        // A road led to another area: where you stand there is still to be said.
        private bool _sayHere;
        private float _areaChangedAt;
        // Walk mode: the step being made ends on a place (its sound has been played).
        private static bool _ontoPlace;
        // The place whose details were opened last (its list key).
        private string _detailsNode;

        public override string Id => "map";
        public override int Priority => 60;
        public override bool UsesListNavigation => !_walkMode;
        /// <summary>A new evening starts on the place you are at, not on the End of the day of the evening before.</summary>
        public override bool ResetFocusOnNewVisit => true;

        private static SelectLocationPanel Panel => UIPanelManager.Instance != null ? UIPanelManager.Instance.GetSelectLocationPanel() : null;
        private static Content_Map CurrentMap => Panel != null ? Panel.currentMap : null;
        private static MapBoardNavigation Board => CurrentMap != null ? CurrentMap.mapBoardNavigation : null;

        public override bool IsActive()
        {
            bool open = Panel != null && Panel.gameObject.activeInHierarchy;
            // The map has closed: it opens with its list again. While it is only covered (the pause menu, the
            // key list), walk mode stays on.
            if (!open) _walkMode = false;
            return open;
        }

        public override void OnEnter()
        {
            _visit = _closeAfterStep = false;
            _lastIndex = Board != null ? Board._currentIndex : -1;
            _wasMoving = false;
            _lastInfoKey = Panel?.previousShowTarget;
            _lastMap = CurrentMap;
            _sayHere = false;
            // (A popup was on top of a place's details: closing those still goes back to that place.)
            if (!DetailsOpen(Panel)) _detailsNode = null;
        }

        public override string Title()
        {
            Content_Map m = CurrentMap;
            return TextCleaner.Join(". ", Loc.Get("ctx_map", m != null ? MapName(m) : "?"), TravelPoints());
        }

        /// <summary>Back on the map in walk mode (the pause menu closed): the mode, and where you are.</summary>
        public override string Intro() => _walkMode ? Loc.Get("walk_mode_on", Here()) : null;

        private static string MapName(Content_Map m) => TextCleaner.Clean(m.detailsKey.GetName(m.name));

        private static string TravelPoints()
        {
            LocationTradeManager lt = LocationTradeManager.Instance;
            return lt == null ? string.Empty : Loc.Get("travel_points", lt.currentTravelPoint, lt.maxTravelPoint, GameText.VehicleName(lt.currentVehicle));
        }

        private static IEnumerable<Content_SelectForMap> Nodes()
        {
            Content_Map m = CurrentMap;
            if (m == null) yield break;
            foreach (Content_SelectForMap n in m.GetComponentsInChildren<Content_SelectForMap>(false))
            {
                if (n.gameObject.activeInHierarchy) yield return n;
            }
        }

        private static HashSet<GridPoint> Walkable(MapBoardNavigation b)
        {
            var set = new HashSet<GridPoint>();
            if (b == null) return set;
            foreach (Vector2Int c in b.pathCoordinates) set.Add(new GridPoint(c.x, c.y));
            return set;
        }

        private static GridPoint? TokenCoord(MapBoardNavigation b)
        {
            if (b == null || b._currentIndex < 0 || b._currentIndex >= b.pathCoordinates.Count) return null;
            Vector2Int c = b.pathCoordinates[b._currentIndex];
            return new GridPoint(c.x, c.y);
        }

        private static bool TokenOn(Content_SelectForMap n)
        {
            GridPoint? at = TokenCoord(Board);
            return at.HasValue && n != null && n.spawnCoordinate.x == at.Value.X && n.spawnCoordinate.y == at.Value.Y;
        }

        private static string NodeKey(Content_SelectForMap n) => "node:" + n.GetInstanceID();

        /// <summary>The list key of the place the token stands on, or null.</summary>
        private static string HereKey()
        {
            Content_SelectForMap here = Nodes().FirstOrDefault(TokenOn);
            return here != null ? NodeKey(here) : null;
        }

        /// <summary>
        /// When the focused item goes away because a place's details closed (Escape, or arriving somewhere
        /// that opens no screen), the focus goes back to that place, not to the next item in the list
        /// (which could be End of the day). Otherwise to the place you are at.
        /// </summary>
        public override string PreferredFocusKey()
        {
            if (_detailsNode != null && Nodes().Any(n => NodeKey(n) == _detailsNode)) return _detailsNode;
            return HereKey();
        }

        /// <summary>Coming back to the map (a shop closed): start on the place you are at.</summary>
        public override int InitialFocus(IReadOnlyList<NavItem> items)
        {
            string key = HereKey();
            if (key == null) return -1;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Key == key) return i;
            }
            return -1;
        }

        private static string NodeName(Content_SelectForMap n)
        {
            if (n is Content_SelectLocation loc && loc.LocationID != null) return GameText.Name(loc.LocationID);
            if (n is Content_SelectSign sign && sign.TargetMap != null) return Loc.Get("road_to", MapName(sign.TargetMap));
            if (n.name.IndexOf("shop", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.name.IndexOf("store", System.StringComparison.OrdinalIgnoreCase) >= 0) return Loc.Get("map_your_shop");
            return TextCleaner.HumanizeName(n.name);
        }

        private static string NodeMarkers(Content_SelectForMap n)
        {
            var parts = new List<string>();
            if (n is Content_SelectLocation loc && loc.LocationID != null)
            {
                LocationTradeManager lt = LocationTradeManager.Instance;
                LocationProfile prof = lt.GetLocationProfile(loc.LocationID);
                // Where the token stands, the distance says "you are here". The game still counts the last shop as the
                // current one after the token has left it for a road sign, so this is only for a map without a token.
                if (prof != null && lt.CurrentAtLocationProfile == prof && TokenCoord(Board) == null) parts.Add(Loc.Get("map_you_are_here"));
                bool quest = false;
                foreach (Journal j in EventJournalManager.Instance.CurrentJournals)
                {
                    if (MarksPlace(j, loc.LocationID)) { quest = true; break; }
                }
                // The map draws one mark: the event's, or else the one for a new place.
                if (quest) parts.Add(Loc.Get("map_quest"));
                else if (!lt.locationAlreadyNotify.Contains(loc.LocationID)) parts.Add(Loc.Get("map_new"));
                if (loc.LocationID.lotteryPanel) parts.Add(Loc.Get("map_lottery"));
                if (loc.LocationID.vehiclePanel) parts.Add(Loc.Get("map_vehicle_shop"));
            }
            else if (n is Content_SelectSign sign && sign.TargetMap != null)
            {
                string there = SignMarker(sign.TargetMap);
                if (there != null) parts.Add(there);
            }
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>
        /// Whether the game marks this place for this event on the map: an event shown in the journal that
        /// sends you there, and since game 0.7.12 only once you have the money it asks for.
        /// </summary>
        private static bool MarksPlace(Journal j, LocationTrade place)
        {
            if (j == null || !j.showToPlayer || !j.haveLocationCondition || j.locationTradeThatTrigger == null || j.locationTradeThatTrigger != place) return false;
            return !j.haveMoneyCondition || (ResourceManager.Instance != null && ResourceManager.Instance.cash >= j.moneyAmount);
        }

        /// <summary>
        /// The game marks a road sign when a place in the area it leads to has an event or is new (the
        /// first such place decides, as in the game).
        /// </summary>
        private static string SignMarker(Content_Map target)
        {
            SelectLocationPanel p = Panel;
            if (p == null || p.allSelectLocation == null || !p.allSelectLocation.TryGetValue(target, out List<Content_SelectForMap> places)) return null;
            LocationTradeManager lt = LocationTradeManager.Instance;
            foreach (Content_SelectForMap place in places)
            {
                if (!(place is Content_SelectLocation loc) || loc.LocationID == null || !loc.gameObject.activeSelf) continue;
                foreach (Journal j in EventJournalManager.Instance.CurrentJournals)
                {
                    if (MarksPlace(j, loc.LocationID)) return Loc.Get("map_sign_event");
                }
                if (!lt.locationAlreadyNotify.Contains(loc.LocationID)) return Loc.Get("map_sign_new");
            }
            return null;
        }

        private static string Distance(Content_SelectForMap n)
        {
            MapBoardNavigation b = Board;
            GridPoint? from = TokenCoord(b);
            if (from == null) return string.Empty;
            int? steps = MapGeometry.StepsBetween(Walkable(b), from.Value, new GridPoint(n.spawnCoordinate.x, n.spawnCoordinate.y));
            string dir = null;
            if (b.playerToken != null)
            {
                Vector3 d = n.transform.position - b.playerToken.position;
                string key = MapGeometry.CompassKey(d.x, d.y, 20);
                if (key != null) dir = Loc.Get(key);
            }
            if (steps == 0) return Loc.Get("map_here");
            return TextCleaner.Join(", ", steps.HasValue ? Loc.Get("map_steps", steps.Value) : null, dir);
        }

        public override void Build(List<NavItem> items)
        {
            SelectLocationPanel p = Panel;
            if (p == null) return;
            string places = Loc.Get("group_places");
            foreach (Content_SelectForMap n in Nodes())
            {
                Content_SelectForMap node = n;
                items.Add(new ActionItem(() => NodeName(node), () => SelectNode(node), NodeKey(node))
                {
                    Group = places,
                    ValueFunc = () => TextCleaner.Join(", ", NodeMarkers(node), Distance(node)),
                    DetailFunc = () => Hints.Get("hint_map_node"),
                    TargetObject = node.gameObject,
                });
            }

            if (p.infoPanel != null && p.infoPanel.activeInHierarchy && !string.IsNullOrEmpty(p.previousShowTarget))
            {
                string info = UiUtil.Text(p.titleProfile);
                UiScan.AddText(items, p.descriptionProfile, info);
                // The game lists the events of this place by name; some events have no name in any
                // language and leave an empty line, so the mod names them.
                string events = EventsLine(p);
                if (events != null) items.Add(new TextItem(events, "events_here") { Group = info });
                LocationProfile prof = InfoProfile(p);
                if (prof != null)
                {
                    // (As here on the map: what there is and how much, no price. That is shown in the shop.)
                    foreach (TradeItemSet t in prof.currentItemList.Where(t => t.item != null))
                    {
                        TradeItemSet set = t;
                        items.Add(new TextItem(() => Loc.Get("goods_line", GameText.Name(set.item), set.amount), "good:" + set.item.name, () => GameText.ItemDetails(set.item)) { Group = info });
                    }
                    foreach (TradeShelfSet t in prof.currentShelfList.Where(t => t.shelf != null))
                    {
                        TradeShelfSet set = t;
                        items.Add(new TextItem(() => Loc.Get("goods_line", GameText.Name(set.shelf), set.amount), "goodb:" + set.shelf.name, () => GameText.BuildingInfo(set.shelf)) { Group = info });
                    }
                }
                LocationTradeManager ltm = LocationTradeManager.Instance;
                if (GoInAgain(prof) && p.travelToLocationButton != null)
                {
                    // Already here (its screen was closed): open it again, without a travel point, as the
                    // game's Travel button does for the place you stand on. Places that open no screen
                    // (the temple) keep the game's own button: there is nothing to go back into.
                    LocationProfile here = prof;
                    Button travelBtn = p.travelToLocationButton;
                    items.Add(new ActionItem(() => Loc.Get("map_go_in_again"), () =>
                    {
                        ltm.ReadLocationProfile(here.locationTradeID);
                    }, "travel_here")
                    {
                        Group = info,
                        EnabledFunc = () => (Board == null || !Board._isMoving) && travelBtn.IsInteractable(),
                        TargetObject = p.travelToLocationButton.gameObject,
                    });
                }
                else
                {
                    UiScan.AddControl(items, p.travelToLocationButton, info);
                }
            }

            string map = Loc.Get("group_map");
            items.Add(new TextItem(TravelPoints, "points") { Group = map });
            // The money the map shows (game 0.7.12).
            Transform phase = p.transform.Find("PhaseMainInterface/phase text");
            TMPro.TMP_Text phaseText = phase != null && phase.gameObject.activeInHierarchy ? phase.GetComponent<TMPro.TMP_Text>() : null;
            if (phaseText != null) items.Add(new TextItem(() => UiUtil.Text(phaseText), "phase") { Group = map });
            Transform cash = p.transform.Find("PhaseMainInterface/cash Text");
            TMPro.TMP_Text cashText = cash != null && cash.gameObject.activeInHierarchy ? cash.GetComponent<TMPro.TMP_Text>() : null;
            if (cashText != null) items.Add(new TextItem(() => Loc.Get("map_money", UiUtil.Text(cashText)), "money") { Group = map });
            items.Add(new TextItem(PurchasedToday, "basket") { Group = map });
            // What customers asked for and did not find today, for the shopping (setting UnmetWishes).
            if (UnmetWishes.Any) items.Add(new TextItem(() => UnmetWishes.Line() ?? Loc.Get("state_empty"), "wishes") { Group = map });
            if (UiUtil.IsShown(p.endOfTheDayButton.gameObject))
            {
                // Not on a trip: the game slides the button away then, as closing the map would leave the trip unfinished
                // and the map busy for good.
                Button end = p.endOfTheDayButton;
                items.Add(new ActionItem(() => UiUtil.LabelFor(end.gameObject), () => UiUtil.Click(end.gameObject), "end_day")
                {
                    Group = map,
                    EnabledFunc = () => (Board == null || !Board._isMoving) && !Patches.AreaChange.Running(p) && end.IsInteractable(),
                    TargetObject = end.gameObject,
                });
            }
            Transform close = p.transform.Find("CloseMap");
            Button closeButton = close != null ? close.GetComponent<Button>() : null;
            if (closeButton != null && UiUtil.IsShown(closeButton.gameObject) && closeButton.IsInteractable())
            {
                // The game's close button skips travel while moving, else closes a place's details, else closes the map.
                items.Add(new ActionItem(() =>
                {
                    MapBoardNavigation board = Board;
                    if (board != null && board._isMoving) return Loc.Get("map_skip_travel");
                    return DetailsOpen(p) ? Loc.Get("label_close_details") : Loc.Get("label_close_map");
                }, () =>
                {
                    bool details = DetailsOpen(p);
                    bool moving = Board != null && Board._isMoving;
                    UiUtil.ClickThen(closeButton.gameObject, () =>
                    {
                        if (!moving && details && !DetailsOpen(p)) SpeechService.Say(Loc.Get("map_details_closed"), true);
                    });
                }, "close_map")
                {
                    Group = map,
                    TargetObject = closeButton.gameObject,
                });
            }
            Transform hud = p.transform.Find("MainButton (1)");
            if (hud != null) UiScan.Add(items, hud.gameObject, map);
            Transform stock = p.transform.Find("StorageSummary/StorageButton");
            if (stock != null && stock.gameObject.activeInHierarchy) UiScan.AddControl(items, stock.GetComponent<Button>(), map, () => Loc.Get("label_storage_summary"));
        }

        /// <summary>
        /// True for the place you are at when it has a screen to open again (a shop with stock today, the
        /// lottery, the vehicle shop), as the game decides when you arrive. Not for a shop you have left for a
        /// road sign, which the game still counts as the current one: that is a trip again.
        /// </summary>
        private static bool GoInAgain(LocationProfile prof)
        {
            LocationTradeManager ltm = LocationTradeManager.Instance;
            if (prof == null || prof.locationTradeID == null || ltm == null || ltm.CurrentAtLocationProfile != prof) return false;
            LocationTrade id = prof.locationTradeID;
            var tiles = Nodes().OfType<Content_SelectLocation>().Where(n => n.LocationID == id).Select(n => new GridPoint(n.spawnCoordinate.x, n.spawnCoordinate.y));
            if (!MapGeometry.IsAt(TokenCoord(Board), tiles)) return false;
            return id.lotteryPanel || id.vehiclePanel
                || (prof.currentItemList != null && prof.currentItemList.Count > 0)
                || (prof.currentShelfList != null && prof.currentShelfList.Count > 0);
        }

        /// <summary>"Events here: ..." for the details panel, or null.</summary>
        private static string EventsLine(SelectLocationPanel p)
        {
            LocationProfile prof = InfoProfile(p);
            if (prof != null)
            {
                List<string> events = EventsAt(prof.locationTradeID);
                return events.Count > 0 ? Loc.Get("map_quests_here", string.Join(", ", events.ToArray())) : null;
            }
            string signText = UiUtil.Text(p.journalDisplay);
            return signText.Length > 0 ? Loc.Get("map_quests_here", signText) : null;
        }

        /// <summary>The events whose task is to go to this place, as the game's info panel lists them.</summary>
        private static List<string> EventsAt(LocationTrade place)
        {
            var names = new List<string>();
            EventJournalManager ej = EventJournalManager.Instance;
            if (ej == null || place == null) return names;
            foreach (Journal j in ej.CurrentJournals)
            {
                if (j != null && j.haveLocationCondition && j.locationTradeThatTrigger == place) names.Add(GameText.Name(j));
            }
            return names;
        }

        private static bool DetailsOpen(SelectLocationPanel p) => p.infoPanel != null && p.infoPanel.activeInHierarchy && !string.IsNullOrEmpty(p.previousShowTarget);

        private static LocationProfile InfoProfile(SelectLocationPanel p)
        {
            LocationTradeManager lt = LocationTradeManager.Instance;
            foreach (LocationProfile prof in lt.locationProfilesList)
            {
                if (prof.locationTradeID != null && prof.locationTradeID.name == p.previousShowTarget) return prof;
            }
            return null;
        }

        private static string PurchasedToday()
        {
            LocationTradeManager lt = LocationTradeManager.Instance;
            var parts = new List<string>();
            foreach (var kv in lt.record_basketItem) parts.Add(Loc.Get("item_stack", GameText.Name(kv.Key), kv.Value));
            foreach (var kv in lt.record_basketShelf) parts.Add(Loc.Get("item_stack", GameText.Name(kv.Key), kv.Value));
            return parts.Count == 0 ? Loc.Get("purchased_nothing") : Loc.Get("purchased_today", string.Join(", ", parts.ToArray()));
        }

        /// <summary>A place or a road sign, which can be chosen. Your own shop is only a marker.</summary>
        private static bool IsPlace(Content_SelectForMap node) =>
            (node is Content_SelectLocation loc && loc.LocationID != null) || (node is Content_SelectSign sign && sign.TargetMap != null);

        private void SelectNode(Content_SelectForMap node)
        {
            if (Board != null && Board._isMoving)
            {
                SpeechService.Say(Loc.Get("map_traveling"), true);
                return;
            }
            if (!IsPlace(node))
            {
                // Your own shop is only a marker on the map: the game does nothing when it is chosen.
                SpeechService.Say(Hints.Add(Loc.Get("map_your_shop"), "hint_your_shop"), true);
                return;
            }
            _detailsNode = NodeKey(node);
            // The game closes and reopens the details in the same frame when the place shown is chosen
            // again (after closing its shop, for example): forget what was read so they are read again
            // and the focus goes to the Travel (or Go in again) button.
            _lastInfoKey = null;
            UiUtil.Click(node.gameObject);
        }

        // N in walk mode, pressed during a step.
        private bool _closeAfterStep;

        internal void CloseAfterStep() => _closeAfterStep = _walkMode;

        public override void Tick()
        {
            SelectLocationPanel p = Panel;
            MapBoardNavigation b = Board;
            if (p == null || b == null) return;
            // A road took the player to another map: say where they are now.
            Content_Map map = CurrentMap;
            if (map != _lastMap)
            {
                _lastMap = map;
                _detailsNode = null;
                _lastIndex = b._currentIndex;
                _wasMoving = b._isMoving;
                AudioCues.Play(Cue.Arrive);
                SpeechService.Say(Title(), false, MsgCategory.Events);
                _sayHere = true;
                _areaChangedAt = Time.unscaledTime;
                return;
            }
            // The places of the old area are gone, and those of the new one appear once the game has changed
            // the picture: start where you stand (the road sign you came by) and say it, as when the map opens.
            if (_sayHere && HereKey() != null)
            {
                _sayHere = false;
                ContextManager cm = AccessibilityRoot.Instance.Contexts;
                cm.Refresh(false);
                int here = InitialFocus(cm.Items);
                if (here >= 0) cm.MoveToSilently(here);
                cm.DropFocusAnnouncement();
                if (_walkMode) SpeechService.Say(Here(), false, MsgCategory.Events);
                else if (here >= 0) cm.AnnounceFocus(includeGroup: false, interrupt: false);
            }
            // Steps of the token while it walks.
            if (b._currentIndex != _lastIndex)
            {
                _lastIndex = b._currentIndex;
                // One sound a step: the end of a trip has its own, and in walk mode a step onto a place was
                // heard as it began.
                if (_walkMode ? !_ontoPlace : b._isMoving) AudioCues.Play(Cue.Step, PanOf(b.playerToken));
            }
            if (_wasMoving && !b._isMoving)
            {
                if (!_walkMode) AudioCues.Play(Cue.Arrive);
                GridPoint? at = TokenCoord(b);
                Content_SelectForMap here = at.HasValue ? Nodes().FirstOrDefault(n => n.spawnCoordinate.x == at.Value.X && n.spawnCoordinate.y == at.Value.Y) : null;
                if (here != null && !_walkMode) SpeechService.Say(Loc.Get("map_arrived", NodeName(here)), false, MsgCategory.Events);
            }
            if (!_wasMoving && b._isMoving && !_walkMode) SpeechService.Say(Loc.Get("map_traveling"), true);
            _wasMoving = b._isMoving;
            if (_visit && !b._isMoving)
            {
                _visit = false;
                if (_walkMode) VisitHere(b);
            }
            if (_closeAfterStep && !b._isMoving)
            {
                _closeAfterStep = false;
                GameActions.ClickIfAvailable(UIPanelManager.Instance.nextPhase, Loc.Get("next_phase_unavailable"));
                return;
            }

            // Info panel for a newly selected place: read it and focus Travel.
            string key = p.infoPanel != null && p.infoPanel.activeInHierarchy ? p.previousShowTarget : null;
            if (key != _lastInfoKey)
            {
                _lastInfoKey = key;
                if (key != null)
                {
                    string travel = GoInAgain(InfoProfile(p))
                        ? Loc.Get("map_go_in_again")
                        : (p.travelToLocationButton != null ? UiUtil.Text(p.travelToLocationButton.GetComponentInChildren<TMPro.TMP_Text>()) : string.Empty);
                    SpeechService.Say(TextCleaner.Join(". ", UiUtil.Text(p.titleProfile), UiUtil.Text(p.descriptionProfile), EventsLine(p), travel), true);
                    FocusTravel();
                }
            }
        }

        private static float PanOf(RectTransform rt)
        {
            if (rt == null) return 0f;
            return Mathf.Clamp(rt.position.x / Mathf.Max(1, Screen.width) * 2f - 1f, -1f, 1f);
        }

        private static void FocusTravel()
        {
            ContextManager cm = AccessibilityRoot.Instance.Contexts;
            cm.Refresh(false);
            SelectLocationPanel p = Panel;
            if (p == null || p.travelToLocationButton == null) return;
            for (int i = 0; i < cm.Items.Count; i++)
            {
                if (cm.Items[i].Target == p.travelToLocationButton.gameObject)
                {
                    cm.MoveToSilently(i);
                    return;
                }
            }
        }

        public override bool HandleInput()
        {
            // The area is still changing: the Travel button of the road sign you came by is not for the new one.
            if (_sayHere && Time.unscaledTime - _areaChangedAt < 3f && (ModInput.Down(KeyCode.Return) || ModInput.Down(KeyCode.KeypadEnter) || ModInput.Down(KeyCode.Space)))
            {
                SpeechService.Say(Loc.Get("map_traveling"), false);
                return true;
            }
            if (ModInput.Down(KeyCode.W) && (_walkMode || ModInput.Ctrl))
            {
                _walkMode = !_walkMode;
                if (!_walkMode) _visit = false;
                SpeechService.Say(_walkMode ? Hints.Add(Loc.Get("walk_mode_on", Here()), "hint_walk") : Loc.Get("walk_off"), true);
                return true;
            }
            if (!_walkMode) return false;
            MapBoardNavigation b = Board;
            if (b == null) return true;
            if (ModInput.Down(KeyCode.UpArrow)) Walk(b, 0, 1);
            else if (ModInput.Down(KeyCode.DownArrow)) Walk(b, 0, -1);
            else if (ModInput.Down(KeyCode.LeftArrow)) Walk(b, -1, 0);
            else if (ModInput.Down(KeyCode.RightArrow)) Walk(b, 1, 0);
            // (A place is named when the step onto it begins, so Enter may come before you stand there.)
            else if (ModInput.Down(KeyCode.Return) || ModInput.Down(KeyCode.KeypadEnter)) _visit = true;
            else if (ModInput.Down(KeyCode.I)) SpeechService.Say(Here(), true);
            return true;
        }

        /// <summary>Enter in walk mode: the details of the place you stand on, back in the list. Your own shop has none.</summary>
        private void VisitHere(MapBoardNavigation b)
        {
            Content_SelectForMap here = NodeAtToken(b);
            if (here == null)
            {
                SpeechService.Say(Loc.Get("walk_no_place"), true);
                return;
            }
            if (IsPlace(here)) _walkMode = false;
            SelectNode(here);
        }

        private static Content_SelectForMap NodeAtToken(MapBoardNavigation b)
        {
            GridPoint? at = TokenCoord(b);
            if (!at.HasValue) return null;
            return Nodes().FirstOrDefault(n => n.spawnCoordinate.x == at.Value.X && n.spawnCoordinate.y == at.Value.Y);
        }

        /// <summary>"At ...", with the key that goes in. Your own shop cannot be entered from the map.</summary>
        private static string At(Content_SelectForMap n)
        {
            string at = Loc.Get("walk_at", NodeName(n));
            return IsPlace(n) ? Hints.Add(at, "hint_visit") : at;
        }

        private static string Here()
        {
            MapBoardNavigation b = Board;
            Content_SelectForMap n = b != null ? NodeAtToken(b) : null;
            if (n != null) return At(n);
            // Nearest place by path distance.
            GridPoint? from = TokenCoord(b);
            if (!from.HasValue) return string.Empty;
            HashSet<GridPoint> walk = Walkable(b);
            Content_SelectForMap best = null;
            int bestSteps = int.MaxValue;
            foreach (Content_SelectForMap node in Nodes())
            {
                int? s = MapGeometry.StepsBetween(walk, from.Value, new GridPoint(node.spawnCoordinate.x, node.spawnCoordinate.y));
                if (s.HasValue && s.Value < bestSteps) { bestSteps = s.Value; best = node; }
            }
            return best != null ? Loc.Get("walk_nearest", NodeName(best), Distance(best)) : Loc.Get("walk_on_road");
        }

        private static void Walk(MapBoardNavigation b, int wantX, int wantY)
        {
            if (b._isMoving) return;
            GridPoint? at = TokenCoord(b);
            if (!at.HasValue) return;
            HashSet<GridPoint> walk = Walkable(b);
            List<GridPoint> neighbours = MapGeometry.NeighboursOf(walk, at.Value);
            var offsets = new List<(double dx, double dy)>();
            Vector3 here = b.pathNodes[b._currentIndex].position;
            foreach (GridPoint g in neighbours)
            {
                int idx = b.pathCoordinates.IndexOf(new Vector2Int(g.X, g.Y));
                Vector3 there = idx >= 0 && idx < b.pathNodes.Count ? b.pathNodes[idx].position : here;
                offsets.Add((there.x - here.x, there.y - here.y));
            }
            int pick = MapGeometry.BestMatch(offsets, wantX, wantY);
            if (pick < 0)
            {
                AudioCues.Play(Cue.Edge, PanOf(b.playerToken));
                SpeechService.Say(Loc.Get("walk_blocked"), true);
                return;
            }
            GridPoint target = neighbours[pick];
            // A step is not a trip: the game still listens for the arrival of the last one, and would make it
            // again (for another travel point) after every step.
            Content_Map map = CurrentMap;
            if (map != null) map._currentTarget = null;
            b.MoveToCoordinate(target.X, target.Y);
            Content_SelectForMap n = Nodes().FirstOrDefault(x => x.spawnCoordinate.x == target.X && x.spawnCoordinate.y == target.Y);
            _ontoPlace = n != null;
            if (n != null)
            {
                AudioCues.Play(Cue.Beacon, PanOf(b.playerToken));
                SpeechService.Say(At(n), true);
            }
            else if (MapGeometry.NeighboursOf(walk, target).Count > 2)
            {
                SpeechService.Say(Loc.Get("walk_crossroads"), true);
            }
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get(_walkMode ? "help_walk" : "help_map");
        }
    }

}
