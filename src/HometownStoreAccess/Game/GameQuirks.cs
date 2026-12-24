using UnityEngine;

namespace HometownStoreAccess.Game
{
    /// <summary>Game behaviour that gets in the way of keyboard and screen reader play.</summary>
    internal static class GameQuirks
    {
        private static bool _cheatChecked;
        private static bool? _uiHidden;

        public static void Update()
        {
            // F3 hides the game's whole on-screen interface (for screenshots); menus look empty then.
            bool hidden = HideUI.IsHidden;
            if (_uiHidden.HasValue && hidden != _uiHidden.Value)
            {
                Speech.SpeechService.Say(hidden ? Hints.Add(Core.Loc.Get("quirk_ui_off"), "hint_f3_show") : Core.Loc.Get("quirk_ui_shown"), true);
            }
            _uiHidden = hidden;

            // GameControl exists only in the game: asked for anywhere else, the game searches the whole
            // scene for it (twice) on every call.
            AccessibilityRoot root = AccessibilityRoot.Instance;
            if (root == null || !root.InGame) return;
            RenameAfterLanguageChange();
            GameControl gc = GameControl.Instance;
            if (gc == null) return;
            // F1 is the mod's help key. The game turns on hidden developer cheats (F2 money, F4 every
            // shop, F8, F9) when F1 is pressed three times within a second, which happens easily when
            // help is asked for again. Never let the presses add up.
            gc.f1PressCount = 0;
            if (!_cheatChecked && GlobeOption.Instance != null)
            {
                _cheatChecked = true;
                if (GlobeOption.Instance.devCheat && !Plugin.Settings.AllowDevCheats.Value)
                {
                    GlobeOption.Instance.devCheat = false;
                    Log.Info("Turned off the game's developer cheats (switched on by pressing F1 three times).");
                }
            }
        }

        private static float _renameAt = -1f;

        /// <summary>The game's language changed: what it wrote down in the old one is put right in a moment.</summary>
        public static void OnLanguageChanged() => _renameAt = Time.unscaledTime + 0.3f;

        /// <summary>
        /// The game writes down the names of the day's sales and purchases as they are made, and fills in a place's
        /// details as it is chosen: both would stay in the old language. The names are read again, and the
        /// details are closed (choosing the place shows them in the new language).
        /// </summary>
        private static void RenameAfterLanguageChange()
        {
            if (_renameAt < 0f || Time.unscaledTime < _renameAt || LanguageFiles.GameTextPending) return;
            _renameAt = -1f;
            SummaryPanel bills = SummaryPanel.Instance;
            if (bills != null)
            {
                foreach (var list in new[] { bills.billSell, bills.billExpense })
                {
                    foreach (var bill in list)
                    {
                        if (bill.refItem != null) bill.text = bill.refItem.detailsKey.GetName(bill.refItem.name, LanguageControl.CurrentLanguage);
                        else if (bill.refBuilding != null) bill.text = bill.refBuilding.detailsKey.GetName(bill.refBuilding.name, LanguageControl.CurrentLanguage) + (bill.isUpkeep ? "Upkeep" : string.Empty);
                    }
                }
            }
            SelectLocationPanel map = UIPanelManager.Instance != null ? UIPanelManager.Instance.GetSelectLocationPanel() : null;
            if (map != null && map.infoPanel != null && map.infoPanel.activeSelf) map.ClickOnSomething();
        }
    }

    /// <summary>
    /// Game bug (0.8.1): the preview of a storage unit takes the unit's slots away from the storage when it is
    /// cancelled, although they are only added once the unit is placed. The storage is then smaller than it
    /// should be until the save is loaded again, and goods in it can keep the shop from opening. The limit is put back.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(StorageObject), "OnDestroy")]
    internal static class StoragePreviewPatch
    {
        private static void Prefix(StorageObject __instance, out int __state)
        {
            __state = -1;
            if (__instance == null || __instance.AlreadyAddStorageSlot || ResourceManager.Instance == null || ResourceManager.Instance.storage == null) return;
            __state = ResourceManager.Instance.storage.slotLimit;
        }

        private static void Postfix(int __state)
        {
            if (__state >= 0 && ResourceManager.Instance != null && ResourceManager.Instance.storage != null) ResourceManager.Instance.storage.slotLimit = __state;
        }
    }

    /// <summary>
    /// Game bug (0.8.2): a save brings its own list of customers, so one that a newer game version added is missing
    /// after loading an older save. An event that sends such a customer (the aunty who asks for work) then never
    /// happens, and the game fails at it again and again. The missing ones are added, as the game does for a new game.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(CustomerManager), nameof(CustomerManager.LoadData))]
    internal static class NewCustomersInOldSavesPatch
    {
        private static void Postfix(CustomerManager __instance)
        {
            if (__instance == null || __instance.customerProfilesList == null) return;
            int before = __instance.customerProfilesList.Count;
            foreach (Customer c in Resources.LoadAll<Customer>("")) __instance.AddCustomerProfile(c);
            int added = __instance.customerProfilesList.Count - before;
            if (added > 0) Log.Info("Customers this save did not know yet: " + added);
        }
    }

    /// <summary>
    /// Game bug (0.8.2): when the next day begins while the map is still closing, the closing never ends, and the
    /// game counts it as going on until a save is loaded: conversations and closing the map then wait 5 seconds
    /// after each time the map opens. In the morning the map is shut, so nothing is going on.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(GameControl), nameof(GameControl.ChangePhase))]
    internal static class MapClosingAtNextDayPatch
    {
        private static void Postfix(GameControl __instance, GamePhase newGamePhase)
        {
            if (newGamePhase != GamePhase.Morning || __instance.CurrentGamePhase != GamePhase.Morning) return;
            SelectLocationPanel map = UIPanelManager.Instance != null ? UIPanelManager.Instance.GetSelectLocationPanel() : null;
            if (map != null && !map.gameObject.activeSelf) map._transitionCount = 0;
        }
    }

    /// <summary>
    /// Game bug (0.8.1): Travel to the place or road sign the token already stands on does nothing the first time.
    /// The game reports the arrival at once, before it has begun to listen for it. It is reported a frame later.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(Content_Map), nameof(Content_Map.NavigatePlayerTo))]
    internal static class TravelWhereYouStandPatch
    {
        private static bool Prefix(Content_Map __instance, Content_SelectForMap target)
        {
            var board = __instance.mapBoardNavigation;
            if (board == null || target == null || board._isMoving || !__instance.isActiveAndEnabled) return true;
            if (board.pathCoordinates.IndexOf(target.spawnCoordinate) != board._currentIndex) return true;
            __instance._currentTarget = target;
            __instance.StartCoroutine(ArriveNextFrame(__instance, target));
            return false;
        }

        private static System.Collections.IEnumerator ArriveNextFrame(Content_Map map, Content_SelectForMap target)
        {
            yield return null;
            if (map._currentTarget == target) map.OnArrived?.Invoke(target);
        }
    }
}
