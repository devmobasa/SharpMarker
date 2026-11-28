using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract class PenFeelText
{
    public abstract string SmoothingLabel { get; }

    public abstract string DetectionLabel { get; }

    public abstract ImmutableArray<(string Name, string Hint)> Smoothing { get; }

    public abstract ImmutableArray<(string Name, string Hint)> Detection { get; }

    public abstract string Summary( int smoothing, int? detection );

    /// <summary>A step of a Pen feel setting, named and counted, as in "Smoothing: Medium (3/6)".</summary>
    public abstract string Stepped( string label, string level, int value, int maximum );
}

public sealed class EnglishPenFeelText : PenFeelText
{
    private readonly string _smoothing;

    private readonly string _stepped;

    private readonly string _detection;

    public EnglishPenFeelText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        SmoothingLabel = transform( "Smoothing" );
        DetectionLabel = transform( "Shape detection" );
        _smoothing = transform( "Smoothing: {0} (click to adjust)" );
        _detection = transform( "Smoothing: {0} · Shape detection: {1} (click to adjust)" );
        _stepped = transform( "{0}: {1} ({2}/{3})" );
        Smoothing =
        [
            (transform( "Off" ), transform( "Strokes stay exactly as drawn" )),
            (transform( "Minimal" ), transform( "Irons out the finest jitter" )),
            (transform( "Light" ), transform( "Evens out small wobbles" )),
            (transform( "Medium" ), transform( "Steadies a shaky hand" )),
            (transform( "Strong" ), transform( "Smooths out visible shake" )),
            (transform( "Stronger" ), transform( "Rounds off small corners too" )),
            (transform( "Maximum" ), transform( "Smoothest; tight corners soften" ))
        ];
        Detection =
        [
            (transform( "Precise" ), transform( "Only near-perfect strokes become shapes" )),
            (transform( "Careful" ), transform( "Clean strokes become shapes" )),
            (transform( "Balanced" ), transform( "Most deliberate strokes become shapes" )),
            (transform( "Forgiving" ), transform( "Rough strokes become shapes" )),
            (transform( "Very forgiving" ), transform( "Even quick scribbles become shapes" ))
        ];
    }

    public override string SmoothingLabel { get; }

    public override string DetectionLabel { get; }

    public override ImmutableArray<(string Name, string Hint)> Smoothing { get; }

    public override ImmutableArray<(string Name, string Hint)> Detection { get; }

    public override string Summary( int smoothing, int? detection )
    {
        var name = Smoothing[Math.Clamp( smoothing, 0, Smoothing.Length - 1 )].Name;
        if ( detection is not { } level )
        {
            return string.Format( CultureInfo.InvariantCulture, _smoothing, name );
        }

        var detectionName = Detection[Math.Clamp( level, 0, Detection.Length - 1 )].Name;

        return string.Format( CultureInfo.InvariantCulture, _detection, name, detectionName );
    }

    public override string Stepped( string label, string level, int value, int maximum ) =>
        string.Format( CultureInfo.InvariantCulture, _stepped, label, level, value, maximum );
}
