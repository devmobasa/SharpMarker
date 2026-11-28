using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SkiaSharp;
using DomainPoint = SharpMarker.Domain.Point2;

namespace SharpMarker.Spikes;

internal sealed record RenderMeasurement(
    int Width,
    int Height,
    float Scale,
    string ColorType,
    string Scene,
    string Gesture,
    int Shapes,
    double P50Ms,
    double P95Ms,
    double MaxMs,
    long ManagedBytesPerFrame,
    int DocumentRepaints,
    int FullDamageFrames,
    double MeanDamageFraction )
{
    public int AdaptiveSharpFrames { get; init; }

    public bool? FirstMotionAdaptiveSharp { get; init; }

    public bool? FirstMotionDocumentRepainted { get; init; }

    public int ExposureRefreshes { get; init; }

    public double SettleMs { get; init; }

    public double SettleP95Ms { get; init; }

    public long[] CycleRssKiB { get; init; } = [];

    public double FullRepaintRate { get; init; }

    public int RasterAllocations { get; init; }

    public int Gen0 { get; init; }

    public int Gen2 { get; init; }

    public long RssStartKiB { get; init; }

    public long RssEndKiB { get; init; }
}

internal static class RenderingContracts
{
    internal static void Verify( string font )
    {
        using var text = new Rendering.SkiaTextLayoutEngine( File.ReadAllBytes( font ) );
        using var composer = new Rendering.FrameComposer( text );
        var app = new InteractionController( new AppConfig( ), TimeProvider.System, text, new( 800, 600 ) );
        app.Execute( "enter_rectangle_mode" );
        app.Handle( new PointerButton( 0, new( 250, 250 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 1, new( 350, 300 ), PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 2, new( 350, 300 ), MouseButton.Left, false, Modifiers.None ) );
        using var pixels = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( pixels, app.Build( ), app.State.Viewport );
        if ( pixels.GetPixel( 250, 275 )
                 .Alpha ==
             0 ||
             composer.PathUsage.Entries == 0 ||
             text.Usage.Entries == 0 )
        {
            throw new InvalidOperationException( "Native rendering contract failed." );
        }

        Console.WriteLine( "Native production rendering, HarfBuzz and chrome contract passed." );
    }

    internal static RenderMeasurement[] Measure( string font, bool viewsOnly = false )
    {
        var measurements = new List<RenderMeasurement>( );
        foreach ( var buffer in new[] { (1920, 1080, 1f), (3840, 2160, 5 / 3f), (4608, 2592, 2f) } )
        {
            foreach ( var scene in new[] { "stroke", "text", "image", "frozen", "overlap" } )
            {
                foreach ( var count in new[] { 200, 10_000 } )
                {
                    foreach ( var gesture in viewsOnly
                                 ? ["zoom", "pan", "pan-subpixel", "pan-long"]
                                 : new[] { "grip", "slider", "single-edit", "move", "resize", "style", "zoom", "pan", "ink", "full" } )
                    {
                        var result = Measure( font, buffer, scene, gesture, count );
                        measurements.Add( result );
                        Console.Error.WriteLine( $"{result.Width}x{result.Height}@{result.Scale} {scene}/{gesture}: p95 {result.P95Ms:F2} ms" );
                    }
                }
            }
        }

        return measurements.ToArray( );
    }

    private static Viewport MotionView( Viewport basis, string gesture, int tick, float delta ) => gesture switch
    {
        "zoom" => basis.ZoomAt( 1.03f + delta * 0.025f, new( 300, 300 ) ),
        "pan-long" => basis.PanBy( new( -tick * basis.Size.Width / 48, 0 ) ),
        "pan-subpixel" => basis.PanBy( new( delta * 0.05f + 0.075f, delta + 2 ) ),
        "pan" => basis.PanBy( new( delta + 4, delta + 2 ) ),
        _ => basis
    };

    private static Viewport CycleView( Viewport basis, string gesture, int cycle ) => gesture switch
    {
        "zoom" => basis.ZoomAt( 1.03f + cycle * 0.005f, new( 300, 300 ) ),
        "pan-subpixel" => basis.PanBy( new( cycle * 0.15f + 0.075f, cycle * 0.05f + 0.025f ) ),
        _ => basis.PanBy( new( cycle * 4, cycle * 2 ) )
    };

    private static RenderMeasurement Measure( string font, (int Width, int Height, float Scale) buffer, string scene, string gesture, int count )
    {
        using var text = new Rendering.SkiaTextLayoutEngine( File.ReadAllBytes( font ) );
        using var imagePixels = scene is "image" or "frozen" ? new SKBitmap( buffer.Width, buffer.Height ) : new SKBitmap( 32, 32 );
        imagePixels.Erase( SKColors.CadetBlue );
        using var image = SKImage.FromBitmap( imagePixels );
        using var imageData = image.Encode( );
        var imageBytes = imageData.ToArray( );
        using var composer = new Rendering.FrameComposer( text, _ => imageBytes );
        var size = new Size2( ( float ) buffer.Width / buffer.Scale, ( float ) buffer.Height / buffer.Scale );
        var session = Session.Create( );
        var shapes = Shapes( scene, session, count );
        session = session with
        {
            Document = session.Document with
            {
                Scenes =
                [
                    session.Document.Scenes[0] with
                    {
                        Shapes = shapes,
                        Background = scene == "image"
                            ? new ImageBackground( new( new string( 'a', 64 ) ), ImageFit.Stretch ) { Frame = new( 0, 0, size.Width, size.Height ) }
                            : session.Document.Scenes[0].Background
                    }
                ]
            }
        };

        var app = new InteractionController( new AppConfig( ), TimeProvider.System, text, size, session );
        var basis = new Viewport( size );
        if ( gesture is "zoom" or "pan" or "pan-subpixel" or "pan-long" )
        {
            basis = basis.ZoomAt( gesture == "pan-long" ? 4 : 2, new( size.Width / 2, size.Height / 2 ) );
        }

        if ( scene == "frozen" )
        {
            basis = basis with { Frozen = new( new( new string( 'a', 64 ) ), true ) };
        }

        var baseFrame = app.Build( );
        var documentIndex = baseFrame.IndexOf( baseFrame.Single( node => node.Payload is DocumentVisual ) );
        var document = ( DocumentVisual ) baseFrame[documentIndex].Payload;
        var targets = Enumerable
            .Range( 0, 3 )
            .Select( _ => new SKBitmap( buffer.Width, buffer.Height, SKColorType.Bgra8888, SKAlphaType.Premul ) )
            .ToArray( );

        try
        {
            foreach ( var target in targets )
            {
                composer.Render( target, baseFrame, basis, buffer.Scale );
            }

            Rendering.FrameResult? firstMotion = null;
            if ( gesture is "zoom" or "pan" or "pan-subpixel" or "pan-long" )
            {
                // Record the cold choice as well as the subsequent measured gesture.
                firstMotion = composer.Render( targets[0], baseFrame, MotionView( basis, gesture, 1, 4 ), buffer.Scale, transientView: true );
                composer.Render( targets[0], baseFrame, basis, buffer.Scale );
            }

            var adaptiveFrames = 0;
            var point = StartChromeGesture( app, gesture );
            var ids = new HashSet<ShapeId> { shapes[0].Id };
            var kind = app.State.Kinds.For( shapes[0] );
            var bounds = kind.LocalBounds( shapes[0], app.State.ShapeContext );
            var anchors = new Dictionary<ShapeId, ResizeShapeAnchor>
            {
                [shapes[0].Id] = new( bounds, shapes[0]
                        .Placement.Transform( bounds ), shapes[0]
                        .Placement.Transform( bounds )
                        .Transform( bounds.Center ), shapes[0] is TextShape label ? label.TextStyle.Size : null, ResizeAnchor.TopLeft,
                    new( bounds.Left, bounds.Top ) )
            };

            var ink = LongInk( session );
            var samples = new double[60];
            long bytes = 0;
            var paints = 0;
            var fullDamage = 0;
            double area = 0;
            var exposures = 0;
            var gen0 = GC.CollectionCount( 0 );
            var gen2 = GC.CollectionCount( 2 );
            var rssStart = Process.GetCurrentProcess( )
                               .WorkingSet64 /
                           1024;

            Viewport viewport = basis;
            for ( var i = -12; i < samples.Length; i++ )
            {
                var delta = (i & 1) * 4;
                var before = GC.GetAllocatedBytesForCurrentThread( );
                var started = Stopwatch.GetTimestamp( );
                var frame = MotionFrame( app, baseFrame, documentIndex, document, shapes[0], ids,
                    anchors, bounds, ink, gesture, i + 12, delta,
                    point );

                viewport = MotionView( basis, gesture, i + 12, delta );
                var result = composer.Render( targets[(i + 12) % 3], frame, viewport, buffer.Scale, forceFull: gesture == "full",
                    transientView: gesture is "zoom" or "pan" or "pan-subpixel" or "pan-long" );

                if ( i >= 0 )
                {
                    samples[i] = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;

                    bytes += GC.GetAllocatedBytesForCurrentThread( ) - before;
                    paints += result.DocumentRepainted ? 1 : 0;
                    adaptiveFrames += result.AdaptiveSharp ? 1 : 0;
                    exposures += result.ExposureRegions.IsEmpty ? 0 : 1;
                    var damaged = result.Regions.Sum( box => ( double ) box.Width * box.Height );
                    area += damaged / buffer.Width / buffer.Height;
                    fullDamage += result.Regions.Any( box => box.Width == buffer.Width && box.Height == buffer.Height ) ? 1 : 0;
                }
            }

            var settleStarted = Stopwatch.GetTimestamp( );
            var settled = composer.Render( targets[0], baseFrame, viewport, buffer.Scale );
            var settleMs = Stopwatch.GetElapsedTime( settleStarted ).TotalMilliseconds;

            var fullRepaints = settled.DocumentRegions.Any( box => box.Width == buffer.Width && box.Height == buffer.Height ) ? 1 : 0;
            var settleSamples = new double[10];
            var cycleRss = new long[10];
            settleSamples[0] = settleMs;
            cycleRss[0] = Process.GetCurrentProcess( )
                              .WorkingSet64 /
                          1024;

            for ( var cycle = 1; cycle < settleSamples.Length; cycle++ )
            {
                if ( gesture is "zoom" or "pan" or "pan-subpixel" or "pan-long" )
                {
                    viewport = CycleView( basis, gesture, cycle );
                    composer.Render( targets[cycle % 3], baseFrame, viewport, buffer.Scale, transientView: true );
                }

                settleStarted = Stopwatch.GetTimestamp( );
                settled = composer.Render( targets[cycle % 3], baseFrame, viewport, buffer.Scale );
                settleSamples[cycle] = Stopwatch.GetElapsedTime( settleStarted ).TotalMilliseconds;

                fullRepaints += settled.DocumentRegions.Any( box => box.Width == buffer.Width && box.Height == buffer.Height ) ? 1 : 0;
                cycleRss[cycle] = Process.GetCurrentProcess( )
                                      .WorkingSet64 /
                                  1024;
            }

            Array.Sort( settleSamples );
            Array.Sort( samples );

            return new( buffer.Width, buffer.Height, buffer.Scale, "BGRA8888/Premul", scene, gesture,
                shapes.Length, samples[30], samples[57], samples[^1], bytes / samples.Length, paints,
                fullDamage, area / samples.Length )
            {
                AdaptiveSharpFrames = adaptiveFrames,
                FirstMotionAdaptiveSharp = firstMotion?.AdaptiveSharp,
                FirstMotionDocumentRepainted = firstMotion?.DocumentRepainted,
                ExposureRefreshes = exposures,
                SettleMs = settleMs,
                SettleP95Ms = settleSamples[^1],
                CycleRssKiB = cycleRss,
                FullRepaintRate = fullRepaints / ( double ) settleSamples.Length,
                RasterAllocations = composer.RasterAllocations,
                Gen0 = GC.CollectionCount( 0 ) - gen0,
                Gen2 = GC.CollectionCount( 2 ) - gen2,
                RssStartKiB = rssStart,
                RssEndKiB = Process.GetCurrentProcess( )
                                .WorkingSet64 /
                            1024
            };
        }
        finally
        {
            foreach ( var target in targets )
            {
                composer.ReleaseTarget( target );
                target.Dispose( );
            }
        }
    }

    private static DomainPoint StartChromeGesture( InteractionController app, string gesture )
    {
        if ( gesture is not ("slider" or "grip") )
        {
            return default;
        }

        var node = app
            .Build( )
            .Single( item => item.Key.Owner == (gesture == "slider" ? "toolbar:width" : "toolbar:grip") );

        var point = gesture == "slider" ? new DomainPoint( node.Bounds.Left + 30, node.Bounds.Center.Y ) : node.Bounds.Center;
        app.Handle( new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ) );

        return point;
    }

    private static ImmutableArray<DisplayNode> MotionFrame( InteractionController app, ImmutableArray<DisplayNode> basis, int index, DocumentVisual document,
        Shape first, HashSet<ShapeId> ids, Dictionary<ShapeId, ResizeShapeAnchor> anchors, Rect2 bounds, InkVisual ink, string gesture, int tick, float delta,
        DomainPoint point )
    {
        if ( gesture is "grip" or "slider" )
        {
            app.Handle( new PointerMoved( tick + 1, new( point.X + delta, point.Y + (gesture == "grip" ? delta : 0) ), PointerButtons.Left, Modifiers.None ) );

            return app.Build( );
        }

        ShapePreviewVisual? preview = gesture switch
        {
            "move" => new MoveVisual( ids, new( delta, delta ), null ),
            "style" => new StyleVisual( ids, new( "opacity" ), new PropertyValue.Number( delta == 0 ? 1 : 0.5f ) ),
            "resize" => new ResizeVisual( ids, ResizeMode.SingleShape, ResizeSpace.ShapeLocal, anchors, bounds,
                new( bounds.Left, bounds.Top, bounds.Right + delta, bounds.Bottom + delta ), 1 + delta / bounds.Width, 1 + delta / bounds.Height, new( "se" ),
                default, Modifiers.None ),
            _ => null
        };

        var nodes = gesture == "single-edit"
            ? document.Nodes.SetItem( 0, document.Nodes[0] with { Payload = first with { Style = first.Style with { Opacity = delta == 0 ? 1 : 0.5f } } } )
            : document.Nodes;

        var frame = basis.SetItem( index, basis[index] with { Payload = new DocumentVisual( nodes, preview ) } );
        if ( gesture == "ink" )
        {
            var tail = ink.Tail.AddRange( Enumerable
                .Range( 0, tick )
                .Select( i => new DomainPoint( 600 + i, 300 + MathF.Sin( i * 0.2f ) * 20 ) ) );

            frame = frame.Add( new( new( NodeLayer.Live, "benchmark-ink", 0 ), new( 200, 270, 700, 330 ), NodeSpace.World, ink with { Tail = tail } ) );
        }

        return frame;
    }

    private static InkVisual LongInk( Session session )
    {
        InkBlock? blocks = null;
        for ( var i = 0; i < 128; i++ )
        {
            var points = Enumerable
                .Range( 0, 256 )
                .Select( j => new DomainPoint( 200 + (i * 256 + j) * 400f / 32768, 300 + MathF.Sin( (i * 256 + j) * 0.02f ) * 20 ) )
                .ToImmutableArray( );

            blocks = new( points, blocks );
        }

        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Pen ),
            Points = []
        };

        return new( stroke, blocks, [] );
    }

    private static ImmutableArray<Shape> Shapes( string scene, Session session, int count ) => Enumerable
        .Range( 0, count )
        .Select( i =>
        {
            var id = ShapeId.New( );
            var placement = scene == "overlap"
                ? new Placement( new( 150 + i % 100 * 5, 180 + i / 100 * 2 ), 0 )
                : new Placement( new( 150 + i % 100 * 20, 180 + i / 100 * 14 ), 0 );

            var style = session.Tools.StyleFor( Tool.Pen ) with { Width = 1 };

            return scene switch
            {
                "text" => ( Shape ) new TextShape
                {
                    Id = id,
                    Placement = placement,
                    Style = style,
                    Text = (i % 10).ToString( System.Globalization.CultureInfo.InvariantCulture ),
                    TextStyle = new( "Sans", 8 )
                },
                "image" => new ImageShape
                {
                    Id = id,
                    Placement = placement,
                    Style = style,
                    Asset = new( new string( 'a', 64 ) ),
                    Size = new( 12, 6 )
                },
                _ => new StrokeShape
                {
                    Id = id,
                    Placement = placement,
                    Style = style,
                    Points = [new( 0, 0 ), new( 4, 3 ), new( 8, 0 ), new( 12, 3 )]
                }
            };
        } )
        .ToImmutableArray( );
}
