namespace SharpMarker.Services.Styles;

/// <summary>The sizes a style library may have, which the store validates and the Configurator's page keeps its edits within.</summary>
public static class StyleLibraryLimits
{
    public const int MaximumPresets = 64;

    public const int MaximumPalettes = 64;

    public const int MaximumColors = 32;

    public const int MaximumLabelLength = 32;

    public const int MaximumNameLength = 64;
}
