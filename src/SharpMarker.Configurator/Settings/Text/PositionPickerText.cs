namespace SharpMarker.Configurator;

/// <summary>
/// The miniature-screen position pickers: the names of the chrome drawn faintly on the screen, the hint a place gets when its chrome
/// moves aside for other chrome there, and the toolbar's draggable preview.
/// </summary>
public abstract class PositionPickerText
{
    public abstract string Toolbar { get; }

    public abstract string ZoomPill { get; }

    public abstract string StatusBar { get; }

    public abstract string InputHud { get; }

    public abstract string Badge { get; }

    public abstract string AsideForToolbar { get; }

    public abstract string AsideForZoomPill { get; }

    public abstract string AsideForStatusBar { get; }

    public abstract string AsideForInputHud { get; }

    public abstract string Preview { get; }

    public abstract string PreviewHelp { get; }
}

public sealed class EnglishPositionPickerText : PositionPickerText
{
    public EnglishPositionPickerText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Toolbar = transform( "Toolbar" );
        ZoomPill = transform( "Zoom pill" );
        StatusBar = transform( "Status bar" );
        InputHud = transform( "Input HUD" );
        Badge = transform( "Badge" );
        AsideForToolbar = transform( "Moves aside for the toolbar." );
        AsideForZoomPill = transform( "Moves aside for the zoom pill." );
        AsideForStatusBar = transform( "Moves aside for the status bar." );
        AsideForInputHud = transform( "Moves aside for the input HUD." );
        Preview = transform( "Position preview" );
        PreviewHelp = transform( "Drag the toolbar to move it; the sliders above set exact values." );
    }

    public override string Toolbar { get; }

    public override string ZoomPill { get; }

    public override string StatusBar { get; }

    public override string InputHud { get; }

    public override string Badge { get; }

    public override string AsideForToolbar { get; }

    public override string AsideForZoomPill { get; }

    public override string AsideForStatusBar { get; }

    public override string AsideForInputHud { get; }

    public override string Preview { get; }

    public override string PreviewHelp { get; }
}
