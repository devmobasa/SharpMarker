using System.Globalization;

namespace SharpMarker.Interaction.Menus;

internal sealed record CommandTarget( string Id, string Label, object Value );

public static partial class CommandArguments
{
    internal static CommandTarget[] MatchTargets( CommandTarget[] targets, string selector )
    {
        if ( string.IsNullOrWhiteSpace( selector ) )
        {
            return [];
        }

        var exact = targets.Where( target => SameTarget( target.Id, selector ) ).ToArray( );
        if ( exact.Length > 0 )
        {
            return exact;
        }

        _ = int.TryParse( selector, NumberStyles.None, CultureInfo.InvariantCulture, out var position );
        var matches = targets
            .Where( ( target, index ) => index + 1 == position || MatchesLabelOrSuffix( target, selector ) )
            .DistinctBy( target => target.Id, StringComparer.OrdinalIgnoreCase );

        return [.. matches];
    }

    private static bool SameTarget( string name, string selector ) => name.Equals( selector, StringComparison.OrdinalIgnoreCase );

    private static bool MatchesLabelOrSuffix( CommandTarget target, string selector ) =>
        SameTarget( target.Label, selector ) || target.Id.EndsWith( selector, StringComparison.OrdinalIgnoreCase );
}
