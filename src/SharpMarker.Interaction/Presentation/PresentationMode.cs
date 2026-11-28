namespace SharpMarker.Interaction.Presentation;

public enum PresentationMode
{
    None, Laser, Spotlight, Highlight
}

internal abstract record PresentationModeEvent
{
    private PresentationModeEvent( ) { }

    internal sealed record Toggled( PresentationMode Pointer ) : PresentationModeEvent;

    internal sealed record Cleared : PresentationModeEvent;

    internal static PresentationModeEvent Clear { get; } = new Cleared( );

    internal static PresentationMode After( PresentationMode mode, PresentationModeEvent change ) => change switch
    {
        Toggled { Pointer: var pointer } when mode != pointer => pointer,
        Toggled or Cleared => PresentationMode.None,
        _ => mode
    };
}
