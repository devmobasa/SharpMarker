using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RegionReviewTests
{
    [Fact]
    public void CutButtonArmsAndTheFirstAxisStaysLockedForTheWholeDrag( )
    {
        var s = Review( );
        ClickReview( s, "cut" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "review:cut" && node.Payload is WidgetVisual { Checked: true } );
        var bounds = ReviewPixels( s ).CropBounds;
        s
            .Press( bounds.Left + 20, bounds.Top + 20 )
            .Move( bounds.Left + 30, bounds.Top + 21 )
            .Move( bounds.Left + 30, bounds.Top + 150 );

        var band = ReviewPixels( s );
        Assert.NotNull( band.CutBand );
        Assert.False( band.CutRows );
        Assert.Equal( bounds.Height, band.CutBand.Value.Height );
        s.Release( );
        Assert.Equal( ReviewCutAxis.Columns, Assert.Single( Assert.Single( s.Effects.OfType<PrepareReviewCuts>( ) ).Cuts ).Axis );
    }

    [Fact]
    public void CutsUseCollapsedCoordinatesAndEveryHistoryActionLeavesBoardHistoryAlone( )
    {
        var seed = Scenario
            .Start( )
            .Command( CommandNames.EnterPenMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( );

        var s = Review( session: seed.Session )
            .Key( TestKeys.X )
            .Key( TestKeys.X, repeat: true );

        Assert.Equal( 1, s.UndoCount );
        var session = s.App.State.Session;
        DragReviewCut( s, 60, 60.25f, 60, 119.75f );
        var rows = Assert.Single( s.Effects.OfType<PrepareReviewCuts>( ) );
        Assert.Equal( new ReviewCut( ReviewCutAxis.Rows, 60, 120 ), Assert.Single( rows.Cuts ) );
        s.Complete( rows, new ReviewImage( new byte[] { 5 }, new byte[] { 6 }, 800, 540, new DiagnosticWorkerNotice( "Cut" ) ) );
        DragReviewCut( s, 100.25f, 30, 159.75f, 30 );
        var columns = s
            .Effects.OfType<PrepareReviewCuts>( )
            .Last( );

        Assert.Equal( new ReviewCut( ReviewCutAxis.Columns, 100, 160 ), columns.Cuts[1] );
        s.Complete( columns, new ReviewImage( new byte[] { 7 }, new byte[] { 8 }, 740, 540, new DiagnosticWorkerNotice( "Cut" ) ) );
        Assert.True( ReviewPixels( s ).CropLocked );
        s
            .Key( TestKeys.X )
            .Key( TestKeys.CtrlAltDown );

        var before = ReviewPixels( s ).CropBounds;
        s
            .Press( before.Left, before.Top )
            .Move( before.Right, before.Bottom )
            .Release( );

        Assert.Equal( before, ReviewPixels( s ).CropBounds );
        s.Key( TestKeys.CtrlZ );
        Assert.Single( s
            .Effects.OfType<PrepareReviewCuts>( )
            .Last( ).Cuts );

        s.Key( TestKeys.CtrlZ );
        Assert.False( ReviewPixels( s ).CropLocked );
        s.Key( TestKeys.CtrlY );
        Assert.Single( s
            .Effects.OfType<PrepareReviewCuts>( )
            .Last( ).Cuts );

        s.Key( TestKeys.CtrlShiftZ );
        Assert.Equal( 2, s
            .Effects.OfType<PrepareReviewCuts>( )
            .Last( ).Cuts.Length );

        ClickReview( s, "reset" );
        Assert.False( ReviewPixels( s ).CropLocked );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "review:redo" && node.Payload is WidgetVisual { Enabled: false } );
        Assert.Same( session, s.App.State.Session );
        s.Key( TestKeys.CtrlZ );
        Assert.Same( session, s.App.State.Session );
    }

    [Fact]
    public void EscapeCancelsTheBandThenDisarmsThenClosesWithoutTouchingTheBoard( )
    {
        var s = Review( )
            .Key( TestKeys.X );

        var bounds = ReviewPixels( s ).CropBounds;
        s
            .Press( bounds.Left + 20, bounds.Top + 20 )
            .Move( bounds.Left + 20, bounds.Top + 60 )
            .Key( TestKeys.Escape )
            .Release( );

        Assert.Null( ReviewPixels( s ).CutBand );
        Assert.True( ReviewPixels( s ).CropLocked );
        Assert.Empty( s.Effects.OfType<PrepareReviewCuts>( ) );
        s.Key( TestKeys.Escape );
        Assert.False( ReviewPixels( s ).CropLocked );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
        Assert.Empty( s.Effects.OfType<InsertReviewedRegion>( ) );
    }

    [Fact]
    public void TinyAndFullAxisCutsDoNothingAndAReverseDragRoundsOutwards( )
    {
        var s = Review( )
            .Key( TestKeys.X );

        var bounds = ReviewPixels( s ).CropBounds;
        s
            .Press( bounds.Left + 20, bounds.Top + 20 )
            .Move( bounds.Left + 22, bounds.Top + 20 )
            .Release( );

        Assert.Empty( s.Effects.OfType<PrepareReviewCuts>( ) );
        s
            .Press( bounds.Left, bounds.Center.Y )
            .Move( bounds.Right + 20, bounds.Center.Y )
            .Release( );

        Assert.Empty( s.Effects.OfType<PrepareReviewCuts>( ) );
        DragReviewCut( s, 120.25f, 60, 100.75f, 60 );
        Assert.Equal( new ReviewCut( ReviewCutAxis.Columns, 100, 121 ), Assert.Single( Assert.Single( s.Effects.OfType<PrepareReviewCuts>( ) ).Cuts ) );
    }

    [Fact]
    public void DrawingsChangesRetireOldWorkersAndFailedOrPendingPixelsCannotBeDelivered( )
    {
        var s = Review( )
            .Key( TestKeys.X );

        DragReviewCut( s, 60, 60, 60, 120 );
        var first = Assert.Single( s.Effects.OfType<PrepareReviewCuts>( ) );
        s
            .Key( TestKeys.Enter )
            .Key( TestKeys.B )
            .Key( TestKeys.D );

        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
        Assert.Empty( s.Effects.OfType<InsertReviewedRegion>( ) );
        var second = s
            .Effects.OfType<PrepareReviewCuts>( )
            .Last( );

        Assert.NotEqual( first.Operation, second.Operation );
        Assert.Equal( new byte[] { 3 }, second.Source.Png.ToArray( ) );
        Assert.Contains( s.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == first.Operation );
        s.Complete( first, new ReviewImage( new byte[] { 9 }, new byte[] { 9 }, 800, 540, new DiagnosticWorkerNotice( "Stale" ) ) );
        Assert.NotEqual( new byte[] { 9 }, ReviewPixels( s ).Preview.ToArray( ) );
        s
            .Complete( second, second.Fail( "Decode failed" ) )
            .Key( TestKeys.X )
            .Key( TestKeys.CtrlC )
            .Key( TestKeys.B );

        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
        Assert.Empty( s.Effects.OfType<InsertReviewedRegion>( ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Cut preview failed; Undo or Reset to recover. Decode failed" } );
        s
            .Key( TestKeys.R )
            .Key( TestKeys.Enter );

        Assert.Single( s.Effects.OfType<DeliverReview>( ) );
    }

    [Fact]
    public void ChangingTheSourceCropAfterUndoDropsRedoAndResetKeepsTheCutSourceCrop( )
    {
        var s = Review( )
            .Key( TestKeys.CtrlAltDown )
            .Key( TestKeys.X );

        DragReviewCut( s, 60, 60, 60, 120 );
        s
            .Key( TestKeys.R )
            .Key( TestKeys.X )
            .Key( TestKeys.CtrlC );

        Assert.Equal( new PixelCrop( 0, 1, 800, 600 ), Assert.Single( s.Effects.OfType<DeliverReview>( ) ).Crop );

        s = Review( )
            .Key( TestKeys.X );

        DragReviewCut( s, 60, 60, 60, 120 );
        s
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.X )
            .Key( TestKeys.CtrlAltDown )
            .Key( TestKeys.CtrlY );

        Assert.Single( s.Effects.OfType<PrepareReviewCuts>( ) );
        Assert.False( ReviewPixels( s ).CropLocked );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RetiredCutWorkersCannotRestorePixelsAfterTimeoutOrClosingReview( bool close )
    {
        var s = Review( )
            .Key( TestKeys.X );

        DragReviewCut( s, 60, 60, 60, 120 );
        var request = Assert.Single( s.Effects.OfType<PrepareReviewCuts>( ) );
        if ( close )
        {
            s
                .Key( TestKeys.Escape )
                .Key( TestKeys.Escape );

            Assert.Contains( s.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == request.Operation );
        }
        else
        {
            s
                .Advance( 31_000 )
                .Key( TestKeys.Enter );

            Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
        }

        s.Complete( request, new ReviewImage( new byte[] { 9 }, new byte[] { 9 }, 800, 540, new DiagnosticWorkerNotice( "Late" ) ) );
        if ( close )
        {
            Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
        }
        else
        {
            Assert.NotEqual( new byte[] { 9 }, ReviewPixels( s ).Preview.ToArray( ) );
            s
                .Key( TestKeys.R )
                .Key( TestKeys.Enter );

            Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        }
    }

    private static void ClickReview( Scenario s, string name )
    {
        var point = s
            .App.Build( )
            .Single( node => node.Key.Owner == "review:" + name ).Bounds.Center;

        s
            .Press( point.X, point.Y )
            .Release( );
    }

    private static ReviewVisual ReviewPixels( Scenario s ) => Assert.IsType<ReviewVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == "review:image" ).Payload );

    private static void DragReviewCut( Scenario s, float x, float y, float endX, float endY )
    {
        var visual = ReviewPixels( s );
        var originalScale = ReviewGeometry.Fit( new( s.App.State.Viewport.Size.Width, s.App.State.Viewport.Size.Height - 100 ), 800, 600 ).Width / 800;
        var bounds = visual.CropBounds;
        s
            .Press( bounds.Left + x * originalScale, bounds.Top + y * originalScale )
            .Move( bounds.Left + endX * originalScale, bounds.Top + endY * originalScale )
            .Release( );
    }
}
