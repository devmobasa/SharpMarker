using SharpMarker.Rendering;

namespace SharpMarker.Rendering.Tests;

public sealed class ViewRenderPolicyTests
{
    /// <summary>A frame that reused kept pressure images says nothing of a gesture's frames, which rasterize them again.</summary>
    [Fact]
    public void AWarmSharpFrameLeavesTheEstimateAndTheGestureTransformed( )
    {
        var policy = new ViewRenderPolicy( );
        SettledFrame( policy, 10_000_000 );
        policy.Transform( 20 );
        policy.Sharp( 20 );
        policy.Sharp( 2, warm: true );

        Assert.Equal( 20, policy.SharpEstimate );
        Assert.False( GestureFrame( policy, 10_000_000 ) );
    }

    [Theory]
    [InlineData( 20, 0.8f, true )]
    [InlineData( 20, 0.95f, false )]
    [InlineData( 20, 1.5f, false )]
    [InlineData( 5, 0.8f, false )]
    public void OnlyASlowGestureThatHasZoomedOutSomeWayFoldsItsFramesIntoTheKeptPixels( double transform, float ratio, bool expected )
    {
        var policy = new ViewRenderPolicy( );
        SettledFrame( policy, 10_000_000 );
        policy.Transform( transform );

        Assert.Equal( expected, policy.PrefersRebase( ratio ) );
    }

    [Fact]
    public void BackdropCostIsReportedSeparatelyButStillCountsAgainstTheSharpBudget( )
    {
        var policy = new ViewRenderPolicy( );
        SettledFrame( policy, 10_000_000 );
        policy.Transform( 20 );
        policy.Sharp( 13, 10 );
        Assert.Equal( 3, policy.SharpEstimate );
        Assert.Equal( 10, policy.BackdropEstimate );
        Assert.False( GestureFrame( policy, 10_000_000 ) );
        SettledFrame( policy, 10_000_000 );
        policy.Sharp( 7, 4 );
        Assert.True( GestureFrame( policy, 10_000_000 ) );
    }

    [Theory]
    [InlineData( 60, 7, true )]
    [InlineData( 60, 8.1, false )]
    [InlineData( 120, 4, true )]
    [InlineData( 120, 5, false )]
    [InlineData( 240, 2, true )]
    [InlineData( 240, 3, false )]
    public void SharpMustFitHalfTheRefreshPeriodAndTheEightMillisecondCap( double refresh, double sharp, bool expected )
    {
        var policy = new ViewRenderPolicy( );
        SettledFrame( policy, 10_000_000, refresh );
        policy.Sharp( sharp );
        policy.Transform( 20 );
        Assert.Equal( expected, GestureFrame( policy, 10_000_000, refresh ) );
    }

    [Theory]
    [InlineData( 1_000_000, 1, false )]
    [InlineData( 10_000_000, 1, true )]
    [InlineData( 10_000_000, 6, false )]
    [InlineData( 10_000_000, 30, false )]
    public void AnUnmeasuredTransformUsesThePixelCostInsteadOfAnEarlierSharpFrame( long pixels, double sharp, bool expected )
    {
        var policy = new ViewRenderPolicy( );
        SettledFrame( policy, pixels );
        policy.Sharp( sharp );
        Assert.Equal( expected, GestureFrame( policy, pixels ) );
    }

    [Fact]
    public void ASlowSharpPaintDoesNotWinJustBecauseTheTransformWasSlower( )
    {
        var policy = new ViewRenderPolicy( );
        policy.Sharp( 25 );
        policy.Transform( 40 );
        Assert.False( GestureFrame( policy ) );
    }

    [Fact]
    public void AColdStartupPaintDoesNotOutweighTheLastSharpSettle( )
    {
        var policy = new ViewRenderPolicy( );
        policy.Sharp( 100 );
        policy.Transform( 5 );
        policy.Sharp( 1 );
        SettledFrame( policy );
        Assert.True( GestureFrame( policy ) );
    }

    [Fact]
    public void LastSharpEstimateSurvivesAnEditAndTheChoiceDoesNotFlipUntilTheGestureEnds( )
    {
        var policy = new ViewRenderPolicy( );
        policy.Sharp( 4 );
        policy.Transform( 10 );
        Assert.True( GestureFrame( policy ) );
        policy.Sharp( 100 );
        Assert.True( GestureFrame( policy ) );
        SettledFrame( policy );
        Assert.False( GestureFrame( policy ) );
        policy.Sharp( 1 );
        SettledFrame( policy );
        Assert.True( GestureFrame( policy ) );
    }

    [Fact]
    public void MeasuredCostUsesHeadroomAndRetainsTheEstimateAcrossGestureBoundaries( )
    {
        var policy = new ViewRenderPolicy( );
        policy.Sharp( 4 );
        Assert.False( GestureFrame( policy ) );
        SettledFrame( policy );
        policy.Transform( 10 );
        Assert.True( GestureFrame( policy ) );
        for ( var index = 0; index < 20; index++ )
        {
            policy.Transform( 2 );
        }

        SettledFrame( policy );
        Assert.False( GestureFrame( policy ) );
        SettledFrame( policy );
        policy.Transform( 100 );
        Assert.True( GestureFrame( policy ) );
    }

    /// <summary>
    /// Every motion (settled, or a gesture that chose sharp or transformed) under every frame: a settled one, one more frame of a gesture, and a
    /// gesture frame on an output whose pixels or refresh rate changed. A cost that would choose the other way is measured first, so a choice
    /// kept is told from one made again.
    /// </summary>
    [Theory]
    [InlineData( null, Settles, null )]
    [InlineData( null, Continues, true )]
    [InlineData( null, Resizes, false )]
    [InlineData( null, Refreshes, true )]
    [InlineData( true, Settles, null )]
    [InlineData( true, Continues, true )]
    [InlineData( true, Resizes, false )]
    [InlineData( true, Refreshes, false )]
    [InlineData( false, Settles, null )]
    [InlineData( false, Continues, false )]
    [InlineData( false, Resizes, false )]
    [InlineData( false, Refreshes, true )]
    public void AGestureKeepsItsChoiceUntilItEndsOrItsOutputChanges( bool? held, string frame, bool? next )
    {
        var policy = new ViewRenderPolicy( );
        SettledFrame( policy, Pixels );
        if ( held is { } sharp )
        {
            policy.Sharp( sharp ? FastSharp : SlowSharp );
            Assert.Equal( sharp, GestureFrame( policy, Pixels ) );
        }

        Assert.Equal( held, policy.LatchedChoice );
        policy.Sharp( held == true ? SlowSharp : FastSharp );
        var painted = frame switch
        {
            Settles => policy.Choose( false, Pixels, 60 ),
            Continues => GestureFrame( policy, Pixels ),
            Resizes => GestureFrame( policy, 2 * Pixels ),
            _ => GestureFrame( policy, Pixels, 240 )
        };

        Assert.Equal( next, policy.LatchedChoice );
        Assert.Equal( next == true, painted );
    }

    private const string Settles = nameof( Settles );

    private const string Continues = nameof( Continues );

    private const string Resizes = nameof( Resizes );

    private const string Refreshes = nameof( Refreshes );

    /// <summary>An output whose unmeasured transform is costed at 5 ms, so a 1 ms sharp paint wins and a 6 ms one does not.</summary>
    private const long Pixels = 10_000_000;

    private const double FastSharp = 1;

    private const double SlowSharp = 6;

    /// <summary>A frame of a gesture on an output of these pixels and refresh rate; answers whether it is painted sharp.</summary>
    private static bool GestureFrame( ViewRenderPolicy policy, long pixels = 1, double refresh = 60 ) => policy.Choose( true, pixels, refresh );

    /// <summary>A frame with the view settled on an output of these pixels and refresh rate, which ends any gesture.</summary>
    private static void SettledFrame( ViewRenderPolicy policy, long pixels = 1, double refresh = 60 ) => policy.Choose( false, pixels, refresh );
}
