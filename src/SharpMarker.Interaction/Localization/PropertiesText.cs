using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>The Properties panel's titles, sections, rows and hints.</summary>
public sealed partial class PropertiesText
{
    public required string ClosePropertiesFirst { get; init; }

    public required string LockedUnlockItToChangeTheseSettings { get; init; }

    public required string TheSelectionIsLocked { get; init; }

    public required string Locked { get; init; }

    public required string Grouped { get; init; }

    public required string Style { get; init; }

    public required string Color { get; init; }

    public required string Fill { get; init; }

    public required string RemoveFill { get; init; }

    public required string AddFill { get; init; }

    public required string Remove { get; init; }

    public required string Add { get; init; }

    public required string Text { get; init; }

    public required string MixedFonts { get; init; }

    public required string EditText { get; init; }

    public required string Background { get; init; }

    public required string RemoveBackground { get; init; }

    public required string AddBackground { get; init; }

    public required string Shape { get; init; }

    public required string ClearLabel { get; init; }

    public required string CropImage { get; init; }

    public required string ResetCrop { get; init; }

    public required string RetryImage { get; init; }

    public required string Transform { get; init; }

    public required string Arrange { get; init; }

    public required string Object { get; init; }

    public required string Duplicate { get; init; }

    public required string Lock { get; init; }

    public required string UnlockSelection { get; init; }

    public required string LockSelection { get; init; }

    public required string Group { get; init; }

    public required string Ungroup { get; init; }

    public required string Delete { get; init; }

    public required string Presets { get; init; }

    public required string NextPreset { get; init; }

    public required string Apply { get; init; }

    public required string Save { get; init; }

    public required string Palette { get; init; }

    public required string ToolSettings { get; init; }

    public required string Eraser { get; init; }

    public required string Mode { get; init; }

    public required string Brush { get; init; }

    public required string EraseWholeObjects { get; init; }

    public required string Pixel { get; init; }

    public required string PixelEraserHint { get; init; }

    public required string Round { get; init; }

    public required string RoundBrushHint { get; init; }

    public required string Rectangle { get; init; }

    public required string RectangleBrushHint { get; init; }

    public required string Width { get; init; }

    // Details
    public required string VisualOnlyHint { get; init; }

    // Formats
    public required string ObjectsFormat { get; init; }

    public required string KindsFormat { get; init; }

    public required string NoteFormat { get; init; }

    public required string NextColorPaletteFormat { get; init; }

    public string Objects( int count ) =>
        string.Format( CultureInfo.InvariantCulture, ObjectsFormat, count );

    public string Kinds( int length ) =>
        string.Format( CultureInfo.InvariantCulture, KindsFormat, length );

    public string Note( string name ) =>
        string.Format( CultureInfo.InvariantCulture, NoteFormat, name );

    public string NextColorPalette( string name ) =>
        string.Format( CultureInfo.InvariantCulture, NextColorPaletteFormat, name );
}
