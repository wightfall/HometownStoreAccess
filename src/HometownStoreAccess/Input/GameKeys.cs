using System.Collections.Generic;
using System.Linq;
using HometownStoreAccess.Contexts;
using HometownStoreAccess.Core;
using HometownStoreAccess.Game;
using HometownStoreAccess.Speech;
using HometownStoreAccess.UI;
using TMPro;
using UnityEngine;

namespace HometownStoreAccess.Input
{
    /// <summary>Hotkeys that only make sense inside the game scene (cash, time, pause, next phase...).</summary>
    internal static class GameKeys
    {
        public static bool Handle(AccessibilityRoot root)
        {
            if (ModInput.Alt) return false;
            GameControl gc = GameControl.Instance;
            UIPanelManager ui = UIPanelManager.Instance;
            if (gc == null || ui == null) return false;

            if (ModInput.Down(KeyCode.C))
            {
                if (ResourceManager.Instance != null) SpeechService.Say(GameText.Money(ResourceManager.Instance.cash), true);
                return true;
            }
            if (ModInput.Down(KeyCode.T))
            {
                SpeechService.Say(StatusText.Short(), true);
                return true;
            }
            if (ModInput.Down(KeyCode.P))
            {
                TogglePause(root);
                return true;
            }
            if (ModInput.Down(KeyCode.N))
            {
                if (IsModalScreen(root))
                {
                    SpeechService.Say(Loc.Get("not_available_now"), true);
                    Audio.AudioCues.Play(Audio.Cue.Error);
                    return true;
                }
                if (MapUp(ui))
                {
                    SelectLocationPanel map = ui.GetSelectLocationPanel();
                    // In a shop opened from the map, or while the map comes or goes, there is no such button.
                    if (map.IsTransitionPlaying || Patches.AreaChange.Running(map) || !(root?.Contexts?.Current is Contexts.MapContext))
                    {
                        SpeechService.Say(Loc.Get("not_available_now"), true);
                        Audio.AudioCues.Play(Audio.Cue.Error);
                        return true;
                    }
                    // On a trip the map must stay: the trip would never end, and the map would never be free again.
                    // As its own Close button then: straight to the end of the trip.
                    if (MapMoving(map))
                    {
                        map.TryToClosePanel();
                        // (In walk mode it is one step, and the map closes right after it.)
                        (root.Contexts.Current as Contexts.MapContext)?.CloseAfterStep();
                        return true;
                    }
                }
                GameActions.ClickIfAvailable(ui.nextPhase, Loc.Get("next_phase_unavailable"));
                return true;
            }
            if (ModInput.Down(KeyCode.B))
            {
                // (Build mode would open unseen under the map.)
                if (IsModalScreen(root) || MapUp(ui))
                {
                    SpeechService.Say(Loc.Get("not_available_now"), true);
                    Audio.AudioCues.Play(Audio.Cue.Error);
                    return true;
                }
                if (CloseBuildMode()) return true;
                Transform build = FindHudButton("BuildButton");
                if (build != null) GameActions.ClickIfAvailable(build.GetComponent<UnityEngine.UI.Button>());
                else SpeechService.Say(Loc.Get("not_available_now"), true);
                return true;
            }
            if (ModInput.Down(KeyCode.K))
            {
                SpeechService.Say(CustomerInfo.Summary(), true);
                return true;
            }
            if (ModInput.Down(KeyCode.J))
            {
                SpeechService.Say(Objective(), true);
                return true;
            }
            if (ModInput.Down(KeyCode.G))
            {
                SpeechService.Say(StorageReport(), true);
                return true;
            }
            if (ModInput.Down(KeyCode.S))
            {
                // The shelves with empty slots and the goods at hand for them.
                SpeechService.Say(RestockCheck.Summary(), true);
                return true;
            }
            return false;
        }

        /// <summary>
        /// B again closes build mode, as the Close button of the build panel does (not while a building is
        /// being placed: Escape cancels that first). False when build mode is not open.
        /// </summary>
        internal static bool CloseBuildMode()
        {
            UIPanelManager ui = UIPanelManager.Instance;
            BuildingPanel panel = ui != null && ui.buildingPanelGameObject != null ? ui.buildingPanelGameObject.GetComponent<BuildingPanel>() : null;
            if (panel == null || !panel.gameObject.activeInHierarchy || Placement.Active) return false;
            Transform close = panel.transform.Find("Close Panel");
            if (close == null) return false;
            GameActions.ClickIfAvailable(close.GetComponent<UnityEngine.UI.Button>());
            return true;
        }

        internal static Transform FindHudButton(string name)
        {
            UIPanelManager ui = UIPanelManager.Instance;
            if (ui?.mainInterface == null) return null;
            foreach (GameObject root in ui.mainInterface)
            {
                if (root == null) continue;
                GameObject found = SceneCache.FindChild(root, name);
                if (found != null) return found.transform;
            }
            GameObject any = SceneCache.Find(name);
            return any != null ? any.transform : null;
        }

        /// <summary>The map is open, or on its way: the game has slid its main buttons off the screen, but they still work.</summary>
        private static bool MapUp(UIPanelManager ui)
        {
            SelectLocationPanel map = ui.GetSelectLocationPanel();
            return map != null && (map.gameObject.activeInHierarchy || map.IsTransitionPlaying || ShutterClosing(ui));
        }

        /// <summary>The shop's shutter comes down as the evening begins; the map opens by itself once it is down.</summary>
        private static bool ShutterClosing(UIPanelManager ui)
        {
            GameControl gc = GameControl.Instance;
            NextPhaseTransition shutter = ui.nextPhaseTransition;
            return gc != null && gc.CurrentGamePhase == GamePhase.Evening && shutter != null && shutter.storefront != null && shutter.storefront.gameObject.activeSelf;
        }

        /// <summary>For the toolbar's own entries: true (and said) while the map is coming, open or going.</summary>
        internal static bool MapInTheWay()
        {
            UIPanelManager ui = UIPanelManager.Instance;
            if (ui == null || !MapUp(ui)) return false;
            SpeechService.Say(Loc.Get("not_available_now"), true);
            return true;
        }

        internal static bool MapMoving(SelectLocationPanel map) =>
            map != null && map.currentMap != null && map.currentMap.mapBoardNavigation != null && map.currentMap.mapBoardNavigation._isMoving;

        private static bool IsModalScreen(AccessibilityRoot root)
        {
            if (GameActions.PopupOpen) return true;
            ScreenContext c = root?.Contexts?.Current;
            // Summary (70), tutorial letter (77), dialog (80), rewards (85), options/pause (90), save slots (94), popups (99-100).
            return c != null && c.Priority >= 70;
        }

        private static void TogglePause(AccessibilityRoot root)
        {
            GameControl gc = GameControl.Instance;
            if (gc.CurrentGamePhase != GamePhase.Noon)
            {
                SpeechService.Say(Loc.Get("pause_only_open"), true);
                return;
            }
            TimeControl tc = TimeControl.Instance;
            if (tc == null) return;
            if (IsModalScreen(root) || tc.IsHaveToStopTime())
            {
                SpeechService.Say(Loc.Get("not_available_now"), true);
                Audio.AudioCues.Play(Audio.Cue.Error);
                return;
            }
            if (Time.timeScale == 0f) tc.SetTimeScaleX1();
            else tc.SetTimeScalePause();
        }

        public static string StorageReport()
        {
            ResourceManager rm = ResourceManager.Instance;
            if (rm == null || rm.storage == null) return Loc.Get("state_empty");
            var parts = new List<string>
            {
                Loc.Get("storage_long", rm.storage.ItemList.Count, rm.storage.slotLimit),
                GameText.Contents(rm.storage),
            };
            if (rm.delivery != null && rm.delivery.ItemList.Count > 0) parts.Add(Loc.Get("delivery_has_items", GameText.Contents(rm.delivery)));
            return TextCleaner.Join(". ", parts.ToArray());
        }

        /// <summary>The current tutorial instruction if one is showing, otherwise the active journal goals.</summary>
        public static string Objective()
        {
            string tutorial = TextCleaner.Join(". ", TutorialHints.CurrentText(), TutorialGuide.CurrentHint());
            if (!string.IsNullOrEmpty(tutorial)) return tutorial;
            EventJournalManager ej = EventJournalManager.Instance;
            if (ej != null)
            {
                var parts = new List<string>();
                foreach (Journal j in ej.CurrentJournals)
                {
                    if (j == null || !j.showToPlayer) continue;
                    var tasks = ej.GetJournalDescription(j);
                    // Done tasks are struck through in the game: say "done" for them.
                    string taskText = tasks != null ? string.Join("; ", tasks.Keys.Select(k => JournalTasks.Describe(k, markDone: true)).ToArray()) : string.Empty;
                    parts.Add(TextCleaner.Join(": ", GameText.Name(j), taskText));
                }
                if (parts.Count > 0) return TextCleaner.Join(". ", parts.ToArray());
            }
            return Loc.Get("no_objective");
        }
    }

    /// <summary>Reads the tutorial's floating instruction notes.</summary>
    internal static class TutorialHints
    {
        public static IEnumerable<GameObject> Notes()
        {
            TutorialManager t = SceneCache.Get<TutorialManager>();
            if (t == null) yield break;
            if (t.Tutorial0MoveCameraObject != null)
            {
                foreach (GameObject g in t.Tutorial0MoveCameraObject) yield return g;
            }
            yield return t.InBuildModeFloat;
            yield return t.doubleClickToShelf;
            yield return t.TextPutCandyTutorial3final;
            yield return t.objectTextTutorial8;
            yield return t.objectTextTutorial10;
            yield return t.objectTextTutorial11;
            yield return t.objectTextTutorial12;
            yield return t.objectTextTutorial14;
        }

        public static string TextOf(GameObject note)
        {
            if (note == null || !note.activeInHierarchy) return string.Empty;
            var texts = new List<string>();
            foreach (TMP_Text t in note.GetComponentsInChildren<TMP_Text>(false))
            {
                string s = TextCleaner.Clean(t.text);
                // Struck-through lines in the build list are already done.
                bool done = (t.fontStyle & FontStyles.Strikethrough) != 0 || (t.text != null && t.text.Contains("<s>"));
                // The build list: its items without their dashes, the built ones done.
                if (t.text != null && (t.text.Contains("<s>") || JournalTasks.IsChecklist(t.text)))
                {
                    s = JournalTasks.DescribeChecklist(t.text);
                    done = false;
                }
                if (s.Length == 0) continue;
                texts.Add(done ? Loc.Get("task_done", s) : s);
            }
            return TextCleaner.Join(". ", texts.ToArray());
        }

        public static string CurrentText()
        {
            var parts = new List<string> { TutorialBox.LineText(), TutorialBox.ChecklistHeading(), TutorialBox.Checklist() };
            foreach (GameObject n in Notes())
            {
                string s = TextOf(n);
                if (s.Length > 0) parts.Add(s);
            }
            return TextCleaner.Join(". ", parts.ToArray());
        }
    }
}
