using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using HometownStoreAccess.Audio;
using HometownStoreAccess.Core;
using HometownStoreAccess.Speech;
using HometownStoreAccess.UI;

namespace HometownStoreAccess.Patches
{
    /// <summary>
    /// Tracks whether the game is inside a manual save or autosave so save/autosave success and failure
    /// are announced once, after the write finishes, in every language, without being cut off when the
    /// save list refreshes.
    /// </summary>
    internal static class SaveFlow
    {
        public static bool InAutoSave;
        public static bool InManualSave;
        public static bool FailedInCurrentSave;

        /// <summary>The names of the saves in the list (without ".save").</summary>
        public static List<string> Names(SaveSlotPanel panel)
        {
            var names = new List<string>();
            foreach (string file in panel.saveFiles ?? Array.Empty<string>()) names.Add(Path.GetFileNameWithoutExtension(file));
            return names;
        }

        public static bool Exists(string name) => File.Exists(SaveSystem.SaveFileNamePath(name));

        public static void GentleSaveList()
        {
            ContextManager cm = AccessibilityRoot.Instance != null ? AccessibilityRoot.Instance.Contexts : null;
            if (cm != null) cm.QueueNextScreens("save_slots");
        }

        public static void Reset()
        {
            InAutoSave = false;
            InManualSave = false;
            FailedInCurrentSave = false;
            // SaveOverwriteWarningPatch.Hooked is intentionally kept: GlobeOption/SaveSlotPanel is DontDestroyOnLoad,
            // so clearing Hooked on scene load would stack duplicate onValueChanged listeners on the same input field.
        }
    }

    /// <summary>Marks autosave calls so SaveSystem.Save announces autosave completion or failure.</summary>
    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.AutoSave))]
    internal static class AutoSaveFlowPatch
    {
        private static void Prefix()
        {
            SaveFlow.InAutoSave = true;
            SaveFlow.FailedInCurrentSave = false;
        }

        private static Exception Finalizer(Exception __exception)
        {
            SaveFlow.InAutoSave = false;
            if (__exception != null)
            {
                Log.Error("Autosave failed: " + __exception);
                if (!SaveFlow.FailedInCurrentSave)
                {
                    SaveFlow.FailedInCurrentSave = true;
                    AudioCues.Play(Cue.Error);
                    SpeechService.Say(Loc.Get("autosave_failed"), false, MsgCategory.Notices);
                }
                return null;
            }
            return null;
        }
    }

    /// <summary>Marks manual saves and validates filenames before the new-save prompt closes.</summary>
    [HarmonyPatch(typeof(SaveSlotPanel), "OnConfirmInputClicked")]
    internal static class SaveInputValidatePatch
    {
        private static bool Prefix(SaveSlotPanel __instance)
        {
            if (__instance == null || __instance.inputNameField == null) return true;
            string raw = __instance.inputNameField.text ?? string.Empty;
            string trimmed = raw.Trim();
            // Empty defaults to "Save Game" in the game's own code; only non-empty invalid names are rejected.
            if (trimmed.Length > 0 && !SaveNameValidator.CanSave(trimmed, SaveFlow.Exists))
            {
                AudioCues.Play(Cue.Error);
                SpeechService.Say(Loc.Get("save_invalid_name", trimmed), true, MsgCategory.Notices);
                return false;
            }
            // Game bug: it looks for a taken name with exact letters, but to Windows "autosave" is the file
            // "AutoSave", which was then overwritten without a question. With the save's own name in the box,
            // the game asks before it overwrites.
            string existing = SaveNames.Existing(SaveFlow.Names(__instance), trimmed.Length == 0 ? "Save Game" : trimmed);
            if (existing != null && existing != trimmed) __instance.inputNameField.SetTextWithoutNotify(existing);
            return true;
        }
    }

    /// <summary>
    /// Game bug: free names were looked for with exact letters. Renaming to a name that differs from another
    /// save's only in capital letters then never found a free one, and the game crashed.
    /// </summary>
    [HarmonyPatch(typeof(SaveSlotPanel), nameof(SaveSlotPanel.GetUniqueSaveName))]
    internal static class UniqueSaveNamePatch
    {
        private static bool Prefix(SaveSlotPanel __instance, string baseName, ref string __result)
        {
            __result = SaveNames.Unique(SaveFlow.Names(__instance), baseName);
            return false;
        }
    }

    /// <summary>Marks manual SaveAndRefresh and handles any failure outside SaveSystem.Save (e.g. HandleSaveData).</summary>
    [HarmonyPatch(typeof(SaveSlotPanel), nameof(SaveSlotPanel.SaveAndRefresh))]
    internal static class ManualSaveFlowPatch
    {
        private static void Prefix()
        {
            SaveFlow.InManualSave = true;
            SaveFlow.FailedInCurrentSave = false;
        }

        private static Exception Finalizer(string saveName, Exception __exception)
        {
            SaveFlow.InManualSave = false;
            if (__exception != null)
            {
                Log.Error("Manual save failed for '" + saveName + "': " + __exception);
                if (!SaveFlow.FailedInCurrentSave)
                {
                    SaveFlow.FailedInCurrentSave = true;
                    SaveFlow.GentleSaveList();
                    AudioCues.Play(Cue.Error);
                    SpeechService.Say(Loc.Get("save_failed", saveName ?? string.Empty), true, MsgCategory.Notices);
                }
                return null;
            }
            return null;
        }
    }

    /// <summary>
    /// Validates the save name before writing, catches any disk/permission/path errors so the player hears
    /// that the save failed, and announces successful manual saves and autosaves in every language.
    /// </summary>
    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.Save))]
    internal static class SaveResultPatch
    {
        private static bool Prefix(string filename)
        {
            if (!SaveNameValidator.CanSave(filename, SaveFlow.Exists))
            {
                SaveFlow.FailedInCurrentSave = true;
                SaveFlow.GentleSaveList();
                AudioCues.Play(Cue.Error);
                SpeechService.Say(
                    SaveFlow.InAutoSave ? Loc.Get("autosave_failed") : Loc.Get("save_invalid_name", filename ?? string.Empty),
                    !SaveFlow.InAutoSave,
                    MsgCategory.Notices);
                Log.Warn("Save rejected invalid file name: " + filename);
                return false;
            }
            return true;
        }

        private static Exception Finalizer(string filename, Exception __exception)
        {
            if (__exception != null)
            {
                SaveFlow.FailedInCurrentSave = true;
                Log.Error("SaveSystem.Save('" + filename + "') failed: " + __exception);
                AudioCues.Play(Cue.Error);
                if (SaveFlow.InAutoSave)
                {
                    SpeechService.Say(Loc.Get("autosave_failed"), false, MsgCategory.Notices);
                }
                else
                {
                    SaveFlow.GentleSaveList();
                    SpeechService.Say(Loc.Get("save_failed", filename ?? string.Empty), true, MsgCategory.Notices);
                }
                return null;
            }
            if (SaveFlow.FailedInCurrentSave) return null;

            if (SaveFlow.InAutoSave)
            {
                if (Plugin.Settings == null || Plugin.Settings.AnnounceAutoSave.Value)
                {
                    SpeechService.Say(Loc.Get("autosave_done"), false, MsgCategory.Notices);
                }
            }
            else
            {
                // Returning from the overwrite confirm popup or refreshing the save list would otherwise
                // interrupt and cut off "Saved as ...".
                SaveFlow.GentleSaveList();
                bool betweenPhases = GameControl.Instance != null
                    && GameControl.Instance.CurrentGamePhase != GamePhase.Morning
                    && GameControl.Instance.CurrentGamePhase != GamePhase.Evening;
                string msg = betweenPhases
                    ? Loc.Get("save_done_last_phase", filename)
                    : Loc.Get("save_done", filename);
                SpeechService.Say(msg, false, MsgCategory.Notices);
            }
            return null;
        }
    }

    /// <summary>Announces save deletion success or failure (and prevents file-lock exceptions from failing silently).</summary>
    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.DeleteSave))]
    internal static class SaveDeletePatch
    {
        private static void Prefix(string filename, out bool __state)
        {
            try
            {
                __state = !string.IsNullOrEmpty(filename) && File.Exists(SaveSystem.SaveFileNamePath(filename));
            }
            catch
            {
                __state = false;
            }
        }

        private static Exception Finalizer(string filename, bool __state, Exception __exception)
        {
            SaveFlow.GentleSaveList();
            if (__exception != null || !__state)
            {
                if (__exception != null) Log.Warn("DeleteSave failed for '" + filename + "': " + __exception.Message);
                AudioCues.Play(Cue.Error);
                SpeechService.Say(Loc.Get("save_delete_failed", filename ?? string.Empty), true, MsgCategory.Notices);
                return null;
            }
            SpeechService.Say(Loc.Get("save_deleted", filename), false, MsgCategory.Notices);
            return null;
        }
    }

    /// <summary>Announces load failure when a save file is missing or unreadable.</summary>
    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.Load))]
    internal static class SaveLoadPatch
    {
        private static bool Prefix(string filename)
        {
            try
            {
                if (!SaveNameValidator.CanLoad(filename, n => File.Exists(SaveSystem.SaveFileNamePath(n))))
                {
                    AudioCues.Play(Cue.Error);
                    SpeechService.Say(Loc.Get("save_load_failed", filename ?? string.Empty), true, MsgCategory.Notices);
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.Warn("SaveLoad check failed for '" + filename + "': " + e.Message);
                AudioCues.Play(Cue.Error);
                SpeechService.Say(Loc.Get("save_load_failed", filename ?? string.Empty), true, MsgCategory.Notices);
                return false;
            }
            return true;
        }

        private static Exception Finalizer(string filename, Exception __exception)
        {
            if (__exception == null) return null;
            Log.Error("SaveSystem.Load('" + filename + "') failed: " + __exception);
            AudioCues.Play(Cue.Error);
            SpeechService.Say(Loc.Get("save_load_failed", filename ?? string.Empty), true, MsgCategory.Notices);
            return null;
        }
    }

    /// <summary>One corrupt .save file must not abort ShowSaveGame / ShowLoadGame mid-loop.</summary>
    [HarmonyPatch]
    internal static class SaveReadGuardPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SaveSystem), nameof(SaveSystem.ReadVersionData));
            yield return AccessTools.Method(typeof(SaveSystem), nameof(SaveSystem.ReadGameData));
        }

        private static Exception Finalizer(Exception __exception, ref string __result)
        {
            if (__exception == null) return null;
            Log.Warn("Reading save metadata failed: " + __exception.Message);
            __result = string.Empty;
            return null;
        }
    }

    /// <summary>
    /// Renaming a save renames the file, but the slot's Load and Delete buttons keep the old name, so
    /// afterwards they act on a file that no longer exists. Rebuild the list so they use the new name,
    /// reject empty/invalid names, and announce rename failure clearly.
    /// </summary>
    [HarmonyPatch(typeof(ContentSaveSlot), nameof(ContentSaveSlot.RenameSave))]
    internal static class SaveRenamePatch
    {
        private static int _depth;
        private static string _oldName;
        private static bool _rejected;

        private static bool Prefix(ContentSaveSlot __instance, ref string newFileName)
        {
            if (_depth == 0)
            {
                _oldName = __instance != null ? __instance._currentSaveFileName : null;
                _rejected = false;
                string trimmed = newFileName != null ? newFileName.Trim() : string.Empty;
                if (trimmed.Length == 0)
                {
                    _rejected = true;
                    AudioCues.Play(Cue.Error);
                    SpeechService.Say(Loc.Get("save_name_empty"), true, MsgCategory.Notices);
                    RestoreText(__instance);
                    return false;
                }
                // (A name left as it is needs no check: a save made without the mod can have any.)
                if (trimmed != _oldName && !SaveNameValidator.IsValid(trimmed))
                {
                    _rejected = true;
                    AudioCues.Play(Cue.Error);
                    SpeechService.Say(Loc.Get("save_invalid_name", trimmed), true, MsgCategory.Notices);
                    RestoreText(__instance);
                    return false;
                }
                newFileName = trimmed;
                if (newFileName == _oldName)
                {
                    // Nothing to do, but the finalizer counts this call too.
                    _depth++;
                    return true;
                }
                if (string.Equals(newFileName, _oldName, StringComparison.OrdinalIgnoreCase) && File.Exists(SaveSystem.SaveFileNamePath(_oldName)))
                {
                    // Only capital letters change: to Windows it is the same file, so the game would take the
                    // new name for a taken one. (An error is reported by the finalizer.)
                    _depth++;
                    string from = SaveSystem.SaveFileNamePath(_oldName);
                    string between = from + ".renaming";
                    File.Move(from, between);
                    try
                    {
                        File.Move(between, SaveSystem.SaveFileNamePath(newFileName));
                    }
                    catch
                    {
                        File.Move(between, from);
                        throw;
                    }
                    __instance._currentSaveFileName = newFileName;
                    return false;
                }
                try
                {
                    if (string.IsNullOrEmpty(_oldName) || !File.Exists(SaveSystem.SaveFileNamePath(_oldName)))
                    {
                        _rejected = true;
                        AudioCues.Play(Cue.Error);
                        SpeechService.Say(Loc.Get("save_rename_failed", _oldName ?? string.Empty), true, MsgCategory.Notices);
                        RestoreText(__instance);
                        return false;
                    }
                }
                catch
                {
                    // Let RenameSave try and report via Finalizer if needed.
                }
            }
            _depth++;
            return true;
        }

        private static Exception Finalizer(ContentSaveSlot __instance, Exception __exception)
        {
            if (_rejected && _depth == 0) return null;
            _depth--;
            // An inner call (the game looking for a unique name): the outer one decides.
            if (_depth > 0) return __exception;
            bool renamed = __instance != null && _oldName != __instance._currentSaveFileName;
            if (renamed)
            {
                // (With a taken name the save got a number: the name box says the name it really has.)
                if (__instance.titleSaveNameText != null) __instance.titleSaveNameText.SetTextWithoutNotify(__instance._currentSaveFileName);
                Rebuild(__instance);
            }
            // Renaming onto an existing name makes the game move the file twice; the second move fails after
            // the file already has its unique name. Nothing is lost, so that error is not passed on.
            if (__exception is IOException && renamed)
            {
                Log.Debug("Save rename: " + __exception.Message);
                return null;
            }
            if (__exception != null)
            {
                Log.Warn("Save rename failed: " + __exception.Message);
                RestoreText(__instance);
                AudioCues.Play(Cue.Error);
                SpeechService.Say(Loc.Get("save_rename_failed", _oldName ?? string.Empty), true, MsgCategory.Notices);
                return null;
            }
            return null;
        }

        private static void RestoreText(ContentSaveSlot slot)
        {
            if (slot != null && slot.titleSaveNameText != null && _oldName != null)
            {
                slot.titleSaveNameText.SetTextWithoutNotify(_oldName);
            }
        }

        private static void Rebuild(ContentSaveSlot slot)
        {
            SaveSlotPanel panel = slot._saveSlotPanel;
            if (panel == null) return;
            SaveFlow.GentleSaveList();
            Contexts.SaveSlotContext.Renamed(slot._currentSaveFileName);
            bool saving = panel.warningBetweenPhase != null && panel.warningBetweenPhase.activeSelf;
            if (saving) panel.ShowSaveGame();
            else panel.ShowLoadGame();
            SpeechService.Say(Loc.Get("save_renamed", slot._currentSaveFileName), false, MsgCategory.Notices);
        }
    }

    /// <summary>
    /// Game bug: the "this will overwrite this save" warning stayed armed after Cancel (or after the save
    /// screen was closed), so the next Confirm with any taken name overwrote that save at once, without
    /// a warning. Every new name box now starts without it, and changing the name clears it, since the
    /// warning was about the earlier name. The game then warns again before overwriting.
    /// </summary>
    [HarmonyPatch(typeof(SaveSlotPanel), "OpenNewSaveInputPanel")]
    internal static class SaveOverwriteWarningPatch
    {
        private static readonly HashSet<int> Hooked = new HashSet<int>();

        private static void Postfix(SaveSlotPanel __instance)
        {
            if (__instance == null) return;
            if (__instance.pendingConfirm != null) __instance.pendingConfirm.SetActive(false);
            if (__instance.inputNameField == null || !Hooked.Add(__instance.GetInstanceID())) return;
            SaveSlotPanel panel = __instance;
            panel.inputNameField.onValueChanged.AddListener(_ =>
            {
                if (panel != null && panel.pendingConfirm != null && panel.pendingConfirm.activeSelf) panel.pendingConfirm.SetActive(false);
            });
        }
    }
}
