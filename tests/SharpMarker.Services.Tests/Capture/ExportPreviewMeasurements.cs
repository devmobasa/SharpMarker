using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

/// <summary>
/// The steps of a 4K canvas export, blank and busy: the render, its PNG encode, the review's preview as the rendered pixels and as decoding
/// the PNG build it, the full decode a direct export keeps, the owner's decode of the preview when the review shows, and the whole preparation
/// the worker runs for a direct export and for a review. Each step is timed on its own after a full collection, with the managed bytes it
/// allocates and the resident memory it adds at its peak; the figures are medians of warmed runs, for the record.
/// </summary>
public sealed class ExportPreviewMeasurements( ITestOutputHelper output )
{
    private const int Warmups = 5;

    private const int Runs = 15;

    private const double KiB = 1024;

    private const string RenderMethod = "Bitmap";

    private const string LoadAverage = "/proc/loadavg";

    private const string ClearRefs = "/proc/self/clear_refs";

    /// <summary>What <see cref="ClearRefs"/> takes to reset the peak resident size to the current one.</summary>
    private const string ResetPeakResident = "5";

    private const string Status = "/proc/self/status";

    private const string PeakResident = "VmHWM:";

    private const string Resident = "VmRSS:";

    private static readonly FixedWorkerNotice Caption = new( WorkerNoticeId.ReviewCanvasNative );

    [Fact]
    [Trait( "Category", "Measurement" )]
    public async Task AFourKExportReadsAsItsRenderEncodeAndPreviewSteps( )
    {
        output.WriteLine( $"processors {Environment.ProcessorCount}; load {File.ReadAllText( LoadAverage ).Trim( )}" );

        foreach ( var export in new[] { ExportPreviewScenes.BlankFourK( ), ExportPreviewScenes.BusyFourK( ) } )
        {
            await MeasureAsync( export );
        }
    }

    private async Task MeasureAsync( ExportPreviewScene export )
    {
        var samples = new Dictionary<string, List<double>>( );
        var sizes = "";
        for ( var run = 0; run < Warmups + Runs; run++ )
        {
            var steps = await StepsAsync( export );

            sizes = $"PNG {steps.Png.Length / KiB:F0} KiB, preview {steps.Preview.Length / KiB:F0} KiB";
            if ( run < Warmups )
            {
                continue;
            }

            foreach ( var (name, step) in steps.Measured )
            {
                Add( samples, name + " ms", step.Milliseconds );
                Add( samples, name + " peak RSS MiB", step.PeakMiB );
                Add( samples, name + " managed MiB", step.ManagedMiB );
            }
        }

        output.WriteLine( $"{export.Name}: {sizes}" );
        foreach ( var (name, values) in samples )
        {
            output.WriteLine( Summary( export.Name, name, values ) );
        }
    }

    /// <summary>One run of every step, in the order the export and the review take them.</summary>
    private static async Task<Steps> StepsAsync( ExportPreviewScene export )
    {
        // render, encode and the preview from the pixels, as the export now builds it
        var render = Step( ( ) => Render( export ) );
        var drawn = FromPixels( render.Value );
        var png = drawn.Encode.Value;

        // the preview from a decode of the PNG, as main built it for every export, and the decode alone, as a direct export keeps it
        var decodePreview = Step( ( ) => ExportPixels.Prepare( png, Caption ) );
        var preview = decodePreview.Value.Preview;
        var directDecode = Step( ( ) => ExportPixels.Delivery( png, Caption ) );

        // the owner's decode of the preview when the review shows
        var ownerDecode = Step( ( ) => SKBitmap.Decode( preview.Span ) );
        ownerDecode.Value.Dispose( );

        // the whole preparation of each command
        var direct = await PrepareAsync( export, preview: false );
        var review = await PrepareAsync( export, preview: true );

        return new( png, preview,
        [
            ("render", render.Figures), ("encode", drawn.Encode.Figures), ("pixel preview", drawn.Preview.Figures),
            ("decode preview", decodePreview.Figures), ("direct decode", directDecode.Figures), ("owner decode", ownerDecode.Figures),
            ("direct prepare", direct), ("review prepare", review)
        ] );
    }

    /// <summary>
    /// One whole preparation as the worker runs it, timed as a step: it completes before it returns, since an export of the canvas alone
    /// awaits nothing.
    /// </summary>
    private static async Task<Figures> PrepareAsync( ExportPreviewScene export, bool preview )
    {
        var prepare = Step( ( ) => export.PrepareAsync( TestContext.Current.CancellationToken, preview ) );
        Assert.True( prepare.Value.IsCompleted );
        await prepare.Value;

        return prepare.Figures;
    }

    /// <summary>The steps that read the rendered pixels, which are released once they end, also when one of them fails.</summary>
    private static PixelSteps FromPixels( SKBitmap rendered )
    {
        using var bitmap = rendered;
        var encode = Step( ( ) => Encode( bitmap ) );
        bitmap.SetImmutable( );
        var preview = Step( ( ) => ExportPixels.Prepare( encode.Value, bitmap, Caption ) );

        return new( encode, preview );
    }

    /// <summary>A step's duration, the managed bytes it allocates and the resident memory it adds at its peak, after a full collection.</summary>
    private static Measured<T> Step<T>( Func<T> step )
    {
        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        GC.Collect( );
        File.WriteAllText( ClearRefs, ResetPeakResident );

        var resident = StatusKiB( Resident );
        var allocated = GC.GetTotalAllocatedBytes( precise: true );
        var started = Stopwatch.GetTimestamp( );
        var value = step( );
        var milliseconds = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
        var managed = GC.GetTotalAllocatedBytes( precise: true ) - allocated;
        var peak = StatusKiB( PeakResident ) - resident;

        return new( new( milliseconds, peak / KiB, managed / KiB / KiB ), value );
    }

    /// <summary>The export's pixels before they are encoded, from the renderer's own step.</summary>
    private static SKBitmap Render( ExportPreviewScene export )
    {
        var method = typeof( DocumentRaster ).GetMethod( RenderMethod, BindingFlags.NonPublic | BindingFlags.Static );
        if ( method is null )
        {
            throw new MissingMethodException( nameof( DocumentRaster ), RenderMethod );
        }

        using var text = new SkiaTextLayoutEngine( );
        Func<AssetId, ReadOnlyMemory<byte>?> assets = export.Read;
        Func<AssetId, AssetInfo?> metadata = export.Info;
        object?[] arguments = [export.Scene, export.Backdrop, export.ExportedViewport, export.Width, export.Height, assets, metadata, text, true,
            CancellationToken.None, null, null, null, null, null, null];

        var bitmap = method.Invoke( null, arguments ) as SKBitmap;
        if ( bitmap is null )
        {
            throw new InvalidOperationException( "The renderer returned no pixels." );
        }

        return bitmap;
    }

    private static byte[] Encode( SKBitmap bitmap )
    {
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return encoded.ToArray( );
    }

    private static long StatusKiB( string field )
    {
        foreach ( var line in File.ReadLines( Status ) )
        {
            if ( line.StartsWith( field, StringComparison.Ordinal ) )
            {
                return long.Parse( line[field.Length..].Trim( ).Split( ' ' )[0], CultureInfo.InvariantCulture );
            }
        }

        throw new InvalidOperationException( field + " is missing from " + Status );
    }

    private static void Add( Dictionary<string, List<double>> samples, string name, double value )
    {
        if ( !samples.TryGetValue( name, out var values ) )
        {
            values = [];
            samples[name] = values;
        }

        values.Add( value );
    }

    /// <summary>The median, quartiles and range of one figure, and its samples on a line of their own for runs that are pooled later.</summary>
    private static string Summary( string export, string name, List<double> values )
    {
        var sorted = values
            .Order( )
            .ToArray( );

        var spread = $"quartiles {Quantile( sorted, .25 ):F2}-{Quantile( sorted, .75 ):F2}  range {sorted[0]:F2}-{sorted[^1]:F2}  n {sorted.Length}";
        var raw = string.Join( ' ', values.Select( value => value.ToString( "F2", CultureInfo.InvariantCulture ) ) );

        return $"{export,-15} {name,-30} median {Quantile( sorted, .5 ),8:F2}  {spread}\nraw|{export}|{name}|{raw}";
    }

    private static double Quantile( double[] sorted, double fraction ) => sorted[( int ) Math.Round( (sorted.Length - 1) * fraction )];

    private sealed record Figures( double Milliseconds, double PeakMiB, double ManagedMiB );

    private sealed record Measured<T>( Figures Figures, T Value );

    private sealed record PixelSteps( Measured<byte[]> Encode, Measured<ReviewImage> Preview );

    private sealed record Steps( byte[] Png, ReadOnlyMemory<byte> Preview, IReadOnlyList<(string Name, Figures Figures)> Measured );
}
