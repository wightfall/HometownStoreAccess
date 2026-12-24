using System;
using System.Collections.Generic;
using HometownStoreAccess.Audio;
using HometownStoreAccess.Core;
using HometownStoreAccess.Input;
using HometownStoreAccess.Speech;
using UnityEngine;

namespace HometownStoreAccess.UI
{
    /// <summary>
    /// Picks the active screen context each frame, keeps its navigation list fresh, announces
    /// screen changes and handles the standard list keys (arrows, Home/End, Tab, Enter, I).
    /// </summary>
    internal sealed class ContextManager
    {
        private const float RebuildInterval = 0.25f;

        private readonly List<ScreenContext> _contexts = new List<ScreenContext>();
        private readonly List<NavItem> _items = new List<NavItem>();
        private readonly List<string> _keys = new List<string>();
        // Each item's section, and the list before the last rebuild (where a vanished item was).
        private readonly List<string> _groups = new List<string>();
        private readonly List<string> _prevKeys = new List<string>();
        private readonly List<string> _prevGroups = new List<string>();
        private readonly Dictionary<string, int> _seenKeys = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<string> HeadingGroups = new List<string>();
        private static readonly Dictionary<int, int> HeadingStarts = new Dictionary<int, int>();
        private static readonly List<NavItem> HeadingResult = new List<NavItem>();
        private readonly NavCursor _cursor = new NavCursor();
        private readonly Dictionary<string, string> _rememberedFocus = new Dictionary<string, string>();
        // The list of a screen when another one covered it, and where the focus was: for when the focused
        // entry is gone on the way back (a save that was deleted in the question on top).
        private sealed class LeftList
        {
            public List<string> Keys, Groups;
            public int Index;
        }
        private readonly Dictionary<string, LeftList> _leftLists = new Dictionary<string, LeftList>();
        // Contexts whose screen closed (not just covered by another one) since they were left.
        private readonly HashSet<string> _closedSinceLeft = new HashSet<string>();
        private float _nextRebuild;
        // The language the list's section names were made in.
        private string _builtLanguage;
        private string _builtStamp;
        private bool _announceFocusAfterRebuild;
        // When the announcement was asked for: a list that is empty for a moment (a screen changing)
        // is given a second to fill before "nothing here" is said.
        private float _announceAskedAt;
        private string _lastAnnouncedGroup;
        // How much longer an extra Enter or Space is ignored. A long frame (the game saves as a day ends) counts for
        // little of it: a key pressed during it is only seen after it.
        private float _enterGuard;
        private const float EnterGuardTime = 0.4f, EnterGuardFrame = 0.05f;
        // Whether the current list has heading items (see ScreenContext.HeadingItems).
        private bool _hasHeadings;

        public ScreenContext Current { get; private set; }
        public IReadOnlyList<NavItem> Items => _items;
        public NavItem Focused => _cursor.Index >= 0 && _cursor.Index < _items.Count ? _items[_cursor.Index] : null;

        /// <summary>
        /// The next screen announcement, when it comes within a few seconds, queues after what is being
        /// said instead of cutting it off: set by a message that a screen opening right after it would cut
        /// (the welcome before the main menu, the shop's upgrade before the day's summary). It lapses on
        /// its own, so a later screen still interrupts as usual.
        /// </summary>
        public bool GentleNextEntry
        {
            get => _gentle.IsOpen(Time.unscaledTime);
            set
            {
                if (value) QueueNextScreens();
                else _gentle.Close();
            }
        }

        /// <summary>
        /// As <see cref="GentleNextEntry"/>, for every screen announced in the next few seconds until the
        /// screen <paramref name="untilScreen"/> (its Id) has been: a new evening is followed by the map,
        /// but a confirmation popup closing first brings the toolbar back before it.
        /// </summary>
        public void QueueNextScreens(string untilScreen = null)
        {
            _gentle.Open(Time.unscaledTime);
            _gentleUntil = untilScreen;
        }

        // (The main menu comes 1 to 2 seconds after the welcome; a screen after a phase message at once,
        // the map after a short transition.)
        private readonly TimeWindow _gentle = new TimeWindow(6f);
        private string _gentleUntil;

        /// <summary>Whether the current list has heading items (a list of one section has none).</summary>
        public bool HasHeadings => _hasHeadings;

        /// <summary>How many groups (Page Up / Page Down stops) the current list has.</summary>
        public int GroupCount => ChoiceStep.GroupCount(_groups);

        private static bool WrapSetting => NavSettings.Wrap;

        /// <summary>Adds a screen. One that a game update broke is left out, and the others still work.</summary>
        public void Register(Func<ScreenContext> create)
        {
            try { _contexts.Add(create()); }
            catch (Exception e) { Health.NotLoaded("Screen " + _contexts.Count, e); }
        }

        public void Clear()
        {
            if (Current != null) SafeExit(Current);
            Current = null;
            _contexts.Clear();
            _items.Clear();
            _keys.Clear();
            _groups.Clear();
            _prevKeys.Clear();
            _prevGroups.Clear();
            _cursor.Reset(_keys);
            _rememberedFocus.Clear();
            _leftLists.Clear();
            _closedSinceLeft.Clear();
            _later = null;
            _lastAnnouncedGroup = null;
            _announceFocusAfterRebuild = false;
            _enterGuard = 0f;
            _gentle.Close();
            _gentleUntil = null;
            _hasHeadings = false;
        }

        public void Update()
        {
            long t0 = Diagnostics.Perf.Start();
            if (_enterGuard > 0f) _enterGuard -= Mathf.Min(Time.unscaledDeltaTime, EnterGuardFrame);
            ScreenContext active = SelectActive();
            Diagnostics.Perf.Stop("contexts.select", t0);
            if (active != Current)
            {
                // (A deferred action belongs to the screen that asked for it.)
                _later = null;
                SwitchTo(active);
            }
            if (Current == null) return;
            RunLater();

            // (The names for the perf command are only built while it measures: no garbage every frame.)
            if (Current.UsesListNavigation && Current.NeedsPeriodicRebuild && Time.unscaledTime >= _nextRebuild)
            {
                long t1 = Diagnostics.Perf.Start();
                Rebuild(false);
                if (t1 != 0) Diagnostics.Perf.Stop("contexts.rebuild:" + Current.Id, t1);
            }
            else if (_builtLanguage != null && (!string.Equals(_builtLanguage, Loc.Language, StringComparison.Ordinal) || !string.Equals(_builtStamp, Current.ListStamp, StringComparison.Ordinal)))
            {
                // Another language, chosen on this very screen (the mod settings): the names of its sections too.
                // Another speech output: its own settings.
                Rebuild(false);
                _lastAnnouncedGroup = Focused?.Group;
            }
            long t2 = Diagnostics.Perf.Start();
            try { Current.Tick(); } catch (Exception e) { Health.Failed("Screen " + Current.Id + " update", e); }
            if (t2 != 0 && Current != null) Diagnostics.Perf.Stop("contexts.tick:" + Current.Id, t2);
            // The game closes sub-lists itself when Escape is released: say where the focus went.
            if (KeyboardState.GetKeyUp(KeyCode.Escape)) AskFocusAnnouncement();

            if (TextEntry.Active) return;
            bool enter = ModInput.Down(KeyCode.Return) || ModInput.Down(KeyCode.KeypadEnter);
            bool guarded = _enterGuard > 0f;
            if (enter && (guarded || TextEntry.FinishedRecently)) return;
            // Space goes on in a conversation too: one press too many is not for the screen below either.
            if (guarded && !Current.ReservesSpace && ModInput.Down(KeyCode.Space)) return;
            if (enter && ModInput.NoFallback)
            {
                // A controller hold of X: only the focused item's third action, never a screen's own Enter
                // (opening a building, going on in a conversation) when X was held a little too long.
                if (Current.UsesListNavigation) HandleListInput();
                else AudioCues.Play(Cue.Edge);
                return;
            }
            // The tutorial's note box has more to read: Enter goes on there first, whatever screen is under it.
            if (enter && Game.TutorialBox.TakeEnter(Current)) return;
            bool consumed = false;
            try { consumed = Current.HandleInput(); } catch (Exception e) { Health.Failed("Screen " + Current.Id + " keys", e); }
            if (!consumed && Current.UsesListNavigation) HandleListInput();
        }

        // Something to do once the game has finished a change (it removes old rows only at the end of a frame).
        private Action _later;
        private int _laterFrame;

        /// <summary>
        /// Runs <paramref name="action"/> two frames from now, on the same screen only: for reading a page
        /// the game has just rebuilt (its old rows are still there until the end of this frame).
        /// </summary>
        public void AfterGameUpdate(Action action)
        {
            _later = action;
            _laterFrame = Time.frameCount + 2;
        }

        private void RunLater()
        {
            if (_later == null || Time.frameCount < _laterFrame) return;
            Action a = _later;
            _later = null;
            try { a(); } catch (Exception e) { Log.Error("Deferred action failed: " + e); }
        }

        /// <summary>Forces an immediate rebuild and announces the focused item if it changed.</summary>
        public void Refresh(bool announceFocus)
        {
            if (Current == null) return;
            if (announceFocus) AskFocusAnnouncement();
            Rebuild(false);
        }

        /// <summary>As <see cref="Refresh"/>, for a caller that says the new list and its focus itself.</summary>
        public void RefreshQuietly()
        {
            _quietRebuild = true;
            try { Refresh(false); }
            finally { _quietRebuild = false; }
        }

        private bool _quietRebuild;

        /// <summary>Asks the next rebuild to re-announce focus when the focused item vanished (after an action).</summary>
        public void AnnounceFocusIfChanged() => AskFocusAnnouncement();

        /// <summary>The screen says the focus itself after what it is about to do: nothing more after the next rebuild.</summary>
        public void DropFocusAnnouncement() => _announceFocusAfterRebuild = false;

        private void AskFocusAnnouncement()
        {
            if (!_announceFocusAfterRebuild) _announceAskedAt = Time.unscaledTime;
            _announceFocusAfterRebuild = true;
        }

        public string DebugState()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("registered=").Append(_contexts.Count).Append(" [");
            foreach (ScreenContext c in _contexts)
            {
                string a;
                try { a = c.IsActive() ? "ON" : "off"; } catch (Exception e) { a = "ERR " + e.GetType().Name + ": " + e.Message; }
                sb.Append(c.Id).Append('=').Append(a).Append("; ");
            }
            sb.Append("] ");
            if (Current == null) return sb.Append("no context").ToString();
            var f = Focused;
            return sb.Append(Current.Id + " items=" + _items.Count + " index=" + _cursor.Index + " focus=" + (f != null ? f.Speak() : "-")).ToString();
        }

        private ScreenContext SelectActive()
        {
            ScreenContext best = null;
            // Every context is asked, even below the best one found so far: some checks also tidy up
            // state (the toolbar closes itself in build mode).
            bool profiling = Diagnostics.Perf.Enabled;
            foreach (ScreenContext c in _contexts)
            {
                long t = Diagnostics.Perf.Start();
                bool active;
                try { active = c.IsActive(); }
                catch (NullReferenceException e)
                {
                    // The game may not have created a screen's objects yet, or a game update may have broken IsActive().
                    Health.Failed("Screen " + c.Id, e);
                    active = false;
                }
                catch (Exception e)
                {
                    Health.Failed("Screen " + c.Id, e);
                    active = false;
                }
                if (profiling) Diagnostics.Perf.Stop("active:" + c.Id, t);
                // Closed while another screen was on top of it (the map, under the summary at the end of the day).
                if (!active && c != Current && _rememberedFocus.ContainsKey(c.Id)) _closedSinceLeft.Add(c.Id);
                if (active && (best == null || c.Priority > best.Priority)) best = c;
            }
            return best;
        }

        private void SwitchTo(ScreenContext next)
        {
            if (Current != null)
            {
                if (_cursor.FocusedKey != null) _rememberedFocus[Current.Id] = _cursor.FocusedKey;
                if (Current.GuardsEnterOnExit) _enterGuard = EnterGuardTime;
                SafeExit(Current);
                bool stillOpen;
                try { stillOpen = Current.IsActive(); } catch { stillOpen = false; }
                _leftLists.Remove(Current.Id);
                if (!stillOpen)
                {
                    _closedSinceLeft.Add(Current.Id);
                    // Closed with its Close entry: the next visit starts at the top, not on Close.
                    if (IsCloseEntry(Focused)) _rememberedFocus.Remove(Current.Id);
                }
                else
                {
                    _closedSinceLeft.Remove(Current.Id);
                    _leftLists[Current.Id] = new LeftList { Keys = new List<string>(_keys), Groups = new List<string>(_groups), Index = _cursor.Index };
                }
            }
            Input.Controller.ScreenChanged();
            Current = next;
            _items.Clear();
            _keys.Clear();
            _cursor.Reset(_keys);
            _lastAnnouncedGroup = null;
            if (Current == null) return;
            Log.Debug("Context -> " + Current.Id);
            try { Current.OnEnter(); } catch (Exception e) { Log.Error("Context " + Current.Id + " enter failed: " + e); }

            BuildItems();
            string remembered = null;
            bool newVisit = _closedSinceLeft.Remove(Current.Id);
            if (!Current.ResetFocusOnEnter && !(newVisit && Current.ResetFocusOnNewVisit)) _rememberedFocus.TryGetValue(Current.Id, out remembered);
            int index = remembered != null ? _keys.IndexOf(remembered) : -1;
            if (index < 0)
            {
                try { index = Current.InitialFocus(_items); } catch (Exception e) { Log.Debug("InitialFocus " + Current.Id + " threw " + e.Message); }
            }
            // No start of its own (the map starts on the place you are at): the entry is gone and the screen
            // was only covered, so its nearest neighbour, never the top of the list, where the next Delete
            // would be for another save.
            if (index < 0 && remembered != null && !newVisit && _leftLists.TryGetValue(Current.Id, out LeftList left))
            {
                index = NavCursor.NearestSurvivor(left.Keys, left.Groups, left.Index, _keys, IsHeadingKey);
            }
            _cursor.Reset(_keys, preferFirst: true);
            if (index > 0) _cursor.MoveTo(index, _keys);
            // A screen opens on its first entry, not on the heading in front of it (whose name is said
            // with the entry), so Enter does what it did before headings: scratch, load, next day...
            if (_cursor.Index == 0 && _items.Count > 1 && _items[0] is HeadingItem && !Current.StartsOnHeading) _cursor.MoveTo(1, _keys);

            // After the welcome message, the first screen is queued behind it instead of cutting it off.
            bool interrupt = !GentleNextEntry;
            // The queueing ends with the screen it waits for (the map after the evening), or the first one.
            if (!interrupt && (_gentleUntil == null || string.Equals(Current.Id, _gentleUntil, StringComparison.Ordinal))) _gentle.Close();
            string title = SafeString(Current.Title);
            string intro = SafeString(Current.Intro);
            SpeechService.Say(TextCleaner.Join(". ", title, intro), interrupt, Current.IntroCategory);
            if (Current.UsesListNavigation && Current.AnnounceFocusOnEnter) AnnounceFocus(includeGroup: true, interrupt: false);
            else _lastAnnouncedGroup = Focused?.Group;
            ApplyVisualFocus();
            _nextRebuild = Time.unscaledTime + RebuildInterval;
        }

        /// <summary>The entry last said because the focus moved to it by itself, and when.</summary>
        public string FocusSaid { get; private set; }
        public float FocusSaidAt { get; private set; } = -10f;

        private void Rebuild(bool preferFirst)
        {
            _nextRebuild = Time.unscaledTime + RebuildInterval;
            _prevKeys.Clear();
            _prevKeys.AddRange(_keys);
            _prevGroups.Clear();
            _prevGroups.AddRange(_groups);
            int oldIndex = _cursor.Index;
            BuildItems();
            string before = _cursor.FocusedKey;
            bool changed = _cursor.Reset(_keys, preferFirst);
            if (changed && before != null && !_keys.Contains(before))
            {
                if (Current.SaysLostFocus && !_quietRebuild) AskFocusAnnouncement();
                string preferred = null;
                try { preferred = Current.PreferredFocusKey(); } catch (Exception e) { Log.Debug("PreferredFocusKey " + Current.Id + " threw " + e.Message); }
                int at = preferred != null ? _keys.IndexOf(preferred) : -1;
                // An entry that took the vanished one's place in the same section (the lottery's hint after
                // the scratch card) keeps the focus. Otherwise the nearest entry that is still there, in
                // the same section first, rather than whatever sits at that position in another section.
                string oldGroup = oldIndex >= 0 && oldIndex < _prevGroups.Count ? _prevGroups[oldIndex] : string.Empty;
                NavItem here = Focused;
                // (A section's name may have a count in it that the change altered: numbers do not count.)
                bool sameSection = here != null && !(here is HeadingItem) && string.Equals(NavCursor.SectionKey(here.Group), NavCursor.SectionKey(oldGroup), StringComparison.Ordinal);
                if (at < 0 && !sameSection) at = NavCursor.NearestSurvivor(_prevKeys, _prevGroups, oldIndex, _keys, IsHeadingKey);
                if (at >= 0) _cursor.MoveTo(at, _keys);
            }
            // A list that was empty when the screen opened, and fills now: its first entry, not its heading.
            else if (before == null && _cursor.Index == 0 && _items.Count > 1 && _items[0] is HeadingItem && !Current.StartsOnHeading)
            {
                _cursor.MoveTo(1, _keys);
            }
            // Keep list focus on the text field being typed in (the game may activate one itself).
            TMPro.TMP_InputField editing = TextEntry.Field;
            if (editing != null)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    if (_items[i] is InputItem input && input.Field == editing && i != _cursor.Index)
                    {
                        _cursor.MoveTo(i, _keys);
                        _lastAnnouncedGroup = _items[i].Group;
                        changed = false;
                        break;
                    }
                }
            }
            // (An empty list right after an action is usually a screen being replaced: wait for it.)
            bool filling = _items.Count == 0 && Time.unscaledTime - _announceAskedAt < 1f;
            if (_announceFocusAfterRebuild && !filling)
            {
                _announceFocusAfterRebuild = false;
                if (changed && Current.UsesListNavigation && _rebuildForKey) _landed = true;
                else if (changed && Current.UsesListNavigation)
                {
                    AnnounceFocus(includeGroup: true, interrupt: false);
                    FocusSaid = SafeString(() => Focused?.Speak());
                    FocusSaidAt = Time.unscaledTime;
                }
            }
            ApplyVisualFocus();
        }

        private static bool IsCloseEntry(NavItem item)
        {
            if (item == null) return false;
            GameObject target = item.Target;
            return target != null && target.name.StartsWith("Close", StringComparison.Ordinal) || item.Key == "close";
        }

        private static bool IsHeadingKey(string key) => key != null && key.StartsWith(HeadingItem.KeyPrefix, StringComparison.Ordinal);

        private void BuildItems()
        {
            _items.Clear();
            _keys.Clear();
            _groups.Clear();
            _builtLanguage = Loc.Language;
            _builtStamp = Current.ListStamp;
            try
            {
                Current.Build(_items);
            }
            catch (Exception e)
            {
                Health.Failed("Screen " + Current.Id + " list", e);
            }
            if (Current.HeadingItems) InsertHeadings(_items);
            _hasHeadings = false;
            foreach (NavItem item in _items)
            {
                if (item is HeadingItem) { _hasHeadings = true; break; }
            }
            // Keys must be unique for focus tracking: suffix duplicates.
            _seenKeys.Clear();
            foreach (NavItem item in _items)
            {
                string k;
                try { k = item.Key ?? string.Empty; } catch { k = "?"; }
                if (_seenKeys.TryGetValue(k, out int n))
                {
                    _seenKeys[k] = n + 1;
                    k = k + "#" + (n + 1);
                }
                else
                {
                    _seenKeys[k] = 0;
                }
                _keys.Add(k);
                _groups.Add(item.Group ?? string.Empty);
            }
        }

        /// <summary>Puts a heading item in front of each section (lists with HeadingItems).</summary>
        internal static void InsertHeadings(List<NavItem> items)
        {
            HeadingGroups.Clear();
            for (int i = 0; i < items.Count; i++) HeadingGroups.Add(items[i].Group);
            if (!ChoiceStep.WantsHeadings(HeadingGroups)) return;
            HeadingStarts.Clear();
            foreach (KeyValuePair<int, int> s in ChoiceStep.SectionStarts(HeadingGroups))
            {
                // (A shelf slot's lock check box is part of its slot, not an entry of its own.)
                int counted = 0;
                for (int k = s.Key; k < s.Key + s.Value; k++)
                {
                    if (items[k].CountsInSection) counted++;
                }
                HeadingStarts[s.Key] = counted;
            }
            HeadingResult.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                if (HeadingStarts.TryGetValue(i, out int n)) HeadingResult.Add(new HeadingItem(items[i].Group, n));
                HeadingResult.Add(items[i]);
            }
            items.Clear();
            items.AddRange(HeadingResult);
            HeadingResult.Clear();
        }

        private void HandleListInput()
        {
            bool shift = ModInput.Shift;
            bool ctrl = ModInput.Ctrl;
            if (ModInput.Down(KeyCode.UpArrow)) Move(-1);
            else if (ModInput.Down(KeyCode.DownArrow)) Move(1);
            else if (ModInput.Down(KeyCode.Home)) MoveTo(0);
            else if (ModInput.Down(KeyCode.End)) MoveTo(_items.Count - 1);
            else if (ModInput.Down(KeyCode.Tab)) MoveGroup(shift ? -1 : 1);
            else if (ModInput.Down(KeyCode.PageDown)) MoveGroup(1);
            else if (ModInput.Down(KeyCode.PageUp)) MoveGroup(-1);
            else if (ModInput.Down(KeyCode.LeftArrow)) AdjustOrMove(-1, shift);
            else if (ModInput.Down(KeyCode.RightArrow)) AdjustOrMove(1, shift);
            else if (ModInput.Down(KeyCode.Return) || ModInput.Down(KeyCode.KeypadEnter) || (!Current.ReservesSpace && ModInput.Down(KeyCode.Space) && !Game.TutorialBox.TakesSpace(Current)))
            {
                Activate(shift, ctrl);
            }
            else if (ModInput.Down(KeyCode.I) && ModInput.Ctrl)
            {
                NavItem f = Focused;
                string detail = f != null ? SafeString(f.Detail) : null;
                SpeechService.Say(string.IsNullOrEmpty(detail) ? Loc.Get("no_details") : detail, true);
            }
            else if (!ModInput.Ctrl && !ModInput.Alt)
            {
                string typed = KeyboardState.Typed;
                if (!string.IsNullOrEmpty(typed))
                {
                    foreach (char ch in typed)
                    {
                        if (char.IsLetter(ch)) { FirstLetter(ch); break; }
                    }
                }
            }
        }

        /// <summary>Jumps to the next item whose label starts with the typed letter (cycles on repeats).</summary>
        private void FirstLetter(char ch)
        {
            bool landed = RebuildForKey();
            var labels = new List<string>(_items.Count);
            foreach (NavItem i in _items)
            {
                string l;
                // A letter jumps to entries, never to a section's heading.
                if (i is HeadingItem) { labels.Add(string.Empty); continue; }
                try { l = TextCleaner.Clean(i.Label()); } catch { l = string.Empty; }
                int start = 0;
                while (start < l.Length && !char.IsLetterOrDigit(l[start])) start++;
                labels.Add(l.Substring(start));
            }
            int from = _cursor.Index;
            // Letters always search the whole list; going round past the end plays the wrap sound.
            if (_cursor.FindNextByPrefix(ch.ToString(), labels, _keys)) Feedback(_cursor.Index <= from ? MoveResult.Wrapped : MoveResult.Moved);
            // (No such entry, but the focus is on another one than before: that one is said.)
            else if (landed) Feedback(MoveResult.Moved);
            else AudioCues.Play(Cue.Edge);
        }

        // A key that moves the focus is about to say where it goes.
        private bool _rebuildForKey, _landed;

        /// <summary>True when the focused entry had just gone: the focus is on another one, not said yet.</summary>
        private bool RebuildForKey()
        {
            _landed = false;
            _rebuildForKey = true;
            try { Rebuild(false); }
            finally { _rebuildForKey = false; }
            return _landed;
        }

        public void Move(int delta)
        {
            // (That entry is the next one: one step further would pass it by, or say two at once.)
            if (RebuildForKey())
            {
                Feedback(MoveResult.Moved);
                return;
            }
            _cursor.Wrap = WrapSetting;
            MoveResult r = _cursor.Move(delta, _keys);
            Feedback(r);
        }

        public void MoveTo(int index)
        {
            RebuildForKey();
            MoveResult r = _cursor.MoveTo(index, _keys);
            Feedback(r == MoveResult.AtEdge ? MoveResult.Moved : r);
        }

        /// <summary>The next announcement says the focused item's section again (a page or view that changed).</summary>
        public void ForgetSection() => _lastAnnouncedGroup = null;

        /// <summary>Moves focus without speaking (the caller announces something more useful).</summary>
        public void MoveToSilently(int index)
        {
            _cursor.MoveTo(index, _keys);
            _lastAnnouncedGroup = Focused?.Group;
            ApplyVisualFocus();
        }

        private void MoveGroup(int direction)
        {
            RebuildForKey();
            _cursor.Wrap = WrapSetting;
            MoveResult r = _cursor.MoveGroup(direction, _groups, _keys);
            _lastAnnouncedGroup = null;
            Feedback(r);
        }

        private void AdjustOrMove(int direction, bool large)
        {
            NavItem f = Focused;
            bool handled = false;
            if (f != null)
            {
                try { handled = f.Adjust(direction, large); }
                catch (Exception e)
                {
                    // Never silence after a key press.
                    Log.Error("Adjust failed: " + e);
                    SpeechService.Say(Loc.Get("not_available_now"), true);
                    handled = true;
                }
            }
            if (handled)
            {
                AnnounceFocusIfChanged();
                return;
            }
            Move(direction);
        }

        private void Activate(bool shift, bool ctrl)
        {
            NavItem f = Focused;
            if (f == null)
            {
                SpeechService.Say(Loc.Get("nothing_here"), true);
                return;
            }
            if (f is HeadingItem)
            {
                // A heading does nothing: it is read again, without the click of a button.
                SpeechService.Say(f.Speak(), true);
                return;
            }
            bool handled;
            bool wasEnabled = f.Enabled;
            int mark = AudioCues.GameSoundMark;
            try
            {
                if (ctrl) handled = f.ActivateThird() || (!ModInput.NoFallback && f.Activate());
                else if (shift) handled = f.ActivateAlt() || f.Activate();
                else handled = f.Activate();
            }
            catch (Exception e)
            {
                // Never silence after a key press.
                Log.Error("Activate failed: " + e);
                SpeechService.Say(Loc.Get("not_available_now"), true);
                handled = true;
            }
            if (!handled && ModInput.NoFallback)
            {
                // X held on something without a third action: nothing happens, which the edge sound says.
                AudioCues.Play(Cue.Edge);
                return;
            }
            if (!handled)
            {
                // A read-only item (such as a TextItem) does nothing: re-read it without the activate click.
                SpeechService.Say(f.Speak(), true);
                return;
            }
            // A sound cue item plays only its own cue, as Left and Right do on a volume.
            // A game button with its own click or close sound: that sound is the only one heard.
            // Disabled controls play Error rather than Activate so the player hears why nothing happened.
            if (!f.PlaysOwnSound) AudioCues.PlayUnlessGame(wasEnabled ? Cue.Activate : Cue.Error, mark);
            AnnounceFocusIfChanged();
        }

        private void Feedback(MoveResult r)
        {
            switch (r)
            {
                case MoveResult.Empty:
                    SpeechService.Say(Loc.Get("nothing_here"), true);
                    return;
                case MoveResult.Wrapped:
                    AudioCues.Play(Cue.Wrap);
                    break;
                case MoveResult.AtEdge:
                    AudioCues.Play(Cue.Edge);
                    break;
                default:
                    AudioCues.Play(Cue.Move);
                    break;
            }
            AnnounceFocus(includeGroup: true, interrupt: true);
            ApplyVisualFocus();
        }

        public void AnnounceFocus(bool includeGroup, bool interrupt)
        {
            NavItem f = Focused;
            if (f == null)
            {
                if (_items.Count == 0 && Current != null && Current.UsesListNavigation) SpeechService.Say(Loc.Get("nothing_here"), interrupt);
                return;
            }
            string text = SafeString(f.Speak);
            string group = f.Group ?? string.Empty;
            // A section's name is said when the focus comes into it: by its heading (Page Down), or in
            // front of the entry when the heading was not heard (a letter, End, a screen opening).
            if (includeGroup && !(f is HeadingItem) && group.Length > 0 && group != _lastAnnouncedGroup)
            {
                text = TextCleaner.Join(", ", group, text);
            }
            _lastAnnouncedGroup = group;
            if (f is HeadingItem)
            {
                SpeechService.Say(text, interrupt);
                return;
            }
            int pos = 0, total = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                if ((_items[i].Group ?? string.Empty) != group || _items[i] is HeadingItem || !_items[i].CountsInSection) continue;
                total++;
                if (i <= _cursor.Index) pos++;
            }
            if (total > 1 && f.CountsInSection && Plugin.Settings.AnnouncePosition.Value) text = TextCleaner.Join(", ", text, Loc.Get("position_of", pos, total));
            SpeechService.Say(text, interrupt);
        }

        private void ApplyVisualFocus()
        {
            try
            {
                NavItem f = Focused;
                UiUtil.VisualFocus(f?.Target);
            }
            catch
            {
                // Visual focus is cosmetic.
            }
        }

        private static void SafeExit(ScreenContext c)
        {
            try { c.OnExit(); } catch (Exception e) { Log.Error("Context " + c.Id + " exit failed: " + e); }
        }

        private static string SafeString(Func<string> f)
        {
            try { return f(); } catch (Exception e) { Health.Failed("Text", e); return null; }
        }
    }
}
