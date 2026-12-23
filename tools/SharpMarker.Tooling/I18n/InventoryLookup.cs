using System.Globalization;

namespace SharpMarker.Tooling;

/// <summary>
/// From the code to the allow-list. <c>--file PATH</c> prints every literal of one file with the row that would review it, and
/// <c>--file PATH --moved-from OLD</c> gives the rows of a moved file its new path instead of reviewing them again.
/// </summary>
public static class InventoryLookup
{
    private const char Tab = '\t';

    private const string Reviewed = "reviewed";

    private const string Unreviewed = "unreviewed";

    /// <summary>
    /// Prints every literal of one file: line and column, whether a row or a rule reviews it, and the allow-list columns that name it, which
    /// need only a reason to become a row.
    /// </summary>
    public static int List( string root, string file, string? allowList, TextWriter output )
    {
        foreach ( var entry in StringInventory.FileEntries( root, file, allowList ) )
        {
            var review = entry.Allowed ? Reviewed : Unreviewed;
            output.WriteLine( string.Join( Tab, Place( entry ), review, AllowListRow.Of( entry ) ) );
        }

        return 0;
    }

    /// <summary>
    /// Replaces, in place, the path <paramref name="movedFrom"/> with <paramref name="file"/> in each allow-list row whose literal is now in
    /// that file. A row whose type was renamed as well stays as it is, and the inventory check then reports it as stale.
    /// </summary>
    public static int MoveRows( string root, string file, string movedFrom, string allowList, TextWriter output )
    {
        var literals = StringInventory
            .FileEntries( root, file )
            .Select( AllowListRow.Of )
            .ToHashSet( );

        var count = 0;
        var lines = File.ReadAllLines( allowList );
        for ( var index = 0; index < lines.Length; index++ )
        {
            if ( AllowListRow.Parse( lines[index] ) is not { } row || row.File != movedFrom )
            {
                continue;
            }

            var moved = row with { File = file };
            if ( literals.Contains( moved ) )
            {
                lines[index] = file + lines[index][movedFrom.Length..];
                count++;
            }
        }

        File.WriteAllText( allowList, string.Join( '\n', lines ) + "\n" );
        output.WriteLine( string.Create( CultureInfo.InvariantCulture, $"Moved {count} allow-list rows from {movedFrom} to {file}." ) );

        return 0;
    }

    private static string Place( StringInventory.Entry entry ) =>
        string.Create( CultureInfo.InvariantCulture, $"{entry.File}:{entry.Line}:{entry.Column}" );
}
