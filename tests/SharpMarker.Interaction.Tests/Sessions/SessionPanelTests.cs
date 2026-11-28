using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SessionPanelTests
{
    private static Scenario Start( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureSessions( new( "Demonstration", FileOperationsAvailable: true ) );

        return s;
    }

    private static void Click( Scenario s, string label )
    {
        var node = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual visual && visual.Label == label );

        s
            .Press( node.Bounds.Center.X, node.Bounds.Center.Y )
            .Release( );
    }

    [Fact]
    public void NavigationSkipsDisabledSaveInBothDirectionsAndReachesRecentSessions( )
    {
        var config = new SharpMarker.Config.AppConfig { Session = new( ) { Save = false } };
        var s = Scenario.Start( config );
        s.App.ConfigureSessions( new( "Current", Recent: [new( "Previous", "token" )], FileOperationsAvailable: true ) );
        s
            .Command( CommandNames.OpenSessionPanel )
            .Key( TestKeys.ArrowDown )
            .Key( TestKeys.ArrowDown );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Save As…", Focused: true } );
        s.Key( TestKeys.ArrowDown );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Rename…", Focused: true } );
        s.Key( TestKeys.ArrowDown );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Save sanitized copy…", Focused: true } );
        s.Key( TestKeys.ArrowDown );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Session info", Focused: true } );
        s.Key( TestKeys.ArrowDown );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Clear session", Focused: true } );
        s.Key( TestKeys.ArrowDown );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Open recent · Previous", Focused: true } );
        s
            .Key( TestKeys.ArrowUp )
            .Key( TestKeys.ArrowUp )
            .Key( TestKeys.ArrowUp )
            .Key( TestKeys.ArrowUp )
            .Key( TestKeys.ArrowUp )
            .Key( TestKeys.ArrowUp );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Open…", Focused: true } );
    }

    [Fact]
    public void PanelOpensFromCatalogueAndOpenRequestsADialogWithoutChangingDrawing( )
    {
        var s = Start( )
            .Command( CommandNames.OpenSessionPanel );

        Assert.Contains( TestSurfaceNames.Sessions, s.Surfaces );
        var before = s.Session;
        Click( s, "Open…" );
        Assert.Single( s.Effects, effect => effect is SessionFileRequest );
        Assert.Same( before, s.Session );
        s.Key( TestKeys.Escape );
        Assert.Contains( s.Effects, effect => effect is CancelOperation );
    }

    [Fact]
    public void AnAcceptedSessionReplacesTheModelAndClearsSelectionAndTheOldView( )
    {
        var s = Start( )
            .Press( 200, 200 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.OpenSessionPanel );

        Click( s, "Open…" );
        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        var next = SharpMarker.Domain.Session.Create( "Opened" );
        s.Complete( request, new SessionFileResolved( next, true, true, "Opened" ) );
        Assert.Same( next, s.Session );
        Assert.Empty( s.App.State.Selection );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.DoesNotContain( "session-file", s.Surfaces );
        Assert.Single( s.Effects.OfType<SessionFileAccepted>( ) );
    }

    [Fact]
    public void HidingCommitsTypedTextCancelsOperationsAndRetiresHeldKeys( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Key( TestKeys.ArrowRight );

        var before = s.Scene;
        s.Effects.AddRange( s.App.Suspend( )
            .Effects );

        s.Key( TestKeys.ArrowRight, repeat: true );
        Assert.Equal( before, s.Scene );
        var typed = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "Keep on hide" );

        typed.Effects.AddRange( typed.App.Suspend( )
            .Effects );

        Assert.Equal( "Keep on hide", Assert.IsType<SharpMarker.Domain.TextShape>( Assert.Single( typed.Scene.Shapes ) )
            .Text );

        typed.Command( CommandNames.ImportImageScene );
        var pending = Assert.Single( typed.Effects.OfType<OpenFileDialog>( ) );
        typed.Effects.AddRange( typed.App.Suspend( )
            .Effects );

        Assert.Contains( typed.Effects, effect => effect is CancelOperation cancel && cancel.Operation == pending.Operation );
    }

    [Fact]
    public void SaveAsRequiresANameAndEscapeDoesNotWriteAnything( )
    {
        var s = Start( )
            .Command( CommandNames.OpenSessionPanel );

        Click( s, "Save As…" );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( s.Effects, effect => effect is SessionFileRequest );
        Click( s, "Save As…" );
        s
            .Text( "Demonstration" )
            .Key( TestKeys.Enter );

        Assert.Single( s.Effects, effect => effect is SessionFileRequest );
    }

    [Fact]
    public void ForgetRecentPublishesMetadataOnlyForAnAcceptedCompletion( )
    {
        var s = Start( );
        s.App.ConfigureSessions( new( "Current", Recent: [new( "Previous", "previous-token" )], FileOperationsAvailable: true ) );
        s.Command( CommandNames.OpenSessionPanel );
        Click( s, "Forget recent · Previous" );
        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        var before = s.Session;
        s.Complete( request, new SessionFileResolved( before, false, true, "Forgot recent" ) );
        Assert.Same( before, s.Session );
        Assert.Single( s.Effects.OfType<SessionFileAccepted>( ) );
        s.Effects.Clear( );
        s.Complete( request, new SessionFileResolved( before, false, true, "Late duplicate" ) );
        Assert.Empty( s.Effects.OfType<SessionFileAccepted>( ) );
    }

    [Fact]
    public void ConflictDisablesFileActionsAndShowsTheReason( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureSessions( new( "Demonstration", FileOperationsAvailable: false, Conflict: "Another process holds the session lock" ) );
        s.Command( CommandNames.OpenSessionPanel );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Open…", Enabled: false } );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Another process holds the session lock" } );
        Click( s, "Open…" );
        Assert.DoesNotContain( s.Effects, effect => effect is SessionFileRequest );
    }

    [Theory]
    [InlineData( "../outside" )]
    [InlineData( "" )]
    public void InvalidNamesKeepThePromptOpenWithoutSubmitting( string name )
    {
        var s = Start( )
            .Command( CommandNames.OpenSessionPanel );

        Click( s, "Rename…" );
        s
            .Text( name )
            .Key( TestKeys.Enter );

        Assert.Contains( "session-name", s.Surfaces );
        Assert.DoesNotContain( s.Effects, effect => effect is SessionFileRequest );
    }

    [Fact]
    public void RecentOpenUsesItsTokenAndFailedWorkerKeepsTheCurrentSession( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureSessions( new( "Current", Recent: [new( "Previous", "opaque-recent-token" )], FileOperationsAvailable: true ) );
        s.Command( CommandNames.OpenSessionPanel );
        Click( s, "Open recent · Previous" );
        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.Open, request.Action );
        Assert.Equal( "opaque-recent-token", request.Target );
        var before = s.Session;
        s.Complete( request, new OperationFailure( "The session is locked" ) );
        Assert.Same( before, s.Session );
        Assert.DoesNotContain( "session-file", s.Surfaces );
        Assert.Equal( "The session is locked", s.App.State.Notices.Text );
    }

    [Fact]
    public void SessionListRepeatStopsWhenPointerChangesTheFocusedRow( )
    {
        var s = Start( )
            .Command( CommandNames.OpenSessionPanel );

        s.Key( TestKeys.ArrowDown );
        Click( s, "New…" );
        s.Key( TestKeys.ArrowDown, repeat: true );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "New…", Focused: true } );
    }
}
