using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Spikes;

if ( args.Length > 1 && args[0] == "--frame-budgets" )
{
    return FrameBudgets.Verify( args[1] );
}

if ( args.Contains( "--contracts" ) )
{
    RenderingContracts.Verify( args.FirstOrDefault( arg => arg != "--contracts" ) ??
                               "tests/SharpMarker.TestSupport/Fixtures/ExportBaseline/LiberationSans-Regular.ttf" );

    InteractionContracts.Verify( );
    SessionPersistenceContracts.Verify( );
    await ConfigurationContracts.Verify( );
}

if ( args.Length > 0 && args[0] is "--render-bench" or "--render-view-bench" )
{
    var measurements = RenderingContracts.Measure( args[1], args[0] == "--render-view-bench" );
    Console.WriteLine( JsonSerializer.Serialize( measurements, ResultJsonContext.Default.RenderMeasurementArray ) );

    return 0;
}

if ( args.Length > 0 && args[0] == "--raster" )
{
    var raster = RasterSpike.Render( args[1], int.Parse( args[2] ), int.Parse( args[3] ),
        double.Parse( args[4], System.Globalization.CultureInfo.InvariantCulture ), args[5] );

    Console.WriteLine( JsonSerializer.Serialize( raster, ResultJsonContext.Default.RasterResult ) );

    return 0;
}

if ( args.Length > 0 && args[0] == "--pixel" )
{
    using var image = SkiaSharp.SKBitmap.Decode( args[1] );
    Console.WriteLine( (( uint ) image.GetPixel( int.Parse( args[2] ), int.Parse( args[3] ) )).ToString( System.Globalization.CultureInfo.InvariantCulture ) );

    return 0;
}

if ( args.Length > 0 && args[0] == "--image-error" )
{
    Console.WriteLine( RasterSpike
        .Error( args[1], args[2] )
        .ToString( System.Globalization.CultureInfo.InvariantCulture ) );

    return 0;
}

var font = args.FirstOrDefault( arg => arg != "--contracts" ) ?? "tests/SharpMarker.TestSupport/Fixtures/ExportBaseline/LiberationSans-Regular.ttf";
using var text = new TextSpike( font );
var result = new SpikeResults( ImmutableSpike.Run( ), DisplaySpike.Run( ), JsonSpike.Run( ), text.Run( ), RedactionSpike.Run( ) );
Console.WriteLine( JsonSerializer.Serialize( result, ResultJsonContext.Default.SpikeResults ) );

// Correctness runs in CI; host-specific performance limits remain measured Phase 0 evidence.
return args.Contains( "--contracts" ) ? 0 :
    result.Immutable.Passed && result.Display.Passed && result.Json.Passed && result.Text.Passed && result.Redaction.Passed ? 0 : 2;

internal sealed record SpikeResults( ImmutableResult Immutable, DisplayResult Display, JsonResult Json, TextResult Text, RedactionResult Redaction );

[JsonSerializable( typeof( SpikeResults ) )]
[JsonSerializable( typeof( RasterResult ) )]
[JsonSerializable( typeof( RenderMeasurement[] ) )]
[JsonSourceGenerationOptions( WriteIndented = true )]
internal partial class ResultJsonContext : JsonSerializerContext;
