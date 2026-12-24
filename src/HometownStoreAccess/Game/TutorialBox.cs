using System.Collections.Generic;
using HarmonyLib;
using HometownStoreAccess.Contexts;
using HometownStoreAccess.Core;
using HometownStoreAccess.Input;
using HometownStoreAccess.Speech;
using HometownStoreAccess.UI;
using UnityEngine;

namespace HometownStoreAccess.Game
{
    /// <summary>
    /// The tutorial's note box (game 0.8): Grandma's instructions in a small box at the top right, line by line,
    /// while the game goes on behind it. A click or Space goes to the next line. The mod says each line as it
    /// appears, and Enter (A on a controller) goes on while there is more to read, as in a conversation; on the
    /// last line, the one that says what to do, Enter acts on the game again.
    /// </summary>
    internal static class TutorialBox
    {
        // Popups (100), the pause menu (90), rewards (85), conversations (80) and the letter (77) are on top of the box.
        private const int PriorityAbove = 76;

        private static TutorialManager Tutorial => SceneCache.Get<TutorialManager>();

        private static TutorialHintPanel Panel
        {
            get
            {
                TutorialManager t = Tutorial;
                return t != null ? t.tutorialHintPanel : null;
            }
        }

        /// <summary>The box is on screen with a line in it (it hides behind a reward and while the map opens).</summary>
        public static bool Showing
        {
            get
            {
                TutorialHintPanel p = Panel;
                return p != null && p._event != null && p.IsShowing && !p._waitingForCongrats && p._lineIndex >= 0
                    && !(UIPanelManager.Instance != null && UIPanelManager.Instance.IsDialogueBlocked());
            }
        }

        /// <summary>True when the note box is in front of <paramref name="current"/> and consumes Space.</summary>
        public static bool TakesSpace(ScreenContext current)
        {
            if (Overlay.IsOpen) return false;
            if (current != null && current.Priority >= PriorityAbove) return false;
            TutorialHintPanel p = Panel;
            return Showing && p != null && !p.IsDone && !p.IsSpaceBlocked();
        }

        /// <summary>The box waits for the player: more lines follow, or the step goes on once the last one is read.</summary>
        public static bool Waiting
        {
            get
            {
                TutorialHintPanel p = Panel;
                if (!Showing || p == null || p.IsDone || p._event.dialogLines == null) return false;
                TutorialManager t = Tutorial;
                if (t == null) return false;
                // Step 5 shows line 0 ("close the shelf") while the shelf is open, then automatically skips
                // to line 1 once the shelf closes: Enter must press Close on the shelf instead of advancing the note.
                if (t.IsTutorial4Complete && !t.IsTutorial5Complete)
                {
                    ShelfPanel shelf = UIPanelManager.Instance != null ? UIPanelManager.Instance._refShelfPanel : null;
                    if (shelf != null && shelf.gameObject.activeInHierarchy) return false;
                }
                return p._lineIndex < p._event.dialogLines.Count - 1 || StepWaitsForReading(t);
            }
        }

        /// <summary>Steps that only explain something: the game goes on (or hides the final note) when the last line is clicked away.</summary>
        private static bool StepWaitsForReading(TutorialManager t) =>
            (t.IsTutorial2Complete && !t.IsTutorial3halfComplete)
            || (t.IsTutorial3finalComplete && !t.IsTutorial4Complete)
            || (t.IsTutorial8Complete && !t.IsTutorial9Complete)
            || t.IsTutorial14Complete;

        /// <summary>The tutorial's text for this step is still to come (it follows a conversation, a reward, or the map as it opens).</summary>
        public static bool TextToCome
        {
            get
            {
                TutorialManager t = Tutorial;
                return t != null && (t._textPending || t._pendingNoteLines != null || HiddenWithMoreToRead);
            }
        }

        /// <summary>The box has a line that was not said yet, but hides behind a reward or while the map opens.</summary>
        private static bool HiddenWithMoreToRead
        {
            get
            {
                TutorialHintPanel p = Panel;
                if (p == null || p._event == null || p._event.dialogLines == null || !p.IsShowing || Showing) return false;
                // (The game finishes a last line in the moment it appears, also when a reward covers it at once.)
                return p._event != _saidEvent || p._lineIndex != _saidLine || p._lineIndex < p._event.dialogLines.Count - 1;
            }
        }

        // When the player last asked for the next line (Enter, A, or the game's Space).
        private static float _continuedAt = -10f;

        /// <summary>Enter on a screen the box lies over: the next line. False when Enter is the screen's own.</summary>
        public static bool TakeEnter(ScreenContext current)
        {
            if (Overlay.IsOpen || current == null || current.Priority >= PriorityAbove || !Waiting) return false;
            _continuedAt = Time.unscaledTime;
            Panel.Advance();
            return true;
        }

        /// <summary>The box's line as it is said: "Grandma: ...".</summary>
        public static string LineText()
        {
            if (!Showing) return string.Empty;
            TutorialHintPanel p = Panel;
            string text = TextCleaner.Clean(p.CurrentLineText);
            string name = p.characterLabel != null ? UiUtil.Text(p.characterLabel) : string.Empty;
            return name.Length > 0 && text.Length > 0 ? Loc.Get("dialog_line", name, text) : text;
        }

        private static string _lastChecklistRaw;
        private static string _lastChecklistText = string.Empty;

        /// <summary>The list of buildings to place, which the box shows under its text (empty when it shows none).</summary>
        public static string Checklist()
        {
            if (!Showing || string.IsNullOrEmpty(Panel._extraText)) return string.Empty;
            TutorialManager t = Tutorial;
            string raw = t != null && t.listToBuild != null ? t.listToBuild.text : Panel._extraText;
            if (raw == _lastChecklistRaw) return _lastChecklistText;
            _lastChecklistRaw = raw;
            _lastChecklistText = t != null && t.listToBuild != null ? JournalTasks.DescribeChecklist(raw) : TextCleaner.Clean(raw);
            return _lastChecklistText;
        }

        /// <summary>The sentence the box can show over that list ("Place these..."), when its own line does not say it.</summary>
        public static string ChecklistHeading()
        {
            if (!Showing || string.IsNullOrEmpty(Panel._extraText)) return string.Empty;
            TutorialManager t = Tutorial;
            string list = t != null && t.listToBuild != null ? t.listToBuild.text.TrimEnd('\n') : string.Empty;
            string shown = Panel._extraText;
            return list.Length > 0 && shown.Length > list.Length && shown.EndsWith(list, System.StringComparison.Ordinal)
                ? TextCleaner.Clean(shown.Substring(0, shown.Length - list.Length))
                : string.Empty;
        }

        // The line last said.
        private static DialogEvent _saidEvent;
        private static int _saidLine = -1;

        /// <summary>Says a new line in the box: at once when the player asked for it, after the running speech when the game brought it.</summary>
        public static void Update()
        {
            // Fast-path after the tutorial is finished and no final note (tutorial14) is showing.
            GameControl gc = GameControl.Instance;
            if (gc != null && gc.IsPlayedTutorial)
            {
                TutorialHintPanel donePanel = Panel;
                if (donePanel == null || !donePanel.IsShowing) return;
            }
            TutorialHintPanel p = Panel;
            if (p == null) return;
            if (p._event == null) _saidEvent = null;
            if (!Showing) return;
            // Do not speak a tutorial line over Mod Settings, Key List, Options, or popups: wait until they close.
            if (Overlay.IsOpen) return;
            ScreenContext cur = AccessibilityRoot.Instance?.Contexts?.Current;
            if (cur != null && cur.Priority >= PriorityAbove) return;
            if (KeyboardState.GetKeyDown(KeyCode.Space)) _continuedAt = Time.unscaledTime;
            if (p._event == _saidEvent && p._lineIndex == _saidLine) return;
            _saidEvent = p._event;
            _saidLine = p._lineIndex;
            bool asked = Time.unscaledTime - _continuedAt < 0.3f;
            _continuedAt = -10f;
            if (!Plugin.Settings.AnnounceTutorial.Value) return;
            string line = LineText();
            if (line.Length > 0) SpeechService.Say(line, asked, MsgCategory.Tutorial);
        }

        public static void Reset()
        {
            _saidEvent = null;
            _saidLine = -1;
            _continuedAt = -10f;
            _lastChecklistRaw = null;
            _lastChecklistText = string.Empty;
        }

        /// <summary>The layer the tutorial moves the button it teaches into, out of its usual place (null when it is empty).</summary>
        public static GameObject HighlightLayer
        {
            get
            {
                TutorialManager t = Tutorial;
                return t != null && t.backgroundArea != null && t.backgroundArea.activeInHierarchy ? t.backgroundArea : null;
            }
        }

        /// <summary>The usual parent of a control the tutorial has moved into its highlight layer; otherwise its parent now.</summary>
        public static Transform UsualParent(Transform control)
        {
            GameObject layer = HighlightLayer;
            if (layer == null || control == null || control.parent != layer.transform) return control != null ? control.parent : null;
            TutorialManager t = Tutorial;
            if (t == null || t.registeredToOriginal == null) return control.parent;
            return t.registeredToOriginal.TryGetValue(control, out TutorialManager.OriginalData usual) ? usual.parent : control.parent;
        }
    }

    /// <summary>Space in the mod's key list or settings is the mod's own: the box behind them stays on its line.</summary>
    [HarmonyPatch(typeof(TutorialHintPanel), "Update")]
    internal static class TutorialBoxKeyGuard
    {
        private static bool Prefix() => !InputGuard.BlockGame;
    }
}
