using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Wayscriber.Tooling;

/// <summary>Offline inventory and font preparation; neither command starts an application.</summary>
public static class I18nCommands
{
    private const int MaxReportedItems = 25;

    public static int Inventory( CommandArguments options, TextWriter? error = null )
    {
        var root = options.Optional( CliOptions.Root ) ?? Environment.CurrentDirectory;
        if ( Lookup( root, options ) is { } answer )
        {
            return answer;
        }

        var allowList = options.Optional( I18nOptions.AllowList );
        var report = StringInventory.Scan( root, allowList );
        if ( options.Optional( I18nOptions.WriteBaseline ) is { } baselineOutput )
        {
            InventoryBaseline.Write( report, baselineOutput );
        }

        var settings = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        var json = JsonSerializer.Serialize( report, settings ) + "\n";
        if ( options.Optional( CliOptions.Output ) is { } output )
        {
            File.WriteAllText( output, json );
        }
        else
        {
            Console.Write( json );
        }

        var baseline = options.Optional( I18nOptions.Baseline );
        bool failed;
        if ( baseline is not null )
        {
            failed = InventoryBaseline.HasChanges( report, baseline );
        }
        else
        {
            failed = report.HasUnreviewed;
        }

        if ( !options.Has( I18nOptions.Check ) || !failed )
        {
            return 0;
        }

        WriteCheckFailure( error ?? Console.Error, report, allowList, baseline );

        return 1;
    }

    private static void WriteCheckFailure( TextWriter error, StringInventory.Report report, string? allowList, string? baseline )
    {
        error.WriteLine( "Interface text inventory check failed." );

        IReadOnlyList<StringInventory.Entry> unreviewed;
        InventoryBaseline.Comparison? comparison = null;
        if ( baseline is not null )
        {
            comparison = InventoryBaseline.Compare( report, baseline );
            unreviewed = comparison.NewUnreviewed;
        }
        else
        {
            unreviewed = report.Entries
                .Where( entry => !entry.Allowed )
                .ToArray( );
        }

        if ( unreviewed.Count != 0 )
        {
            WriteCapped( error, "Unreviewed strings", unreviewed.Select( FormatEntry ), unreviewed.Count );
        }

        if ( report.StaleAllowList.Count != 0 )
        {
            WriteCapped( error, "Stale allow-list rows", report.StaleAllowList, report.StaleAllowList.Count );
        }

        if ( comparison is { HasBaselineDrift: true } )
        {
            WriteBaselineDrift( error, comparison );
        }

        WriteNextSteps( error, allowList, unreviewed );
    }

    private static void WriteBaselineDrift( TextWriter error, InventoryBaseline.Comparison comparison )
    {
        var drift = comparison.AddedRows
            .Select( row => "+ " + row )
            .Concat( comparison.RemovedRows.Select( row => "- " + row ) )
            .ToArray( );

        if ( drift.Length != 0 )
        {
            WriteCapped( error, "Baseline drift", drift, drift.Length );
        }
        else if ( comparison.FormattingMismatch )
        {
            error.WriteLine( "Baseline drift: file formatting differs from the generated baseline." );
        }
    }

    private static void WriteCapped( TextWriter error, string heading, IEnumerable<string> items, int total )
    {
        error.WriteLine( string.Create( CultureInfo.InvariantCulture, $"{heading} ({total}):" ) );

        var shown = 0;
        foreach ( var item in items )
        {
            if ( shown >= MaxReportedItems )
            {
                break;
            }

            error.WriteLine( "  " + item );
            shown++;
        }

        if ( total > shown )
        {
            error.WriteLine( string.Create( CultureInfo.InvariantCulture, $"  ... and {total - shown} more." ) );
        }
    }

    private static void WriteNextSteps( TextWriter error, string? allowList, IReadOnlyList<StringInventory.Entry> unreviewed )
    {
        var allowListArgument = allowList is null ? "" : $" {I18nOptions.AllowList} {allowList}";
        var sampleFile = unreviewed.Count != 0 ? unreviewed[0].File : "<path>";

        error.WriteLine( $"Inspect a file: smtool i18n inventory {I18nOptions.File} {sampleFile}{allowListArgument}" );
        error.WriteLine( $"Update moved rows: smtool i18n inventory {I18nOptions.File} <new-path> {I18nOptions.MovedFrom} <old-path>{allowListArgument}" );
    }

    private static string FormatEntry( StringInventory.Entry entry ) =>
        string.Create( CultureInfo.InvariantCulture, $"{entry.File}:{entry.Line}:{entry.Column}\t{entry.Type}\t{InventoryBaseline.Escape( entry.Text )}" );

    // --file answers a reviewer's question about one file, or moves its rows, instead of writing the report.
    private static int? Lookup( string root, CommandArguments options )
    {
        if ( options.Optional( I18nOptions.File ) is not { } file )
        {
            return null;
        }

        if ( options.Optional( I18nOptions.MovedFrom ) is { } movedFrom )
        {
            return InventoryLookup.MoveRows( root, file, movedFrom, options.Require( I18nOptions.AllowList ), Console.Out );
        }

        return InventoryLookup.List( root, file, options.Optional( I18nOptions.AllowList ), Console.Out );
    }

    public static int Subset( CommandArguments options )
    {
        var index = uint.Parse( options.Optional( I18nOptions.FaceIndex ) ?? "0", CultureInfo.InvariantCulture );
        var text = File.ReadAllText( options.Require( I18nOptions.Text ) );
        var subset = FontSubset.Create( options.Require( I18nOptions.Font ), index, text );
        using var output = new FileStream( options.Require( CliOptions.Output ), FileMode.CreateNew );
        output.Write( subset );
        Console.WriteLine( $"Subset: {subset.Length} bytes, face {index}." );

        return 0;
    }
}
