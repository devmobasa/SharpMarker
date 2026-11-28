using System.Collections.Immutable;
using System.Text;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>The chords and the problems found in one piece of "Edit as text" input.</summary>
internal sealed record ChordListResult( ImmutableArray<string> Chords, ImmutableArray<ChordListProblem> Errors );

/// <summary>One user-supplied token and its structured parse problem.</summary>
internal sealed record ChordListProblem( string Token, BindingProblem Problem );

/// <summary>
/// Reads chords typed as text: one per line or separated by commas. A comma that follows a plus or stands alone is the comma key,
/// so <c>Ctrl+,</c> and <c>A, ,</c> both mean what they say.
/// </summary>
internal static class ChordList
{
    internal static ChordListResult Parse( string text )
    {
        var chords = ImmutableArray.CreateBuilder<string>( );
        var errors = ImmutableArray.CreateBuilder<ChordListProblem>( );
        var seen = new HashSet<string>( );
        foreach ( var token in Split( text ) )
        {
            if ( !KeybindingSyntax.TryParseProblem( token, out var parsed, out var error ) )
            {
                errors.Add( new( token, error! ) );

                continue;
            }

            if ( seen.Add( ChordText.Parse( token ).Identity ) )
            {
                chords.Add( parsed.Display );
            }
        }

        return new ChordListResult( chords.ToImmutable( ), errors.ToImmutable( ) );
    }

    private static IEnumerable<string> Split( string text )
    {
        foreach ( var line in text.Split( '\n' ) )
        {
            foreach ( var token in SplitLine( line ) )
            {
                if ( token.Length > 0 )
                {
                    yield return token;
                }
            }
        }
    }

    private static IEnumerable<string> SplitLine( string line )
    {
        var current = new StringBuilder( );
        for ( var index = 0; index < line.Length; index++ )
        {
            if ( line[index] == ',' && IsSeparator( line, index, current ) )
            {
                yield return current
                    .ToString( )
                    .Trim( );

                current.Clear( );

                continue;
            }

            current.Append( line[index] );
        }

        yield return current
            .ToString( )
            .Trim( );
    }

    private static bool IsSeparator( string line, int index, StringBuilder current )
    {
        if ( index > 0 && line[index - 1] == '+' )
        {
            return false;
        }

        var empty = current.ToString( ).Trim( ).Length == 0;
        var last = index + 1 >= line.Length || line[index + 1] == ',' || char.IsWhiteSpace( line[index + 1] );

        return !(empty && last);
    }
}
