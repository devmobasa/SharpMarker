using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;

namespace Wayscriber.Rendering.Painters;

/// <summary>The numbers callouts and numbered arrows show, and their styles, kept so that repainting them makes neither again.</summary>
public sealed partial class ShapePainter
{
    /// <summary>How many numbers or styles are kept before they start again: far more than one page shows.</summary>
    private const int MaximumKeptLabels = 256;

    private const int LabelWeight = 700;

    private readonly Dictionary<int, string> _labelNumbers = [];

    private readonly Dictionary<float, TextStyle> _calloutLabelStyles = [];

    private readonly Dictionary<float, TextStyle> _arrowLabelStyles = [];

    /// <summary>A badge's number, as its digits.</summary>
    private string LabelNumber( int number )
    {
        if ( _labelNumbers.TryGetValue( number, out var digits ) )
        {
            return digits;
        }

        digits = number.ToString( System.Globalization.CultureInfo.InvariantCulture );

        return Keep( _labelNumbers, number, digits );
    }

    /// <summary>The style of a callout's number: bold, a little larger than the badge's radius.</summary>
    private TextStyle CalloutLabelStyle( CalloutShape callout )
    {
        var size = MathF.Max( 8, callout.Radius * CalloutLimits.LabelSizePerRadius );
        if ( _calloutLabelStyles.TryGetValue( size, out var style ) )
        {
            return style;
        }

        return Keep( _calloutLabelStyles, size, new TextStyle( FontNames.Sans, size, LabelWeight ) );
    }

    /// <summary>The style of a numbered arrow's number, as <see cref="ArrowCurveGeometry.LabelStyle"/> gives it.</summary>
    private TextStyle ArrowLabelStyle( ArrowShape arrow )
    {
        var size = ArrowCurveGeometry.LabelFontSize( arrow );
        if ( _arrowLabelStyles.TryGetValue( size, out var style ) )
        {
            return style;
        }

        return Keep( _arrowLabelStyles, size, ArrowCurveGeometry.LabelStyle( arrow ) );
    }

    private static TValue Keep<TKey, TValue>( Dictionary<TKey, TValue> kept, TKey key, TValue value ) where TKey : notnull
    {
        if ( kept.Count >= MaximumKeptLabels )
        {
            kept.Clear( );
        }

        kept[key] = value;

        return value;
    }
}
