using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The parts built as the ink being drawn grows (its path and the index of its blocks, the halo sampled along it, pressure ink's outlines and
/// the stretches found faint) under each change of what they were built for: a composer that drew the ink through the change paints it as a
/// fresh composer does. Every frame is repainted in full, so what is compared is what the parts were built from, not how far damage reaches.
/// </summary>
public sealed class LiveInkKeyTests
{
    /// <summary>
    /// Every part under every change but one: the halo along plain ink is sampled for the width the stroke has when it starts, as a stroke
    /// being drawn keeps its width.
    /// </summary>
    public static TheoryData<string, string> Cases( )
    {
        var cases = new TheoryData<string, string>( );
        foreach ( var part in Parts )
        {
            foreach ( var change in Changes )
            {
                if ( part != HaloPart || change != Width )
                {
                    cases.Add( part, change );
                }
            }
        }

        return cases;
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void TheInkBeingDrawnPaintsAsAFreshComposerPaintsItAfterEachChangeOfItsKey( string part, string change )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var scene = new Scene( part );
        using var composer = new FrameComposer( text, scene.Asset, colors: ( ) => scene.Colors );
        using var pixels = ComposerTests.Target( );
        foreach ( var count in new[] { 10, 20, 34 } )
        {
            composer.Render( pixels, scene.Frame( count ), View, forceFull: true );
        }

        var last = scene.Change( change, composer, pixels );
        composer.Render( pixels, last, View, forceFull: true );

        using var expected = ComposerTests.Target( );
        using var fresh = new FrameComposer( text, scene.Asset, colors: ( ) => scene.Colors );
        fresh.Render( expected, last, View, forceFull: true );
        Assert.True( expected.Bytes.AsSpan( ).SequenceEqual( pixels.Bytes ), $"{part} after {change}: {Differing( expected, pixels )} pixels differ" );
    }

    /// <summary>
    /// The freeform polygon's draft ends at the pointer, so a vertex can be added in the frame the pointer moves: the ink no longer passes
    /// where it ended, which is damaged with the rest of it, and not only around its newest segment.
    /// </summary>
    [Fact]
    public void InkWhoseEndMovedAsAPointWasAddedIsRepaintedWhereItWasAndWhereItWent( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var prototype = PressurePaintingTests.Stroke( ) with { Placement = new( new( 50, 150 ), 0 ), Points = [], Pressure = null };

        ImmutableArray<DisplayNode> Frame( params Point2[] points ) =>
            ComposerTests.Frame( [], PressurePaintingTests.LiveNode( new InkVisual( prototype, null, [.. points] ) ) );

        composer.Render( pixels, Frame( new( 0, 0 ), new( 100, 0 ), new( 200, -100 ) ), View );
        var last = Frame( new( 0, 0 ), new( 100, 0 ), new( 200, 100 ), new( 200, 100 ) );
        composer.Render( pixels, last, View );

        using var expected = ComposerTests.Target( );
        using var fresh = new FrameComposer( text );
        fresh.Render( expected, last, View, forceFull: true );
        Assert.True( expected.Bytes.AsSpan( ).SequenceEqual( pixels.Bytes ), $"{Differing( expected, pixels )} pixels differ" );
    }

    private static int Differing( SKBitmap expected, SKBitmap actual )
    {
        var differing = 0;
        for ( var y = 0; y < expected.Height; y++ )
        {
            for ( var x = 0; x < expected.Width; x++ )
            {
                if ( expected.GetPixel( x, y ) != actual.GetPixel( x, y ) )
                {
                    differing++;
                }
            }
        }

        return differing;
    }

    private const string PathPart = nameof( PathPart );

    private const string RegionsPart = nameof( RegionsPart );

    private const string HaloPart = nameof( HaloPart );

    private const string OutlinesPart = nameof( OutlinesPart );

    private const string StretchesPart = nameof( StretchesPart );

    private const string Grows = nameof( Grows );

    private const string AnotherStroke = nameof( AnotherStroke );

    private const string FewerPoints = nameof( FewerPoints );

    private const string InkColour = nameof( InkColour );

    private const string Ground = nameof( Ground );

    private const string Width = nameof( Width );

    private const string NoInk = nameof( NoInk );

    private const string HaloToggled = nameof( HaloToggled );

    private const string NewPixels = nameof( NewPixels );

    private const string EndMoves = nameof( EndMoves );

    private const string EndMovesAndGrows = nameof( EndMovesAndGrows );

    private static readonly string[] Parts = [PathPart, RegionsPart, HaloPart, OutlinesPart, StretchesPart];

    private static readonly string[] Changes =
    [
        Grows, AnotherStroke, FewerPoints, InkColour, Ground, Width, NoInk, HaloToggled, NewPixels, EndMoves, EndMovesAndGrows
    ];

    private const int BlockSize = 32;

    private static readonly Viewport View = new( new( 400, 300 ) );

    private static readonly AssetId FirstPicture = new( new string( 'd', 64 ) );

    private static readonly AssetId SecondPicture = new( new string( 'e', 64 ) );

    /// <summary>
    /// The ink, its colours and what lies beneath it, which a change alters. The path and regions are drawn without a halo over a board, the
    /// halo and stretches are found with auto over striped pictures, and pressure ink's outlines are drawn with the halo on.
    /// </summary>
    private sealed class Scene
    {
        private readonly Dictionary<AssetId, byte[]> _pictures = new( )
        {
            [FirstPicture] = Stripes( ( _, y ) => y % 30 < 15 ),
            [SecondPicture] = Stripes( ( x, _ ) => x % 40 < 20 )
        };

        /// <summary>
        /// The ink's points, 7 units apart: a wave, or a straight line along the pixel grid for ink drawn into a live raster, whose newest part is
        /// painted under a clip, and whose curved edges Skia smooths a little differently under another clip.
        /// </summary>
        private ImmutableArray<Point2> _points;

        private readonly ImmutableArray<float> _pressures = [.. Enumerable.Range( 0, 48 ).Select( index => 0.3f + index % 5 * 0.15f )];

        private readonly bool _pressure;

        private readonly bool _stable;

        private readonly bool _overPicture;

        private StrokeShape _prototype = PressurePaintingTests.Stroke( ) with
        {
            Placement = new( new( 40, 150 ), 0 ),
            Points = [],
            Pressure = null
        };

        private AssetId _picture = FirstPicture;

        private Rgba _board = new( 255, 255, 255 );

        internal Scene( string part )
        {
            _pressure = part is OutlinesPart or StretchesPart;
            _stable = part == RegionsPart;
            _overPicture = part is HaloPart or StretchesPart;
            _points = [.. Enumerable.Range( 0, 48 ).Select( index => _stable ? new( index * 7, 0 ) : Wave( index ) )];
            _prototype = _prototype with { Style = _prototype.Style with { Width = 12 } };
            Colors = InkColors.For( ColorProfile.Normal, Halo( part ) );
        }

        internal InkColors Colors { get; private set; }

        internal ReadOnlyMemory<byte>? Asset( AssetId asset ) => _pictures[asset];

        internal ImmutableArray<DisplayNode> Frame( int count ) => Frame( PressurePaintingTests.LiveNode( Ink( count ) ) );

        /// <summary>Makes the change, rendering any frame it needs on the way, and returns the frame that paints the ink after it.</summary>
        internal ImmutableArray<DisplayNode> Change( string change, FrameComposer composer, SKBitmap pixels )
        {
            switch ( change )
            {
                case AnotherStroke:
                    _prototype = _prototype with { Id = ShapeId.New( ) };

                    return Frame( 25 );
                case FewerPoints:
                    return Frame( 15 );
                case EndMoves:
                    MoveEnd( );

                    return Frame( 34 );
                case EndMovesAndGrows:
                    MoveEnd( );

                    return Frame( 35 );
                case InkColour:
                    _prototype = _prototype with { Style = _prototype.Style with { Stroke = new( 255, 255, 255 ) } };

                    break;
                case Ground:
                    _picture = SecondPicture;
                    _board = new( 120, 120, 120 );

                    break;
                case Width:
                    _prototype = _prototype with { Style = _prototype.Style with { Width = 20 } };

                    break;
                case NoInk:
                    composer.Render( pixels, Frame( null ), View, forceFull: true );
                    Assert.Equal( 0, composer.PathUsage.Entries );

                    break;
                case HaloToggled:
                    Colors = InkColors.For( ColorProfile.Normal, Colors.RimmedEverywhere ? StrokeHalo.Auto : StrokeHalo.On );

                    break;
                case NewPixels:
                    _pictures[_picture] = Stripes( ( x, y ) => (x + y) % 50 < 25 );
                    composer.InvalidateImages( _picture );

                    break;
            }

            return Frame( change == Grows ? 40 : 36 );
        }

        /// <summary>Moves the point the ink last ended at, as the freeform polygon's draft ends at the pointer.</summary>
        private void MoveEnd( ) => _points = _points.SetItem( 33, new( _points[33].X, _points[33].Y + 30 ) );

        private ImmutableArray<DisplayNode> Frame( DisplayNode? ink )
        {
            if ( _overPicture )
            {
                return ComposerTests.Frame( [], ink, background: new ImageBackground( _picture ) { Frame = new( 0, 0, 400, 300 ) } );
            }

            return ComposerTests.Frame( [], ink, board: _board );
        }

        /// <summary>The ink's first points, sealed in blocks of 32 as they are drawn, with its pressures for pressure ink.</summary>
        private InkVisual Ink( int count )
        {
            var sealedCount = (count - 1) / BlockSize * BlockSize;
            InkBlock? blocks = null;
            for ( var first = 0; first < sealedCount; first += BlockSize )
            {
                blocks = new( _points.Slice( first, BlockSize ), blocks ) { Pressure = _pressure ? _pressures.Slice( first, BlockSize ) : null };
            }

            return new( _prototype, blocks, _points[sealedCount..count] )
            {
                TailPressure = _pressure ? _pressures[sealedCount..count] : null,
                StableCoverage = _stable
            };
        }

        private static Point2 Wave( int index ) => new( index * 7, 25 * MathF.Sin( index / 4f ) );

        private static StrokeHalo Halo( string part ) => part switch
        {
            HaloPart or StretchesPart => StrokeHalo.Auto,
            OutlinesPart => StrokeHalo.On,
            _ => StrokeHalo.Off
        };

        private static byte[] Stripes( Func<int, int, bool> dark ) =>
            ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, y ) => dark( x, y ) ? SKColors.Black : SKColors.White );
    }
}
