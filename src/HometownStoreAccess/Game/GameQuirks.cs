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
            LotteryDraw();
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

        // The lottery's draw (about 2 seconds) is running, and what a winning ticket will pay.
        private static LotteryPanel _draw;
        private static bool? _lotteryChecked;

        /// <summary>
        /// Game bug (0.8.1): closing the lottery stand while the number is being drawn stops the draw before it pays.
        /// The ticket is then shown as won, but its prize never comes. It is paid as the stand closes, and said.
        /// </summary>
        private static void LotteryDraw()
        {
            LotteryPanel p = UIPanelManager.Instance != null ? UIPanelManager.Instance.lotteryPanel : null;
            if (p == null || ResourceManager.Instance == null)
            {
                _draw = null;
                _lotteryChecked = null;
                return;
            }
            bool open = p.gameObject.activeInHierarchy;
            if (open && _lotteryChecked == false && p.isChecked) _draw = p;
            _lotteryChecked = open ? p.isChecked : (bool?)null;
            if (_draw == null) return;
            if (p.messageBubble.activeSelf || !p.isChecked)
            {
                _draw = null;
                return;
            }
            if (open) return;
            _draw = null;
            // (What the draw does at its end.)
            p.messageBubble.SetActive(true);
            if (!p.boughtNumbers.Contains(p.winningNumberValue)) return;
            int prize = p.gameSetup.reward;
            EventAnnouncer.QuietCash(a => a == prize);
            ResourceManager.Instance.ModifyCash(prize);
            EventAnnouncer.ClearCashQuiet();
            string number = p.winningNumberValue.ToString("00");
            Speech.SpeechService.Say(Core.TextCleaner.Join(". ",
                Core.Loc.Get("lottery_winning", number),
                LocalizationManager.GetString(LocalizationTable.MainInterface, "StatusWin", prize.ToString()),
                Core.Loc.Get("lottery_money", Core.Loc.Get("money_baht", ResourceManager.Instance.cash))), false, Core.MsgCategory.Events);
        }

        /// <summary>The prize of the draw that is running: its result, read a moment later, says it with the money.</summary>
        public static bool IsLotteryPrize(int amount) => _draw != null && _draw.gameObject.activeInHierarchy && amount == _draw.gameSetup.reward;
    }

    /// <summary>
    /// Game bug (0.8.1): a save made after the day's draw is loaded with the Buy button on, although a ticket
    /// bought then can never pay. The button is on only until the draw, as on the day itself.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(LotteryPanel), "Setup")]
    internal static class LotteryBuyAfterDrawPatch
    {
        private static void Postfix(LotteryPanel __instance)
        {
            if (__instance.buyButton != null) __instance.buyButton.interactable = !__instance.isDrawnToday;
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
