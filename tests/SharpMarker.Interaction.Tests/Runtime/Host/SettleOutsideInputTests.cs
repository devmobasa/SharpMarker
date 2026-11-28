using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Frames only draw, so whatever changes Spotlight's magnification from outside a command settles at once: a worker's result arriving, as
/// another session opening, and the platform showing another page each say the desktop must be frozen to magnify, with no further input or
/// frame. A picker opened from outside ends the drag-tool hint the same way.
/// </summary>
public sealed class SettleOutsideInputTests
{
    private static readonly string FreezeToMagnify = UiText.English.ChromeNotices.FreezeTheScreenToPreviewSpotlightMagnification;

    [Fact]
    public void AnotherSessionArrivingOnTheLiveDesktopSaysSpotlightNeedsAFreeze( )
    {
        var s = MagnifyingOnABoard( );
        var operation = s.App.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        Assert.True( operation.Accepted );

        s.Complete( operation.Id, OperationCompletion.Of( new SessionFileResolved( Session.Create( "Replacement" ), true, true, "Opened" ) ) );

        Assert.True( s.App.State.Backdrop.IsLive );
        Assert.Equal( PresentationMode.Spotlight, s.App.PresentationMode );
        Assert.Equal( FreezeToMagnify, s.App.State.Notices.Text );
    }

    [Fact]
    public void ThePlatformShowingTheLiveDesktopsPageSaysSpotlightNeedsAFreeze( )
    {
        var s = MagnifyingOnABoard( );
        var desktop = s.Session.Document.Scenes.First( scene => scene.Board == BoardId.Overlay ).Id;

        s.App.ShowPage( desktop );

        Assert.Equal( desktop, s.App.ActivePage );
        Assert.Equal( FreezeToMagnify, s.App.State.Notices.Text );
    }

    /// <summary>The toolbar highlights the drag tool while a modifier is held; a picker opened from outside ends the hint, highlight and all.</summary>
    [Fact]
    public void APickerOpenedFromOutsideEndsTheDragToolHint( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: new( 1280, 800 ) )
            .Move( 600, 450 );

        var resting = Shapes( s );
        s.Move( 600, 450, Modifiers.Ctrl );
        Assert.True( Shapes( s ).Checked );

        s.App.OpenColorPicker( );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "drag-tool:badge" );
        Assert.Equal( resting.Checked, Shapes( s ).Checked );
        Assert.Equal( resting.IconKey, Shapes( s ).IconKey );
    }

    private static WidgetVisual Shapes( Scenario s ) => Assert.IsType<WidgetVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == "toolbar:shapes" ).Payload );

    /// <summary>Spotlight on with magnification over a board, where it can magnify without a freeze, and no notice left showing.</summary>
    private static Scenario MagnifyingOnABoard( )
    {
        var config = Scenario.StillToolbar( ) with { Overlay = new( ) { SpotlightMagnification = 2 } };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ToggleSpotlight )
            .Advance( 60_000 );

        Assert.False( s.App.State.Backdrop.IsLive );
        Assert.Equal( PresentationMode.Spotlight, s.App.PresentationMode );
        Assert.Null( s.App.State.Notices.Text );

        return s;
    }
}
