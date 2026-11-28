using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Regular and Advanced show the Polygon button as the Shapes fly-out, so every shape is on the toolbar. A click on the button's face picks
/// the shape it shows and its corner arrow opens the list. Advanced keeps buttons of its own for some shapes, and a tool with its own
/// button lights that button alone.
/// </summary>
public sealed class ToolbarShapesTests
{
    private const string ShapesButton = "toolbar:shapes";

    private const string ToolIds = "toolbar-popup:tool.";

    [Fact]
    public void AdvancedsFlyOutTakesThePolygonButtonsPlaceAndListsEveryShape( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Advanced } );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:tool.polygon" );

        ClickArrow( s );

        Assert.Equal( [
            "tool.rectangle", "tool.ellipse", "tool.triangle", "tool.parallelogram", "tool.rhombus", "tool.polygon", "tool.freeform-polygon",
            "tool.redaction", "tool.sticky-note", "tool.stamp"
        ], PopupTools( s ) );
    }

    [Fact]
    public void TheSimpleLayoutHasNoFlyOut( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Simple } );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == ShapesButton );
    }

    [Fact]
    public void AdvancedReachesAShapeThatHasNoButtonThroughTheFlyOut( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Advanced } );

        ClickArrow( s );
        Click( s, "toolbar-popup:tool.triangle" );

        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.True( Button( s, ShapesButton ).Checked );
    }

    [Fact]
    public void RegularReachesTheStampThroughTheFlyOutWithoutGrowing( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Regular } );
        var width = Node( s, "toolbar:tools:panel" ).Bounds.Width;

        ClickArrow( s );
        Click( s, "toolbar-popup:tool.stamp" );

        Assert.Equal( Tool.Stamp, s.Session.Tools.CurrentTool );
        Assert.Equal( "tool.stamp", Button( s, ShapesButton ).IconKey );
        Assert.Equal( width, Node( s, "toolbar:tools:panel" ).Bounds.Width );
    }

    [Fact]
    public void EveryRowOfTheFlyOutCarriesItsOwnIcon( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Regular } );

        ClickArrow( s );

        Assert.Equal( "‹ Shapes", Button( s, "toolbar-popup:back" ).Label );

        Assert.All( PopupTools( s ), id => Assert.Equal( id, Button( s, "toolbar-popup:" + id ).IconKey ) );
    }

    [Fact]
    public void TheFaceOfTheButtonPicksTheShapeItShows( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Regular } );

        ClickFace( s );

        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    [Fact]
    public void TheFacePicksTheLastShapeAgainAfterAnotherTool( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Regular } );

        ClickArrow( s );
        Click( s, "toolbar-popup:tool.rhombus" );

        Assert.True( Button( s, ShapesButton ).Checked );

        s.Command( CommandNames.EnterPenMode );

        Assert.Equal( "tool.rhombus", Button( s, ShapesButton ).IconKey );

        ClickFace( s );

        Assert.True( Button( s, ShapesButton ).Checked );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    /// <summary>A shape already in use gains nothing from being picked again, so the click goes where it can do something.</summary>
    [Fact]
    public void AClickOnTheFaceOfTheShapeInUseOpensTheList( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Regular } );

        ClickFace( s );
        ClickFace( s );

        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    [Fact]
    public void TheCornerArrowOpensTheListWhileTheShapeIsNotInUse( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Regular } );

        ClickArrow( s );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    /// <summary>The arrow is found through the toolbar's size, so a larger toolbar keeps it under the pointer.</summary>
    [Fact]
    public void TheCornerArrowFollowsTheToolbarsSize( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Regular, Scale = 1.5f } );

        ClickArrow( s );

        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    [Fact]
    public void TheKeyboardOpensTheList( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Regular } );

        s.Command( CommandNames.FocusToolbar );
        while ( !Button( s, ShapesButton ).Focused )
        {
            s.Key( TestKeys.Tab );
        }

        s.Key( TestKeys.Enter );

        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    [Fact]
    public void ATextButtonNamesNoShapeSoItOpensTheList( )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Layout = ToolbarLayout.Regular, UseIcons = false } }, size: new( 2400, 1200 ) );

        ClickFace( s );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    [Fact]
    public void TheTooltipSaysWhatTheFacePicksAndWhereTheListIs( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Regular } );
        var center = Node( s, ShapesButton ).Bounds.Center;

        s.Move( center.X, center.Y ).Advance( 1_000 );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Rectangle tool · corner arrow for all shapes" } );
    }

    [Fact]
    public void AdvancedLightsARectangleButtonAloneWhileItsToolIsActive( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Advanced } )
            .Command( CommandNames.EnterRectangleMode );

        Assert.True( Button( s, "toolbar:tool.rectangle" ).Checked );
        Assert.False( Button( s, ShapesButton ).Checked );
    }

    [Fact]
    public void AdvancedNeverShowsAShapeTwiceOnTheToolbar( )
    {
        var s = Start( new( ) { Layout = ToolbarLayout.Advanced } );

        Assert.Equal( "tool.polygon", Button( s, ShapesButton ).IconKey );

        s.Command( CommandNames.EnterEllipseMode );

        Assert.Equal( "tool.polygon", Button( s, ShapesButton ).IconKey );
    }

    /// <summary>Hiding the button leaves the fly-out as the way to the tool, so the fly-out stands for it again.</summary>
    [Fact]
    public void AHiddenButtonsToolLightsTheFlyOutInstead( )
    {
        var toolbar = new ToolbarConfig { Layout = ToolbarLayout.Advanced }.WithItemShownIn( ToolbarLayout.Advanced, CommandIds.ToolEllipse, false );
        var s = Start( toolbar )
            .Command( CommandNames.EnterEllipseMode );

        Assert.True( Button( s, ShapesButton ).Checked );
        Assert.Equal( "tool.ellipse", Button( s, ShapesButton ).IconKey );
    }

    [Fact]
    public void HidingPolygonInAdvancedHidesTheFlyOut( )
    {
        var toolbar = new ToolbarConfig { Layout = ToolbarLayout.Advanced }.WithItemShownIn( ToolbarLayout.Advanced, CommandIds.ToolPolygon, false );
        var s = Start( toolbar );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == ShapesButton );
    }

    private static Scenario Start( ToolbarConfig toolbar ) => Scenario.Start( new AppConfig { Toolbar = toolbar }, size: new( 1600, 900 ) );

    private static string[] PopupTools( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( ToolIds, StringComparison.Ordinal ) )
            .OrderBy( node => node.Bounds.Top )
            .Select( node => node.Key.Owner["toolbar-popup:".Length..] )
    ];

    private static DisplayNode Node( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner );

    private static WidgetVisual Button( Scenario s, string owner ) => Assert.IsType<WidgetVisual>( Node( s, owner ).Payload );

    private static void ClickFace( Scenario s ) => Click( s, ShapesButton );

    private static void ClickArrow( Scenario s )
    {
        var bounds = Node( s, ShapesButton ).Bounds;

        s.Press( bounds.Right - 6, bounds.Bottom - 6 ).Release( );
    }

    private static void Click( Scenario s, string owner )
    {
        var center = Node( s, owner ).Bounds.Center;

        s.Press( center.X, center.Y ).Release( );
    }
}
