using System.Collections.Immutable;
using CsCheck;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Rendering.Painters;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

public sealed class LiveHaloAndFontFallbackTests
{
    private const int LivePressurePoints = 80;

    private const string DumpName = "live-pressure-halo";

    private static readonly Func<bool> Aliased = ( ) => false;

    private enum PressureStepKind
    {
        Grows, TailMoves, FewerPoints, AnotherStroke, HaloToggled, GroundChanged, NoInk
    }

    private readonly record struct PressureStep( PressureStepKind Kind, int Amount );

    [Fact]
    public void PressureOutlineBytesMatchSnapshotChargeAcrossSegmentShapes( )
    {
        using var outline = new PressureOutline( );

        using var emptySnapshot = outline.Snapshot( );

        Assert.True( outline.IsEmpty );
        Assert.Equal( PressureInk.Charge( emptySnapshot ), outline.Bytes );

        TaperedSegment[] segments =
        [
            new( new( 10, 10 ), new( 10, 10 ), 5, 5 ),
            new( new( 10, 10 ), new( 30, 10 ), 5, 8 ),
            new( new( 30, 10 ), new( 32, 10 ), 8, 3 ),
            new( new( 80, 40 ), new( 120, 60 ), 6, 4 ),
            new( new( 120, 60 ), new( 125, 60 ), 4, 0 )
        ];

        foreach ( var segment in segments )
        {
            outline.Add( segment );
            using var snapshot = outline.Snapshot( );

            Assert.Equal( PressureInk.Charge( snapshot ), outline.Bytes );
        }

        Assert.False( outline.IsEmpty );
    }

    [Theory]
    [InlineData( StrokeHalo.Off, 12f, 1 )]
    [InlineData( StrokeHalo.On, 12f, 1 )]
    [InlineData( StrokeHalo.On, 40f, 12 )]
    [InlineData( StrokeHalo.Auto, 24f, 8 )]
    public void PressureBoundsMatchGrownHaloOutlineBounds( StrokeHalo halo, float width, int count )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text ) { Colors = InkColors.For( ColorProfile.Normal, halo ) };
        var points = BuildWavePoints( count );
        var pressures = BuildWavePressures( count );
        var stroke = PressurePaintingTests.Stroke( ) with
        {
            Points = points,
            Pressure = pressures,
            Style = PressurePaintingTests.Stroke( ).Style with { Width = width }
        };

        using var outline = PressureInk.Build( PressureInk.Visual( stroke ) );
        var actual = painter.PressureBounds( stroke, outline );
        var expected = outline.Bounds;
        if ( halo != StrokeHalo.Off )
        {
            using var grown = PressureInk.Build( PressureInk.Visual( stroke ), ShapePainter.HaloReach( stroke.Style ) );
            expected = SKRect.Union( outline.Bounds, grown.Bounds );
        }

        Assert.Equal( expected.Left, actual.Left, 3 );
        Assert.Equal( expected.Top, actual.Top, 3 );
        Assert.Equal( expected.Right, actual.Right, 3 );
        Assert.Equal( expected.Bottom, actual.Bottom, 3 );
    }

    [Fact]
    public void LivePressureAutoHaloSkipsGrownOutlineAndPreservesCommittedHaloCache( )
    {
        var asset = new AssetId( new string( 'a', 64 ) );
        var imageBytes = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, y ) => y % 30 < 15 ? SKColors.Black : SKColors.White );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text, id => id == asset ? imageBytes : null )
        {
            Colors = InkColors.For( ColorProfile.Normal, StrokeHalo.Auto )
        };

        var background = new ImageBackground( asset ) { Frame = new( 0, 0, 400, 300 ) };
        var backdrop = Backdrop.Of( BoardLook.Transparent, background );
        var viewport = new Viewport( new( 400, 300 ) );
        painter.PaintOver( backdrop, viewport );

        var committed = PressurePaintingTests.Stroke( ) with
        {
            Points = [new( 20, 40 ), new( 180, 40 ), new( 340, 40 )],
            Pressure = [.5f, 1f, .5f],
            Style = PressurePaintingTests.Stroke( ).Style with { Width = 12 }
        };

        var livePrototype = PressurePaintingTests.Stroke( ) with
        {
            Placement = new( new( 20, 120 ), 0 ),
            Points = [],
            Pressure = null,
            Style = PressurePaintingTests.Stroke( ).Style with { Width = 12 }
        };

        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        painter.Paint( canvas, committed );

        var committedHaloBefore = painter.PressureHaloPath( committed );
        Assert.NotNull( committedHaloBefore );

        var points = BuildWavePoints( 60 );
        var pressures = BuildWavePressures( 60 );
        for ( var count = 2; count <= points.Length; count++ )
        {
            var visual = PressureTailTests.Visual( livePrototype, points[..count], pressures[..count] );
            painter.PaintInk( canvas, visual );
        }

        // Committed path (1) + live pressure ink outline (1) + live auto stretches (1); no unused grown halo outline.
        Assert.Equal( 3, painter.PathUsage.Entries );
        Assert.Same( committedHaloBefore, painter.PressureHaloPath( committed ) );

        painter.EndFrame( inkVisible: false );
        Assert.Equal( 1, painter.PathUsage.Entries );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void SingleDotLivePressureAutoHaloMatchesFreshComposer( bool faintBackground )
    {
        var asset = new AssetId( new string( 'b', 64 ) );
        var fill = faintBackground ? SKColors.Black : SKColors.Yellow;
        var imageBytes = ScenePngBuilder.Image( 200, 200, PngColor.Rgba, ( _, _ ) => fill );
        Func<AssetId, ReadOnlyMemory<byte>?> assets = id => id == asset ? imageBytes : null;
        Func<InkColors> colors = ( ) => InkColors.For( ColorProfile.Normal, StrokeHalo.Auto );
        var backdrop = Backdrop.Of( BoardLook.Transparent, new ImageBackground( asset ) { Frame = new( 0, 0, 200, 200 ) } );
        var prototype = PressurePaintingTests.Stroke( ) with
        {
            Placement = new( new( 100, 100 ), 0 ),
            Points = [],
            Pressure = null,
            Style = PressurePaintingTests.Stroke( ).Style with { Width = 24 }
        };

        var dot = new InkVisual( prototype, null, [new( 0, 0 )] ) { TailPressure = [0.75f] };
        var frame = ComposerTests.Frame( [], PressurePaintingTests.LiveNode( dot ) with { Bounds = new( 0, 0, 200, 200 ) }, backdrop: backdrop );
        var viewport = new Viewport( new( 200, 200 ) );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, assets: assets, colors: colors );
        using var actual = new SKBitmap( 200, 200, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        composer.Render( actual, frame, viewport );

        using var fresh = new FrameComposer( text, assets: assets, colors: colors );
        fresh.Render( expected, frame, viewport, forceFull: true );

        Assert.Equal( expected.Bytes, actual.Bytes );
        Assert.Equal( faintBackground, actual.GetPixel( 100, 111 ) != fill );
    }

    [Fact]
    public void GeneratedLivePressureHaloSequencesMatchFreshComposer( )
    {
        Gen
            .Select( Gen.Enum<PressureStepKind>( ), Gen.Int[1, 20], ( kind, amount ) => new PressureStep( kind, amount ) )
            .Array[5, 18]
            .Sample( ExerciseLivePressureHalo, iter: 25 );
    }

    [Fact]
    public void DistinctHanziStringsUnderOneLanguageResolveFallbackOnce( )
    {
        var han = File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "InterfaceLanguages", "NotoSansCJKsc-Catalogue.otf" ) );
        using var engine = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: han );
        var style = new TextStyle( "sans-serif", 16 );
        string[] chineseStrings = ["新建页面", "关闭画布", "撤销", "重做", "骨直令", "直令骨", "令骨直"];

        foreach ( var text in chineseStrings )
        {
            var layout = engine.Layout( text, style, null, "zh-Hans" );
            Assert.True( layout.Size.Width > 0 );
        }

        Assert.Equal( 1, engine.FallbackMatches );

        foreach ( var text in chineseStrings )
        {
            var layout = engine.Layout( text, style, null, "ja" );
            Assert.True( layout.Size.Width > 0 );
        }

        Assert.Equal( 2, engine.FallbackMatches );

        foreach ( var text in chineseStrings )
        {
            var layout = engine.Layout( text, style, null );
            Assert.True( layout.Size.Width > 0 );
        }

        Assert.Equal( 3, engine.FallbackMatches );
    }

    [Fact]
    public void ScriptFallbackCacheMatchesFreshEngineAcrossLanguagesAndCommonGlyphs( )
    {
        var liberation = File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "ExportBaseline", "LiberationSans-Regular.ttf" ) );
        using var cached = new SkiaTextLayoutEngine( liberation );
        var style = new TextStyle( "Sans", 20 );

        (string Text, string? Language)[] cases =
        [
            ("骨直令", "zh-Hans"),
            ("页面设置", "zh-Hans"),
            ("保存画布", "zh-Hans"),
            ("骨直令", "ja"),
            ("画面保存", "ja"),
            ("☐", null),
            ("☑", null),
            ("☐ ☑", null),
            ("页面 ☐ 保存", "zh-Hans"),
            ("hello 123", "zh-Hans")
        ];

        foreach ( var (text, language) in cases )
        {
            var actual = cached.Layout( text, style, null, language );
            using var fresh = new SkiaTextLayoutEngine( liberation );
            var expected = fresh.Layout( text, style, null, language );

            AssertSameLayout( expected, actual );
        }

        var matchesBeforeRepeat = cached.FallbackMatches;

        // Re-running distinct Hanzi strings under the same language reuses the script fallback face without new MatchCharacter calls.
        var extraHan = cached.Layout( "关闭撤销重做", style, null, "zh-Hans" );
        using ( var fresh = new SkiaTextLayoutEngine( liberation ) )
        {
            AssertSameLayout( fresh.Layout( "关闭撤销重做", style, null, "zh-Hans" ), extraHan );
        }

        Assert.Equal( matchesBeforeRepeat, cached.FallbackMatches );
    }

    [Fact]
    public void GeneratedMultilingualLayoutsMatchFreshEngine( )
    {
        string[] samples = ["骨直令", "页面", "保存", "关闭", "☐", "☑", "hello", "hello 页面 ☐", "אבג", "سلام"];
        string?[] languages = [null, "zh-Hans", "ja", "en"];
        int[] weights = [400, 700];
        var han = File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "InterfaceLanguages", "NotoSansCJKsc-Catalogue.otf" ) );

        Gen
            .Select( Gen.Int[0, samples.Length - 1], Gen.Int[0, languages.Length - 1], Gen.Int[0, weights.Length - 1], Gen.Bool,
                ( textIndex, languageIndex, weightIndex, italic ) => (samples[textIndex], languages[languageIndex], weights[weightIndex], italic) )
            .Array[6, 20]
            .Sample( items =>
            {
                using var cached = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: han );
                foreach ( var (text, language, weight, italic) in items )
                {
                    var style = new TextStyle( "sans-serif", 16, Weight: weight, Italic: italic );
                    var actual = cached.Layout( text, style, null, language );
                    using var fresh = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: han );
                    var expected = fresh.Layout( text, style, null, language );

                    AssertSameLayout( expected, actual );
                }
            }, iter: 20 );
    }

    private static void AssertSameLayout( TextLayout expected, TextLayout actual )
    {
        Assert.Equal( expected.Size, actual.Size );
        Assert.Equal( expected.Lines.Length, actual.Lines.Length );

        for ( var index = 0; index < expected.Lines.Length; index++ )
        {
            var left = expected.Lines[index];
            var right = actual.Lines[index];

            Assert.Equal( left.Text, right.Text );
            Assert.Equal( left.Offset, right.Offset );
            Assert.Equal( left.Baseline, right.Baseline );
            Assert.Equal( left.Top, right.Top );
            Assert.Equal( left.Height, right.Height );
            Assert.Equal( left.RightToLeft, right.RightToLeft );
            Assert.Equal( left.Carets.AsEnumerable( ), right.Carets.AsEnumerable( ) );
            Assert.Equal( left.AlternateCarets.AsEnumerable( ), right.AlternateCarets.AsEnumerable( ) );
            Assert.Equal( left.Spans.AsEnumerable( ), right.Spans.AsEnumerable( ) );
        }
    }

    private static void ExerciseLivePressureHalo( PressureStep[] steps )
    {
        var scene = new LivePressureScene( );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, assets: scene.Asset, antialiasing: Aliased, colors: ( ) => scene.Colors );
        using var actual = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        var viewport = new Viewport( new( 400, 300 ) );

        composer.Render( actual, scene.Frame( ), viewport );

        foreach ( var step in steps )
        {
            scene.Apply( step );
            var frame = scene.Frame( );
            composer.Render( actual, frame, viewport );

            using var freshText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
            using var fresh = new FrameComposer( freshText, assets: scene.Asset, antialiasing: Aliased, colors: ( ) => scene.Colors );
            fresh.Render( expected, frame, viewport, forceFull: true );

            // Live pressure ink fills an aliased winding union directly; exact pixel equality holds across full and damaged frames.
            FramePixels.AssertSame( expected, actual, $"Live pressure halo after {step} (halo={scene.Halo})", DumpName );
        }
    }

    private static ImmutableArray<Point2> BuildWavePoints( int count )
    {
        var builder = ImmutableArray.CreateBuilder<Point2>( count );
        for ( var index = 0; index < count; index++ )
        {
            builder.Add( new( index * 4.5f, 35 * MathF.Sin( index / 5f ) ) );
        }

        return builder.MoveToImmutable( );
    }

    private static ImmutableArray<float> BuildWavePressures( int count )
    {
        var builder = ImmutableArray.CreateBuilder<float>( count );
        for ( var index = 0; index < count; index++ )
        {
            builder.Add( 0.25f + 0.75f * (index % 7) / 6f );
        }

        return builder.MoveToImmutable( );
    }

    private sealed class LivePressureScene
    {
        private static readonly AssetId HorizontalStripes = new( new string( '1', 64 ) );

        private static readonly AssetId VerticalStripes = new( new string( '2', 64 ) );

        private readonly Dictionary<AssetId, byte[]> _images = new( )
        {
            [HorizontalStripes] = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, y ) => y % 28 < 14 ? SKColors.Black : SKColors.White ),
            [VerticalStripes] = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, _ ) => x % 36 < 18 ? SKColors.Black : SKColors.White )
        };

        private readonly StrokeShape _committed = PressurePaintingTests.Stroke( ) with
        {
            Points = [new( 30, 50 ), new( 190, 55 ), new( 350, 45 )],
            Pressure = [.4f, .9f, .5f],
            Style = PressurePaintingTests.Stroke( ).Style with { Width = 14 }
        };

        private ImmutableArray<Point2> _points = BuildWavePoints( LivePressurePoints );

        private ImmutableArray<float> _pressures = BuildWavePressures( LivePressurePoints );

        private StrokeShape _prototype = PressurePaintingTests.Stroke( ) with
        {
            Placement = new( new( 25, 160 ), 0 ),
            Points = [],
            Pressure = null,
            Style = PressurePaintingTests.Stroke( ).Style with { Width = 14 }
        };

        private int _count = 2;

        private bool _showLive = true;

        private int _groundMode;

        internal StrokeHalo Halo { get; private set; } = StrokeHalo.Auto;

        internal InkColors Colors => InkColors.For( ColorProfile.Normal, Halo );

        internal ReadOnlyMemory<byte>? Asset( AssetId id ) => _images.TryGetValue( id, out var bytes ) ? bytes : null;

        internal void Apply( PressureStep step )
        {
            switch ( step.Kind )
            {
                case PressureStepKind.Grows:
                    _showLive = true;
                    _count = Math.Min( _count + step.Amount, LivePressurePoints );

                    break;
                case PressureStepKind.TailMoves:
                    _showLive = true;
                    var end = _points[_count - 1];
                    _points = _points.SetItem( _count - 1, new( end.X, end.Y + step.Amount - 10 ) );
                    _pressures = _pressures.SetItem( _count - 1, 0.2f + step.Amount % 8 * 0.1f );

                    break;
                case PressureStepKind.FewerPoints:
                    _showLive = true;
                    _count = Math.Max( 1, _count - step.Amount );

                    break;
                case PressureStepKind.AnotherStroke:
                    _showLive = true;
                    var opacity = step.Amount % 2 == 0 ? 1f : 0.45f;
                    var width = 10 + step.Amount % 10;
                    _prototype = _prototype with { Id = ShapeId.New( ), Style = _prototype.Style with { Width = width, Opacity = opacity } };
                    _count = Math.Clamp( step.Amount, 1, LivePressurePoints );

                    break;
                case PressureStepKind.HaloToggled:
                    Halo = ( StrokeHalo ) ((( int ) Halo + step.Amount) % 3);

                    break;
                case PressureStepKind.GroundChanged:
                    _groundMode = (_groundMode + step.Amount) % 4;

                    break;
                case PressureStepKind.NoInk:
                    _showLive = false;

                    break;
            }
        }

        internal ImmutableArray<DisplayNode> Frame( )
        {
            DisplayNode? liveNode = null;
            if ( _showLive )
            {
                var visual = PressureTailTests.Visual( _prototype, _points[.._count], _pressures[.._count] );
                liveNode = PressurePaintingTests.LiveNode( visual ) with { Bounds = new( 0, 0, 400, 300 ) };
            }

            return _groundMode switch
            {
                0 => ComposerTests.Frame( [_committed], liveNode, background: new ImageBackground( HorizontalStripes ) { Frame = new( 0, 0, 400, 300 ) } ),
                1 => ComposerTests.Frame( [_committed], liveNode, background: new ImageBackground( VerticalStripes ) { Frame = new( 0, 0, 400, 300 ) } ),
                2 => ComposerTests.Frame( [_committed], liveNode, board: new( 20, 20, 20 ) ),
                _ => ComposerTests.Frame( [_committed], liveNode, board: new( 240, 240, 240 ) )
            };
        }
    }
}
