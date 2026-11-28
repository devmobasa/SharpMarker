using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Where the toast goes while it slides aside from a stroke, and where it stays while one of its buttons is pressed: never onto a surface
/// that would hide it or take its presses, and never from under the pointer that is pressing it.
/// </summary>
public sealed partial class NoticeButtonTests
{
    /// <summary>
    /// A stroke drawn just above the toast while a delivery chip sits below it sends the toast another way than into the chip, so its Undo,
    /// pressed where it shows, restores the page and the screenshot goes on saving.
    /// </summary>
    [Fact]
    public void ASlideAsideNeverPutsTheToastOnTheDeliveryChip( )
    {
        var s = Delivering( Deleted( ) );
        var toast = Node( s, "page-deleted" );

        s
            .Press( toast.Center.X, toast.Top - 20 )
            .Move( toast.Center.X + 4, toast.Top - 18 )
            .Advance( 200 );

        Assert.NotEqual( default, Offset( s, "page-deleted" ) );
        Assert.Null( Drawn( s, "page-deleted" ).Intersect( Chip( s ) ) );

        s.Release( );
        var undo = Drawn( s, "page-deleted:restore_deleted_scene" ).Center;
        s
            .Press( undo.X, undo.Y )
            .Release( );

        Assert.Equal( 2, s.Session.Document.Scenes.Length );
        Assert.DoesNotContain( s.Effects, effect => effect is CancelOperation );
    }

    /// <summary>A stroke just below the toast never sends it onto the recovery notice, which would take its presses.</summary>
    [Fact]
    public void ASlideAsideNeverPutsTheToastOnTheRecoveryNotice( )
    {
        var s = Deleted( );
        s.App.ShowRecoveryNotice( 2 );
        var toast = Node( s, "page-deleted" );

        s
            .Press( toast.Right - 32, toast.Bottom + 4 )
            .Move( toast.Right - 30, toast.Bottom + 5 )
            .Advance( 200 );

        Assert.NotEqual( default, Offset( s, "page-deleted" ) );
        Assert.Null( Drawn( s, "page-deleted" ).Intersect( Node( s, "recoveries:dismiss" ) ) );
    }

    /// <summary>
    /// A delivery that ends while Undo is held down takes its chip away, which lets the toast drop back; it waits for the press to end, so
    /// a release on the spot still runs Undo, and only then takes its new place.
    /// </summary>
    [Fact]
    public void TheToastStaysUnderAPressedButtonUntilTheRelease( )
    {
        var s = Delivering( Deleted( ) );
        var request = s.Effects.OfType<CaptureScreen>( ).Single( );
        var undo = Node( s, "page-deleted:restore_deleted_scene" ).Center;

        s.Press( undo.X, undo.Y );
        s.Complete( request, new OperationMessage( "Copied screenshot" ) );

        Assert.DoesNotContain( "capture", s.Surfaces );
        Assert.Equal( undo, Node( s, "page-deleted:restore_deleted_scene" ).Center );

        s.Release( );

        Assert.Equal( 2, s.Session.Document.Scenes.Length );
    }

    /// <summary>
    /// An output resize cancels every press under way, a button's on the toast too: the toast takes its place on the new output at once, and
    /// the release that follows runs nothing, as for any other control.
    /// </summary>
    [Fact]
    public void AResizeEndsAPressOnTheToastLikeAnyOther( )
    {
        var s = Deleted( );
        var undo = Node( s, "page-deleted:restore_deleted_scene" ).Center;

        s.Press( undo.X, undo.Y );
        s.Effects.AddRange( s.App.ResizeViewport( new( 1000, 700 ) ).Effects );

        Assert.Equal( 692f, Node( s, "page-deleted" ).Bottom );

        s.Release( );

        Assert.Single( s.Session.Document.Scenes );
        Assert.Contains( "page-deleted", s.Surfaces );
    }

    /// <summary>Where a node is drawn: its bounds, moved by the slide aside its surface is making.</summary>
    private static Rect2 Drawn( Scenario s, string owner ) => Node( s, owner ).Translate( Offset( s, owner ) );
}
