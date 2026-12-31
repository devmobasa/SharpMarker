using System.Collections.Immutable;
using System.Security.Cryptography;
using CsCheck;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

/// <summary>
/// A reused frame rasterizer keeps its painter, decoded background and target bitmap across frames. Random sequences of backdrop changes,
/// background pictures, animated strokes, shapes and redactions must produce the exact pixels a fresh <see cref="DocumentRaster.RenderPixels"/>
/// call makes for every frame.
/// </summary>
public sealed class DocumentFrameRasterizerTests
{
    private const int BytesPerPixel = 4;

    private const int ImageWidth = 240;

    private const int ImageHeight = 160;

    private static readonly byte[] PictureAPng = ScenePngBuilder.Image( ImageWidth, ImageHeight, PngColor.Rgb,
        ( x, y ) => new SKColor( ( byte ) (x * 3 + y), ( byte ) (x ^ y), ( byte ) (200 - y) ) );

    private static readonly byte[] PictureBPng = ScenePngBuilder.Image( ImageWidth, ImageHeight, PngColor.Rgb,
        ( x, y ) => new SKColor( ( byte ) (40 + y), ( byte ) (x * 2), ( byte ) ((x + y * 3) & 0xff) ) );

    private static readonly AssetId PictureA = new( Convert.ToHexStringLower( SHA256.HashData( PictureAPng ) ) );

    private static readonly AssetId PictureB = new( Convert.ToHexStringLower( SHA256.HashData( PictureBPng ) ) );

    private static readonly ImmutableDictionary<AssetId, AssetInfo> Metadata = ImmutableDictionary<AssetId, AssetInfo>
        .Empty.Add( PictureA, new( PictureA, "image/png", ImageWidth, ImageHeight, PictureAPng.Length ) )
        .Add( PictureB, new( PictureB, "image/png", ImageWidth, ImageHeight, PictureBPng.Length ) );

    private enum Change
    {
        Backdrop, GrowStroke, ShrinkStroke, GrowPressureStroke, ShrinkPressureStroke, AppendStroke, DropAppendedStroke, MoveBox, ToggleImage,
        CycleRedaction, MoveRedaction, SwitchView
    }

    private readonly record struct Step( Change Change, int Value );

    [Theory]
    [InlineData( 1f, false, ColorProfile.Normal, StrokeHalo.Off )]
    [InlineData( 0.5f, false, ColorProfile.Normal, StrokeHalo.Off )]
    [InlineData( 1.25f, true, ColorProfile.Normal, StrokeHalo.Off )]
    [InlineData( 1f, false, ColorProfile.Print, StrokeHalo.Auto )]
    public void GeneratedFrameSequencesMatchFreshRenderPixelsOnEveryFrame( float scale, bool antialiasing, ColorProfile profile, StrokeHalo halo )
    {
        Gen
            .Select( Gen.Enum<Change>( ), Gen.Int[0, 30], ( change, value ) => new Step( change, value ) )
            .Array[4, 14]
            .Sample( steps => Exercise( steps, scale, antialiasing, InkColors.For( profile, halo ) ), iter: 20 );
    }

    [Fact]
    public void DisposedRasterizerRefusesFurtherFramesAndHonoursCancellation( )
    {
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );
        using var cancelled = DocumentRaster.CreateFrameRasterizer( Assets, id => Metadata.GetValueOrDefault( id ), stop: stop.Token );
        var scene = Scene.Create( "Cancelled" );
        var view = new Viewport( new( 80, 60 ) );
        var buffer = new byte[80 * 60 * BytesPerPixel];

        Assert.Throws<OperationCanceledException>( ( ) => cancelled.RenderTo( scene, Backdrop.Live, view, 80, 60, 1, buffer ) );

        var rasterizer = DocumentRaster.CreateFrameRasterizer( Assets, id => Metadata.GetValueOrDefault( id ),
            stop: TestContext.Current.CancellationToken );
        rasterizer.Dispose( );

        Assert.Throws<ObjectDisposedException>( ( ) => rasterizer.RenderTo( scene, Backdrop.Live, view, 80, 60, 1, buffer ) );
        Assert.Throws<ObjectDisposedException>( ( ) => rasterizer.RenderPixels( scene, Backdrop.Live, view, 80, 60, 1 ) );
    }

    private static void Exercise( Step[] steps, float scale, bool antialiasing, InkColors colors )
    {
        var font = ComposerTests.Font( );
        var token = TestContext.Current.CancellationToken;
        using var rasterizer = DocumentRaster.CreateFrameRasterizer( Assets, id => Metadata.GetValueOrDefault( id ), primaryFont: font,
            antialiasing: antialiasing, stop: token, colors: colors );

        var sequence = new Sequence( );
        foreach ( var step in steps )
        {
            sequence.Apply( step );
            var (scene, backdrop, view) = sequence.Current( );
            var raw = TargetPixelSize.For( view.Size, scale );
            var width = raw.Width - raw.Width % 2;
            var height = raw.Height - raw.Height % 2;
            var actual = new byte[width * height * BytesPerPixel];

            rasterizer.RenderTo( scene, backdrop, view, width, height, scale, actual );

            var expected = DocumentRaster.RenderPixels( scene, backdrop, view, width, height, scale, Assets,
                id => Metadata.GetValueOrDefault( id ), primaryFont: font, antialiasing: antialiasing, stop: token, colors: colors );

            AssertMatchingRows( expected, actual, width, height, $"Frame mismatch at scale {scale} after {step}" );
        }
    }

    private static void AssertMatchingRows( RasterPixels expected, byte[] actual, int width, int height, string message )
    {
        var rowBytes = width * BytesPerPixel;
        for ( var row = 0; row < height; row++ )
        {
            var expectedRow = expected.Bgra.Span.Slice( row * expected.Width * BytesPerPixel, rowBytes );
            var actualRow = actual.AsSpan( row * rowBytes, rowBytes );
            Assert.True( expectedRow.SequenceEqual( actualRow ), $"{message} on row {row}" );
        }
    }

    private static ReadOnlyMemory<byte>? Assets( AssetId id )
    {
        if ( id == PictureA )
        {
            return PictureAPng;
        }

        if ( id == PictureB )
        {
            return PictureBPng;
        }

        return null;
    }

    private sealed class Sequence
    {
        private static readonly ImmutableArray<Point2> FullStroke =
        [
            .. Enumerable
                .Range( 0, 24 )
                .Select( i => new Point2( 20 + i * 8, 50 + MathF.Sin( i * 0.45f ) * 30 ) )
        ];

        private static readonly ImmutableArray<Point2> FullPressureStroke =
        [
            .. Enumerable
                .Range( 0, 20 )
                .Select( i => new Point2( 18 + i * 9, 105 + MathF.Cos( i * 0.4f ) * 22 ) )
        ];

        private static readonly ImmutableArray<float> FullPressure =
        [
            .. Enumerable
                .Range( 0, 20 )
                .Select( i => 0.25f + 0.75f * MathF.Abs( MathF.Sin( i * 0.35f ) ) )
        ];

        private readonly ShapeId _strokeId = ShapeId.New( );

        private readonly ShapeId _pressureId = ShapeId.New( );

        private readonly ShapeId _boxId = ShapeId.New( );

        private readonly ShapeId _imageId = ShapeId.New( );

        private readonly ShapeId _redactionId = ShapeId.New( );

        private readonly Style _strokeStyle = ToolSettings
            .Create( )
            .StyleFor( Tool.Pen ) with
        {
            Stroke = new( 220, 45, 35 ),
            Width = 5
        };

        private readonly Style _pressureStyle = ToolSettings
            .Create( )
            .StyleFor( Tool.Pen ) with
        {
            Stroke = new( 30, 140, 75 ),
            Width = 7
        };

        private readonly Style _boxStyle = ToolSettings
            .Create( )
            .StyleFor( Tool.Rectangle ) with
        {
            Stroke = new( 35, 90, 210 ),
            Fill = new( 35, 90, 210, 180 )
        };

        private readonly Style _imageStyle = ToolSettings
            .Create( )
            .StyleFor( Tool.Image );

        private readonly Style _redactionStyle = ToolSettings
            .Create( )
            .StyleFor( Tool.Redaction );

        private readonly List<Shape> _appended = [];

        private int _backdropKind;

        private int _strokePoints = 4;

        private int _pressurePoints = 4;

        private Point2 _boxOrigin = new( 40, 35 );

        private bool _showImage = true;

        private bool _useSecondImage;

        private RedactionMode? _redactionMode = RedactionMode.Blur;

        private Point2 _redactionOrigin = new( 70, 40 );

        private bool _alternateView;

        private ImageShape _imageShape;

        private RectangleShape _boxShape;

        private StrokeShape _strokeShape;

        private StrokeShape _pressureShape;

        private RedactionShape? _redactionShape;

        internal Sequence( )
        {
            _imageShape = BuildImage( );
            _boxShape = BuildBox( );
            _strokeShape = BuildStroke( );
            _pressureShape = BuildPressureStroke( );
            _redactionShape = BuildRedaction( );
        }

        internal void Apply( Step step )
        {
            switch ( step.Change )
            {
                case Change.Backdrop:
                    _backdropKind = step.Value % 4;

                    break;
                case Change.GrowStroke:
                    _strokePoints = Math.Min( FullStroke.Length, _strokePoints + 1 + step.Value % 6 );
                    _strokeShape = BuildStroke( );

                    break;
                case Change.ShrinkStroke:
                    _strokePoints = Math.Max( 2, _strokePoints - (1 + step.Value % 5) );
                    _strokeShape = BuildStroke( );

                    break;
                case Change.GrowPressureStroke:
                    _pressurePoints = Math.Min( FullPressureStroke.Length, _pressurePoints + 1 + step.Value % 5 );
                    _pressureShape = BuildPressureStroke( );

                    break;
                case Change.ShrinkPressureStroke:
                    _pressurePoints = Math.Max( 2, _pressurePoints - (1 + step.Value % 4) );
                    _pressureShape = BuildPressureStroke( );

                    break;
                case Change.AppendStroke:
                    if ( _appended.Count < 6 )
                    {
                        _appended.Add( BuildAppendedStroke( step.Value ) );
                    }

                    break;
                case Change.DropAppendedStroke:
                    if ( _appended.Count > 0 )
                    {
                        _appended.RemoveAt( _appended.Count - 1 );
                    }

                    break;
                case Change.MoveBox:
                    _boxOrigin = new( 15 + step.Value * 4, 20 + step.Value % 10 * 6 );
                    _boxShape = BuildBox( );

                    break;
                case Change.ToggleImage:
                    _showImage = step.Value % 3 != 0;
                    _useSecondImage = step.Value % 2 == 1;
                    _imageShape = BuildImage( );

                    break;
                case Change.CycleRedaction:
                    _redactionMode = (step.Value % 5) switch
                    {
                        0 => null,
                        1 => RedactionMode.Blur,
                        2 => RedactionMode.Pixelate,
                        3 => RedactionMode.Secure,
                        _ => RedactionMode.BlackOut
                    };

                    _redactionShape = BuildRedaction( );

                    break;
                case Change.MoveRedaction:
                    _redactionOrigin = new( 25 + step.Value * 3, 25 + step.Value % 8 * 7 );
                    _redactionShape = BuildRedaction( );

                    break;
                case Change.SwitchView:
                    _alternateView = !_alternateView;

                    break;
            }
        }

        internal (Scene Scene, Backdrop Backdrop, Viewport View) Current( )
        {
            var view = _alternateView ? new Viewport( new( 201, 141 ) ) { Zoom = 1.15f, Pan = new( -8, -5 ) } : new Viewport( new( 240, 160 ) );
            var baseScene = Scene.Create( "Replay" );
            Background background = _backdropKind switch
            {
                2 => new ImageBackground( PictureA ) { Frame = new( 0, 0, ImageWidth, ImageHeight ) },
                3 => new ImageBackground( PictureB ) { Frame = new( 0, 0, ImageWidth, ImageHeight ) },
                _ => baseScene.Background
            };

            var backdrop = _backdropKind switch
            {
                0 => Backdrop.Live,
                1 => Backdrop.Of( BoardLook.Solid( new( 242, 245, 238 ) ), background ),
                _ => Backdrop.Of( BoardLook.Solid( new( 250, 248, 242 ) ), background )
            };

            var shapes = ImmutableArray.CreateBuilder<Shape>( );
            if ( _showImage )
            {
                shapes.Add( _imageShape );
            }

            shapes.Add( _boxShape );
            shapes.Add( _strokeShape );
            if ( _redactionShape is { } redaction )
            {
                shapes.Add( redaction );
            }

            foreach ( var appended in _appended )
            {
                shapes.Add( appended );
            }

            shapes.Add( _pressureShape );
            var scene = baseScene with { Background = background, Shapes = shapes.ToImmutable( ) };

            return (scene, backdrop, view);
        }

        private ImageShape BuildImage( ) => new( )
        {
            Id = _imageId,
            Asset = _useSecondImage ? PictureB : PictureA,
            Placement = new( new( 30, 25 ), 0 ),
            Size = new( 80, 60 ),
            Style = _imageStyle
        };

        private RectangleShape BuildBox( ) => new( )
        {
            Id = _boxId,
            Placement = new( _boxOrigin, 0 ),
            Size = new( 64, 48 ),
            Style = _boxStyle
        };

        private StrokeShape BuildStroke( ) => new( )
        {
            Id = _strokeId,
            Placement = default,
            Style = _strokeStyle,
            Points = [.. FullStroke.Take( _strokePoints )],
            Kind = StrokeKind.Pen
        };

        private StrokeShape BuildPressureStroke( ) => new( )
        {
            Id = _pressureId,
            Placement = default,
            Style = _pressureStyle,
            Points = [.. FullPressureStroke.Take( _pressurePoints )],
            Pressure = [.. FullPressure.Take( _pressurePoints )],
            Kind = StrokeKind.Pen
        };

        private StrokeShape BuildAppendedStroke( int value )
        {
            var y = 25 + value % 10 * 11;
            var points = ImmutableArray.Create( new Point2( 20 + value * 2, y ), new Point2( 95 + value * 2, y + 18 ), new Point2( 165, y - 6 ) );

            return new( )
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = value % 2 == 0 ? _pressureStyle : _strokeStyle,
                Points = points,
                Pressure = value % 2 == 0 ? [0.35f, 0.9f, 0.5f] : null,
                Kind = StrokeKind.Pen
            };
        }

        private RedactionShape? BuildRedaction( ) => _redactionMode is { } mode
            ? new RedactionShape
            {
                Id = _redactionId,
                Placement = new( _redactionOrigin, 0 ),
                Style = _redactionStyle,
                Area = new( RedactionAreaKind.Rectangle, new( 72, 46 ) ),
                Mode = mode
            }
            : null;
    }
}
