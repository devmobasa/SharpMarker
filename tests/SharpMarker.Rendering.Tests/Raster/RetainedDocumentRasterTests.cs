using SharpMarker.Domain;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The retained raster's own contract: when it is sharp, when a view invalidates it, and what it allocates and releases.</summary>
public sealed class RetainedDocumentRasterTests
{
    private static readonly SKImageInfo Format = new( 40, 30, SKColorType.Bgra8888, SKAlphaType.Premul );

    private static readonly Viewport View = new Viewport( new( 20, 15 ) ).ZoomAt( 2, new( 10, 7.5f ) );

    [Fact]
    public void ASettledPaintIsSharpOnlyForItsViewUntilItIsRepaintedOrTransformed( )
    {
        using var raster = new RetainedDocumentRaster( );
        Assert.False( raster.IsSharp( View ) );
        Assert.True( raster.Invalidates( Format, View, 2 ) );

        Paint( raster, View );
        Assert.True( raster.IsSharp( View ) );
        Assert.False( raster.IsSharp( View.PanBy( new( -1, 0 ) ) ) );
        Assert.False( raster.Invalidates( Format, View, 2 ) );

        raster.MarkTransformed( );
        Assert.False( raster.IsSharp( View ) );

        raster.Settle( View, 2 );
        Assert.True( raster.IsSharp( View ) );

        raster.BeginPaint( );
        Assert.Null( raster.Image );
        Assert.False( raster.IsSharp( View ) );
    }

    [Fact]
    public void AnAbandonedRasterKeepsItsSurfacesButIsInvalidatedUntilItIsPaintedAgain( )
    {
        using var raster = new RetainedDocumentRaster( );
        Paint( raster, View );
        var surface = raster.Surface;
        var sealedBefore = raster.Image!;

        raster.Abandon( );
        Assert.Equal( IntPtr.Zero, sealedBefore.Handle );
        Assert.Null( raster.Image );
        Assert.Same( surface, raster.Surface );
        Assert.True( raster.Invalidates( Format, View, 2 ) );
        Assert.False( raster.CanTransform( Format, View.PanBy( new( -1, 0 ) ), 2 ) );

        Paint( raster, View );
        Assert.False( raster.Invalidates( Format, View, 2 ) );
        Assert.Equal( 1, raster.Allocations );
    }

    [Fact]
    public void AnotherFormatViewOrScaleInvalidatesTheRaster( )
    {
        using var raster = new RetainedDocumentRaster( );
        Paint( raster, View );

        Assert.False( raster.Invalidates( Format, View, 2 ) );
        Assert.True( raster.Invalidates( Format.WithSize( 41, 30 ), View, 2 ) );
        Assert.True( raster.Invalidates( Format.WithColorType( SKColorType.Rgba8888 ), View, 2 ) );
        Assert.True( raster.Invalidates( Format, View.PanBy( new( -1, 0 ) ), 2 ) );
        Assert.True( raster.Invalidates( Format, View, 1 ) );
    }

    [Fact]
    public void OnlyASealedRasterOfTheSameFormatScaleSizeAndFrozenBackgroundCanPreviewAnotherView( )
    {
        using var raster = new RetainedDocumentRaster( );
        Paint( raster, View );
        var panned = View.PanBy( new( -3, -2 ) );
        var resized = panned with { Size = new( 21, 15 ) };
        var frozen = panned with { Frozen = new( new( new string( 'a', 64 ) ), true ) };

        Assert.True( raster.CanTransform( Format, panned, 2 ) );
        Assert.True( raster.CanTransform( Format, View.ZoomAt( 1.5f, new( 10, 7.5f ) ), 2 ) );
        Assert.False( raster.CanTransform( Format, panned, 1 ) );
        Assert.False( raster.CanTransform( Format.WithSize( 41, 30 ), panned, 2 ) );
        Assert.False( raster.CanTransform( Format, resized, 2 ) );
        Assert.False( raster.CanTransform( Format, frozen, 2 ) );

        raster.BeginPaint( );
        Assert.False( raster.CanTransform( Format, panned, 2 ) );
    }

    [Fact]
    public void WholePixelShiftsAlternateBetweenTwoSurfacesAndAFormatChangeDropsBoth( )
    {
        using var raster = new RetainedDocumentRaster( );
        Paint( raster, View, marked: new( 10, 10 ) );
        var first = raster.Surface;
        var sealedBefore = raster.Image!;

        raster.Shift( Format, 5, 3 );
        Assert.Null( raster.Image );
        Assert.Equal( IntPtr.Zero, sealedBefore.Handle );
        Assert.NotSame( first, raster.Surface );
        Assert.Equal( View, raster.View );
        raster.EndPaint( );
        var second = raster.Surface;
        Assert.Equal( SKColors.Red, Pixel( raster.Image!, 15, 13 ) );

        raster.Shift( Format, -5, -3 );
        raster.EndPaint( );
        Assert.Same( first, raster.Surface );
        Assert.Equal( SKColors.Red, Pixel( raster.Image!, 10, 10 ) );
        Assert.Equal( 0, Pixel( raster.Image!, 15, 13 )
            .Alpha );

        Assert.Equal( 2, raster.Allocations );

        var retired = raster.Image!;
        raster.Ensure( Format.WithSize( 41, 30 ) );
        Assert.Null( raster.Image );
        Assert.Equal( IntPtr.Zero, retired.Handle );
        Assert.Equal( IntPtr.Zero, first!.Handle );
        Assert.Equal( IntPtr.Zero, second!.Handle );
        Assert.Equal( 3, raster.Allocations );
        raster.Ensure( Format.WithSize( 41, 30 ) );
        Assert.Equal( 3, raster.Allocations );
    }

    [Fact]
    public void ARebasedSpareBecomesTheSealedRasterOfItsView( )
    {
        using var raster = new RetainedDocumentRaster( );
        Paint( raster, View );
        var original = raster.Surface;
        var previous = raster.Image!;
        var rebasedView = View.ZoomAt( 1.5f, new( 10, 7.5f ) );

        var spare = raster.BeginRebase( Format );
        Assert.NotSame( raster.Surface, spare );
        spare.Canvas.Clear( SKColors.Blue );
        raster.Promote( rebasedView );

        Assert.Same( spare, raster.Surface );
        Assert.Equal( IntPtr.Zero, previous.Handle );
        Assert.Equal( SKColors.Blue, Pixel( raster.Image!, 0, 0 ) );
        Assert.Equal( rebasedView, raster.View );
        Assert.False( raster.Transformed );
        Assert.Same( original, raster.BeginRebase( Format ) );
        Assert.Equal( 2, raster.Allocations );
    }

    [Fact]
    public void AReplacedBackdropIsReleasedAndDisposeReleasesEveryRetainedResource( )
    {
        var raster = new RetainedDocumentRaster( );
        Paint( raster, View );
        raster.Shift( Format, 1, 0 );
        raster.EndPaint( );
        var replaced = Backdrop( );
        var backdrop = Backdrop( );
        raster.ReplaceBackdrop( replaced );
        raster.ReplaceBackdrop( backdrop );
        Assert.Equal( IntPtr.Zero, replaced.Handle );
        Assert.NotEqual( IntPtr.Zero, backdrop.Handle );
        var image = raster.Image!;
        var surface = raster.Surface!;
        var spare = raster.BeginRebase( Format );

        raster.Dispose( );

        Assert.Equal( IntPtr.Zero, backdrop.Handle );
        Assert.Equal( IntPtr.Zero, image.Handle );
        Assert.Equal( IntPtr.Zero, surface.Handle );
        Assert.Equal( IntPtr.Zero, spare.Handle );
    }

    [Fact]
    public void EveryStepRunsOnlyInThePhasesItsOrderAllowsAndLeadsToThePhaseTheProtocolNames( )
    {
        foreach ( var (phase, path) in PhasePaths )
        {
            foreach ( var step in Steps.Keys )
            {
                using var raster = Replay( path );
                var context = $"{step} from {phase}";
                if ( !Transitions.TryGetValue( (phase, step), out var next ) )
                {
                    Assert.Throws<InvalidOperationException>( ( ) => Steps[step]( raster ) );
                    Assert.True( phase == PhaseAfter( path, refused: step ), context );

                    continue;
                }

                Steps[step]( raster );
                Assert.True( next == PhaseAfter( [.. path, step] ), context );
                Assert.True( (raster.Image is not null) == (next is Sealed or Rebasing), context );
            }
        }
    }

    private const string Unallocated = nameof( Unallocated );

    private const string Empty = nameof( Empty );

    private const string Painting = nameof( Painting );

    private const string Sealed = nameof( Sealed );

    private const string Shifted = nameof( Shifted );

    private const string Rebasing = nameof( Rebasing );

    private const string Ensure = nameof( Ensure );

    private const string EnsureAnother = nameof( EnsureAnother );

    private const string BeginPaint = nameof( BeginPaint );

    private const string EndPaint = nameof( EndPaint );

    private const string Shift = nameof( Shift );

    private const string BeginRebase = nameof( BeginRebase );

    private const string Promote = nameof( Promote );

    private const string MarkTransformed = nameof( MarkTransformed );

    private const string Settle = nameof( Settle );

    private const string ReplaceBackdrop = nameof( ReplaceBackdrop );

    private const string Abandon = nameof( Abandon );

    /// <summary>Every step the raster takes.</summary>
    private static readonly Dictionary<string, Action<RetainedDocumentRaster>> Steps = new( )
    {
        [Ensure] = raster => raster.Ensure( Format ),
        [EnsureAnother] = raster => raster.Ensure( Format.WithSize( 41, 30 ) ),
        [BeginPaint] = raster => raster.BeginPaint( ),
        [EndPaint] = raster => raster.EndPaint( ),
        [Shift] = raster => raster.Shift( Format, 1, 0 ),
        [BeginRebase] = raster => raster.BeginRebase( Format ),
        [Promote] = raster => raster.Promote( View ),
        [MarkTransformed] = raster => raster.MarkTransformed( ),
        [Settle] = raster => raster.Settle( View, 2 ),
        [ReplaceBackdrop] = raster => raster.ReplaceBackdrop( null ),
        [Abandon] = raster => raster.Abandon( )
    };

    /// <summary>The steps that take a new raster to each phase.</summary>
    private static readonly Dictionary<string, string[]> PhasePaths = new( )
    {
        [Unallocated] = [],
        [Empty] = [Ensure],
        [Painting] = [Ensure, BeginPaint],
        [Sealed] = [Ensure, BeginPaint, EndPaint],
        [Shifted] = [Ensure, BeginPaint, EndPaint, Shift],
        [Rebasing] = [Ensure, BeginPaint, EndPaint, BeginRebase]
    };

    /// <summary>Where each step that a phase allows leads; every pair missing here is refused.</summary>
    private static readonly Dictionary<(string Phase, string Step), string> Transitions = new( )
    {
        [(Unallocated, Ensure)] = Empty,
        [(Unallocated, EnsureAnother)] = Empty,
        [(Unallocated, ReplaceBackdrop)] = Unallocated,
        [(Unallocated, Abandon)] = Unallocated,
        [(Empty, Ensure)] = Empty,
        [(Empty, EnsureAnother)] = Empty,
        [(Empty, BeginPaint)] = Painting,
        [(Empty, ReplaceBackdrop)] = Empty,
        [(Empty, Abandon)] = Empty,
        [(Painting, EndPaint)] = Sealed,
        [(Painting, ReplaceBackdrop)] = Painting,
        [(Painting, Abandon)] = Empty,
        [(Sealed, Ensure)] = Sealed,
        [(Sealed, EnsureAnother)] = Empty,
        [(Sealed, BeginPaint)] = Painting,
        [(Sealed, Shift)] = Shifted,
        [(Sealed, BeginRebase)] = Rebasing,
        [(Sealed, MarkTransformed)] = Sealed,
        [(Sealed, Settle)] = Sealed,
        [(Sealed, ReplaceBackdrop)] = Sealed,
        [(Sealed, Abandon)] = Empty,
        [(Shifted, Ensure)] = Shifted,
        [(Shifted, EnsureAnother)] = Empty,
        [(Shifted, BeginPaint)] = Painting,
        [(Shifted, EndPaint)] = Sealed,
        [(Shifted, ReplaceBackdrop)] = Shifted,
        [(Shifted, Abandon)] = Empty,
        [(Rebasing, Promote)] = Sealed,
        [(Rebasing, ReplaceBackdrop)] = Rebasing,
        [(Rebasing, Abandon)] = Empty
    };

    /// <summary>
    /// The phase a raster is in after these steps, told apart by the steps it allows next, as no two phases allow the same; a step the
    /// raster refuses after them is tried too.
    /// </summary>
    private static string PhaseAfter( string[] path, string? refused = null )
    {
        var allowed = new HashSet<string>( );
        foreach ( var probe in Steps.Keys )
        {
            using var raster = Replay( path );
            if ( refused is not null )
            {
                Assert.Throws<InvalidOperationException>( ( ) => Steps[refused]( raster ) );
            }

            if ( TryStep( raster, probe ) )
            {
                allowed.Add( probe );
            }
        }

        return PhasePaths.Keys.Single( phase => allowed.SetEquals( Steps.Keys.Where( step => Transitions.ContainsKey( (phase, step) ) ) ) );
    }

    private static bool TryStep( RetainedDocumentRaster raster, string step )
    {
        try
        {
            Steps[step]( raster );

            return true;
        }
        catch ( InvalidOperationException )
        {
            return false;
        }
    }

    private static RetainedDocumentRaster Replay( string[] path )
    {
        var raster = new RetainedDocumentRaster( );
        foreach ( var step in path )
        {
            Steps[step]( raster );
        }

        return raster;
    }

    private static void Paint( RetainedDocumentRaster raster, Viewport view, SKPointI? marked = null )
    {
        raster.Ensure( Format );
        var surface = raster.BeginPaint( );
        surface.Canvas.Clear( SKColors.Transparent );
        if ( marked is { } point )
        {
            using var paint = new SKPaint { Color = SKColors.Red };
            surface.Canvas.DrawRect( point.X, point.Y, 1, 1, paint );
        }

        raster.EndPaint( );
        raster.Settle( view, 2 );
    }

    private static SKColor Pixel( SKImage image, int x, int y )
    {
        using var bitmap = SKBitmap.FromImage( image );

        return bitmap.GetPixel( x, y );
    }

    private static SKImage Backdrop( )
    {
        using var bitmap = new SKBitmap( Format );
        bitmap.Erase( SKColors.Green );

        return SKImage.FromBitmap( bitmap );
    }
}
