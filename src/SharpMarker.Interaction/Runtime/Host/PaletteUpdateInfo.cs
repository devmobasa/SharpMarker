namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>The last successful update answer, supplied by the app without starting work while the palette paints.</summary>
public sealed record PaletteUpdateInfo( DateTimeOffset Checked, string? Available );

public sealed partial class InteractionController
{
    public void ConfigurePaletteUpdate( PaletteUpdateInfo info ) => _runtime.PaletteSource.Update = info;
}
