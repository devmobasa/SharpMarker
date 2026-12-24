namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The last successful update answer, supplied by the app without starting work while the palette paints.</summary>
public sealed record PaletteUpdateInfo( DateTimeOffset Checked, string? Available );
