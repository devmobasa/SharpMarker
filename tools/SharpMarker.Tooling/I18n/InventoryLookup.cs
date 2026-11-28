using System.Globalization;

namespace SharpMarker.Tooling;

/// <summary>
/// From an allow-list row to its code and back. A row holds only a key, so a reviewer cannot otherwise see which literal it covers:
/// <c>--explain KEY</c> prints the literals with that key, <c>--file PATH</c> prints every literal of one file with its key, and
/// <c>--file PATH --moved-from OLD</c> rewrites the rows of a moved file to their new keys instead of reviewing them again.
/// </summary>
public static class InventoryLookup
{
    private const char Tab = '\t';

    private const string Reviewed = "reviewed";

    private const string Unreviewed = "unreviewed";

    /// <summary>Prints each literal whose key is <paramref name="key"/>; answers 1 when no literal has it (the row is stale).</summary>
    public static int Explain( string root, string key, string? allowList, TextWriter output )
    {
        var report = StringInventory.Scan( root, allowList );
        var matches = report
            .Entries.Where( entry => entry.Key == key )
            .ToArray( );

        foreach ( var entry in matches )
        {
            output.WriteLine( string.Join( Tab, Place( entry ), entry.Kind, entry.Text ) );
        }

        if ( Reason( allowList, key ) is { } reason )
        {
            output.WriteLine( "allow-list: " + reason );
        }

        if ( matches.Length != 0 )
        {
            return 0;
        }

        output.WriteLine( "No literal has this key; its allow-list row is stale." );

        return 1;
    }

    /// <summary>Prints every literal of one file: line and column, key, whether a row or a rule reviews it, and the text.</summary>
    public static int List( string root, string file, string? allowList, TextWriter output )
    {
        var allowed = Rows( allowList );
        foreach ( var entry in StringInventory.FileEntries( root, file, file ) )
        {
            var review = allowed.ContainsKey( entry.Key ) || entry.Classification is not null ? Reviewed : Unreviewed;
            output.WriteLine( string.Join( Tab, Place( entry ), entry.Key, review, entry.Text ) );
        }

        return 0;
    }

    /// <summary>
    /// Rewrites, in place, each allow-list row that a literal of <paramref name="file"/> had at <paramref name="movedFrom"/> to the key
    /// it has now, and the old path in its reason to the new one. Rows of other files are left as they are.
    /// </summary>
    public static int Rekey( string root, string file, string movedFrom, string allowList, TextWriter output )
    {
        var before = StringInventory.FileEntries( root, file, movedFrom );
        var after = StringInventory.FileEntries( root, file, file );
        var renamed = new Dictionary<string, string>( StringComparer.Ordinal );
        for ( var index = 0; index < before.Count; index++ )
        {
            renamed.TryAdd( before[index].Key, after[index].Key );
        }

        var count = 0;
        var lines = File.ReadAllLines( allowList );
        for ( var index = 0; index < lines.Length; index++ )
        {
            var fields = lines[index].Split( Tab, 2 );
            if ( fields.Length == 2 && renamed.TryGetValue( fields[0], out var key ) )
            {
                lines[index] = key + Tab + fields[1].Replace( movedFrom, file, StringComparison.Ordinal );
                count++;
            }
        }

        File.WriteAllText( allowList, string.Join( '\n', lines ) + "\n" );
        output.WriteLine( string.Create( CultureInfo.InvariantCulture, $"Rekeyed {count} allow-list rows from {movedFrom} to {file}." ) );

        return 0;
    }

    private static string Place( StringInventory.Entry entry ) =>
        string.Create( CultureInfo.InvariantCulture, $"{entry.File}:{entry.Line}:{entry.Column}" );

    private static string? Reason( string? allowList, string key ) => Rows( allowList ).GetValueOrDefault( key );

    private static Dictionary<string, string> Rows( string? allowList )
    {
        var rows = new Dictionary<string, string>( StringComparer.Ordinal );
        if ( allowList is null )
        {
            return rows;
        }

        foreach ( var line in File.ReadLines( allowList ) )
        {
            var fields = line.Split( Tab, 2 );
            if ( fields.Length == 2 && !line.StartsWith( '#' ) )
            {
                rows.TryAdd( fields[0], fields[1] );
            }
        }

        return rows;
    }
}
