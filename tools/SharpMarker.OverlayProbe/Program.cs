using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.Services.Persistence;
using SkiaSharp;

namespace SharpMarker.OverlayProbe;

internal static class Program
{
    public static int Main( string[] args )
    {
        if ( args is [LocalNames.Seed, _, _, _, _] )
        {
            var session = ProbeData.Seed( int.Parse( args[2] ), new( int.Parse( args[3] ), int.Parse( args[4] ) ) );
            using var store = new SessionStore( args[1] );
            var prepared = store.Save( session, 0 );
            using var stored = prepared.Value;
            if ( !prepared.Success )
            {
                throw new IOException( "Could not prepare a valid benchmark session: " + prepared.Error );
            }

            return 0;
        }

        if ( Environment.GetEnvironmentVariable( LocalNames.WAYSCRIBEROWNEDPROBE ) != LocalNames.Value1 || args.Length != 3 )
        {
            Console.Error.WriteLine( "Run only in an owned compositor through smproof (tools/SharpMarker.Proofs); " +
                                     "--seed SESSION COUNT WIDTH HEIGHT writes a seeded session." );

            return 2;
        }

        var width = int.Parse( args[0] );
        var height = int.Parse( args[1] );
        var scale = float.Parse( args[2], System.Globalization.CultureInfo.InvariantCulture );
        using var text = new SkiaTextLayoutEngine( );
        var count = int.Parse( Environment.GetEnvironmentVariable( LocalNames.WAYSCRIBERBENCHSHAPES ) ?? "0" );
        var seed = count == 0 ? null : ProbeData.Seed( count, new( width, height ) );
        var controller = new InteractionController( new AppConfig { Overlay = new( ) { DefaultMode = OverlayMode.Whiteboard } }, TimeProvider.System, text,
            new( width, height ), seed );

        using var queue = new OwnerCompletionQueue<string>( _ => { } );

        using var runtime = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance,
            new( Fractional: scale != ( int ) scale ), outputName: "TEST" );

        var commands = Task.Run( ( ) =>
        {
            while ( Console.ReadLine( ) is { } line )
            {
                queue.Post( line );
                if ( line == LocalNames.Quit )
                {
                    break;
                }
            }
        } );

        var stopped = false;
        while ( !stopped && !runtime.ExitRequested )
        {
            runtime.Step( queue, line =>
            {
                if ( line == LocalNames.Quit )
                {
                    stopped = true;

                    return;
                }

                if ( line.StartsWith( "reference ", StringComparison.Ordinal ) || line.StartsWith( "snapshot ", StringComparison.Ordinal ) )
                {
                    if ( line.StartsWith( "reference ", StringComparison.Ordinal ) && controller.State.Scene.Shapes.IsEmpty )
                    {
                        Console.Error.WriteLine( "Pixel proof requires a drawn shape; viewport=" + controller.State.Viewport );

                        throw new InvalidOperationException( "Pixel proof requires a drawn shape." );
                    }

                    var units = ( uint ) MathF.Round( scale * 120, MidpointRounding.AwayFromZero );
                    using var pixels = new SKBitmap( new SKImageInfo( BufferScale.Pixels( width, units ), BufferScale.Pixels( height, units ),
                        SKColorType.Bgra8888, SKAlphaType.Premul ) );

                    using var composer = new FrameComposer( text );
                    composer.Render( pixels, controller.Build( ), controller.State.Viewport, scale, forceFull: true );
                    using var image = SKImage.FromBitmap( pixels );
                    using var data = image.Encode( SKEncodedImageFormat.Png, 100 );
                    var path = line[(line.IndexOf( ' ' ) + 1)..];
                    ProbeData.WriteState( controller, path );
                    using var output = File.Create( path );
                    data.SaveTo( output );
                    Console.WriteLine( $"reference-view {controller.State.Viewport.Zoom:R} {controller.State.Viewport.Pan.X:R} " +
                                       $"{controller.State.Viewport.Pan.Y:R} {controller.IsViewGestureActive}" );

                    Console.WriteLine( LocalNames.ReferenceReady );
                }
            } );
        }

        commands
            .GetAwaiter( )
            .GetResult( );

        return runtime.Failed ? 1 : 0;
    }
}

file static class LocalNames
{
    internal const string Quit = "quit";

    internal const string ReferenceReady = "reference-ready";

    internal const string Seed = "--seed";

    internal const string WAYSCRIBERBENCHSHAPES = "WAYSCRIBER_BENCH_SHAPES";

    internal const string WAYSCRIBEROWNEDPROBE = "WAYSCRIBER_OWNED_PROBE";

    internal const string Value1 = "1";
}
