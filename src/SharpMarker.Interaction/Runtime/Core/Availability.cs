namespace SharpMarker.Interaction.Runtime.Core;

public enum RefusalReason
{
    None, NoSelection, SelectToolRequired, NeedTwoObjects, AlreadyGrouped, NoGroup, NeedText, Locked, NoUndo, NoRedo,
    NoRepeat, NoPreset, NotZoomed, NotTransparent, ToolbarDisabled, CaptureDisabled, SaveDisabled, Busy, TextInput,
    ReviewOpen, SceneLimit, FirstScene, LastScene, LastSceneDeletion, NoDeletedScene, InvalidValue, MaxZoom,
    BoardNotMoved, NothingToExport, ChromeHidden, BoardLimit, NoDeletedBoard, FirstBoard, LastBoard, NoBoard, ToolLocked
}

public readonly record struct Availability( RefusalReason Reason, string? Text = null )
{
    public bool Available => Reason == RefusalReason.None;

    public static Availability Yes => new( RefusalReason.None );
}
