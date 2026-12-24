using HarmonyLib;
using HometownStoreAccess.Audio;
using HometownStoreAccess.Core;
using HometownStoreAccess.Input;
using HometownStoreAccess.Speech;
using UnityEngine;

namespace HometownStoreAccess.Game
{
    /// <summary>
    /// Keyboard placement of buildings. While active, the "ghost" building follows the floor cursor
    /// instead of the mouse. Moving the mouse hands control back to the mouse for sighted players.
    /// </summary>
    internal static class Placement
    {
        /// <summary>When the mod last placed a building (unscaled time), to tell a placement from a cancel.</summary>
        public static float PlacedAt = -100f;

        /// <summary>The cell a placed building was lifted from: the cursor goes back there when moving it is cancelled.</summary>
        public static ScanSpot? LiftedFrom;

        // Where the pointer was when the keyboard took over.
        private static Vector3 _mouseThen;

        /// <summary>True when the keyboard, not the mouse, positions the ghost building.</summary>
        public static bool KeyboardControl { get; private set; } = true;

        public static BuildingObject Temp => BuildingSystem.Instance != null ? BuildingSystem.Instance.currentTempBuilding : null;

        /// <summary>A building is in hand. (Outside build mode the game may still keep one there that did not fit as a save loaded.)</summary>
        public static bool Active => Temp != null && GameControl.Instance != null && GameControl.Instance.CurrentGameplayMode != GameplayMode.Default;

        public static void TakeKeyboardControl()
        {
            KeyboardControl = true;
            _mouseThen = KeyboardState.PointerPosition;
        }

        public static void GiveToMouse() => KeyboardControl = false;

        /// <summary>
        /// Called every frame: a real mouse movement, however slow, gives control back to the mouse (more than
        /// 20 pixels from where it was at the last key, so that a bump of the table does not).
        /// </summary>
        public static void Update()
        {
            if (KeyboardControl && (KeyboardState.PointerPosition - _mouseThen).sqrMagnitude > 400f) KeyboardControl = false;
        }

        /// <summary>
        /// Before the game handles the building in hand. While the keyboard has it, the game must reckon with the
        /// cursor's cells, not the pointer's: a click (a touchpad tap, a screen reader's click key) would place the
        /// building in the cells under the pointer while it is drawn, and saved, at the cursor. Returns false when
        /// the game must leave this frame out: such a click does nothing.
        /// </summary>
        internal static bool BeforeGame(ref Vector2 mousePosition2D)
        {
            if (!Active || !KeyboardControl || BuildingSystem.Instance.AreaTilemap == null) return true;
            if ((GameInput.ClickDown || GameInput.ClickUp) && !GameInput.CancelUp && !GameInput.RightClickDown) return false;
            mousePosition2D = FloorCursor.WorldPosition;
            return true;
        }

        /// <summary>Positions a freshly created ghost at the nearest spot where it fits, and announces it.</summary>
        public static void Begin(BuildingObject temp)
        {
            TakeKeyboardControl();
            FloorCursor.Refresh();
            CellKind need = StoreFloor.RequiredKind(temp.ID);
            int size = Mathf.Max(1, temp.ID.sizeX);
            FloorRow row = FloorCursor.Row;
            int? fit = FloorNav.FirstFit(row, size, need, FloorCursor.X);
            if (!fit.HasValue)
            {
                foreach (FloorRow r in FloorCursor.Floor.Rows)
                {
                    fit = FloorNav.FirstFit(r, size, need, r.MinX);
                    if (fit.HasValue) { FloorCursor.SetPosition(fit.Value, r.Y); break; }
                }
            }
            else
            {
                FloorCursor.SetPosition(fit.Value, row.Y);
            }
            // The game does not move a building to the cell the last one was moved to: a new one would stay where
            // the mouse is, stand there after placing, and be saved there.
            if (BuildingSystem.Instance != null) BuildingSystem.Instance._prevAreaInCell = new Vector3Int(int.MinValue, int.MinValue, 0);
            Follow();
            string intro = Hints.Add(Loc.Get("placing_begin", GameText.Name(temp.ID), size), "hint_placing");
            SpeechService.Say(TextCleaner.Join(". ", intro, DescribeSpot()), true);
        }

        public static void Follow()
        {
            BuildingObject temp = Temp;
            if (temp == null || BuildingSystem.Instance == null || BuildingSystem.Instance.AreaTilemap == null) return;
            BuildingSystem.Instance.FollowBuilding(temp, FloorCursor.WorldPosition);
        }

        /// <summary>"Cell 3 of 11: can place" / "blocked by Wooden storage" / "needs the back room".</summary>
        public static string DescribeSpot()
        {
            BuildingObject temp = Temp;
            if (temp == null) return FloorCursor.Describe();
            FloorRow row = FloorCursor.Row;
            FloorCell cell = FloorCursor.Cell;
            if (row == null || cell == null) return FloorCursor.Describe();
            int size = Mathf.Max(1, temp.ID.sizeX);
            PlacementCheck check = FloorNav.CheckPlacement(row, FloorCursor.X, size, StoreFloor.RequiredKind(temp.ID));
            bool gameSays = temp.CanBePlaced(FloorCursor.WorldPosition);
            string where = Loc.Get("cell_position", row.Cells.IndexOf(cell) + 1, row.Cells.Count);
            string status;
            if (gameSays) status = Loc.Get("place_ok");
            else
            {
                switch (check.Problem)
                {
                    case PlacementProblem.Occupied:
                        FloorCursor.Floor.Buildings.TryGetValue(check.BlockingOccupant ?? string.Empty, out BuildingObject blocker);
                        status = Loc.Get("place_blocked_by", blocker != null ? GameText.Name(blocker.ID) : "?");
                        break;
                    case PlacementProblem.WrongArea:
                        status = StoreFloor.RequiredKind(temp.ID) == CellKind.BackRoom ? Loc.Get("place_needs_back_room") : Loc.Get("place_needs_shop_floor");
                        break;
                    default:
                        status = Loc.Get("place_outside");
                        break;
                }
            }
            return TextCleaner.Join(", ", where, status);
        }

        /// <param name="prefix">Said first (the row's name after a change of row).</param>
        public static void Moved(string prefix = null)
        {
            TakeKeyboardControl();
            Follow();
            BuildingObject temp = Temp;
            bool ok = temp != null && temp.CanBePlaced(FloorCursor.WorldPosition);
            AudioCues.Play(ok ? Cue.CursorTick : Cue.PlaceBlocked, FloorNav.Pan(FloorCursor.Row, FloorCursor.X), ok ? 1.3f : 1f, ok ? 1f : 0.6f);
            SpeechService.Say(TextCleaner.Join(", ", prefix, DescribeSpot()), true);
        }

        /// <summary>Places the ghost at the cursor if the game allows it.</summary>
        public static bool TryPlace()
        {
            BuildingObject temp = Temp;
            if (temp == null) return false;
            TakeKeyboardControl();
            Vector3 pos = FloorCursor.WorldPosition;
            BuildingSystem.Instance.FollowBuilding(temp, pos);
            if (!temp.CanBePlaced(pos))
            {
                AudioCues.Play(Cue.Error);
                Controller.Rumble(0.4f, 0.15f);
                SpeechService.Say(Loc.Get("place_failed", DescribeSpot()), true);
                return false;
            }
            string name = GameText.Name(temp.ID);
            int mark = AudioCues.GameSoundMark;
            temp.Place(pos);
            BuildingSystem.Instance.currentTempBuilding = null;
            BuildingSystem.Instance.Refresh();
            // The game plays its own placing sound: the mod's only if it did not.
            AudioCues.PlayUnlessGame(Cue.PlaceOk, mark, FloorNav.Pan(FloorCursor.Row, FloorCursor.X));
            SpeechService.Say(Loc.Get("placed", name), true);
            PlacedAt = Time.unscaledTime;
            return true;
        }
    }

    [HarmonyPatch(typeof(GameControl), "HandleBuildMode")]
    internal static class BuildModePatch
    {
        private static bool Prefix(ref Vector2 mousePosition2D) => Placement.BeforeGame(ref mousePosition2D);
    }

    [HarmonyPatch(typeof(GameControl), "HandleMoveMode")]
    internal static class MoveModePatch
    {
        private static bool Prefix(GameControl __instance, ref Vector2 mousePosition2D)
        {
            if (Placement.Active) return Placement.BeforeGame(ref mousePosition2D);
            // With nothing in hand the game lifts the building clicked last, in the frame of the click. With the mouse
            // that is always a new click (the one on "Move" forgets the building before it); with the keyboard an old
            // one is still remembered, and would be lifted by itself, again and again.
            BuildingObject clicked = __instance._hitBuildingObject;
            if (!GameInput.ClickDown)
            {
                if (clicked != null) clicked.OnDeselected();
                __instance._hitBuildingObject = null;
            }
            else if (clicked != null) Placement.GiveToMouse();
            return true;
        }
    }

    /// <summary>While the keyboard controls placement, the game's per-frame "follow the mouse" uses the cursor instead.</summary>
    [HarmonyPatch(typeof(BuildingSystem), nameof(BuildingSystem.FollowBuilding))]
    internal static class FollowBuildingPatch
    {
        private static void Prefix(BuildingObject building, ref Vector2 mousePosition2D)
        {
            if (!Placement.KeyboardControl || building == null) return;
            if (BuildingSystem.Instance == null || building != BuildingSystem.Instance.currentTempBuilding) return;
            GameControl gc = GameControl.Instance;
            if (gc == null || gc.CurrentGameplayMode == GameplayMode.Default) return;
            if (BuildingSystem.Instance.AreaTilemap == null) return;
            // Keep explicit restore positions (Escape in move mode) untouched.
            if (gc.CurrentGameplayMode == GameplayMode.MoveMode && (Vector2)gc.beforeMovePosition == mousePosition2D) return;
            mousePosition2D = FloorCursor.WorldPosition;
        }
    }

    /// <summary>When the camera follows the keyboard cursor, the arrow keys must not also scroll it.</summary>
    [HarmonyPatch(typeof(CameraScript), "Update")]
    internal static class CameraUpdatePatch
    {
        private static bool Prefix(CameraScript __instance)
        {
            if (Plugin.Settings == null || !Plugin.Settings.CameraFollowsCursor.Value) return true;
            __instance.SetCameraBounds();
            return false;
        }
    }

    /// <summary>The first tutorial step waits for the camera to move; moving the floor cursor counts.</summary>
    [HarmonyPatch(typeof(CameraScript), nameof(CameraScript.IsMove), MethodType.Getter)]
    internal static class CameraIsMovePatch
    {
        private static void Postfix(ref bool __result)
        {
            if (FloorCursor.MovedRecently) __result = true;
        }
    }
}
