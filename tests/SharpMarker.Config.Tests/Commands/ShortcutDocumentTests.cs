using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed partial class ShortcutDocumentTests
{
    [Fact]
    public void TheShortcutDocumentNamesEveryDefaultKey( )
    {
        var documented = MarkedKeys( File.ReadAllText( DocumentPath( ) ) )
            .Select( Chord )
            .ToHashSet( );

        var missing = CommandSpecifications.All
            .SelectMany( command => command.DefaultBindings, static ( command, key ) => (command.Label, Key: key) )
            .Where( row => !documented.Contains( Chord( row.Key ) ) )
            .ToArray( );

        Assert.True( missing.Length == 0, string.Join( '\n', missing ) );
    }

    /// <summary>The keys the document marks, with a range such as Ctrl+1 to Ctrl+5 read as each key in it.</summary>
    private static IEnumerable<string> MarkedKeys( string text )
    {
        var keys = KeyPattern( )
            .Matches( text )
            .Select( match => match.Groups["key"].Value );
        var ranges = RangePattern( )
            .Matches( text )
            .SelectMany( KeysInRange );

        return keys.Concat( ranges );
    }

    private static IEnumerable<string> KeysInRange( Match range )
    {
        var first = int.Parse( range.Groups["first"].Value, CultureInfo.InvariantCulture );
        var last = int.Parse( range.Groups["last"].Value, CultureInfo.InvariantCulture );

        return Enumerable.Range( first, last - first + 1 ).Select( digit => $"{range.Groups["prefix"].Value}{digit}" );
    }

    private static BindingChord? Chord( string key ) => KeybindingSyntax.TryParse( key, out var parsed, out _ ) ? parsed.Chord : null;

    [GeneratedRegex( "(?:<kbd>|`)(?<key>[^`]+?)(?:</kbd>|`)" )]
    private static partial Regex KeyPattern( );

    [GeneratedRegex( @"<kbd>(?<prefix>[^<]*?)(?<first>\d)</kbd>–<kbd>\k<prefix>(?<last>\d)</kbd>" )]
    private static partial Regex RangePattern( );

    private static string DocumentPath( [CallerFilePath] string source = "" ) =>
        Path.GetFullPath( Path.Combine( Path.GetDirectoryName( source )!, "../../../docs/shortcuts.md" ) );
}
