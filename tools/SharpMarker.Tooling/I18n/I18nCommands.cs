using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SharpMarker.Tooling;

/// <summary>Offline inventory and font preparation; neither command starts an application.</summary>
public static class I18nCommands
{
    public static int Inventory( CommandArguments options )
    {
        var root = options.Optional( CliOptions.Root ) ?? Environment.CurrentDirectory;
        if ( Lookup( root, options ) is { } answer )
        {
            return answer;
        }

        var report = StringInventory.Scan( root, options.Optional( I18nOptions.AllowList ) );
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

        var failed = options.Optional( I18nOptions.Baseline ) is { } baseline
            ? InventoryBaseline.HasChanges( report, baseline )
            : report.HasUnreviewed;

        return options.Has( I18nOptions.Check ) && failed ? 1 : 0;
    }

    // --explain and --file answer a reviewer's question about one row or one file instead of writing the report.
    private static int? Lookup( string root, CommandArguments options )
    {
        var allowList = options.Optional( I18nOptions.AllowList );
        if ( options.Optional( I18nOptions.Explain ) is { } key )
        {
            return InventoryLookup.Explain( root, key, allowList, Console.Out );
        }

        if ( options.Optional( I18nOptions.File ) is not { } file )
        {
            return null;
        }

        if ( options.Optional( I18nOptions.MovedFrom ) is { } movedFrom )
        {
            return InventoryLookup.Rekey( root, file, movedFrom, options.Require( I18nOptions.AllowList ), Console.Out );
        }

        return InventoryLookup.List( root, file, allowList, Console.Out );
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
