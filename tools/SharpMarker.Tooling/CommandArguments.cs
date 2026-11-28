namespace SharpMarker.Tooling;

/// <summary>Strict flags keep misspelled safety options from silently selecting another mode.</summary>
public sealed class CommandArguments
{
    private readonly Dictionary<string, string> _values = new( StringComparer.Ordinal );

    private readonly HashSet<string> _flags = new( StringComparer.Ordinal );

    public CommandArguments( IEnumerable<string> arguments, IEnumerable<string> values, IEnumerable<string>? flags = null )
    {
        var allowedValues = values.ToHashSet( StringComparer.Ordinal );
        var allowedFlags = (flags ?? []).ToHashSet( StringComparer.Ordinal );
        using var input = arguments.GetEnumerator( );
        while ( input.MoveNext( ) )
        {
            var parts = input.Current.Split( '=', 2 );
            var option = parts[0];
            if ( parts.Length == 1 && allowedFlags.Contains( option ) && _flags.Add( option ) )
            {
                continue;
            }

            if ( !allowedValues.Contains( option ) || _values.ContainsKey( option ) )
            {
                throw new ArgumentException( "Unknown or repeated option: " + option );
            }

            string value;
            if ( parts.Length == 2 )
            {
                value = parts[1];
            }
            else if ( input.MoveNext( ) && !input.Current.StartsWith( "--", StringComparison.Ordinal ) )
            {
                value = input.Current;
            }
            else
            {
                throw new ArgumentException( "Incomplete option: " + option );
            }

            _values.Add( option, value );
        }
    }

    public string Require( string name ) => Optional( name ) ?? throw new ArgumentException( "Required option: " + name );

    public string? Optional( string name ) => _values.GetValueOrDefault( name );

    public bool Has( string name ) => _flags.Contains( name );

    /// <summary>Every option and flag that was given, so a mode can refuse the ones it does not use.</summary>
    public IEnumerable<string> Supplied => _values.Keys.Concat( _flags );
}
