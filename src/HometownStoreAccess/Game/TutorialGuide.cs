using HometownStoreAccess.Core;

namespace HometownStoreAccess.Game
{
    /// <summary>
    /// The game's tutorial tells you where to click. This adds, for every step, which mod keys do the
    /// same thing. The step is derived from the tutorial manager's completion flags, in the order of game 0.8
    /// (its names keep the older numbers: step 5 comes before "4 and a half").
    /// </summary>
    internal static class TutorialGuide
    {
        /// <summary>Localization key of the hint for the current step, or null when there is none.</summary>
        public static string CurrentKey()
        {
            GameControl gc = GameControl.Instance;
            if (gc == null || gc.IsPlayedTutorial) return null;
            TutorialManager t = UI.SceneCache.Get<TutorialManager>();
            if (t == null) return null;
            if (!t.IsTransitioningComplete) return null;
            // The note box has more to say first: what to do comes with its last line.
            if (TutorialBox.Waiting) return "tg_next";
            if (TutorialBox.TextToCome) return null;
            UIPanelManager ui = UIPanelManager.Instance;
            if (!t.IsTutorial0Complete) return "tg_move";
            if (!t.IsTutorial0halfComplete) return "tg_build";
            if (!t.IsTutorial1Complete) return "tg_place";
            if (!t.IsTutorial2Complete) return "tg_open_shelf";
            if (!t.IsTutorial3Complete || !t.IsTutorial3halfComplete) return null;
            if (!t.IsTutorial3finalComplete) return "tg_stock";
            if (!t.IsTutorial4Complete) return null;
            if (!t.IsTutorial5Complete)
            {
                bool shelfOpen = ui != null && ui._refShelfPanel != null && ui._refShelfPanel.gameObject.activeInHierarchy;
                return shelfOpen ? "tg_close_shelf" : "tg_customers";
            }
            if (!t.IsTutorial5halfComplete) return ui != null && ui.IsCustomerPanelActive() ? "tg_close_customers" : null;
            if (!t.IsTutorialStorageButtonComplete) return "tg_storage";
            if (!t.IsTutorialStorageComplete) return "tg_close_storage";
            if (!t.IsTutorial4halfComplete) return "tg_open";
            if (!t.IsTutorial6Complete) return "tg_wait";
            if (!t.IsTutorial7Complete) return "tg_map";
            // (Its text comes once the map has opened, unlike the other steps', which come at once.)
            if (!t.IsTutorial8Complete) return t.runDialog7 ? "tg_travel" : null;
            if (!t.IsTutorial9Complete) return null;
            if (!t.IsTutorial10Complete) return "tg_travel";
            if (!t.IsTutorial11Complete) return "tg_buy";
            if (!t.IsTutorial12Complete) return "tg_end_day";
            if (!t.IsTutorial13Complete) return "tg_next_day";
            if (!t.IsTutorial14Complete) return "tg_delivery";
            return null;
        }

        public static string CurrentHint()
        {
            string key = CurrentKey();
            return key == null ? null : Loc.Get(key);
        }
    }
}
