namespace SharpMarker.Config;

/// <summary>The most rows the command palette shows before it scrolls; section headings count, as they take a row's height.</summary>
public static class PaletteRowLimits
{
    public const string Key = "paletteRows";

    public const int Minimum = 6;

    public const int Maximum = 20;

    public const int Default = 10;
}
