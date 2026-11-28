using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TemporaryEraserPersistenceTests
{
    [Theory]
    [InlineData( "Save As…", SessionFileAction.SaveAs )]
    [InlineData( "Rename…", SessionFileAction.Rename )]
    [InlineData( "Save sanitized copy…", SessionFileAction.Sanitized )]
    public void SessionFileRequestsCarryTheRealToolAndAdoptionKeepsALiveHold( string label, SessionFileAction action )
    {
        var s = Scenario.Start( );
        s.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true ) );
        s.Command( CommandNames.EnterStickyNoteMode );
        TemporaryEraserTests.Barrel( s.App, true );
        s.Command( CommandNames.OpenSessionPanel );
        var button = s.App
            .Build( )
            .Single( node => node.Payload is WidgetVisual visual && visual.Label == label ).Bounds.Center;

        s
            .Press( button.X, button.Y )
            .Release( )
            .Text( "Copied" )
            .Key( TestKeys.Enter );

        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( action, request.Action );
        Assert.Equal( Tool.Text, request.Snapshot.Tools.CurrentTool );
        Assert.Equal( Tool.Eraser, TemporaryEraserTests.Current( s.App ) );
        var copy = request.Snapshot with { Info = request.Snapshot.Info with { Name = "Copied" } };
        s.Complete( request, new SessionFileResolved( copy, action != SessionFileAction.Sanitized, true, "Saved" ) );
        Assert.Equal( Tool.Eraser, TemporaryEraserTests.Current( s.App ) );
        Assert.Equal( Tool.Text, s.App.PersistenceSnapshot.Tools.CurrentTool );
        TemporaryEraserTests.Barrel( s.App, false );
        Assert.Equal( Tool.Text, TemporaryEraserTests.Current( s.App ) );
        Assert.True( s.App.State.StickyNoteArmed );
    }

    [Fact]
    public void OpeningAnotherSessionDoesNotRestoreTheOldToolWhenItsHolderEnds( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true ) );
        s.Command( CommandNames.EnterStickyNoteMode );
        TemporaryEraserTests.Barrel( s.App, true );
        s.Command( CommandNames.OpenSessionPanel );
        var button = s.App
            .Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Open…" } ).Bounds.Center;

        s
            .Press( button.X, button.Y )
            .Release( );
        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        var next = Session.Create( );
        next = next with { Tools = next.Tools with { CurrentTool = Tool.Select } };
        s.Complete( request, new SessionFileResolved( next, true, true, "Opened" ) );
        TemporaryEraserTests.Barrel( s.App, false );

        Assert.Same( next, s.Session );
        Assert.Equal( Tool.Select, TemporaryEraserTests.Current( s.App ) );
    }
}
