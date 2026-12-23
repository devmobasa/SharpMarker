namespace SharpMarker.Tooling;

/// <summary>Temporary extraction debt, separate from the reviewed non-UI allow-list. Both additions and stale entries fail.</summary>
public static class InventoryBaseline
{
    public static void Write( StringInventory.Report report, string path ) => File.WriteAllText( path, Content( report ) );

    public static bool HasChanges( StringInventory.Report report, string path ) =>
        report.StaleAllowList.Count != 0 || !File.ReadAllBytes( path ).AsSpan( ).SequenceEqual( System.Text.Encoding.UTF8.GetBytes( Content( report ) ) );

    private static string Content( StringInventory.Report report ) => string.Join( '\n', Rows( report ) ) + "\n";

    private static IEnumerable<string> Rows( StringInventory.Report report ) => report
        .Entries.Where( entry => !entry.Allowed )
        .GroupBy( entry => entry.Key, StringComparer.Ordinal )
        .OrderBy( group => group.Key, StringComparer.Ordinal )
        .Select( group => string.Join( '\t', group.Key, group.Count( ).ToString( System.Globalization.CultureInfo.InvariantCulture ),
            group.First( ).File, Escape( group.First( ).Text ) ) );

    /// <summary>The text as a quoted C# literal, so that it stays on one line. The allow-list writes its texts the same way.</summary>
    internal static string Escape( string value ) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral( value, quote: true );
}
