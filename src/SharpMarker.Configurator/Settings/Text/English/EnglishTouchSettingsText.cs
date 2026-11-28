namespace SharpMarker.Configurator;

public sealed class EnglishTouchSettingsText( Func<string, string>? transform = null ) : TouchSettingsText( Strings, transform )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.TouchpadPinch] = "Touchpad pinch zooms",
        [Key.TouchpadPinchDescription] = "Pinch with two or more fingers on a touchpad to zoom around the pointer. Independent of Two-finger gestures.",
        [Key.Title] = "Touch",
        [Key.Description] = "Touchscreen gestures, pinch to zoom and finger drawing.",
        [Key.Gestures] = "Two-finger gestures",
        [Key.GesturesDescription] = "Pinch to zoom and drag two fingers to move the view. " +
            "On a whiteboard or blackboard, a two-finger drag moves the board.",
        [Key.Experimental] = "Experimental. Try it on your touchscreen before you rely on it.",
        [Key.Undo] = "Two-finger tap undoes",
        [Key.UndoDescription] = "A quick tap with two fingers runs Undo.",
        [Key.Redo] = "Three-finger tap redoes",
        [Key.RedoDescription] = "A quick tap with three fingers runs Redo. " +
            "Some desktops use three-finger touches for their own gestures; this tap then does nothing.",
        [Key.FingerDrawing] = "Finger drawing",
        [Key.FingerDrawingDescription] = "With native tablet input on, a finger that lands while a pen is near, or within a second after, " +
            "does nothing. A pen tip always takes over from a finger. " +
            "Without native tablet input the pen cannot be detected, so this works like Always.",
        [Key.NextOpen] = "Takes effect the next time the overlay opens.",
        [Key.Always] = "Always",
        [Key.UnlessPenNearby] = "Unless a pen is nearby",
        [Key.Never] = "Never: fingers only move the view"
    };
}
