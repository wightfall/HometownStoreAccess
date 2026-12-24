using System.Collections.Generic;
using UnityEngine;

namespace HometownStoreAccess.UI
{
    /// <summary>
    /// A screen, panel or mode the player can be in (main menu, shelf panel, map, shop floor...).
    /// The active context with the highest priority receives input and builds the navigation list.
    /// </summary>
    internal abstract class ScreenContext
    {
        public abstract string Id { get; }

        /// <summary>Higher wins when several contexts are active (popups above panels above the HUD).</summary>
        public virtual int Priority => 0;

        public abstract bool IsActive();

        /// <summary>Spoken when the context becomes active (panel name).</summary>
        public virtual string Title() => null;

        /// <summary>Extra text spoken after the title on entry (message body, current line...).</summary>
        public virtual string Intro() => null;

        /// <summary>Fills the navigation list. Called on entry and regularly while active.</summary>
        public abstract void Build(List<NavItem> items);

        /// <summary>Context-specific keys, checked before the default list navigation. Return true to consume.</summary>
        public virtual bool HandleInput() => false;

        public virtual void OnEnter() { }
        public virtual void OnExit() { }

        /// <summary>Per-frame hook while active (watch for changes worth announcing).</summary>
        public virtual void Tick() { }

        /// <summary>
        /// Screens dismissed by pressing Enter repeatedly (dialog, rewards, popups) set this so that an
        /// extra Enter (or Space) right after they close does not also activate something on the screen below.
        /// </summary>
        public virtual bool GuardsEnterOnExit => false;

        /// <summary>
        /// Time goes on while this screen is open, and entries can go away by themselves (goods customers buy):
        /// the entry the focus lands on is then read, so that the next key is not for one never heard.
        /// </summary>
        public virtual bool SaysLostFocus => false;

        /// <summary>History category of the title and intro spoken on entry.</summary>
        public virtual HometownStoreAccess.Core.MsgCategory IntroCategory => HometownStoreAccess.Core.MsgCategory.All;

        /// <summary>Whether the focused item is read after the title when the screen opens.</summary>
        public virtual bool AnnounceFocusOnEnter => true;

        /// <summary>When true, Space is left to the game (dialog advance) instead of activating items.</summary>
        public virtual bool ReservesSpace => false;

        /// <summary>When false, the context handles all arrow keys itself (shop floor, placement).</summary>
        public virtual bool UsesListNavigation => true;

        /// <summary>
        /// When false, the list is rebuilt only on entry and user actions rather than every 0.25 s
        /// (used by static mod screens such as the key list and mod settings).
        /// </summary>
        public virtual bool NeedsPeriodicRebuild => true;

        /// <summary>For a list without that: it is built again when this changes.</summary>
        public virtual string ListStamp => null;

        /// <summary>
        /// When true (the default), each named section starts with a heading item of its own when the
        /// list has two sections or more: Page Up / Page Down land on the heading alone, and items are
        /// read without the section name in front of them. Off for screens where the first item must
        /// be the one Enter uses (a conversation's replies).
        /// </summary>
        public virtual bool HeadingItems => true;

        /// <summary>
        /// When true, the screen opens on the heading of its first section (the key list and the mod
        /// settings); otherwise it opens on the first entry, with the section's name said in front of it.
        /// </summary>
        public virtual bool StartsOnHeading => false;

        /// <summary>
        /// Start at the first item when the screen was closed since it was last used (a new visit), but
        /// keep the focus when it was only covered by a popup (a confirmation, a notice).
        /// </summary>
        public virtual bool ResetFocusOnNewVisit => false;

        /// <summary>Return to the first item each time the context is entered instead of the last focus.</summary>
        public virtual bool ResetFocusOnEnter => false;

        /// <summary>
        /// Where focus goes when the focused item disappears (a sub-list opened or closed), when that item
        /// is in the new list; null keeps the default (the same position).
        /// </summary>
        public virtual string PreferredFocusKey() => null;

        /// <summary>
        /// Where focus starts when the screen opens and no earlier focus is remembered; -1 (or 0) is the
        /// first item.
        /// </summary>
        public virtual int InitialFocus(IReadOnlyList<NavItem> items) => -1;

        /// <summary>Help lines specific to this screen, appended to the general help.</summary>
        public virtual IEnumerable<string> HelpLines() { yield break; }

        /// <summary>Everything readable on this screen, for "read all".</summary>
        public virtual string ReadAll() => null;
    }
}
