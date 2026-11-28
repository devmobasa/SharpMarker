using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TemporaryEraserSessionSwitchTests
{
    [Theory]
    [InlineData( "Default session", SessionFileAction.Home, false, false )]
    [InlineData( "Default session", SessionFileAction.Home, false, true )]
    [InlineData( "Open recent · Previous", SessionFileAction.Open, false, false )]
    [InlineData( "Open recent · Previous", SessionFileAction.Open, false, true )]
    [InlineData( "Clear session", SessionFileAction.Clear, false, false )]
    [InlineData( "Clear session", SessionFileAction.Clear, false, true )]
    [InlineData( "Clear session", SessionFileAction.Clear, true, false )]
    [InlineData( "Clear session", SessionFileAction.Clear, true, true )]
    public void ReplacingTheSessionKeepsTheUnderlyingToolsDuringAndAfterRelease(
        string label, SessionFileAction action, bool restoreTools, bool eraserEnd )
    {
        var s = Start( restoreTools );
        var tools = s.Session.Tools;
        var colors = s.Session.RecentColors;
        Hold( s, eraserEnd, true );
        var request = Request( s, label );
        Assert.Equal( action, request.Action );
        Assert.Equal( tools, request.Snapshot.Tools );
        var opened = Session.Create( "Opened" );
        if ( action == SessionFileAction.Clear )
        {
            opened = opened with { Info = request.Snapshot.Info, Tools = request.Snapshot.Tools, RecentColors = request.Snapshot.RecentColors };
        }

        s.Complete( request, new SessionFileResolved( opened, true, true, "Opened" ) );

        Assert.Same( opened.Document, s.Session.Document );
        Assert.Equal( tools, s.Session.Tools );
        Assert.Equal( colors, s.Session.RecentColors );
        AssertTool( s, Tool.Highlighter );
        Hold( s, eraserEnd, false );
        AssertTool( s, Tool.Highlighter );
    }

    [Theory]
    [InlineData( "Default session", false )]
    [InlineData( "Default session", true )]
    [InlineData( "Open recent · Previous", false )]
    [InlineData( "Open recent · Previous", true )]
    public void RestoredToolsWinOverTheHoldAndItsRestoreTarget( string label, bool eraserEnd )
    {
        var s = Start( restoreTools: true );
        Hold( s, eraserEnd, true );
        var request = Request( s, label );
        var opened = Session.Create( "Opened" );

        s.Complete( request, new SessionFileResolved( opened, true, true, "Opened" ) );

        Assert.Same( opened, s.Session );
        AssertTool( s, Tool.Pen );
        Hold( s, eraserEnd, false );
        AssertTool( s, Tool.Pen );
    }

    [Theory]
    [InlineData( "New…", false )]
    [InlineData( "New…", true )]
    [InlineData( "Default session", false )]
    [InlineData( "Default session", true )]
    public void CreatedSessionsUseTheirConfiguredToolsAndEndTheOldHold( string label, bool eraserEnd )
    {
        var s = Start( restoreTools: false );
        Hold( s, eraserEnd, true );
        var request = Request( s, label );
        var created = s.App.CreateSession( "Created" );

        s.Complete( request, new SessionFileResolved( created, true, true, "Created" ) { Created = true } );

        Assert.Same( created, s.Session );
        AssertTool( s, Tool.Pen );
        Hold( s, eraserEnd, false );
        AssertTool( s, Tool.Pen );
    }

    private static Scenario Start( bool restoreTools )
    {
        var config = new AppConfig { Session = new( ) { RestoreToolState = restoreTools } };
        config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.hold-eraser" ), ["F12"] ) };
        var s = Scenario.Start( config );
        s.App.ConfigureSessions( new( "Current", Recent: [new( "Previous", "previous-token" )], FileOperationsAvailable: true, AtHome: false ) );
        s.Command( CommandNames.EnterHighlighterMode );
        s.Command( CommandNames.SetDrawingColor, new Rgba( 10, 20, 30 ) );

        return s;
    }

    private static void Hold( Scenario s, bool eraserEnd, bool held )
    {
        if ( eraserEnd )
        {
            TemporaryEraserTests.Near( s.App, LocalNames.EraserTool, held );
        }
        else
        {
            s.App.Handle( new KeyEvent( 0, KeyCode.F12, "", held, false, Modifiers.None ) );
        }

        if ( held )
        {
            Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        }
    }

    private static SessionFileRequest Request( Scenario s, string label )
    {
        s.Command( CommandNames.OpenSessionPanel );
        var button = s.App
            .Build( )
            .Single( node => node.Payload is WidgetVisual visual && visual.Label == label )
            .Bounds.Center;

        s
            .Press( button.X, button.Y )
            .Release( );

        if ( label == "New…" )
        {
            s
                .Text( "Created" )
                .Key( "Enter" );
        }

        return Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
    }

    private static void AssertTool( Scenario s, Tool expected )
    {
        Assert.Equal( expected, s.Session.Tools.CurrentTool );
        Assert.Equal( expected, s.App.PersistenceSnapshot.Tools.CurrentTool );
    }
}

file static class LocalNames
{
    internal const long EraserTool = 42;
}
