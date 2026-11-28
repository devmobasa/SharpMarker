using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A hidden button leaves nothing on the toolbar, so hiding offers it back and the toolbar's menu says how many are gone.</summary>
public sealed class ToolbarHiddenItemsTests
{
    private const string Toast = "toast:toolbar-item-hidden";

    private const string UndoButton = "toast:toolbar-item-hidden:undo-hide";

    [Fact]
    public void HidingAButtonSaysSoAndUndoPutsItBack( )
    {
        var s = Start( );

        Hide( s, "toolbar:tool.pen", "tool.pen" );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Pen tool hidden" } );
        Assert.False( s.App.State.Toolbar.ShownIn( ToolbarLayout.Regular, "tool.pen" ) );

        Click( s, UndoButton );

        Assert.True( s.App.State.Toolbar.ShownIn( ToolbarLayout.Regular, "tool.pen" ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar:tool.pen" );
        Assert.True( s.Effects.OfType<SaveToolbar>( ).Last( ).Config.ShownIn( ToolbarLayout.Regular, "tool.pen" ) );
        Assert.DoesNotContain( Toast, s.Surfaces );
    }

    [Fact]
    public void TheFlyOutIsHiddenUnderTheNameTheToolbarGivesIt( )
    {
        var s = Start( );

        Hide( s, "toolbar:shapes", "tool.polygon" );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Shapes hidden" } );
    }

    [Fact]
    public void UndoRestoresTheLayoutItWasHiddenFromAfterALayoutChange( )
    {
        var s = Start( );

        Hide( s, "toolbar:tool.pen", "tool.pen" );
        s.App.ConfigureToolbar( s.App.State.Toolbar with { Layout = ToolbarLayout.Advanced } );
        Click( s, UndoButton );

        Assert.True( s.App.State.Toolbar.ShownIn( ToolbarLayout.Regular, "tool.pen" ) );
    }

    [Fact]
    public void TheNoticeClosesOnceTheButtonIsBackAnotherWay( )
    {
        var s = Start( );

        Hide( s, "toolbar:tool.pen", "tool.pen" );
        s.App.ConfigureToolbar( s.App.State.Toolbar.WithItemShownIn( ToolbarLayout.Regular, "tool.pen", true ) );
        s.Advance( 1 );

        Assert.DoesNotContain( Toast, s.Surfaces );
    }

    [Fact]
    public void TheToolbarMenuHasNoHiddenRowWhileNothingIsHidden( )
    {
        var s = Start( );

        OpenToolbarMenu( s );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:hidden-items" );
    }

    [Fact]
    public void TheToolbarMenuCountsOnlyThisLayoutsHiddenItems( )
    {
        var toolbar = new ToolbarConfig( )
            .WithItemShownIn( ToolbarLayout.Regular, "tool.pen", false )
            .WithItemShownIn( ToolbarLayout.Regular, "tool.text", false )
            .WithItemShownIn( ToolbarLayout.Advanced, "tool.rectangle", false );

        var s = Start( toolbar );

        OpenToolbarMenu( s );

        var row = Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:hidden-items" )
            .Payload );

        Assert.Equal( "2 hidden…", row.Label );
    }

    [Fact]
    public void TheHiddenRowOpensCustomize( )
    {
        var s = Start( new ToolbarConfig( ).WithItemShownIn( ToolbarLayout.Regular, "tool.pen", false ) );

        OpenToolbarMenu( s );
        Click( s, "toolbar-popup:hidden-items" );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:show:tool.pen" );
    }

    private static Scenario Start( ToolbarConfig? toolbar = null ) =>
        Scenario.Start( new AppConfig { Toolbar = toolbar ?? new( ) }, size: new( 1600, 900 ) );

    private static void Hide( Scenario s, string button, string id )
    {
        OpenMenu( s, s.App.Build( ).Single( node => node.Key.Owner == button ).Bounds.Center );
        Click( s, "toolbar-popup:chrome:hide-item:" + id );
    }

    private static void OpenToolbarMenu( Scenario s )
    {
        var grip = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( "toolbar:grip", StringComparison.Ordinal ) );

        OpenMenu( s, grip.Bounds.Center );
    }

    private static void OpenMenu( Scenario s, SharpMarker.Domain.Point2 at ) =>
        s.Press( at.X, at.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );

    private static void Click( Scenario s, string owner )
    {
        var center = s
            .App.Build( )
            .Single( node => node.Key.Owner == owner )
            .Bounds.Center;

        s.Press( center.X, center.Y ).Release( );
    }
}
