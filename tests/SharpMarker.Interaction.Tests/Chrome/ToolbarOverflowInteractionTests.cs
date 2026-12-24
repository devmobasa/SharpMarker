using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

public sealed class ToolbarOverflowInteractionTests
{

    [Fact]
    public void ToolbarPopupUsesAvailableHeightAndShortcutBadges( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) );
        s.App.OpenToolbarMenu( "overflow", new( 0, 0, 32, 32 ) );
        var nodes = s.App.Build( );
        Assert.DoesNotContain( nodes, node => node.Key.Owner == "toolbar-popup:scroll" );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual { Label: "Open command palette…", Shortcut: "Ctrl+K / Ctrl+Shift+P" } );
        Assert.Single( nodes.Where( node => node.Key.Owner.StartsWith( "toolbar-popup:", StringComparison.Ordinal ) &&
                                            node.Payload is WidgetVisual { Kind: WidgetKind.Panel } ) );
    }

    [Theory]
    [InlineData( 1280, false )]
    [InlineData( 240, true )]
    public void MoreRepeatsRedoOnlyWhenTheToolbarHasDroppedIt( float width, bool listed )
    {
        var s = Scenario.Start( size: new( width, 900 ) );
        Assert.Equal( !listed, s
            .App.Build( )
            .Any( node => node.Key.Owner ==
                          "toolbar:" +
                          s.App.Commands.Get( CommandNames.Redo )
                              .Id.Value ) );

        s.App.OpenToolbarMenu( "overflow", new( 0, 0, 32, 32 ) );
        var labels = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar-popup:", StringComparison.Ordinal ) )
            .Select( node => (node.Payload as WidgetVisual)?.Label )
            .ToArray( );

        Assert.Equal( listed, labels.Contains( "Redo" ) );
        Assert.Equal( ["Clear drawings", "Exit overlay"], labels.Where( label => label is "Clear drawings" or "Exit overlay" ) );
    }

    [Fact]
    public void ToolbarSettingsUseReadableNames( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) );
        scenario.App.OpenToolbarMenu( TokenNames.Settings, new( 100, 100, 150, 140 ) );
        var labels = scenario
            .App.Build( )
            .Where( n => n.Payload is WidgetVisual )
            .Select( n => (( WidgetVisual ) n.Payload).Label );

        Assert.Contains( "Pin toolbar", labels );
        Assert.Contains( "Icons", labels );
        Assert.Contains( "Quick colours", labels );
        Assert.Contains( "Remember toolbar", labels );
    }

    [Theory]
    [InlineData( ToolbarLayout.Regular )]
    [InlineData( ToolbarLayout.Advanced )]
    public void PolygonIsDiscoverableInTheRegularAndAdvancedToolbar( ToolbarLayout layout )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Layout = layout } }, size: new( 2400, 1200 ) );
        var shapes = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:shapes" ).Bounds;

        s
            .Press( shapes.Right - 6, shapes.Bottom - 6 )
            .Release( );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:tool.polygon" );
    }

    [Fact]
    public void TheRegularToolbarsShapesFlyOutChoosesAShapeAndShowsItOnItsButton( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var button = Shapes( s );
        Assert.True( button.Opens );
        Assert.False( button.Checked );
        Assert.Equal( "tool.rectangle", button.IconKey );

        var shapes = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:shapes" ).Bounds;

        s
            .Press( shapes.Right - 6, shapes.Bottom - 6 )
            .Release( );

        var rows = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar-popup:tool.", StringComparison.Ordinal ) )
            .Select( node => node.Key.Owner["toolbar-popup:".Length..] )
            .ToArray( );

        Assert.Equal( [
            "tool.rectangle", "tool.ellipse", "tool.triangle", "tool.parallelogram", "tool.rhombus", "tool.polygon",
            "tool.freeform-polygon", "tool.redaction", "tool.sticky-note", "tool.stamp"
        ], rows );

        var ellipse = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:tool.ellipse" ).Bounds.Center;

        s
            .Press( ellipse.X, ellipse.Y )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Equal( Tool.Ellipse, s.Session.Tools.CurrentTool );
        Assert.True( Shapes( s )
            .Checked );

        Assert.Equal( "tool.ellipse", Shapes( s )
            .IconKey );

        s.Command( CommandNames.EnterPenMode );

        Assert.False( Shapes( s )
            .Checked );

        Assert.Equal( "tool.ellipse", Shapes( s )
            .IconKey );

        static WidgetVisual Shapes( Scenario s ) =>
            Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "toolbar:shapes" )
                .Payload );
    }

    [Fact]
    public void NarrowToolbarKeepsArrowStyleAndHeadControlsReachableThroughOverflow( )
    {
        var s = Scenario
            .Start( size: new( 400, 600 ) )
            .Command( CommandNames.EnterArrowMode );

        var more = Assert.Single( s
            .App.Build( )
            .Where( node => node.Key.Owner == "toolbar:style-more" ) );

        s
            .Press( more.Bounds.Center.X, more.Bounds.Center.Y )
            .Release( );

        var nodes = s.App.Build( );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar-popup:arrow-style-curved" );
        var heads = nodes
            .Where( node => node.Key.Owner.StartsWith( "toolbar-popup:arrow-heads-", StringComparison.Ordinal ) )
            .ToArray( );

        Assert.Equal( 3, heads.Length );
        Assert.Single( heads
            .Select( node => node.Bounds.Top )
            .Distinct( ) );

        var start = heads.Single( node => node.Key.Owner == "toolbar-popup:arrow-heads-start" );
        s
            .Press( start.Bounds.Center.X, start.Bounds.Center.Y )
            .Release( );

        Assert.Equal( ArrowHeads.Start, s.Session.Tools.Arrow.Heads );
    }
}
