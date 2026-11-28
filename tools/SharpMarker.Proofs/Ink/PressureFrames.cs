using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Proofs.Ink;

/// <summary>Offline before/after images of the growing and committed pressure-frame workload, independent of its timing gate.</summary>
internal static class PressureFrames
{
    internal static readonly Proof Proof = new( "ink", "pressure-frames",
        "Capture pressure frames or compare --candidate PATH with --reference PATH.", [], [ReferenceOption, CandidateOption, CaseOption], [], Run );

    private const string ReferenceOption = "--reference";

    private const string CandidateOption = "--candidate";

    private const string CaseOption = "--case";

    private const string FontFixture = "tests/SharpMarker.TestSupport/Fixtures/ExportBaseline/LiberationSans-Regular.ttf";

    private const int Width = 2304;

    private const int Height = 1296;

    private const int StrokePoints = 2000;

    private const int FrameCount = 45;

    private const int BlockPoints = 32;

    private const float PenWidth = 8;

    private const string ImageName = "frame";

    private static readonly AssetId BackgroundAsset = new( new string( 'd', 64 ) );

    private sealed class Clock : TimeProvider
    {
        public override long GetTimestamp( ) => 0;

        public override DateTimeOffset GetUtcNow( ) => DateTimeOffset.UnixEpoch;
    }

    private static Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        if ( options.PathOption( CandidateOption ) is { } candidate )
        {
            return Task.FromResult( CompareExisting( options, candidate, cancellation ) );
        }

        var font = File.ReadAllBytes( Path.Combine( options.Root, FontFixture ) );
        var cases = new JsonArray( );
        foreach ( var scale in new[] { 2f, 5f / 3f } )
        {
            foreach ( var committed in new[] { false, true } )
            {
                foreach ( var halo in new[] { StrokeHalo.Off, StrokeHalo.On, StrokeHalo.Auto } )
                {
                    if ( options.Arguments.Optional( CaseOption ) is { } selected && selected != CaseName( scale, committed, halo ) )
                    {
                        continue;
                    }

                    cases.Add( Capture( options, font, scale, committed, halo, cancellation ) );
                }
            }
        }

        if ( cases.Count == 0 )
        {
            throw new ArgumentException( "No pressure-frame cases matched --case." );
        }

        return Task.FromResult( new JsonObject { ["owned_compositor"] = false, ["frames_per_case"] = FrameCount, ["cases"] = cases } );
    }

    private static JsonObject Capture( ProofOptions options, byte[] font, float scale, bool committed, StrokeHalo halo, CancellationToken cancellation )
    {
        using var text = new SkiaTextLayoutEngine( font );
        using var backgroundPixels = BackgroundPixels( );
        using var backgroundData = backgroundPixels.Encode( SKEncodedImageFormat.Png, 100 );
        var backgroundBytes = backgroundData.ToArray( );
        using var composer = new FrameComposer( text, _ => backgroundBytes, colors: ( ) => InkColors.For( ColorProfile.Normal, halo ) );
        var info = new SKImageInfo( ( int ) MathF.Round( Width * scale ), ( int ) MathF.Round( Height * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        using var target = new SKBitmap( info );
        var app = new InteractionController( new AppConfig( ), new Clock( ), text, new( Width, Height ) );
        var prototype = Prototype( );
        var stroke = prototype with { Points = Points( StrokePoints ), Pressure = Fractions( StrokePoints ) };
        var underneath = prototype with
        {
            Id = ShapeId.New( ),
            Kind = StrokeKind.Highlighter,
            Points = [new( 0, 0 ), new( 1680, 440 )],
            Style = prototype.Style with { Width = 1, Stroke = new( 255, 0, 0 ) }
        };

        Background background = new TransparentBackground( );
        if ( halo == StrokeHalo.Auto )
        {
            background = new ImageBackground( BackgroundAsset ) { Frame = new( 0, 0, Width, Height ) };
        }

        var name = CaseName( scale, committed, halo );
        var directory = Path.Combine( options.Output, name );
        Directory.CreateDirectory( directory );
        var reference = options.PathOption( ReferenceOption );
        var maximum = 0;
        var differing = 0L;
        var frames = new JsonArray( );
        for ( var index = 0; index < FrameCount; index++ )
        {
            cancellation.ThrowIfCancellationRequested( );
            app.Tell( "Pressure frame " + index );
            var frame = Frame( app.Build( ), background, committed ? [underneath with { Placement = new( new( 280 + index % 2, 280 ), 0 ) }, stroke] : [] );
            if ( !committed )
            {
                var points = Points( StrokePoints + index );
                var ink = Visual( prototype, points, Fractions( points.Length ) );
                frame = frame.Add( new( new( NodeLayer.Live, "pressure-ink", 0 ), new( 280, 280, 1980, 720 ), NodeSpace.World, ink ) );
            }

            composer.Render( target, frame, app.State.Viewport, scale );
            var filename = $"{ImageName}-{index:D2}.png";
            var path = Path.Combine( directory, filename );
            Png.Save( target, path );
            if ( reference is not null )
            {
                var details = index == FrameCount - 1 ? directory : null;
                var difference = Compare( Path.Combine( reference, name, filename ), path, details );
                maximum = Math.Max( maximum, difference.Maximum );
                differing += difference.Pixels;
                frames.Add( new JsonObject { ["frame"] = index, ["max_channel_difference"] = difference.Maximum, ["differing_pixels"] = difference.Pixels } );
            }
        }

        Console.WriteLine( $"{name}: {FrameCount} frames, max channel difference={maximum}, differing pixels={differing}" );

        var facts = new JsonObject
        {
            ["case"] = name,
            ["compared"] = reference is not null,
            ["max_channel_difference"] = maximum,
            ["differing_pixels"] = differing,
            ["frames"] = frames
        };

        File.WriteAllText( Path.Combine( directory, "comparison.json" ), facts.ToJsonString( ) );

        return facts;
    }

    private static string CaseName( float scale, bool committed, StrokeHalo halo )
    {
        return FormattableString.Invariant( $"scale-{scale:F6}-committed-{committed}-halo-{halo}" );
    }

    private static JsonObject CompareExisting( ProofOptions options, string candidate, CancellationToken cancellation )
    {
        var reference = options.PathOption( ReferenceOption );
        if ( reference is null )
        {
            throw new ArgumentException( "Comparing captured images requires --reference." );
        }

        var cases = new JsonArray( );
        foreach ( var directory in Directory.EnumerateDirectories( candidate ).Order( StringComparer.Ordinal ) )
        {
            var name = Path.GetFileName( directory );
            var output = Path.Combine( options.Output, name );
            Directory.CreateDirectory( output );
            var maximum = 0;
            var pixels = 0L;
            for ( var index = 0; index < FrameCount; index++ )
            {
                cancellation.ThrowIfCancellationRequested( );
                var filename = $"{ImageName}-{index:D2}.png";
                var details = index == FrameCount - 1 ? output : null;
                var difference = Compare( Path.Combine( reference, name, filename ), Path.Combine( directory, filename ), details );
                maximum = Math.Max( maximum, difference.Maximum );
                pixels += difference.Pixels;
            }

            cases.Add( new JsonObject { ["case"] = name, ["max_channel_difference"] = maximum, ["differing_pixels"] = pixels } );
            Console.WriteLine( $"{name}: {FrameCount} frames, max channel difference={maximum}, differing pixels={pixels}" );
        }

        if ( cases.Count == 0 )
        {
            throw new ArgumentException( "The candidate contains no pressure-frame captures." );
        }

        return new JsonObject { ["frames_per_case"] = FrameCount, ["cases"] = cases };
    }

    private static (int Maximum, long Pixels) Compare( string reference, string actual, string? details )
    {
        using var before = Png.Load( reference );
        using var after = Png.Load( actual );
        Proof.Require( before.Info == after.Info, "Pressure frame image dimensions or format changed." );
        var a = before.GetPixelSpan( );
        var b = after.GetPixelSpan( );
        var maximum = 0;
        var worst = 0;
        var pixels = 0L;
        for ( var offset = 0; offset < a.Length; offset += 4 )
        {
            var difference = 0;
            for ( var channel = 0; channel < 4; channel++ )
            {
                difference = Math.Max( difference, Math.Abs( a[offset + channel] - b[offset + channel] ) );
            }

            if ( difference > maximum )
            {
                maximum = difference;
                worst = offset;
            }

            if ( difference > 0 )
            {
                pixels++;
            }
        }

        if ( details is not null && maximum > 0 )
        {
            SaveDetails( before, after, worst, details );
        }

        return (maximum, pixels);
    }

    private static void SaveDetails( SKBitmap before, SKBitmap after, int worst, string directory )
    {
        const int radius = 24;
        var y = worst / before.RowBytes;
        var x = worst % before.RowBytes / 4;
        var bounds = new SKRectI( Math.Max( 0, x - radius ), Math.Max( 0, y - radius ),
            Math.Min( before.Width, x + radius ), Math.Min( before.Height, y + radius ) );
        using var first = Png.Crop( before, bounds );
        using var second = Png.Crop( after, bounds );
        SaveDetail( first, Path.Combine( directory, "before-detail.png" ) );
        SaveDetail( second, Path.Combine( directory, "after-detail.png" ) );
        Png.SaveDifference( first, second, Path.Combine( directory, "difference-detail.png" ) );
    }

    private static void SaveDetail( SKBitmap pixels, string path )
    {
        const int magnification = 8;
        using var matte = new SKBitmap( pixels.Width * magnification, pixels.Height * magnification );
        using var canvas = new SKCanvas( matte );
        using var image = SKImage.FromBitmap( pixels );
        canvas.Clear( SKColors.LightGray );
        canvas.DrawImage( image, new SKRect( 0, 0, matte.Width, matte.Height ), new SKSamplingOptions( SKFilterMode.Nearest ) );
        Png.Save( matte, path );
    }

    private static SKBitmap BackgroundPixels( )
    {
        var pixels = new SKBitmap( Width * 2, Height * 2, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( pixels );
        using var paint = new SKPaint( ) { Color = SKColors.Black };
        canvas.Clear( SKColors.White );
        const int stripePeriod = 128;
        const int stripeHeight = 64;
        for ( var y = 0; y < pixels.Height; y += stripePeriod )
        {
            canvas.DrawRect( 0, y, pixels.Width, stripeHeight, paint );
        }

        return pixels;
    }

    private static StrokeShape Prototype( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Points = [],
        Kind = StrokeKind.Pen,
        Style = ToolSettings.Create( ).StyleFor( Tool.Pen ) with
        {
            Width = PenWidth,
            Stroke = new( 0, 0, 0 ),
            Cap = LineCap.Round,
            Join = LineJoin.Round
        }
    };

    private static ImmutableArray<DisplayNode> Frame( ImmutableArray<DisplayNode> built, Background background, ImmutableArray<Shape> shapes )
    {
        var nodes = shapes
            .Select( shape => new DisplayNode( new( NodeLayer.Document, "shape", 0, shape.Id ), default, NodeSpace.World, shape ) )
            .ToImmutableArray( );

        ImmutableArray<DisplayNode> frame =
        [
            new( new( NodeLayer.Background, "scene", 0 ), new( 0, 0, 400, 300 ), NodeSpace.Screen, Backdrop.Of( BoardLook.Transparent, background ) ),
            new( new( NodeLayer.Document, "document", 0 ), default, NodeSpace.World, new DocumentVisual( nodes, null ) )
        ];

        return frame.AddRange( built.Where( node => node.Key.Layer > NodeLayer.Document ) );
    }

    private static InkVisual Visual( StrokeShape prototype, ImmutableArray<Point2> points, ImmutableArray<float> fractions )
    {
        var sealedCount = (points.Length - 1) / BlockPoints * BlockPoints;
        InkBlock? blocks = null;
        for ( var first = 0; first < sealedCount; first += BlockPoints )
        {
            blocks = new( points.Slice( first, BlockPoints ), blocks ) { Pressure = fractions.Slice( first, BlockPoints ) };
        }

        return new( prototype, blocks, points[sealedCount..] ) { TailPressure = fractions[sealedCount..] };
    }

    private static ImmutableArray<Point2> Points( int count ) => [.. Enumerable.Range( 0, count ).Select( PointAt )];

    private static Point2 PointAt( int index ) => new( 300 + index * .8f, 500 + 200 * MathF.Sin( index / 20f ) );

    private static ImmutableArray<float> Fractions( int count ) =>
        [.. Enumerable.Range( 0, count ).Select( index => .25f + .75f * (1 + MathF.Sin( index / 15f )) / 2 )];
}
