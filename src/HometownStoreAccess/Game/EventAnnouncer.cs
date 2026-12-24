using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using HometownStoreAccess.Audio;
using HometownStoreAccess.Contexts;
using HometownStoreAccess.Core;
using HometownStoreAccess.Input;
using HometownStoreAccess.Speech;
using TMPro;
using UnityEngine;

namespace HometownStoreAccess.Game
{
    /// <summary>
    /// Announces what happens in the game while you are doing something else: phases, customers,
    /// sales, empty shelves, deliveries, closing time, saving, tutorial instructions, new events.
    /// </summary>
    internal static class EventAnnouncer
    {
        private static float _nextPoll;
        private static readonly Dictionary<int, int> ShelfCounts = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> MachineDone = new Dictionary<int, int>();
        private static readonly Dictionary<GameObject, string> TutorialNotes = new Dictionary<GameObject, string>();
        private static int _deliveryCount = -1;
        private static bool _truckShown;
        private static string _announcedDeliveryContents;
        private static GamePhase _lastPhase;
        private static string _lastGuideKey, _nextGuideKey;
        private static string _checklist = string.Empty;
        private static bool _toldNext;
        private static bool _rush, _ended, _storageFull;
        private static bool? _lastAlwaysShowInfo;
        // The time-of-day word the screen shows while the shop is open (its text key), once seen.
        private static string _dayWord;

        // Customers often come in and leave a few at a time: those within a second (a setting) are said in one message.
        private static float GroupWindow => ModSettings.Seconds(Plugin.Settings.CustomerGroup, 0f, 10f);
        private static readonly List<string> Arrivals = new List<string>();
        private static readonly List<string> Departures = new List<string>();
        private static float _arrivalsSince, _departuresSince;

        // A message that already says the money (a sale, a purchase, a lottery ticket) makes the separate
        // "every change of money" message for that same change only a repeat. Only that one change is
        // left unsaid: any other change in the same frame (an event's bonus at the cashier) still is.
        private static int _cashQuietFrame = -1;
        private static System.Predicate<int> _cashQuietWhich;

        /// <summary>The money change in this frame that <paramref name="which"/> picks is said by its own message.</summary>
        public static void QuietCash(System.Predicate<int> which)
        {
            _cashQuietFrame = Time.frameCount;
            _cashQuietWhich = which;
        }

        /// <summary>After the action: a change that did not come (a ticket that could not be bought) mutes nothing.</summary>
        public static void ClearCashQuiet() => _cashQuietWhich = null;

        /// <summary>True, once, for the money change that a message already says.</summary>
        public static bool TakeCashQuiet(int amount)
        {
            if (_cashQuietFrame != Time.frameCount || _cashQuietWhich == null || !_cashQuietWhich(amount)) return false;
            _cashQuietWhich = null;
            return true;
        }

        public static void Reset()
        {
            Arrivals.Clear();
            Departures.Clear();
            ShelfCounts.Clear();
            MachineDone.Clear();
            TutorialNotes.Clear();
            _deliveryCount = -1;
            _truckShown = false;
            _announcedDeliveryContents = null;
            _lastPhase = default;
            _rush = _ended = _storageFull = false;
            _lastAlwaysShowInfo = null;
            _dayWord = null;
            _lastGuideKey = null;
            _nextGuideKey = null;
            PointersSaid.Clear();
            _pointedAt = null;
            _toldNext = false;
            _checklist = string.Empty;
            TutorialBox.Reset();
            _weather = null;
            _weatherStrength = -1;
            _cashQuietFrame = -1;
            _cashQuietWhich = null;
            AngryEmojiPatch.Reset();
            UnmetWishes.Clear();
        }

        public static void ClearBuildingCaches()
        {
            ShelfCounts.Clear();
            MachineDone.Clear();
        }

        public static void MarkDeliveryAnnounced(string contents) => _announcedDeliveryContents = contents;

        private static readonly System.Action ShopPart = () => PollShop(GameControl.Instance);
        private static readonly System.Action TutorialPart = () => PollTutorial();
        private static readonly System.Action WeatherPart = () => PollWeather();

        public static void Update()
        {
            FlushGroups(false);
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + 0.3f;
            GameControl gc = GameControl.Instance;
            if (gc == null || BuildingSystem.Instance == null || ResourceManager.Instance == null) return;
            Health.Run("Shop events", ShopPart);
            Health.Run("Tutorial events", TutorialPart);
            Health.Run("Weather events", WeatherPart);
        }

        // The weather last said (or seen when the save loaded), as its text key, and the kind and
        // strength it came from (compared first, so nothing is built while the weather stays).
        private static string _weather;
        private static WeatherType _weatherKind;
        private static int _weatherStrength = -1;

        /// <summary>
        /// Rain and fog (game 0.7.12) are only pictures on the screen: say when they start, change or
        /// stop (the game rolls the day's weather each morning). Clear weather when a save loads is
        /// left unsaid, as there is nothing to see.
        /// </summary>
        private static void PollWeather()
        {
            WeatherManager wm = GameText.Weather();
            if (wm == null) return;
            if (_weather != null && wm.CurrentWeather == _weatherKind && wm.Intensity == _weatherStrength) return;
            _weatherKind = wm.CurrentWeather;
            _weatherStrength = wm.Intensity;
            string now = WeatherWords.Key(wm.CurrentWeather.ToString(), wm.Intensity) ?? wm.CurrentWeather.ToString();
            if (now == _weather) return;
            bool first = _weather == null;
            _weather = now;
            if (!Plugin.Settings.AnnounceWeather.Value) return;
            if (first && wm.CurrentWeather == WeatherType.Clear) return;
            SpeechService.Say(Loc.Get("weather_now", GameText.WeatherText(wm)), false, MsgCategory.Events);
        }

        private static void PollShop(GameControl gc)
        {
            ModSettings s = Plugin.Settings;
            bool open = gc.CurrentGamePhase == GamePhase.Noon;
            bool hasStorage = false;
            foreach (BuildingObject b in BuildingSystem.Instance.allBuildings)
            {
                if (b is StorageObject)
                {
                    hasStorage = true;
                }
                else if (b is ShelfObject shelf)
                {
                    int id = shelf.GetInstanceID();
                    // (A slot locked to a kind of goods stays when it sells out: count the filled ones.)
                    int now = shelf.ShelfInventory.FilledSlotCount();
                    if (ShelfCounts.TryGetValue(id, out int before) && open && before > 0 && now == 0 && s.AnnounceStock.Value)
                    {
                        SpeechService.Say(Loc.Get("shelf_empty", GameText.Name(shelf.ID)), false, MsgCategory.Shop);
                    }
                    ShelfCounts[id] = now;
                }
                else if (b is ManufactureObject m)
                {
                    int id = m.GetInstanceID();
                    if (MachineDone.TryGetValue(id, out int before) && m.todayDoneTime > before && s.AnnounceStock.Value)
                    {
                        SpeechService.Say(Loc.Get("machine_done", GameText.Name(m.ID), GameText.Contents(m.OutputInventory)), false, MsgCategory.Shop);
                    }
                    MachineDone[id] = m.todayDoneTime;
                }
            }

            // The truck with goods, when the game shows it: every morning, and at any other time once it
            // holds goods and the map is closed (goods bought on the map in the evening come at once). A new
            // morning says the delivery itself (the phase message), so only other arrivals are said here, and
            // none behind the day's summary: the morning follows it.
            int delivery = ResourceManager.Instance.delivery.ItemList.Count;
            if (delivery == 0) _announcedDeliveryContents = null;
            DeliveryObject truck = UI.SceneCache.Get<DeliveryObject>();
            bool shown = truck != null && truck.isVisible && delivery > 0;
            bool saidInTheMorning = gc.CurrentGamePhase == GamePhase.SummaryPhase
                || (gc.CurrentGamePhase == GamePhase.Morning && _lastPhase != GamePhase.Morning);
            if (_deliveryCount >= 0 && shown && !_truckShown && !saidInTheMorning && s.AnnounceStock.Value)
            {
                string contents = GameText.Contents(ResourceManager.Instance.delivery);
                if (contents != _announcedDeliveryContents)
                {
                    _announcedDeliveryContents = contents;
                    SpeechService.Say(Loc.Get("delivery_arrived", contents), false, MsgCategory.Shop);
                }
            }
            _truckShown = shown;
            _lastPhase = gc.CurrentGamePhase;
            _deliveryCount = delivery;

            Inventory st = ResourceManager.Instance.storage;
            bool full = st.ItemList.Count >= st.slotLimit && st.slotLimit > 0 && hasStorage;
            if (full && !_storageFull && s.AnnounceStock.Value) SpeechService.Say(Loc.Get("storage_full"), false, MsgCategory.Shop);
            _storageFull = full;

            // Alt double-tap toggles alwaysShowInfo (customer/employee floating labels).
            GlobeOption opt = GlobeOption.Instance;
            if (opt != null)
            {
                bool info = opt.alwaysShowInfo;
                if (_lastAlwaysShowInfo.HasValue && info != _lastAlwaysShowInfo.Value)
                {
                    SpeechService.Say(Loc.Get(info ? "info_overlay_on" : "info_overlay_off"), true, MsgCategory.Notices);
                }
                _lastAlwaysShowInfo = info;
            }

            TimeControl tc = TimeControl.Instance;
            if (tc != null && open)
            {
                // The screen's time-of-day word and picture (Morning, Daylight at 15% of the day, Evening
                // at 90%, as the sky changes): said when it changes, not when a save loads.
                string dayWord = GameText.OpenDayWordKey(tc);
                if (_dayWord != null && dayWord != _dayWord && s.AnnounceTimeOfDay.Value)
                    SpeechService.Say(GameText.OpenDayWord(tc), false, MsgCategory.Events);
                _dayWord = dayWord;
                bool rush = tc.ReachedRushTime();
                bool ended = GameText.ShopClosed(tc);
                // Closed already when closing time is first seen (a save loaded after closing, or nobody in
                // the shop at closing time): only "shop closed" is said.
                if (rush && !_rush && !ended)
                {
                    FlushGroups(true);
                    SpeechService.Say(Loc.Get("closing_time"), false, MsgCategory.Events);
                }
                _rush = rush;
                if (ended && !_ended)
                {
                    // The last customers' "left the shop" comes before "everyone has gone".
                    FlushGroups(true);
                    AudioCues.Play(Cue.Arrive);
                    SpeechService.Say(Hints.Add(Loc.Get("shop_closed_all_left"), "hint_go_map"), false, MsgCategory.Events);
                }
                _ended = ended;
            }
            else
            {
                _rush = _ended = false;
                _dayWord = null;
            }
        }

        private static readonly HashSet<string> PointersSaid = new HashSet<string>();
        private static RectTransform _pointedAt;

        /// <summary>
        /// After the tutorial the game's hand still points at a button now and then: the first event in the
        /// journal, and (game 0.8.2) the way to an employee who has never worked: Customers, then
        /// Employees, then their Working switch. Each is said once.
        /// </summary>
        private static void PollPointers()
        {
            TutorialManager t = UI.SceneCache.Get<TutorialManager>();
            RectTransform target = t == null ? null : Pointed(t._employeePointer) ?? Pointed(t._journalPointer);
            // As with the steps below: said at the next look, so that a screen's title comes first.
            bool seen = target == _pointedAt;
            _pointedAt = target;
            if (target == null || !seen) return;
            string name = target.GetComponent<UnityEngine.UI.Toggle>() != null ? Loc.Get("fixed_working") : UI.UiUtil.LabelFor(target.gameObject);
            if (PointersSaid.Add(name)) SpeechService.Say(Loc.Get("pointer_at", name), false, MsgCategory.Tutorial);
        }

        private static RectTransform Pointed(TutorialPointerUI hand) =>
            hand != null && hand.gameObject.activeInHierarchy && hand.Target != null ? hand.Target : null;

        private static void PollTutorial()
        {
            if (!Plugin.Settings.AnnounceTutorial.Value) return;
            PollPointers();
            if (GameControl.Instance != null && GameControl.Instance.IsPlayedTutorial) return;
            // Mod key hints for the tutorial step, spoken once the step's dialog has finished.
            bool dialogOpen = GameProgressionControl.Instance != null && GameProgressionControl.Instance.GetDialogPanelActiveSelf();
            if (!dialogOpen)
            {
                string key = TutorialGuide.CurrentKey();
                bool seen = key == null || key == _nextGuideKey;
                _nextGuideKey = key;
                // A step often changes as a screen opens or closes: its hint waits for the next look, so that
                // the screen's title comes first.
                if (key != _lastGuideKey && seen)
                {
                    _lastGuideKey = key;
                    // How to go on in the note box is the same every time: said for the first note only.
                    bool told = key == "tg_next" && _toldNext;
                    if (key == "tg_next") _toldNext = true;
                    // (The tutorial's key hints are the mod's own: they follow Key hints too.)
                    if (key != null && !told && Hints.On) SpeechService.Say(Loc.Get("tutorial_hint", Loc.Get(key)), false, MsgCategory.Tutorial);
                }
            }

            // The note box's list of buildings to place: when it appears, and each time one is done.
            string checklist = TutorialBox.Checklist();
            if (checklist != _checklist)
            {
                _checklist = checklist;
                if (checklist.Length > 0) SpeechService.Say(Loc.Get("tutorial_note", checklist), false, MsgCategory.Tutorial);
            }

            foreach (GameObject note in TutorialHints.Notes())
            {
                if (note == null) continue;
                string text = note.activeInHierarchy ? TutorialHints.TextOf(note) : string.Empty;
                TutorialNotes.TryGetValue(note, out string before);
                if (text != (before ?? string.Empty))
                {
                    TutorialNotes[note] = text;
                    if (text.Length > 0) SpeechService.Say(Loc.Get("tutorial_note", text), false, MsgCategory.Tutorial);
                }
            }
        }

        public static void CustomerArrived(string name, float pan)
        {
            if (!Plugin.Settings.AnnounceCustomers.Value) return;
            if (Arrivals.Count == 0)
            {
                _arrivalsSince = Time.unscaledTime;
                AudioCues.Play(Cue.CustomerArrive, pan);
            }
            Arrivals.Add(name);
        }

        public static void CustomerLeft(string name)
        {
            if (!Plugin.Settings.AnnounceCustomersLeaving.Value) return;
            if (Departures.Count == 0) _departuresSince = Time.unscaledTime;
            Departures.Add(name);
        }

        /// <param name="now">True: say what is waiting at once (before closing time or a new phase is said).</param>
        public static void FlushGroups(bool now)
        {
            FlushGroup(Arrivals, _arrivalsSince, now, Plugin.Settings.AnnounceCustomers.Value, "customer_arrived", "customers_arrived_same", "customers_arrived_mixed");
            FlushGroup(Departures, _departuresSince, now, Plugin.Settings.AnnounceCustomersLeaving.Value, "customer_left", "customers_left_same", "customers_left_mixed");
        }

        private static void FlushGroup(List<string> names, float since, bool now, bool enabled, string one, string same, string mixed)
        {
            if (names.Count == 0 || (!now && Time.unscaledTime - since < GroupWindow)) return;
            // The setting may have been turned off while these were waiting.
            string text = enabled ? GroupedNames.Describe(names, one, same, mixed) : null;
            names.Clear();
            if (text != null) SpeechService.Say(text, false, MsgCategory.Customers);
        }

        public static void Customer(string message, Cue? cue = null, float pan = 0f)
        {
            if (!Plugin.Settings.AnnounceCustomers.Value) return;
            if (cue.HasValue) AudioCues.Play(cue.Value, pan);
            SpeechService.Say(message, false, MsgCategory.Customers);
        }

        public static float PanOfWorld(Vector3 world)
        {
            Camera cam = Camera.main;
            if (cam == null) return 0f;
            Vector3 vp = cam.WorldToViewportPoint(world);
            return Mathf.Clamp(vp.x * 2f - 1f, -1f, 1f);
        }
    }

    [HarmonyPatch(typeof(GameControl), nameof(GameControl.ChangePhase))]
    internal static class PhaseChangePatch
    {
        private static void Prefix(GameControl __instance, out GamePhase __state) => __state = __instance.CurrentGamePhase;

        private static void Postfix(GameControl __instance, GamePhase __state, GamePhase newGamePhase)
        {
            if (__instance.CurrentGamePhase == __state) return;
            EventAnnouncer.FlushGroups(true);
            // A screen comes right after the message: the shop floor after the day's summary, the screen a
            // confirmation popup covered (opening the shop with goods on the truck, skipping to the map),
            // and the map after a short transition in the evening. They are read after the message instead
            // of cutting it off; in the evening every screen until the map is.
            UI.ContextManager cm = AccessibilityRoot.Instance != null ? AccessibilityRoot.Instance.Contexts : null;
            if (cm != null && newGamePhase == GamePhase.Evening) cm.QueueNextScreens("map");
            else if (cm != null && (newGamePhase == GamePhase.Morning || newGamePhase == GamePhase.Noon)) cm.QueueNextScreens();
            switch (newGamePhase)
            {
                case GamePhase.Morning:
                    SpeechService.Say(Hints.Add(Loc.Get("phase_morning_begin", TimeControl.Instance.DayPlayerPlay), "hint_morning"), false, MsgCategory.Events);
                    if (ResourceManager.Instance.delivery.ItemList.Count > 0 && Plugin.Settings.AnnounceStock.Value)
                    {
                        string contents = GameText.Contents(ResourceManager.Instance.delivery);
                        EventAnnouncer.MarkDeliveryAnnounced(contents);
                        SpeechService.Say(Loc.Get("delivery_arrived", contents), false, MsgCategory.Shop);
                    }
                    break;
                case GamePhase.Noon:
                    UnmetWishes.Clear();
                    SpeechService.Say(Loc.Get("phase_noon_start"), false, MsgCategory.Events);
                    break;
                case GamePhase.Evening:
                    SpeechService.Say(Hints.Add(Loc.Get("phase_evening_begin"), "hint_evening"), false, MsgCategory.Events);
                    break;
            }
        }
    }

    [HarmonyPatch]
    internal static class TimeScalePatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(TimeControl), nameof(TimeControl.SetTimeScalePause));
            yield return AccessTools.Method(typeof(TimeControl), nameof(TimeControl.SetTimeScaleX1));
            yield return AccessTools.Method(typeof(TimeControl), nameof(TimeControl.SetTimeScaleX2));
            yield return AccessTools.Method(typeof(TimeControl), nameof(TimeControl.SetTimeScaleX3));
            yield return AccessTools.Method(typeof(TimeControl), nameof(TimeControl.SetTimeScaleX4));
        }

        private static void Prefix(out float __state) => __state = Time.timeScale;

        private static void Postfix(float __state)
        {
            if (Mathf.Approximately(__state, Time.timeScale)) return;
            // After closing time the game sets the speed back to normal in the next frame: nothing pauses.
            TimeControl tc = TimeControl.Instance;
            bool closed = tc != null && GameControl.Instance != null && GameControl.Instance.CurrentGamePhase == GamePhase.Noon && GameText.ShopClosed(tc);
            SpeechService.Say(closed ? Loc.Get("pause_only_open") : StatusText.SpeedText(), true);
        }
    }

    [HarmonyPatch(typeof(CustomerSpawnSystem), nameof(CustomerSpawnSystem.SpawnCustomer), typeof(CustomerProfile), typeof(Impact), typeof(bool))]
    internal static class CustomerSpawnPatch
    {
        private static void Postfix(CustomerProfile customer)
        {
            if (customer?.customerID == null) return;
            CustomerObject obj = CustomerSpawnSystem.Instance.customerOnScreen.LastOrDefault();
            float pan = obj != null ? EventAnnouncer.PanOfWorld(obj.transform.position) : -1f;
            EventAnnouncer.CustomerArrived(GameText.Name(customer.customerID), pan);
        }
    }

    /// <summary>
    /// The customer whose turn the game is running: a customer takes goods from a shelf in its turn
    /// (CustomerObject.OnTickReceived), and the game shows the red "-2 Candy" over their head right then.
    /// </summary>
    [HarmonyPatch(typeof(CustomerObject), nameof(CustomerObject.OnTickReceived))]
    internal static class CustomerTurnPatch
    {
        internal static CustomerObject Current;

        private static void Prefix(CustomerObject __instance, out CustomerObject __state)
        {
            if (Plugin.Settings == null || !Plugin.Settings.AnnounceGoodsTaken.Value)
            {
                __state = null;
                return;
            }
            __state = Current;
            Current = __instance;
        }

        // Also when the game's turn throws: the exception goes on as it was.
        private static System.Exception Finalizer(System.Exception __exception, CustomerObject __state)
        {
            if (Current != null || __state != null) Current = __state;
            return __exception;
        }
    }

    /// <summary>
    /// The red text over a customer who takes goods from a shelf ("-2 Candy"), as the game shows it
    /// (setting GoodsTaken, off by default). The game puts it above the customer's head.
    /// </summary>
    [HarmonyPatch(typeof(FloatingText), nameof(FloatingText.Setup), typeof(Sprite), typeof(string), typeof(Color))]
    internal static class GoodsTakenPatch
    {
        private static void Postfix(FloatingText __instance, string text, Color color)
        {
            if (!Plugin.Settings.AnnounceGoodsTaken.Value || __instance == null || color != Color.red || string.IsNullOrEmpty(text)) return;
            // Taken by the customer whose turn it is (the text's place is shifted at random, and two
            // customers may stand at one shelf). An employee's red text (goods out of storage) comes
            // outside a customer's turn and is left out.
            CustomerObject taker = CustomerTurnPatch.Current;
            if (taker == null || taker.customerProfile?.customerID == null) return;
            SpeechService.Say(Loc.Get("goods_taken", GameText.Name(taker.customerProfile.customerID), TextCleaner.Clean(text)), false, MsgCategory.Shop);
        }
    }

    /// <summary>
    /// A customer's angry face: the game shows it (with its line in the message box) only when the
    /// customer walks out with most of what they wanted not found. The mod says it then, as the game
    /// shows it; the line itself comes from the message box.
    /// </summary>
    [HarmonyPatch(typeof(FloatingEmoji), nameof(FloatingEmoji.Setup))]
    internal static class AngryEmojiPatch
    {
        // The game sets the angry face up several times as the customer turns to leave: each customer
        // is said once (by its object, for a few seconds).
        private static readonly Dictionary<int, float> Said = new Dictionary<int, float>();

        public static void Reset() => Said.Clear();

        private static void Postfix(FloatingEmoji __instance, string customerState)
        {
            if (customerState == null || customerState.ToLowerInvariant() != "angry") return;
            if (__instance == null) return;
            CustomerObject customer = __instance.GetComponentInParent<CustomerObject>();
            if (customer == null && CustomerSpawnSystem.Instance != null)
            {
                foreach (CustomerObject c in CustomerSpawnSystem.Instance.customerOnScreen)
                {
                    if (c != null && c.emoji == __instance) { customer = c; break; }
                }
            }
            if (customer == null || customer.customerProfile?.customerID == null) return;
            int id = customer.GetInstanceID();
            float now = Time.unscaledTime;
            if (Said.TryGetValue(id, out float at) && now - at < 10f) return;
            // Only customers said more than 10 seconds ago are let go, so one whose face is still being set
            // up is never said again.
            if (Said.Count >= 64)
            {
                foreach (int old in Said.Where(kv => now - kv.Value >= 10f).Select(kv => kv.Key).ToList()) Said.Remove(old);
            }
            Said[id] = now;
            EventAnnouncer.Customer(Loc.Get("customer_upset", GameText.Name(customer.customerProfile.customerID)), Cue.CustomerAngry, EventAnnouncer.PanOfWorld(customer.transform.position));
        }
    }

    /// <summary>A customer who walked out of the door: the game removes them when they reach the exit.</summary>
    [HarmonyPatch(typeof(CustomerObject), nameof(CustomerObject.OnDestroy))]
    internal static class CustomerLeftPatch
    {
        private static void Prefix(CustomerObject __instance)
        {
            // Not the customers removed when a save loads or the game goes back to the menu.
            if (__instance == null || !__instance.gameObject.scene.isLoaded) return;
            if (__instance.currentCustomerState != CustomerState.WalkOut || __instance.customerProfile?.customerID == null) return;
            AccessibilityRoot root = AccessibilityRoot.Instance;
            if (root == null || !root.InGame) return;
            EventAnnouncer.CustomerLeft(GameText.Name(__instance.customerProfile.customerID));
        }
    }

    [HarmonyPatch(typeof(CashierObject), nameof(CashierObject.CheckOut))]
    internal static class CheckoutPatch
    {
        private static void Prefix(CustomerObject customer, out (int value, string items, string name, bool quiet) __state)
        {
            __state = (0, string.Empty, string.Empty, false);
            if (customer == null || customer.focusToCashier || customer.inventoryBasket == null) return;
            int value = Mathf.RoundToInt(customer.inventoryBasket.CalculateAllItemsValue());
            // The sale message says the new money itself. Not when the customer brings an event: its
            // reward, paid out first, might be the same amount, and both changes are then said as usual.
            bool quiet = value > 0 && Plugin.Settings.AnnounceSales.Value && (customer.carryImpact == null || !customer.carryImpact.HaveImpact());
            if (quiet) EventAnnouncer.QuietCash(a => a == value);
            __state = (value, GameText.Contents(customer.inventoryBasket), GameText.CustomerName(customer), quiet);
        }

        private static void Postfix((int value, string items, string name, bool quiet) __state)
        {
            EventAnnouncer.ClearCashQuiet();
            if (__state.value <= 0 || !Plugin.Settings.AnnounceSales.Value) return;
            string text = __state.quiet && Plugin.Settings.AnnounceCashChanges.Value
                ? Loc.Get("sale_cash", __state.name, __state.value, __state.items, ResourceManager.Instance.cash)
                : Loc.Get("sale", __state.name, __state.value, __state.items);
            SpeechService.Say(text, false, MsgCategory.Sales);
        }
    }

    [HarmonyPatch]
    internal static class MessageBoxPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(MessageBoxPanel), nameof(MessageBoxPanel.SentSatisfiedMessage));
            yield return AccessTools.Method(typeof(MessageBoxPanel), nameof(MessageBoxPanel.SentNeedItemMessage));
            yield return AccessTools.Method(typeof(MessageBoxPanel), nameof(MessageBoxPanel.SentLevelUpMessage));
        }

        private static void Prefix(MessageBoxPanel __instance, out int __state) =>
            __state = __instance != null && __instance.messageParent != null ? __instance.messageParent.childCount : int.MaxValue;

        private static void Postfix(MessageBoxPanel __instance, Customer complainCustomer, int __state, System.Reflection.MethodBase __originalMethod)
        {
            // Trust level-ups bypass the game's own message-box toggle so sighted players always see them.
            bool isLevelUp = __originalMethod != null && __originalMethod.Name == nameof(MessageBoxPanel.SentLevelUpMessage);
            if (!isLevelUp && !Plugin.Settings.AnnounceCustomerMessages.Value) return;
            if (__instance == null || __instance.messageParent == null || __instance.messageParent.childCount <= __state) return;
            Transform last = __instance.messageParent.GetChild(__instance.messageParent.childCount - 1);
            var row = last.GetComponent<ContentMessage>();
            // The row shows the customer's name and their line separately; read only the line.
            string text = row != null && row.text != null
                ? TextCleaner.Clean(row.text.text)
                : string.Join(" ", last.GetComponentsInChildren<TMP_Text>(true).Select(t => TextCleaner.Clean(t.text)).Where(t => t.Length > 0).ToArray());
            if (text.Length > 0) SpeechService.Say(Loc.Get("customer_says", GameText.Name(complainCustomer), text), false, MsgCategory.Customers);
        }
    }

    [HarmonyPatch(typeof(EventJournalManager), nameof(EventJournalManager.AddJournal), typeof(Journal))]
    internal static class JournalAddedPatch
    {
        private static void Prefix(EventJournalManager __instance, Journal journal, out bool __state) =>
            __state = __instance != null && journal != null && !__instance.CurrentJournals.Contains(journal) && !__instance.DoneJournals.Contains(journal);

        private static void Postfix(Journal journal, bool __state)
        {
            if (__state && journal != null && journal.showToPlayer) SpeechService.Say(Loc.Get("journal_new", GameText.Name(journal)), false, MsgCategory.Events);
        }
    }

    /// <summary>Announces when an active event journal completes its conditions.</summary>
    [HarmonyPatch(typeof(EventJournalManager), nameof(EventJournalManager.CheckJournalCondition), new System.Type[0])]
    internal static class JournalCompletedPatch
    {
        private static void Prefix(EventJournalManager __instance, out List<Journal> __state)
        {
            __state = __instance != null && __instance.CurrentJournals != null && __instance.CurrentJournals.Count > 0
                ? new List<Journal>(__instance.CurrentJournals)
                : null;
        }

        private static void Postfix(EventJournalManager __instance, List<Journal> __state)
        {
            if (__state == null || __instance == null || __instance.CurrentJournals == null) return;
            foreach (Journal j in __state)
            {
                if (j != null && j.showToPlayer && !__instance.CurrentJournals.Contains(j))
                {
                    SpeechService.Say(Loc.Get("journal_completed", GameText.Name(j)), false, MsgCategory.Events);
                }
            }
        }
    }

    /// <summary>Employee work activity (restocking shelves, returning leftovers, starting work, going home).</summary>
    [HarmonyPatch(typeof(EmployeeObject), "ShowFloatingText")]
    internal static class EmployeeActivityPatch
    {
        private static void Postfix(EmployeeObject __instance, Item item, string amountText, Color color)
        {
            if (Plugin.Settings == null || !Plugin.Settings.AnnounceEmployees.Value) return;
            if (__instance == null || __instance.EmployeeID == null || item == null || string.IsNullOrEmpty(amountText)) return;
            string qty = amountText.TrimStart('+', '-');
            string emp = GameText.Name(__instance.EmployeeID);
            string itemName = GameText.Name(item);
            if (color == Color.green)
            {
                SpeechService.Say(Loc.Get("emp_restocked", emp, qty, itemName), false, MsgCategory.Shop);
            }
            else if (color == Color.white)
            {
                SpeechService.Say(Loc.Get("emp_returned", emp, qty, itemName), false, MsgCategory.Shop);
            }
        }
    }

    [HarmonyPatch(typeof(EmployeeManager), "Spawn")]
    internal static class EmployeeSpawnPatch
    {
        private static void Postfix(EmployeeProfile profile)
        {
            if (Plugin.Settings == null || !Plugin.Settings.AnnounceEmployees.Value) return;
            if (profile == null || profile.employeeID == null) return;
            AccessibilityRoot root = AccessibilityRoot.Instance;
            if (root != null && (!root.InGame || Time.unscaledTime - root.SceneLoadedAt < 2f)) return;
            SpeechService.Say(Loc.Get("emp_started", GameText.Name(profile.employeeID)), false, MsgCategory.Shop);
        }
    }

    [HarmonyPatch(typeof(EmployeeObject), nameof(EmployeeObject.ResumeWork))]
    internal static class EmployeeResumePatch
    {
        private static void Prefix(EmployeeObject __instance, out bool __state) =>
            __state = __instance != null && __instance.IsGoingHome && __instance.EmployeeID != null;

        private static void Postfix(EmployeeObject __instance, bool __state)
        {
            if (!__state || Plugin.Settings == null || !Plugin.Settings.AnnounceEmployees.Value) return;
            if (__instance == null || __instance.IsGoingHome) return;
            AccessibilityRoot root = AccessibilityRoot.Instance;
            if (root != null && (!root.InGame || Time.unscaledTime - root.SceneLoadedAt < 2f)) return;
            SpeechService.Say(Loc.Get("emp_started", GameText.Name(__instance.EmployeeID)), false, MsgCategory.Shop);
        }
    }

    [HarmonyPatch(typeof(EmployeeObject), nameof(EmployeeObject.SendHome))]
    internal static class EmployeeLeavePatch
    {
        private static void Prefix(EmployeeObject __instance, out bool __state) =>
            __state = __instance != null && !__instance.IsGoingHome && __instance.EmployeeID != null;

        private static void Postfix(EmployeeObject __instance, bool __state)
        {
            if (!__state || Plugin.Settings == null || !Plugin.Settings.AnnounceEmployees.Value) return;
            if (__instance == null || !__instance.IsGoingHome) return;
            AccessibilityRoot root = AccessibilityRoot.Instance;
            if (root != null && (!root.InGame || Time.unscaledTime - root.SceneLoadedAt < 2f)) return;
            SpeechService.Say(Loc.Get("emp_going_home", GameText.Name(__instance.EmployeeID)), false, MsgCategory.Shop);
        }
    }

    /// <summary>
    /// The shop grows when the game really upgrades it. Since game 0.7.12 StoreLevelUp only queues the
    /// upgrade (when you agree to it); DoStoreLevelUp does it, as the day's summary opens: it raises the
    /// level, puts every building back into the blueprints and plays the upgrade sound.
    /// </summary>
    [HarmonyPatch(typeof(StoreManager), nameof(StoreManager.DoStoreLevelUp))]
    internal static class StoreLevelPatch
    {
        private static void Postfix(StoreManager __instance)
        {
            FloorCursor.Reset();
            EventAnnouncer.ClearBuildingCaches();
            // The day's summary opens right after: it is read after this message instead of cutting it off.
            UI.ContextManager cm = AccessibilityRoot.Instance != null ? AccessibilityRoot.Instance.Contexts : null;
            if (cm != null && (cm.Current == null || cm.Current.Id != "summary")) cm.GentleNextEntry = true;
            SpeechService.Say(Loc.Get("store_level_up", __instance.StoreLevel + 1), false, MsgCategory.Events);
        }
    }

    [HarmonyPatch(typeof(ResourceManager), nameof(ResourceManager.ModifyCash))]
    internal static class CashPatch
    {
        private static void Postfix(int amount)
        {
            if (!Plugin.Settings.AnnounceCashChanges.Value || amount == 0 || EventAnnouncer.TakeCashQuiet(amount)) return;
            // The game gives its starting money as the scene loads, before a save sets the real amount.
            AccessibilityRoot root = AccessibilityRoot.Instance;
            // (It does so before Unity reports the scene as loaded, while the mod still thinks it is in the menu.)
            if (root != null && (!root.InGame || Time.unscaledTime - root.SceneLoadedAt < 2f)) return;
            SpeechService.Say(Loc.Get(amount > 0 ? "cash_plus" : "cash_minus", Mathf.Abs(amount), ResourceManager.Instance.cash), false, MsgCategory.Sales);
        }
    }

    [HarmonyPatch(typeof(TradePanel), nameof(TradePanel.CheckOut))]
    internal static class TradeCheckoutPatch
    {
        private static void Prefix(TradePanel __instance, out (int cash, bool empty, string bought, int sound) __state)
        {
            bool empty = __instance != null
                && (__instance.basketItem == null || __instance.basketItem.Count == 0)
                && (__instance.basketShelf == null || __instance.basketShelf.Count == 0);
            // Goods come with the truck; buildings go straight to the build mode list.
            bool goods = __instance != null && __instance.basketItem != null && __instance.basketItem.Count > 0;
            bool buildings = __instance != null && __instance.basketShelf != null && __instance.basketShelf.Count > 0;
            __state = (ResourceManager.Instance.cash, empty, !buildings ? "trade_bought" : goods ? "trade_bought_both" : "trade_bought_buildings", AudioCues.GameSoundMark);
            // The purchase message says what is left: not the payment again.
            if (!empty) EventAnnouncer.QuietCash(a => a < 0);
        }

        private static void Postfix(TradePanel __instance, (int cash, bool empty, string bought, int sound) __state)
        {
            EventAnnouncer.ClearCashQuiet();
            if (__state.empty)
            {
                AccessibilityRoot.Instance?.Contexts?.QueueNextScreens();
                // (No cue: the game plays its cash register and closing sounds here too.)
                SpeechService.Say(Loc.Get("trade_basket_empty"), true, MsgCategory.Notices);
                return;
            }
            int spent = __state.cash - ResourceManager.Instance.cash;
            if (spent > 0)
            {
                AccessibilityRoot.Instance?.Contexts?.QueueNextScreens();
                SpeechService.Say(Loc.Get(__state.bought, spent, ResourceManager.Instance.cash), true, MsgCategory.Sales);
                return;
            }
            // Storage-full opens a NotiflyPanel; insufficient cash or stock only logs silently in TradePanel.CheckOut.
            if (UIPanelManager.Instance != null && UIPanelManager.Instance.CheckIfNotifyActive()) return;
            if (__instance != null && ResourceManager.Instance != null)
            {
                bool noCash = !ResourceManager.Instance.CanRemoveCash(__instance.SummaryBasketPrice());
                // (The game closes the shop with its own sound: no second one.)
                AudioCues.PlayUnlessGame(Cue.Error, __state.sound);
                SpeechService.Say(Loc.Get(noCash ? "trade_not_enough_money" : "trade_out_of_stock"), true, MsgCategory.Notices);
            }
        }
    }
}
