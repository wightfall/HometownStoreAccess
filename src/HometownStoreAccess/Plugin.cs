using System;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using HometownStoreAccess.Speech;
using UnityEngine;

namespace HometownStoreAccess
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInProcess("HometownStore.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.wightfall.hometownstoreaccess";
        public const string Name = "Hometown Store Access";
        public const string Version = "1.5.10";

        /// <summary>The game version this release was made for and tested with.</summary>
        public const string MadeForGame = "0.8.2";

        internal static ModSettings Settings { get; private set; }
        internal static string PluginDirectory { get; private set; }
        internal static Harmony Harmony { get; private set; }

        private void Awake()
        {
            Log.Init(Logger);
            PluginDirectory = Path.GetDirectoryName(Info.Location);
            Settings = new ModSettings(Config);
            Input.Controller.UseSettings(Settings);
            Log.DebugEnabled = Settings.DebugLogging.Value;

            SpeechService.LogSpeech = Settings.LogSpeech.Value;
            string early = GameLanguage.EarlyLanguage();
            if (early != null) Core.Loc.SetLanguage(early);
            SpeechService.LanguageKnown = early != null;
            SpeechService.Initialize(PluginDirectory, Settings.SpeechBackend.Value);

            try
            {
                Harmony = new Harmony(Guid);
                // One class at a time: a patch whose game method is gone (after a game update) is skipped and
                // said in the log, and every other patch still applies.
                Type[] types;
                try
                {
                    types = typeof(Plugin).Assembly.GetTypes();
                }
                catch (System.Reflection.ReflectionTypeLoadException rtle)
                {
                    types = rtle.Types;
                    if (rtle.LoaderExceptions != null)
                    {
                        foreach (Exception le in rtle.LoaderExceptions)
                        {
                            if (le != null) Health.NotLoaded("Assembly type load", le);
                        }
                    }
                }
                foreach (Type type in types)
                {
                    if (type == null) continue;
                    try
                    {
                        Harmony.CreateClassProcessor(type).Patch();
                    }
                    catch (Exception e)
                    {
                        Health.NotLoaded("Harmony patch " + type.FullName, e);
                    }
                }
                Log.Info("Harmony patches applied: " + string.Join(", ", Harmony.GetPatchedMethods().Select(m => m.DeclaringType?.Name + "." + m.Name).ToArray()));
            }
            catch (Exception e)
            {
                Log.Error("Applying Harmony patches failed: " + e);
            }

            var go = new GameObject("HometownStoreAccess");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            go.AddComponent<AccessibilityRoot>();
            Log.Info(Name + " " + Version + " initialised; speech backend " + SpeechService.BackendName + "; game " + Application.version + " (made for " + MadeForGame + ")");
        }
    }
}
