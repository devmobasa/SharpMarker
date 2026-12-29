using System.Globalization;
using System.Text;

namespace Wayscriber.Tooling;

/// <summary>Temporary extraction debt, separate from the reviewed non-UI allow-list. Both additions and stale entries fail.</summary>
public static class InventoryBaseline
{
    public sealed record Comparison(
        IReadOnlyList<StringInventory.Entry> NewUnreviewed,
        IReadOnlyList<string> AddedRows,
        IReadOnlyList<string> RemovedRows,
        bool FormattingMismatch )
    {
        public bool HasBaselineDrift => AddedRows.Count != 0 || RemovedRows.Count != 0 || FormattingMismatch;
    }

    public static void Write( StringInventory.Report report, string path ) => File.WriteAllText( path, Content( report ) );

    public static bool HasChanges( StringInventory.Report report, string path ) =>
        report.StaleAllowList.Count != 0 || !File.ReadAllBytes( path ).AsSpan( ).SequenceEqual( Encoding.UTF8.GetBytes( Content( report ) ) );

    public static Comparison Compare( StringInventory.Report report, string path )
    {
        var expectedContent = Content( report );
        var actualBytes = File.ReadAllBytes( path );
        var expectedBytes = Encoding.UTF8.GetBytes( expectedContent );
        if ( actualBytes.AsSpan( ).SequenceEqual( expectedBytes ) )
        {
            return new( [], [], [], false );
        }

        var expectedRows = Rows( report ).ToArray( );
        var actualText = Encoding.UTF8.GetString( actualBytes );
        var actualRows = SplitRows( actualText );

        var actualSet = actualRows.ToHashSet( StringComparer.Ordinal );
        var expectedSet = expectedRows.ToHashSet( StringComparer.Ordinal );
        var actualKeys = actualRows
            .Select( RowKey )
            .Where( key => key.Length != 0 )
            .ToHashSet( StringComparer.Ordinal );

        var added = expectedRows
            .Where( row => !actualSet.Contains( row ) )
            .ToArray( );

        var removed = actualRows
            .Where( row => !expectedSet.Contains( row ) )
            .ToArray( );

        var newUnreviewed = report.Entries
            .Where( entry => !entry.Allowed && !actualKeys.Contains( entry.Key ) )
            .ToArray( );

        var formattingMismatch = added.Length == 0 && removed.Length == 0;

        return new( newUnreviewed, added, removed, formattingMismatch );
    }

    private static string Content( StringInventory.Report report ) => string.Join( '\n', Rows( report ) ) + "\n";

    private static IEnumerable<string> Rows( StringInventory.Report report ) => report
        .Entries.Where( entry => !entry.Allowed )
        .GroupBy( entry => entry.Key, StringComparer.Ordinal )
        .OrderBy( group => group.Key, StringComparer.Ordinal )
        .Select( group => string.Join( '\t', group.Key, group.Count( ).ToString( CultureInfo.InvariantCulture ),
            group.First( ).File, Escape( group.First( ).Text ) ) );

    private static string[] SplitRows( string text ) => text
        .ReplaceLineEndings( "\n" )
        .Split( '\n', StringSplitOptions.RemoveEmptyEntries );

    private static string RowKey( string row )
    {
        var tab = row.IndexOf( '\t', StringComparison.Ordinal );

        return tab > 0 ? row[..tab] : string.Empty;
    }

    /// <summary>The text as a quoted C# literal, so that it stays on one line. The allow-list writes its texts the same way.</summary>
    internal static string Escape( string value ) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral( value, quote: true );
}
