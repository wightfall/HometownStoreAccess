using BepInEx.Configuration;

namespace HometownStoreAccess
{
    /// <summary>User-editable settings (BepInEx/config/com.wightfall.hometownstoreaccess.cfg).</summary>
    internal sealed class ModSettings
    {
        public readonly ConfigEntry<string> SpeechBackend;
        public readonly ConfigEntry<bool> LogSpeech;
        public readonly ConfigEntry<string> ModLanguage;

        public readonly ConfigEntry<string> WindowsVoice;
        public readonly ConfigEntry<string> WindowsSpeed;
        public readonly ConfigEntry<string> WindowsVolume;

        public readonly ConfigEntry<bool> AnnounceCustomers;
        public readonly ConfigEntry<bool> AnnounceSales;
        public readonly ConfigEntry<bool> AnnounceGoodsTaken;
        public readonly ConfigEntry<bool> ShowUnmetWishes;
        public readonly ConfigEntry<bool> AnnounceStock;
        public readonly ConfigEntry<bool> AnnounceCustomerMessages;
        public readonly ConfigEntry<bool> AnnounceCashChanges;
        public readonly ConfigEntry<bool> ReadDialogAutomatically;
        public readonly ConfigEntry<bool> AnnouncePictures;
        public readonly ConfigEntry<bool> AnnounceShaking;
        public readonly ConfigEntry<bool> AnnounceAchievements;
        public readonly ConfigEntry<bool> AnnounceWeather;
        public readonly ConfigEntry<bool> AnnounceTimeOfDay;
        public readonly ConfigEntry<bool> AnnounceAutoSave;
        public readonly ConfigEntry<bool> AnnounceEmployees;
        public readonly ConfigEntry<bool> KeyHints;
        public readonly ConfigEntry<bool> AnnounceCustomersLeaving;

        public readonly ConfigEntry<bool> AnnouncePosition;
        public readonly ConfigEntry<string> GameLocale;

        public readonly ConfigEntry<bool> AudioCues;
        public readonly ConfigEntry<bool> MenuSounds;
        public readonly ConfigEntry<float> AudioCueVolume;
        public readonly ConfigEntry<bool> CameraFollowsCursor;
        public readonly ConfigEntry<bool> ControllerEnabled;
        public readonly ConfigEntry<bool> ControllerRumble;
        public readonly ConfigEntry<string> ControllerHold;
        public readonly ConfigEntry<string> ControllerRepeat;
        public readonly ConfigEntry<string> ReplyWait;
        public readonly ConfigEntry<string> CustomerGroup;
        public readonly ConfigEntry<bool> WrapAround;
        public readonly ConfigEntry<bool> SkipIntro;

        public readonly ConfigEntry<bool> AnnounceTutorial;
        private readonly ConfigFile _config;
        private readonly System.Collections.Generic.Dictionary<Audio.Cue, ConfigEntry<float>> _cueVolumes = new System.Collections.Generic.Dictionary<Audio.Cue, ConfigEntry<float>>();

        public readonly ConfigEntry<bool> DebugLogging;
        public readonly ConfigEntry<bool> TestHooks;
        public readonly ConfigEntry<bool> AllowDevCheats;

        public ModSettings(ConfigFile config)
        {
            _config = config;
            // BepInEx writes the file at every Bind and every change, and fails there when it cannot (read-only, or
            // open in another program): at the start that would stop the mod before it can speak. Written here instead.
            config.SaveOnConfigSet = false;
            // Read before any Bind writes the file: was the 1.4.3 setting "CustomersLeaving" there already?
            bool hadCustomersLeaving = true;
            try
            {
                hadCustomersLeaving = !System.IO.File.Exists(config.ConfigFilePath)
                    || System.IO.File.ReadAllText(config.ConfigFilePath).IndexOf("CustomersLeaving", System.StringComparison.Ordinal) >= 0;
            }
            catch (System.Exception)
            {
                // Unreadable: keep the default.
            }
            SpeechBackend = config.Bind("Speech", "Backend", "Auto",
                "Speech output used through Prism. 'Auto' picks your running screen reader (NVDA, JAWS, ZDSR, ...) or falls back to Windows speech. You can force one by name, e.g. NVDA, JAWS, OneCore, SAPI.");
            LogSpeech = config.Bind("Speech", "LogSpeech", true, "Also write everything that is spoken to the BepInEx log (useful for bug reports).");
            ModLanguage = config.Bind("Speech", "ModLanguage", "Auto",
                "Language of the mod's own messages: Auto (follow the game), en, th, ja, id, zh, or the code of a translation file in the lang folder (es for es.mod.txt).");

            AnnouncePosition = config.Bind("Speech", "AnnouncePosition", true, "Say the position in lists, e.g. '3 of 8'.");
            GameLocale = config.Bind("Speech", "GameLocale", "",
                "Game language chosen through the mod (any of the game's languages, e.g. ja, id, zh-HK). Empty = use the game's own setting.");

            WindowsVoice = config.Bind("Speech", "WindowsVoice", "Auto",
                "Voice of Windows speech (OneCore, SAPI), used when no screen reader runs. Auto: a voice that speaks the mod's language. Or a voice's name, as in the mod settings.");
            WindowsSpeed = config.Bind("Speech", "WindowsSpeed", "Auto", "Speed of Windows speech: Auto (its own), or 0 to 100. A screen reader keeps its own.");
            WindowsVolume = config.Bind("Speech", "WindowsVolume", "Auto", "Volume of Windows speech: Auto (its own), or 10 to 100. A screen reader keeps its own.");

            AnnounceCustomers = config.Bind("Announcements", "Customers", true, "Announce customers coming in and getting upset.");
            AnnounceSales = config.Bind("Announcements", "Sales", true, "Announce money received when a customer pays at the cashier.");
            ShowUnmetWishes = config.Bind("Announcements", "UnmetWishes", true, "Gather the goods customers asked for and did not find during the shop day (the game's \"why don't you have...\" lines): a line on the map and \"asked for\" on a shop's goods, for the evening's shopping.");
            AnnounceGoodsTaken = config.Bind("Announcements", "GoodsTaken", false, "Say the red text the game shows when a customer takes goods from a shelf (\"-2 Candy\"). Can be chatty; the sale at the cashier is said either way.");
            AnnounceStock = config.Bind("Announcements", "Stock", true, "Announce empty shelves, storage full, deliveries arriving and finished machines.");
            AnnounceCustomerMessages = config.Bind("Announcements", "CustomerMessages", true, "Read customer speech bubbles from the message box.");
            AnnounceCashChanges = config.Bind("Announcements", "CashChanges", false, "Announce every change of cash (can be chatty).");
            ReadDialogAutomatically = config.Bind("Announcements", "ReadDialog", true, "Read story dialog lines automatically as they appear.");
            AnnouncePictures = config.Bind("Announcements", "Pictures", true, "In conversations, say a character's new face (smiling, surprised) and when a story picture appears, before the line.");
            AnnounceShaking = config.Bind("Announcements", "Shaking", true, "In conversations, say when a character's picture shakes (on a strong reaction), before the line.");
            AnnounceCustomersLeaving = config.Bind("Announcements", "CustomersLeaving", true, "Announce customers leaving the shop.");
            // 1.4.3 split leaving off the Customers setting: whoever had turned customers off keeps it quiet.
            if (!hadCustomersLeaving) AnnounceCustomersLeaving.Value = AnnounceCustomers.Value;
            AnnounceAchievements = config.Bind("Announcements", "Achievements", true, "Say Steam achievements when the game unlocks them (Steam shows them only in its overlay).");
            KeyHints = config.Bind("Announcements", "KeyHints", true, "Say how to use a screen: the key hints in messages (\"press N to go to the map\"), when a screen opens, and in the Ctrl+I details. F1 and the key list always list every key.");
            AnnounceWeather = config.Bind("Announcements", "Weather", true, "Say when rain or fog starts, changes or stops (the game rolls the weather every morning). The T key says the weather either way.");
            AnnounceTimeOfDay = config.Bind("Announcements", "TimeOfDay", true, "Say the time of day the screen shows while the shop is open when it changes (Daylight, then Evening shortly before closing time). The T key says it either way.");
            AnnounceAutoSave = config.Bind("Announcements", "AutoSave", true, "Say when the game autosaves (manual saves and save failures are always announced).");
            AnnounceEmployees = config.Bind("Announcements", "Employees", true, "Announce employees starting work, restocking shelves, returning leftovers and going home.");

            AudioCues = config.Bind("Audio", "Cues", true, "Play positional audio cues for the shop floor cursor, placement, customers and menus.");
            MenuSounds = config.Bind("Audio", "MenuSounds", true, "Play short sounds when moving through menus, wrapping around and reaching the edge of a list.");
            AudioCueVolume = config.Bind("Audio", "CueVolume", 0.6f, new ConfigDescription("Volume of the mod's audio cues.", new AcceptableValueRange<float>(0f, 1f)));
            CameraFollowsCursor = config.Bind("Controls", "CameraFollowsCursor", true, "Keep the camera centred on the keyboard shop-floor cursor (arrow keys then move the cursor instead of the camera).");
            ControllerEnabled = config.Bind("Controls", "Controller", true, "Enable Xbox-compatible (XInput) controller support. Other controllers work through Steam Input.");
            ControllerRumble = config.Bind("Controls", "ControllerRumble", true, "Short controller vibration for errors and blocked placement.");
            ControllerHold = config.Bind("Controls", "ControllerHold", "0.6", "How long a controller button is held for its second action, in seconds (0.3 to 3).");
            ControllerRepeat = config.Bind("Controls", "ControllerRepeat", "Normal", "How fast a held direction on the controller repeats: Off, Slow, Normal or Fast.");
            ReplyWait = config.Bind("Controls", "ReplyWait", "0.5", "Seconds that Enter waits before it can choose a reply in a conversation, so one press too many chooses nothing (0 to 5).");
            CustomerGroup = config.Bind("Announcements", "CustomerGroup", "1", "Customers who come in or leave within this many seconds are said in one message (0 to 10; 0 says each at once).");
            WrapAround = config.Bind("Controls", "WrapAround", true,
                "Wrap around at the ends of lists: Down on the last item goes to the first, Page Down in the last group goes to the first group, and left and right on a choice go round its values. Off: the focus stops at the ends with the edge sound.");
            SkipIntro = config.Bind("Controls", "SkipIntro", true,
                "Skip the game's logo intro at start so the main menu is there at once (the same as pressing a key during the intro), and shorten the two-second fade to black before a game loads.");

            AnnounceTutorial = config.Bind("Announcements", "Tutorial", true, "Read tutorial notes and the mod's key hints for each tutorial step.");
            foreach (Audio.Cue cue in System.Enum.GetValues(typeof(Audio.Cue)))
            {
                _cueVolumes[cue] = config.Bind("CueVolumes", cue.ToString(), 1f, new ConfigDescription("Volume of the " + cue + " sound cue, relative to CueVolume.", new AcceptableValueRange<float>(0f, 1f)));
            }

            DebugLogging = config.Bind("Debug", "Verbose", false, "Write detailed diagnostic messages to the log.");
            TestHooks = config.Bind("Debug", "TestHooks", false, "Developer only: read commands from BepInEx/hsa_cmd.txt (UI dumps, simulated keys).");
            AllowDevCheats = config.Bind("Debug", "AllowDevCheats", false, "Keep the game's hidden developer cheats when they were switched on (pressing F1 three times quickly). Off: the mod switches them off at start, since F1 is its help key.");

            Save();
            // (Said only after a change of the player's.)
            _saveFailed = false;
            config.SettingChanged += (sender, e) => Save();
        }

        public ConfigEntry<float> CueVolume(Audio.Cue cue) => _cueVolumes[cue];

        /// <summary>A number setting kept as text (one of the values on the settings screen, or typed in the file).</summary>
        public static float Seconds(ConfigEntry<string> entry, float min, float max) => Core.SettingNumber.Read(entry.Value, (string)entry.DefaultValue, min, max);

        /// <summary>
        /// For the test commands: sets the option with this key (in any section) from text; returns its new
        /// value, or null when there is no such option or the text does not fit it.
        /// </summary>
        public string SetFromText(string key, string value)
        {
            foreach (ConfigDefinition def in _config.Keys)
            {
                if (!string.Equals(def.Key, key, System.StringComparison.OrdinalIgnoreCase)) continue;
                ConfigEntryBase entry = _config[def];
                string before = entry.GetSerializedValue();
                try
                {
                    entry.SetSerializedValue(value);
                }
                catch (System.Exception)
                {
                    return null;
                }
                string after = entry.GetSerializedValue();
                // (BepInEx keeps the old value, without an error, when the text does not fit the option.)
                if (after == before && !string.Equals(before, value, System.StringComparison.OrdinalIgnoreCase)) return null;
                SyncSideEffects(def.Key);
                return def.Section + "." + def.Key + " = " + after;
            }
            return null;
        }

        private void SyncSideEffects(string key)
        {
            if (string.Equals(key, "LogSpeech", System.StringComparison.OrdinalIgnoreCase)) Speech.SpeechService.LogSpeech = LogSpeech.Value;
            else if (string.Equals(key, "Verbose", System.StringComparison.OrdinalIgnoreCase)) Log.DebugEnabled = DebugLogging.Value;
            else if (string.Equals(key, "Backend", System.StringComparison.OrdinalIgnoreCase)) Speech.SpeechService.SetPreferred(SpeechBackend.Value);
            else if (key.StartsWith("Windows", System.StringComparison.OrdinalIgnoreCase)) Speech.SpeechService.ApplyVoice();
            else if (string.Equals(key, "ModLanguage", System.StringComparison.OrdinalIgnoreCase)) GameLanguage.SyncModLanguage();
        }

        /// <summary>True, once, after a change that could not be written to the settings file.</summary>
        public bool TakeSaveFailed()
        {
            bool failed = _saveFailed;
            _saveFailed = false;
            return failed;
        }

        private bool _saveFailed;
        private bool _holdSave;

        private void Save()
        {
            if (_holdSave) return;
            try
            {
                _config.Save();
            }
            catch (System.Exception e)
            {
                _saveFailed = true;
                Log.Warn("The settings could not be saved: " + e.Message);
            }
        }

        /// <summary>Puts every option (except the developer ones) back to its default value.</summary>
        public void ResetToDefaults()
        {
            // (Written once, at the end.)
            _holdSave = true;
            foreach (ConfigDefinition def in _config.Keys)
            {
                // The developer settings stay; the detailed log is on the settings screen, so it resets too.
                if (def.Section == "Debug" && def.Key != "Verbose") continue;
                ConfigEntryBase entry = _config[def];
                entry.BoxedValue = entry.DefaultValue;
            }
            _holdSave = false;
            Save();
        }
    }
}
