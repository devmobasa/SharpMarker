namespace SharpMarker.Interaction.Localization;

public enum PanDirection
{
    Left, Up, Down, Right
}

/// <summary>The zoom pill's readout and actions.</summary>
public abstract class ZoomText
{
    protected ZoomText( IReadOnlyDictionary<PanDirection, string> moves, Func<string, string>? transform )
    {
        foreach ( var direction in Enum.GetValues<PanDirection>( ) )
        {
            _ = moves[direction];
        }

        Moves = TextTables.Translate( moves, transform );
    }

    public IReadOnlyDictionary<PanDirection, string> Moves { get; }

    public abstract string PanHelpLabel { get; }

    public abstract string PanHelpAction { get; }

    public abstract string Readout( float zoom, bool locked );

    public abstract string Percentage( float zoom, bool locked );

    public abstract string Reset { get; }

    public abstract string Frozen { get; }

    public abstract string GoLive { get; }
}
