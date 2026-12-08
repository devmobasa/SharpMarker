using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber's Info, Clear and way home in the session panel: what each row asks of the worker and how its result lands.</summary>
public sealed class SessionPanelHomeTests
{
    private static Scenario Open( SessionPanelInfo info, AppConfig? config = null )
    {
        var s = Scenario.Start( config );
        s.App.ConfigureSessions( info );

        return s.Command( CommandNames.OpenSessionPanel );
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
    public void TheWayHomeNamesTheDefaultSessionAndIsOffWhileItIsActive( )
    {
        var s = Open( new( "default", FileOperationsAvailable: true ) );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Default session", Enabled: false } );
        Click( s, "Default session" );
        Assert.DoesNotContain( s.Effects, effect => effect is SessionFileRequest );
    }

    [Fact]
    public void AwayFromHomeTheRowReturnsToTheSessionChosenAtLaunchAsOpenWould( )
    {
        var s = Open( new( "Other", FileOperationsAvailable: true, HomeName: "Lecture 4", AtHome: false ) );

        Click( s, "Back to Lecture 4" );

        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.Home, request.Action );
        Assert.Null( request.Target );
        Assert.False( request.Choosing );
        var home = Session.Create( "Lecture 4" );
        s.Complete( request, new SessionFileResolved( home, true, true, "Returned to Lecture 4" ) );
        Assert.Same( home, s.Session );
        Assert.DoesNotContain( "sessions", s.Surfaces );
        Assert.Single( s.Effects.OfType<SessionFileAccepted>( ) );
    }

    [Fact]
    public void InfoAsksTheWorkerAndKeepsTheSessionAndThePanel( )
    {
        var s = Open( new( "Lecture", FileOperationsAvailable: true ) );
        var before = s.Session;

        Click( s, "Session info" );

        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.Info, request.Action );
        s.Complete( request, new SessionFileResolved( before, false, true, "Session Lecture: 12.0 KiB" ) );
        Assert.Same( before, s.Session );
        Assert.Contains( "sessions", s.Surfaces );
        Assert.Single( s.Effects.OfType<SessionFileAccepted>( ) );
    }

    [Fact]
    public void ClearReplacesTheDrawingWithTheEmptySessionTheWorkerReturns( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        s.App.ConfigureSessions( new( "Lecture", FileOperationsAvailable: true ) );
        s.Command( CommandNames.OpenSessionPanel );
        Click( s, "Clear session" );

        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.Clear, request.Action );
        Assert.Single( request.Snapshot.Document.Active.Shapes );
        var empty = Session.Create( "Lecture" ) with { Info = s.Session.Info, Tools = s.Session.Tools };
        s.Complete( request, new SessionFileResolved( empty, true, true, "Cleared session Lecture" ) );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( s.Session.Info.Id, request.Snapshot.Info.Id );
    }

    [Fact]
    public void ClearRequiresLeavingThePracticeBoardFirst( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.ConfigureSessions( new( "Lecture", FileOperationsAvailable: true ) );
        var original = s.Session;
        s.Command( CommandNames.ReplayTour );
        s.Command( CommandNames.OpenSessionPanel );

        Click( s, "Clear session" );

        Assert.Empty( s.Effects.OfType<SessionFileRequest>( ) );
        Assert.Same( original, s.App.DrawingBeforeTour );
        Assert.Contains( "Skip tour", s.App.State.Notices.Text );

        s.Key( TestKeys.Escape );
        s.Key( TestKeys.ShiftEscape );
        s.Command( CommandNames.OpenSessionPanel );
        Click( s, "Clear session" );

        Assert.Equal( SessionFileAction.Clear, Assert.Single( s.Effects.OfType<SessionFileRequest>( ) ).Action );
    }

    [Fact]
    public void WithoutRestoredToolsAnOpenedSessionKeepsTheToolsInUse( )
    {
        var config = new AppConfig { Session = new( ) { RestoreToolState = false } };
        var s = Open( new( "Current", FileOperationsAvailable: true ), config );
        s.Key( "Escape" );
        s.Command( CommandNames.EnterHighlighterMode );
        var tools = s.Session.Tools;
        s.Command( CommandNames.OpenSessionPanel );
        Click( s, "Open…" );
        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        var saved = Session.Create( "Opened" );

        s.Complete( request, new SessionFileResolved( saved, true, true, "Opened" ) );

        Assert.Same( saved.Document, s.Session.Document );
        Assert.Equal( tools, s.Session.Tools );
        Assert.Equal( Tool.Highlighter, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void WithRestoredToolsAnOpenedSessionBringsItsOwnTools( )
    {
        var s = Open( new( "Current", FileOperationsAvailable: true ) );
        s.Key( "Escape" );
        s.Command( CommandNames.EnterHighlighterMode );
        s.Command( CommandNames.OpenSessionPanel );
        Click( s, "Open…" );
        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        var saved = Session.Create( "Opened" );

        s.Complete( request, new SessionFileResolved( saved, true, true, "Opened" ) );

        Assert.Same( saved, s.Session );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void BusyOrUnavailableFileOperationsLeaveTheNewRowsWithoutRequests( )
    {
        var s = Open( new( "Lecture", FileOperationsAvailable: false, Conflict: "Locked elsewhere", HomeName: "Home", AtHome: false ) );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Session info", Enabled: false } );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Clear session", Enabled: false } );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Back to Home", Enabled: false } );
        Click( s, "Clear session" );
        Assert.DoesNotContain( s.Effects, effect => effect is SessionFileRequest );
    }
}
