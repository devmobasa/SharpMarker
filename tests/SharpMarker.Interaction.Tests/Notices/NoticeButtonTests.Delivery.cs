using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A screenshot's delivery chip and a notice's toast both belong at the right end of the status band. While the chip holds it, the toast
/// stands just above the chip, so each is read and pressed where it shows.
/// </summary>
public sealed partial class NoticeButtonTests
{
    /// <summary>Exit on a toast told during a delivery leaves Presenter mode, and the screenshot goes on saving.</summary>
    [Fact]
    public void AToastToldDuringADeliveryStandsAboveTheChipAndItsButtonWorks( )
    {
        var s = Delivering( Scenario.Start( ) );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Null( Node( s, "chrome-mode" ).Intersect( Chip( s ) ) );
        Click( s, "chrome-mode:toggle_presenter_mode" );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.DoesNotContain( s.Effects, effect => effect is CancelOperation );
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.Capture ) );
    }

    /// <summary>
    /// A delivery that starts while a toast shows lifts the toast above its chip, so Undo restores the page rather than canceling the
    /// screenshot; the chip's own Cancel still cancels it. Once the delivery ends, the toast drops back into the band.
    /// </summary>
    [Fact]
    public void ADeliveryStartedUnderAToastLiftsItAndItDropsBackAfterwards( )
    {
        var s = Delivering( Deleted( ) );
        var request = s.Effects.OfType<CaptureScreen>( ).Single( );

        Assert.Null( Node( s, "page-deleted" ).Intersect( Chip( s ) ) );
        Assert.True( Node( s, "page-deleted" ).Bottom <= Chip( s ).Top );

        s.Complete( request, new OperationMessage( "Copied screenshot" ) );

        Assert.Equal( 592f, Node( s, "page-deleted" ).Bottom );
        Click( s, "page-deleted:restore_deleted_scene" );
        Assert.Equal( 2, s.Session.Document.Scenes.Length );

        s = Delivering( Deleted( ) );
        var cancel = s.App.Build( ).Single( node => node is { Key.Owner: "capture", Payload: WidgetVisual { Label: "Cancel" } } ).Bounds.Center;
        s
            .Press( cancel.X, cancel.Y )
            .Release( );

        Assert.Contains( s.Effects, effect => effect is CancelOperation );
        Assert.Contains( "page-deleted", s.Surfaces );
    }

    /// <summary>A full-screen save, past its acquisition, its delivery chip showing.</summary>
    private static Scenario Delivering( Scenario s )
    {
        s.Command( CommandNames.CaptureFileFull );
        var request = s.Effects.OfType<CaptureScreen>( ).Single( );

        return s.Send( new AcquisitionFinished( 0, request.Operation ) );
    }

    /// <summary>The delivery chip: its panel, its label and its Cancel.</summary>
    private static Rect2 Chip( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == "capture" )
        .Select( node => node.Bounds )
        .Aggregate( ( a, b ) => a.Union( b ) );
}
