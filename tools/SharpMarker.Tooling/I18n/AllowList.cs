namespace SharpMarker.Tooling;

/// <summary>
/// The columns of an allow-list line that name a reviewed string; the reason follows as the last column. The text is escaped as a C# literal,
/// so every row fits on one line, and rows are compared by that escaped text.
/// </summary>
internal readonly record struct AllowListRow( string File, string Type, string Kind, string Text )
{
    private const char Separator = '\t';

    private const char Comment = '#';

    private const int LineColumns = 5;

    public static AllowListRow Of( StringInventory.Entry entry ) => new( entry.File, entry.Type, entry.Kind, InventoryBaseline.Escape( entry.Text ) );

    /// <summary>The rows of the allow-list at <paramref name="path"/>, or none without a path.</summary>
    public static HashSet<AllowListRow> Read( string? path )
    {
        var rows = new HashSet<AllowListRow>( );
        if ( path is null )
        {
            return rows;
        }

        foreach ( var line in System.IO.File.ReadLines( path ) )
        {
            if ( Parse( line ) is { } row && !rows.Add( row ) )
            {
                throw new InvalidDataException( $"The allow-list repeats a row: {row}" );
            }
        }

        return rows;
    }

    /// <summary>The row of one allow-list line, or null for a blank line or a comment.</summary>
    public static AllowListRow? Parse( string line )
    {
        if ( string.IsNullOrWhiteSpace( line ) || line.StartsWith( Comment ) )
        {
            return null;
        }

        var columns = line.Split( Separator );
        if ( columns.Length != LineColumns || columns.Any( string.IsNullOrWhiteSpace ) )
        {
            throw new InvalidDataException( $"An allow-list row needs a file, type, kind, escaped text and reason, separated by tabs: {line}" );
        }

        return new( columns[0], columns[1], columns[2], columns[3] );
    }

    public override string ToString( ) => string.Join( Separator, File, Type, Kind, Text );
}
