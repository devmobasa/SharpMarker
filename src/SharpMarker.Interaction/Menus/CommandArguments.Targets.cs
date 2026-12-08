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

        var named = targets.Where( target => SameTarget( target.Label, selector ) ).ToArray( );
        if ( named.Length > 0 )
        {
            return named;
        }

        if ( int.TryParse( selector, NumberStyles.None, CultureInfo.InvariantCulture, out var position ) && IsTargetPosition( position, targets.Length ) )
        {
            return [targets[position - 1]];
        }

        return [.. targets.Where( target => target.Id.EndsWith( selector, StringComparison.OrdinalIgnoreCase ) )];
    }

    private static bool SameTarget( string name, string selector ) => name.Equals( selector, StringComparison.OrdinalIgnoreCase );

    private static bool IsTargetPosition( int position, int count ) => position > 0 && position <= count;
}
