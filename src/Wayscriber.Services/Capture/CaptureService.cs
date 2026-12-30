using System.Text.Json;
using Wayscriber.Domain;
using Wayscriber.Interaction.Capture;
using Wayscriber.Interaction.Operations;
using Wayscriber.Services.Processes;
using InteractionTokens = global::Wayscriber.Interaction.Names;

namespace Wayscriber.Services.Capture;

/// <param name="Png">The portal's screenshot, when it took one.</param>
/// <param name="Pixels">Native pixels from direct capture, encoded by the caller once the overlay is back.</param>
public sealed record CaptureResult( byte[]? Png, WorkerNotice? Failure, bool Canceled = false, Rect2? Region = null, RasterPixels? Pixels = null )
{
    public string? App { get; init; }

    public string? Window { get; init; }

    public bool Success => (Png is { Length: > 0 } || Pixels is not null) && Failure is null;
}

/// <summary>
/// Captures the full output or the active window exactly with direct capture; window rectangles stay in logical compositor coordinates.
/// Compositor IPC locates the active window, and the read is cut from the overlay's output, or stitched across outputs. A region is picked
/// in the overlay over a frozen frame and cropped from it, so it never comes here unless the portal is to choose it instead.
/// </summary>
/// <param name="drawings">Draws the overlay's drawing over every output read; without it, the outputs stay as they were read.</param>
public sealed class CaptureService( IProcessRunner? runner = null, string hyprctl = "hyprctl", string swaymsg = "swaymsg", IDesktopCapture? direct = null,
    AnnotatedDesktopCapture? drawings = null, TimeProvider? time = null )
{
    /// <summary>How long one direct read may take.</summary>
    private static readonly TimeSpan DirectBudget = TimeSpan.FromSeconds( 1.5 );

    /// <summary>The most memory a region across outputs may hold while it is stitched.</summary>
    private const long StitchLimit = 1L << 30;

    private const long WindowPixelLimit = 64L * 1024 * 1024;

    private const string ActiveWindow = "activewindow";

    private readonly IProcessRunner _runner = runner ?? new ProcessRunner( );

    /// <param name="others">
    /// The other outputs, in the order the compositor announced them, for a window that reaches into them; for a picture of all monitors,
    /// the other monitors taking part.
    /// </param>
    public async Task<CaptureResult> CaptureAsync( CaptureGeometry output, string area, CancellationToken stop, IReadOnlyList<CaptureGeometry>? others = null )
    {
        if ( direct is not { Available: true } )
        {
            return new( null, WorkerNoticeId.DirectCaptureUnavailable );
        }

        // Only the portal chooses a region outside the overlay's picker.
        if ( area == InteractionTokens.TokenNames.Region )
        {
            return new( null, WorkerNoticeId.RegionUsesOverlayPicker );
        }

        Rect2? rectangle = null;
        CaptureWindow? window = null;
        if ( area == InteractionTokens.TokenNames.Monitors )
        {
            rectangle = MonitorsArea( output, others ?? [] );
        }

        if ( area == LocalNames.Window )
        {
            window = await LocateWindowAsync( stop )
                .ConfigureAwait( false );

            if ( window is null )
            {
                return new( null, WorkerNoticeId.ActiveWindowNotLocated );
            }

            rectangle = window.Bounds;
        }

        var captured = await DirectAsync( direct, output, others ?? [], rectangle, stop, drawings )
            .ConfigureAwait( false );

        if ( captured is null )
        {
            return new( null, WorkerNoticeId.ScreenCaptureInexact );
        }

        return captured with { App = window?.App, Window = window?.Title };
    }

    /// <summary>
    /// Every monitor taking part as one area of the desktop layout, in logical pixels: the overlay's output and, for a picture of all
    /// monitors, the others taking part, which the caller passes as <paramref name="others"/>.
    /// </summary>
    private static Rect2 MonitorsArea( CaptureGeometry output, IReadOnlyList<CaptureGeometry> others ) =>
        others.Aggregate( LogicalArea( output ), ( area, other ) => area.Union( LogicalArea( other ) ) );

    private static Rect2 LogicalArea( CaptureGeometry output ) => new( output.X, output.Y, output.X + output.LogicalWidth, output.Y + output.LogicalHeight );

    /// <summary>
    /// The direct read of this output, whole or cut to a region. A region reaching into other outputs reads each of them too, after this
    /// one, and is stitched at this output's scale; this output wins an overlap, then the earlier announced. Drawings are laid over the
    /// outputs only once all of them are read. Null when a read fails or is not exact, retaining a diagnostic when the read supplied one
    /// without pixels.
    /// </summary>
    internal static async Task<CaptureResult?> DirectAsync( IDesktopCapture capture, CaptureGeometry output, IReadOnlyList<CaptureGeometry> others,
        Rect2? rectangle, CancellationToken stop, AnnotatedDesktopCapture? drawings = null )
    {
        var read = await capture
            .CaptureAsync( DirectBudget, stop )
            .ConfigureAwait( false );

        if ( read.Pixels is not { } pixels || !Exact( read, output ) )
        {
            return Refused( read );
        }

        var crossing = Crossing( output, others, rectangle, pixels );
        var scale = ( double ) pixels.Width / Math.Max( 1, output.LogicalWidth );
        if ( rectangle is { } region && crossing.Count > 0 && WorkingSet( region, scale, pixels, crossing ) > StitchLimit )
        {
            return null;
        }

        var reads = await ReadAllAsync( capture, output, read, crossing, stop )
            .ConfigureAwait( false );

        if ( reads is null )
        {
            return null;
        }

        if ( drawings is not null )
        {
            await drawings
                .PixelsAcquiredAsync( stop )
                .ConfigureAwait( false );

            for ( var index = 0; index < reads.Count; index++ )
            {
                reads[index] = reads[index] with { Read = drawings.Draw( reads[index].Read, reads[index].Output, stop ) };
            }
        }

        return Assemble( reads, rectangle, scale );
    }

    /// <summary>The other outputs that a region leaving this one reaches into, the one that wins an overlap last; none for any other capture.</summary>
    private static List<CaptureGeometry> Crossing( CaptureGeometry output, IReadOnlyList<CaptureGeometry> others, Rect2? rectangle, RasterPixels pixels )
    {
        if ( rectangle is not { } region || PixelCrop.FromOutputRegion( output, region, pixels.Width, pixels.Height ) is not null )
        {
            return [];
        }

        return
        [
            .. others
                .Reverse( )
                .Where( other => Crosses( other, region ) )
        ];
    }

    /// <summary>
    /// Reads the outputs of <paramref name="crossing"/> one after the other, and lists them before <paramref name="own"/>, the read of this
    /// output. Null when one of them fails or is not exact.
    /// </summary>
    private static async Task<List<OutputRead>?> ReadAllAsync( IDesktopCapture capture, CaptureGeometry output, DirectCaptureResult own,
        IReadOnlyList<CaptureGeometry> crossing, CancellationToken stop )
    {
        var reads = new List<OutputRead>( );
        foreach ( var other in crossing )
        {
            if ( string.IsNullOrEmpty( other.Name ) )
            {
                return null;
            }

            var read = await capture
                .CaptureAsync( DirectBudget, stop, other.Name )
                .ConfigureAwait( false );

            if ( read.Pixels is null || !Exact( read, other ) )
            {
                return null;
            }

            reads.Add( new( other, read ) );
        }

        reads.Add( new( output, own ) );

        return reads;
    }

    /// <summary>The picture of the outputs in <paramref name="reads"/>, this output last: all of it, or the region cut or stitched from them.</summary>
    private static CaptureResult? Assemble( List<OutputRead> reads, Rect2? rectangle, double scale )
    {
        var (output, read) = reads[^1];
        if ( read.Pixels is not { } pixels )
        {
            return Refused( read );
        }

        if ( rectangle is not { } region )
        {
            return new( null, null, Pixels: pixels );
        }

        if ( CapturePixels.Crop( pixels, output, region ) is { } cropped )
        {
            return new( null, null, Region: region, Pixels: cropped );
        }

        var sources = new List<(CaptureGeometry, RasterPixels)>( );
        foreach ( var part in reads )
        {
            if ( part.Read.Pixels is not { } partPixels )
            {
                return null;
            }

            sources.Add( (part.Output, partPixels) );
        }

        return CapturePixels.Stitch( region, scale, sources ) is { } stitched ? new( null, null, Region: region, Pixels: stitched ) : null;
    }

    /// <summary>The reason a read gave for having no pixels; null when it gave none, or its pixels are not exact.</summary>
    private static CaptureResult? Refused( DirectCaptureResult read ) =>
        read is { Pixels: null, Failure: { } failure } ? new( null, failure ) : null;

    /// <summary>
    /// The most bytes a stitch holds at once, checked before any other output is read: every source and the result, the larger of two
    /// copies that never overlap, a source's while it is drawn and the result's as it is returned, and the shared memory the capture keeps
    /// for its next read, as large as the largest source. Sizes come from the outputs' geometry, which a verified read must match; doubles
    /// cannot overflow.
    /// </summary>
    private static double WorkingSet( Rect2 region, double scale, RasterPixels own, IReadOnlyList<CaptureGeometry> others )
    {
        double[] sources =
            [4d * own.Width * own.Height, .. others.Select( other => 4d * Math.Max( 0, other.NativeWidth ) * Math.Max( 0, other.NativeHeight ) )];

        var result = 4d * Math.Ceiling( region.Width * scale ) * Math.Ceiling( region.Height * scale );

        return sources.Sum( ) + result + Math.Max( sources.Max( ), result ) + sources.Max( );
    }

    /// <summary>
    /// A verified read of the output as the window was located on it: an output that moved or changed scale meanwhile would put its pixels
    /// in the wrong place.
    /// </summary>
    private static bool Exact( DirectCaptureResult read, CaptureGeometry expected ) => read.Verified && (read.Output is null || read.Output == expected);

    private static bool Crosses( CaptureGeometry output, Rect2 region ) => region.Left < output.X + output.LogicalWidth &&
                                                                           region.Right > output.X &&
                                                                           region.Top < output.Y + output.LogicalHeight &&
                                                                           region.Bottom > output.Y;

    private async Task<CaptureWindow?> LocateWindowAsync( CancellationToken stop )
    {
        var hyprland = !string.IsNullOrEmpty( Environment.GetEnvironmentVariable( EnvironmentNames.HYPRLANDINSTANCESIGNATURE ) );
        var sway = !string.IsNullOrEmpty( Environment.GetEnvironmentVariable( EnvironmentNames.SWAYSOCK ) );
        if ( !hyprland && !sway )
        {
            return null;
        }

        var json = hyprland
            ? await AskHyprlandWindowAsync( stop )
                .ConfigureAwait( false )
            : await RunWindowQueryAsync( swaymsg, [CliOptions.T, ProtocolNames.GetTree, CliOptions.R], stop )
                .ConfigureAwait( false );

        if ( json is null )
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse( json );

            return ReadWindow( document.RootElement, hyprland );
        }
        catch ( JsonException )
        {
            return null;
        }
    }

    private Task<string?> AskHyprlandWindowAsync( CancellationToken stop )
    {
        if ( runner is not null || time is null || hyprctl != "hyprctl" )
        {
            return RunWindowQueryAsync( hyprctl, [ActiveWindow, CliOptions.J], stop );
        }

        return HyprlandRequests.AskJsonAsync( ActiveWindow, time,
            token => RunWindowQueryAsync( hyprctl, [ActiveWindow, CliOptions.J], token ), stop );
    }

    private async Task<string?> RunWindowQueryAsync( string executable, string[] arguments, CancellationToken stop )
    {
        var result = await _runner
            .RunAsync( executable, arguments, new( TimeSpan.FromSeconds( 2 ), 256 * 1024, Lifetime: ChildLifetime.Owned ), cancellationToken: stop )
            .ConfigureAwait( false );

        return result.Success ? result.Text : null;
    }

    internal static Rect2? HyprlandRectangle( JsonElement window ) => WindowGeometry.Hyprland( window, WindowPixelLimit );

    internal static CaptureWindow? ReadWindow( JsonElement window, bool hyprland ) =>
        hyprland ? ReadHyprlandWindow( window ) : ReadSwayWindow( window );

    private static CaptureWindow? ReadHyprlandWindow( JsonElement window )
    {
        var bounds = HyprlandRectangle( window );

        return bounds is { } size ? new( size, WindowText( window, "class" ), WindowText( window, "title" ) ) : null;
    }

    private static CaptureWindow? ReadSwayWindow( JsonElement window )
    {
        if ( window.ValueKind != JsonValueKind.Object )
        {
            return null;
        }

        // A focused node without usable geometry is passed over, and the search goes on into its children.
        if ( window.TryGetProperty( JsonFields.Focused, out var focused ) &&
             focused.ValueKind == JsonValueKind.True &&
             WindowGeometry.Sway( window, WindowPixelLimit ) is { } bounds )
        {
            return new( bounds, WindowText( window, "app_id" ), WindowText( window, "name" ) );
        }

        foreach ( var name in new[] { "nodes", ProtocolNames.FloatingNodes } )
        {
            if ( window.TryGetProperty( name, out var nodes ) && nodes.ValueKind == JsonValueKind.Array )
            {
                foreach ( var node in nodes.EnumerateArray( ) )
                {
                    if ( ReadSwayWindow( node ) is { } found )
                    {
                        return found;
                    }
                }
            }
        }

        return null;
    }

    private static string? WindowText( JsonElement window, string name ) =>
        window.TryGetProperty( name, out var value ) && value.ValueKind == JsonValueKind.String ? value.GetString( ) : null;

    private readonly record struct OutputRead( CaptureGeometry Output, DirectCaptureResult Read );

    internal sealed record CaptureWindow( Rect2 Bounds, string? App, string? Title );
}

file static class LocalNames
{
    internal const string Window = "window";
}
