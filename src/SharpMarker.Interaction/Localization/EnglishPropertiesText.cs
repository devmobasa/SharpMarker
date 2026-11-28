namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishPropertiesText : PropertiesText
{
    public EnglishPropertiesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        VisualOnlyHint = transform( "Blur and Pixelate are visual only. Use Secure or Black out for sensitive content." );
        _objects = transform( "{0} objects" );
        _kinds = transform( "{0} kinds" );
        _note = transform( "{0} note" );
        _nextColorPalette = transform( "Next colour palette · {0}" );
        ClosePropertiesFirst = transform( "Close Properties first" );
        LockedUnlockItToChangeTheseSettings = transform( "Locked. Unlock it to change these settings." );
        TheSelectionIsLocked = transform( "The selection is locked" );
        Locked = transform( "Locked" );
        Grouped = transform( "Grouped" );
        Style = transform( "Style" );
        Color = transform( "Colour" );
        Fill = transform( "Fill" );
        RemoveFill = transform( "Remove fill" );
        AddFill = transform( "Add fill" );
        Remove = transform( "Remove" );
        Add = transform( "Add" );
        Text = transform( "Text" );
        MixedFonts = transform( "Mixed fonts…" );
        EditText = transform( "Edit text" );
        Background = transform( "Background" );
        RemoveBackground = transform( "Remove background" );
        AddBackground = transform( "Add background" );
        Shape = transform( "Shape" );
        ClearLabel = transform( "Clear label" );
        CropImage = transform( "Crop image" );
        ResetCrop = transform( "Reset crop" );
        RetryImage = transform( "Retry image" );
        Transform = transform( "Transform" );
        Arrange = transform( "Arrange" );
        Object = transform( "Object" );
        Duplicate = transform( "Duplicate" );
        Lock = transform( "Lock" );
        UnlockSelection = transform( "Unlock selection" );
        LockSelection = transform( "Lock selection" );
        Group = transform( "Group" );
        Ungroup = transform( "Ungroup" );
        Delete = transform( "Delete" );
        Presets = transform( "Presets" );
        NextPreset = transform( "Next preset" );
        Apply = transform( "Apply" );
        Save = transform( "Save…" );
        Palette = transform( "Palette" );
        ToolSettings = transform( "Tool settings" );
        Eraser = transform( "Eraser" );
        Mode = transform( "Mode" );
        Brush = transform( "Brush" );
        EraseWholeObjects = transform( "Erase whole objects" );
        Pixel = transform( "Pixel" );
        PixelEraserHint = transform( "Erase parts of pen and highlighter ink; other objects stay whole" );
        Round = transform( "Round" );
        RoundBrushHint = transform( "Erase with a round brush" );
        Rectangle = transform( "Rectangle" );
        RectangleBrushHint = transform( "Erase with a rectangle brush: a square, upright on the screen" );
        Width = transform( "Width" );
    }

    public override string ClosePropertiesFirst { get; }

    public override string LockedUnlockItToChangeTheseSettings { get; }

    public override string TheSelectionIsLocked { get; }

    public override string Locked { get; }

    public override string Grouped { get; }

    public override string Style { get; }

    public override string Color { get; }

    public override string Fill { get; }

    public override string RemoveFill { get; }

    public override string AddFill { get; }

    public override string Remove { get; }

    public override string Add { get; }

    public override string Text { get; }

    public override string MixedFonts { get; }

    public override string EditText { get; }

    public override string Background { get; }

    public override string RemoveBackground { get; }

    public override string AddBackground { get; }

    public override string Shape { get; }

    public override string ClearLabel { get; }

    public override string CropImage { get; }

    public override string ResetCrop { get; }

    public override string RetryImage { get; }

    public override string Transform { get; }

    public override string Arrange { get; }

    public override string Object { get; }

    public override string Duplicate { get; }

    public override string Lock { get; }

    public override string UnlockSelection { get; }

    public override string LockSelection { get; }

    public override string Group { get; }

    public override string Ungroup { get; }

    public override string Delete { get; }

    public override string Presets { get; }

    public override string NextPreset { get; }

    public override string Apply { get; }

    public override string Save { get; }

    public override string Palette { get; }

    public override string ToolSettings { get; }

    public override string Eraser { get; }

    public override string Mode { get; }

    public override string Brush { get; }

    public override string EraseWholeObjects { get; }

    public override string Pixel { get; }

    public override string PixelEraserHint { get; }

    public override string Round { get; }

    public override string RoundBrushHint { get; }

    public override string Rectangle { get; }

    public override string RectangleBrushHint { get; }

    public override string Width { get; }
}
