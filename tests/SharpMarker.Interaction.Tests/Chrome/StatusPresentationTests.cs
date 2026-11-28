using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class StatusPresentationTests
{

    [Fact]
    public void StatusHasOneToolSegmentAndOmitsAnUnboundHelpHint( )
    {
        var config = new AppConfig
        {
            Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( new CommandCatalog( new( ),
                 UiText.English.Commands, UiText.English.Drag ).Get( CommandNames.ToggleHelp )
                .Id, [] )
        };

        var s = Scenario.Start( config );
        var status = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<StatusVisual>( )
            .Single( );

        Assert.StartsWith( "● Pen · ", status.Text );
        Assert.DoesNotContain( "Help", status.Text );
    }

    private static DisplayNode Node( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner );

    [Fact]
    public void TheStatusPillHugsItsLineAndStaysOnANarrowOutput( )
    {
        var s = Scenario.Start( );
        var pill = Node( s, TestNodeNames.Status ).Bounds;

        Assert.Equal( (8f, 568f, 592f), (pill.Left, pill.Top, pill.Bottom) );
        Assert.InRange( pill.Right, 100, 400 );

        s.Send( new InputNotice( 0, new DiagnosticWorkerNotice( "Settings closed" ) ) );
        Assert.True( Node( s, TestNodeNames.Status )
                         .Bounds.Right >
                     pill.Right );

        // On a narrow output Help steps aside, as wayscriber's optional chips do, and the pill hugs the rest; the text still names it.
        var narrow = Node( Scenario.Start( size: new( 160, 400 ) ), TestNodeNames.Status );
        Assert.Equal( (8f, 392f), (narrow.Bounds.Left, narrow.Bounds.Bottom) );
        Assert.InRange( narrow.Bounds.Right, 60, 152 );
        var line = Assert.IsType<StatusVisual>( narrow.Payload );
        Assert.DoesNotContain( line.Parts, part => part.Segment.Action == StatusAction.Help );
        Assert.Contains( "Help", line.Text );
    }

    [Fact]
    public void StatusUsesFriendlyToolNamesAndNoticeStaysWhenStatusIsHidden( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterObjectEraserMode );

        Assert.Contains( "Object eraser", (( StatusVisual ) Node( s, TestNodeNames.Status )
            .Payload).Text );

        s
            .Command( CommandNames.ToggleStatusBar )
            .Send( new InputNotice( 0, new DiagnosticWorkerNotice( "Session is locked by another process" ) ) );

        Assert.Equal( "Session is locked by another process", (( StatusVisual ) Node( s, TestNodeNames.Status )
            .Payload).Notice );

        s.Advance( 10000 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.Status );
    }

    [Fact]
    public void ToolSpecificPillStatusAndPresentationKeepUsefulState( )
    {
        var config = new AppConfig { Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( new( "present.toggle-help" ), ["F2"] ) };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.ToggleLaserPointer );

        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        s
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.EnterTextMode );

        var nodes = s.App.Build( );
        Assert.DoesNotContain( nodes, node => node.Key.Owner is "toolbar:width" or "toolbar:fill" );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar:font" );
        var status = Assert.IsType<StatusVisual>( nodes.Single( node => node.Key.Owner == TestNodeNames.Status )
                .Payload ).Text;

        Assert.Contains( "●", status );
        Assert.Contains( "20 px", status );
        Assert.Contains( "F2 Help", status );
    }
}
