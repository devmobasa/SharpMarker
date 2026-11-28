namespace SharpMarker.Interaction.Localization;

public sealed class EnglishZoomText : ZoomText
{
    private readonly string _readout;

    private readonly string _lockedReadout;

    private readonly string _percentage;

    private readonly string _lockedPercentage;

    private static readonly Dictionary<PanDirection, string> MoveCaptions = new( )
    {
        [PanDirection.Left] = "Scroll left",
        [PanDirection.Up] = "Scroll up",
        [PanDirection.Down] = "Scroll down",
        [PanDirection.Right] = "Scroll right"
    };

    public EnglishZoomText( Func<string, string>? transform = null ) : base( MoveCaptions, transform )
    {
        transform ??= static value => value;
        _readout = transform( "Zoom {0:0}%" );
        _lockedReadout = transform( "Zoom {0:0}% locked" );
        _percentage = transform( "{0:0}%" );
        _lockedPercentage = transform( "{0:0}% · locked" );
        Reset = transform( "Reset" );
        Frozen = transform( "Frozen" );
        GoLive = transform( "Go live" );
        PanHelpLabel = transform( "Zoom pill arrows" );
        PanHelpAction = transform( "Scroll the view; hold to repeat" );
    }

    public override string Readout( float zoom, bool locked ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, locked ? _lockedReadout : _readout, MathF.Round( zoom * 100 ) );

    public override string Percentage( float zoom, bool locked ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, locked ? _lockedPercentage : _percentage, MathF.Round( zoom * 100 ) );

    public override string Reset { get; }

    public override string Frozen { get; }

    public override string GoLive { get; }

    public override string PanHelpLabel { get; }

    public override string PanHelpAction { get; }
}
