using HarmonyLib;
using HometownStoreAccess.Audio;
using UnityEngine;

namespace HometownStoreAccess.Patches
{
    /// <summary>
    /// Notes every sound the game plays, so the mod's own cue for the same action stays quiet
    /// (<see cref="AudioCues.PlayUnlessGame"/>), and skips a second copy of a sound in the same frame:
    /// the game closes a shelf, truck or machine screen in two halves, each with its own "close" sound.
    /// </summary>
    [HarmonyPatch(typeof(SoundManager), nameof(SoundManager.PlaySound))]
    internal static class GameSoundPatch
    {
        private static bool IsActionSound(SoundType sound)
        {
            switch (sound)
            {
                case SoundType.Click_One_Interact:
                case SoundType.Click_Twice_Interact:
                case SoundType.Close_UI:
                case SoundType.Inventory_Transfer:
                case SoundType.Place_Object:
                case SoundType.Garage:
                    return true;
                default:
                    return false;
            }
        }

        private static bool Prefix(SoundType sound, AudioSource source)
        {
            try
            {
                return AudioCues.OnGameSound((int)sound, sound, source == null, UI.UiUtil.Clicking || IsActionSound(sound));
            }
            catch (System.Exception e)
            {
                Log.Error("Game sound check failed: " + e);
                return true;
            }
        }
    }
}
