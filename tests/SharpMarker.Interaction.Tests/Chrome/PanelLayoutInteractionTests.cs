using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PanelLayoutInteractionTests
{
    [Theory]
    [InlineData( CommandNames.ToggleHelp )]
    [InlineData( CommandNames.OpenSessionPanel )]
    [InlineData( CommandNames.OpenSelectionProperties )]
    public void NarrowPanelsReserveEightPixelSideMargins( string command )
    {
        var s = Scenario
            .Start( size: new( 400, 600 ) )
            .Press( 200, 300 )
            .Move( 230, 320 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( command );

        var panels = s
            .App.Build( )
            .Where( node => node is { Payload: WidgetVisual { Kind: WidgetKind.Panel }, Key.Owner: "properties:panel" or "help:panel" or "sessions:panel" } )
            .ToArray( );

        Assert.NotEmpty( panels );
        Assert.All( panels, panel => Assert.True( panel.Bounds is { Left: >= 8, Right: <= 392 }, panel.Key.ToString( ) ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleSceneList, TestSurfaceNames.Boards )]
    [InlineData( CommandNames.ToggleHelp, TestSurfaceNames.Help )]
    [InlineData( CommandNames.OpenSelectionProperties, TestSurfaceNames.Properties )]
    [InlineData( CommandNames.OpenSessionPanel, TestSurfaceNames.Sessions )]
    public void OpeningAPanelClearsToolbarKeyboardFocus( string command, string panel )
    {
        var scenario = Scenario.Start( );
        scenario
            .Press( 500, 300 )
            .Move( 540, 340 )
            .Release( );

        scenario
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        scenario.Command( CommandNames.FocusToolbar );
        Assert.True( scenario.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.Toolbar )
            .WantsKeys );

        scenario.Command( command );
        Assert.False( scenario.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.Toolbar )
            .WantsKeys );

        Assert.Equal( panel, scenario.App.Router.ResolveKeyOwner( new KeyEvent( 0, KeyCode.ArrowDown, "", true, false, Modifiers.None ) )
            .Surface?.Value );
    }

    [Fact]
    public void ACompletionNoticeCannotCoverTheOpenHelpFooterWhenStatusIsDisabled( )
    {
        var scenario = Scenario
            .Start( size: new( 400, 600 ) )
            .Command( CommandNames.ToggleStatusBar )
            .Command( CommandNames.ToggleHelp );

        Assert.DoesNotContain( scenario.App.Build( ), node => node.Key.Owner == TestNodeNames.Status );
        scenario.Send( new InputNotice( 0, new DiagnosticWorkerNotice( "Settings closed" ) ) );
        var nodes = scenario.App.Build( );
        Assert.True( nodes.Single( node => node.Key.Owner == "help:footer" )
                         .Bounds.Bottom <=
                     nodes.Single( node => node.Key.Owner == TestNodeNames.Status )
                         .Bounds.Top );
    }

    [Theory]
    [InlineData( CommandNames.OpenSelectionProperties, "properties:" )]
    [InlineData( CommandNames.OpenCommandPalette, "palette:" )]
    public void PanelsStayInTheFreeAreaAndScrollingKeepsRowsReachable( string command, string owner )
    {
        var s = PanelScenario
            .Selected( )
            .Command( command );

        var frame = s.App.Build( );
        var toolbarBottom = frame
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) )
            .Max( node => node.Bounds.Bottom );

        var rows = frame
            .Where( node => node.Key.Owner.StartsWith( owner, StringComparison.Ordinal ) )
            .ToArray( );

        Assert.All( rows, node => Assert.InRange( node.Bounds.Top, toolbarBottom + 8, 568 ) );
        Assert.All( rows, node => Assert.True( node.Bounds.Bottom <= 568 ) );
        var bottom = rows.MaxBy( node => node.Bounds.Bottom )!;
        s
            .Move( bottom.Bounds.Center.X, bottom.Bounds.Center.Y )
            .Scroll( -20 );

        Assert.NotEmpty( s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( owner, StringComparison.Ordinal ) ) );
    }

    [Theory]
    [InlineData( "menu" )]
    [InlineData( "properties" )]
    [InlineData( "toolbar-popup" )]
    [InlineData( "help" )]
    public void ScrollablePanelsShowProgressAndKeepTheLastRowsReachable( string panel )
    {
        var session = Session.Create( );
        var app = Scenario.Start( session: session, size: new( 800, 320 ) );
        if ( panel == "properties" )
        {
            app
                .Command( CommandNames.EnterRectangleMode )
                .Press( 400, 160 )
                .Move( 450, 190 )
                .Release( )
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects );
        }

        if ( panel == "menu" )
        {
            app
                .Press( 300, 200, button: MouseButton.Right )
                .Release( button: MouseButton.Right );
        }
        else if ( panel == "toolbar-popup" )
        {
            app.App.OpenToolbarMenu( "overflow", new( 300, 100, 330, 120 ) );
        }
        else
        {
            app.Command( panel == "help" ? "toggle_help" : "open_selection_properties" );
        }

        var frame = app.App.Build( );
        var indicator = Assert.Single( frame.Where( node => node.Key.Owner == panel + ":scroll" ) );
        var before = Assert.IsType<ScrollVisual>( indicator.Payload ).Offset;

        app
            .Move( indicator.Bounds.Left + 2, indicator.Bounds.Bottom - 8 )
            .Scroll( -100 );

        var after = Assert.Single( app
            .App.Build( )
            .Where( node => node.Key.Owner == panel + ":scroll" ) );

        Assert.True( Assert.IsType<ScrollVisual>( after.Payload )
                         .Offset >
                     before );

        if ( panel == "menu" )
        {
            Assert.Contains( app.App.Build( ), node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "Exit overlay" } );
        }
    }

    [Theory]
    [InlineData( "picker" )]
    [InlineData( "palette" )]
    [InlineData( "menu" )]
    public void OpenPanelsFollowTheResizedViewport( string panel )
    {
        var s = Scenario.Start( size: new( 1280, 720 ) );
        if ( panel == "picker" )
        {
            s.App.OpenColorPicker( );
        }
        else if ( panel == "palette" )
        {
            s.Command( CommandNames.OpenCommandPalette );
        }
        else
        {
            s
                .Press( 1000, 500, button: MouseButton.Right )
                .Release( button: MouseButton.Right );
        }

        s.App.ResizeViewport( new( 400, 300 ) );
        Assert.All( s
            .App.Build( )
            .Where( node => node.Key.Owner == panel || node.Key.Owner.StartsWith( panel + ":", StringComparison.Ordinal ) ), node =>
        {
            Assert.InRange( node.Bounds.Left, 0, 400 );
            Assert.InRange( node.Bounds.Right, 0, 400 );
            Assert.InRange( node.Bounds.Top, 0, 300 );
            Assert.InRange( node.Bounds.Bottom, 0, 300 );
        } );
    }
}
