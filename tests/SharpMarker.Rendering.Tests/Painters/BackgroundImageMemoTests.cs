using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The background picture or frozen desktop the shape painter holds decoded, waiting for its pixels, or not at all.</summary>
public sealed class BackgroundImageMemoTests
{
    private static readonly AssetId First = new( new string( 'a', 64 ) );

    private static readonly AssetId Second = new( new string( 'b', 64 ) );

    [Fact]
    public void ADecodeThatThrowsLetsGoOfTheImageItReplacesInsteadOfKeepingItDisposed( )
    {
        var failing = false;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text, new ImageSource( decodedAssets: _ =>
        {
            if ( failing )
            {
                throw new IOException( "pixels unreadable" );
            }

            return Pixels( );
        } ) );

        var first = painter.BackgroundImage( First )!;
        failing = true;
        Assert.Throws<IOException>( ( ) => painter.BackgroundImage( Second ) );
        Assert.Equal( IntPtr.Zero, first.Handle );
        Assert.True( painter.Decoded( First ) is null );

        failing = false;
        var again = painter.BackgroundImage( First );
        Assert.False( ReferenceEquals( first, again ) );
        Assert.NotEqual( IntPtr.Zero, again!.Handle );
    }

    /// <summary>
    /// Every state (nothing held, the first asset waiting for its pixels, or decoded) under every event: retaining the same asset, another or
    /// none, painting the same or another, invalidating the same images, others or all, and disposing. Both assets' pixels have come before
    /// each event, so a wait that is kept is told from one tried again. An image the memo stops holding is disposed, and one it keeps is not.
    /// </summary>
    [Theory]
    [InlineData( Nothing, RetainSame, PendingFirst )]
    [InlineData( Nothing, RetainOther, PendingSecond )]
    [InlineData( Nothing, RetainNone, Nothing )]
    [InlineData( Nothing, PaintSame, DecodedFirst )]
    [InlineData( Nothing, PaintOther, DecodedSecond )]
    [InlineData( Nothing, InvalidateSame, Nothing )]
    [InlineData( Nothing, InvalidateOther, Nothing )]
    [InlineData( Nothing, InvalidateAll, Nothing )]
    [InlineData( Nothing, DisposeIt, Nothing )]
    [InlineData( PendingFirst, RetainSame, PendingFirst )]
    [InlineData( PendingFirst, RetainOther, PendingSecond )]
    [InlineData( PendingFirst, RetainNone, Nothing )]
    [InlineData( PendingFirst, PaintSame, PendingFirst )]
    [InlineData( PendingFirst, PaintOther, DecodedSecond )]
    [InlineData( PendingFirst, InvalidateSame, Nothing )]
    [InlineData( PendingFirst, InvalidateOther, Nothing )]
    [InlineData( PendingFirst, InvalidateAll, Nothing )]
    [InlineData( PendingFirst, DisposeIt, Nothing )]
    [InlineData( DecodedFirst, RetainSame, DecodedFirst )]
    [InlineData( DecodedFirst, RetainOther, PendingSecond )]
    [InlineData( DecodedFirst, RetainNone, Nothing )]
    [InlineData( DecodedFirst, PaintSame, DecodedFirst )]
    [InlineData( DecodedFirst, PaintOther, DecodedSecond )]
    [InlineData( DecodedFirst, InvalidateSame, Nothing )]
    [InlineData( DecodedFirst, InvalidateOther, DecodedFirst )]
    [InlineData( DecodedFirst, InvalidateAll, DecodedFirst )]
    [InlineData( DecodedFirst, DisposeIt, Nothing )]
    public void EveryEventMovesTheMemoFromEveryStateAsItsRulesSay( string start, string step, string expected )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var scenario = new Scenario( text, start, step );
        var held = scenario.Held;
        if ( held is not null && expected == DecodedFirst )
        {
            Assert.True( ReferenceEquals( held, scenario.Painter.Decoded( First ) ) );
            Assert.NotEqual( IntPtr.Zero, held!.Handle );
        }
        else if ( held is not null )
        {
            Assert.Equal( IntPtr.Zero, held.Handle );
        }

        if ( step != DisposeIt )
        {
            Assert.Equal( expected, StateAfter( text, start, step ) );
        }
    }

    private const string Nothing = nameof( Nothing );

    private const string PendingFirst = nameof( PendingFirst );

    private const string PendingSecond = nameof( PendingSecond );

    private const string DecodedFirst = nameof( DecodedFirst );

    private const string DecodedSecond = nameof( DecodedSecond );

    private const string RetainSame = nameof( RetainSame );

    private const string RetainOther = nameof( RetainOther );

    private const string RetainNone = nameof( RetainNone );

    private const string PaintSame = nameof( PaintSame );

    private const string PaintOther = nameof( PaintOther );

    private const string InvalidateSame = nameof( InvalidateSame );

    private const string InvalidateOther = nameof( InvalidateOther );

    private const string InvalidateAll = nameof( InvalidateAll );

    private const string DisposeIt = nameof( DisposeIt );

    /// <summary>
    /// The state a painter's memo is in after the start and the event, told apart by the image it holds decoded, or else by which asset
    /// asking for decodes again; each question is asked of a scenario of its own, as asking moves the memo.
    /// </summary>
    private static string StateAfter( SkiaTextLayoutEngine text, string start, string step )
    {
        using ( var held = new Scenario( text, start, step ) )
        {
            if ( held.Painter.Decoded( First ) is not null )
            {
                return DecodedFirst;
            }

            if ( held.Painter.Decoded( Second ) is not null )
            {
                return DecodedSecond;
            }
        }

        using var first = new Scenario( text, start, step );
        using var second = new Scenario( text, start, step );
        var decodesFirst = first.Decodes( First );
        var decodesSecond = second.Decodes( Second );
        if ( decodesFirst == decodesSecond )
        {
            return decodesFirst ? Nothing : "waiting for both";
        }

        return decodesFirst ? PendingSecond : PendingFirst;
    }

    /// <summary>The events other than disposing, each as one call on the painter.</summary>
    private static readonly Dictionary<string, Action<ShapePainter>> Events = new( )
    {
        [RetainSame] = painter => painter.Retain( [], background: First ),
        [RetainOther] = painter => painter.Retain( [], background: Second ),
        [RetainNone] = painter => painter.Retain( [] ),
        [PaintSame] = painter => painter.BackgroundImage( First ),
        [PaintOther] = painter => painter.BackgroundImage( Second ),
        [InvalidateSame] = painter => painter.InvalidateImages( First ),
        [InvalidateOther] = painter => painter.InvalidateImages( Second ),
        [InvalidateAll] = painter => painter.InvalidateImages( )
    };

    private static RasterPixels Pixels( ) => new( 2, 2, new byte[16] );

    /// <summary>A painter brought to a start state, whose image source counts its decodes, and the event applied to it.</summary>
    private sealed class Scenario : IDisposable
    {
        private readonly HashSet<AssetId> _arrived = [];

        private readonly Dictionary<AssetId, int> _decodes = [];

        private bool _disposed;

        internal Scenario( SkiaTextLayoutEngine text, string start, string step )
        {
            Painter = new( text, new ImageSource( decodedAssets: Decode ) );
            if ( start == PendingFirst )
            {
                Painter.BackgroundImage( First );
            }

            _arrived.UnionWith( [First, Second] );
            if ( start == DecodedFirst )
            {
                Held = Painter.BackgroundImage( First );
            }

            Apply( step );
        }

        internal ShapePainter Painter { get; }

        /// <summary>The first asset's image, when the start state held it decoded.</summary>
        internal SKImage? Held { get; }

        /// <summary>Asks for the asset's image, and answers whether that decoded it.</summary>
        internal bool Decodes( AssetId asset )
        {
            var before = _decodes.GetValueOrDefault( asset );
            Painter.BackgroundImage( asset );

            return _decodes.GetValueOrDefault( asset ) > before;
        }

        private void Apply( string step )
        {
            if ( step == DisposeIt )
            {
                Dispose( );

                return;
            }

            Events[step]( Painter );
        }

        private RasterPixels? Decode( AssetId asset )
        {
            _decodes[asset] = _decodes.GetValueOrDefault( asset ) + 1;

            return _arrived.Contains( asset ) ? Pixels( ) : null;
        }

        public void Dispose( )
        {
            if ( _disposed )
            {
                return;
            }

            _disposed = true;
            Painter.Dispose( );
        }
    }
}
