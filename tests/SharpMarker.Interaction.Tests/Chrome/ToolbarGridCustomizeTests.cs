using SharpMarker.Config;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.ToolbarGridSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Customize lists every layout's items with a checkbox per layout, a dash where a layout lacks the item, and orders the union.</summary>
public sealed class ToolbarGridCustomizeTests
{
    private static readonly ToolbarLayout[] Layouts = [ToolbarLayout.Simple, ToolbarLayout.Regular, ToolbarLayout.Advanced];

    [Fact]
    public void ThereIsNoScopeSwitchSharedListOrShowAll( )
    {
        var s = Open( "customize" );

        foreach ( var id in new[] { "scope-row", "scope-all-button", "scope-only-button", "shared-list", "show-all" } )
        {
            Assert.False( Has( s, id ), id );
        }

        Assert.Equal( "Drag to reorder", Visual( s, "customize-hint" ).Label );
        Assert.Equal( ["Simple", "Regular", "Advanced"], Layouts.Select( layout => Visual( s, "head:" + layout ).Label ) );
    }

    [Fact]
    public void TheListHoldsItemsTheCurrentLayoutLacksWithADashInItsColumn( )
    {
        var s = Open( "customize" );

        Assert.True( Has( s, "show:tool.rectangle" ) );
        Assert.Equal( "—", Visual( s, "dash:tool.rectangle:Simple" ).Label );
        Assert.Equal( "—", Visual( s, "dash:tool.rectangle:Regular" ).Label );
        Assert.False( Has( s, "cell:tool.rectangle:Simple" ) );
        Assert.False( Visual( s, "dash:tool.rectangle:Simple" ).Enabled );
        Assert.True( Has( s, "cell:tool.rectangle:Advanced" ) );
        Assert.All( Layouts, layout => Assert.True( Has( s, "cell:tool.pen:" + layout ), layout.ToString( ) ) );
    }

    [Fact]
    public void ADashTakesNoFocus( )
    {
        var s = Open( "customize" );

        for ( var tab = 0; tab < 200 && Focused( s ) != "earlier:app.exit"; tab++ )
        {
            s.Key( TestKeys.Tab );

            Assert.False( Focused( s )?.StartsWith( "dash:", StringComparison.Ordinal ) ?? false );
        }

        Assert.Equal( "earlier:app.exit", Focused( s ) );
    }

    [Fact]
    public void TheCurrentLayoutsColumnIsHighlightedAndFollowsTheLayout( )
    {
        foreach ( var current in Layouts )
        {
            var s = Open( "customize", current );

            Assert.All( Layouts, layout => Assert.Equal( layout == current, Visual( s, "head:" + layout ).Current ) );
            Assert.All( Layouts, layout => Assert.Equal( layout == current, Visual( s, "cell:tool.pen:" + layout ).Current ) );
        }
    }

    [Fact]
    public void ACellEditsOnlyItsLayoutAndTheToolbarUpdatesAtOnce( )
    {
        var s = Open( "customize" );

        Click( s, "cell:tool.pen:Regular" );

        var toolbar = s.App.State.Toolbar;
        Assert.True( toolbar.ShownIn( ToolbarLayout.Simple, CommandIds.ToolPen ) );
        Assert.False( toolbar.ShownIn( ToolbarLayout.Regular, CommandIds.ToolPen ) );
        Assert.True( toolbar.ShownIn( ToolbarLayout.Advanced, CommandIds.ToolPen ) );
        Assert.True( Visual( s, "cell:tool.pen:Simple" ).Checked );
        Assert.False( Visual( s, "cell:tool.pen:Regular" ).Checked );
        Assert.NotNull( ToolbarVisual( s, CommandIds.ToolPen ) );

        Click( s, "cell:tool.pen:Simple" );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ToolbarPen );
    }

    [Fact]
    public void AnItemRowTogglesMixedToAllShownAndAllShownToAllHidden( )
    {
        var s = Open( "customize", toolbar: new ToolbarConfig( ).WithItemShownIn( ToolbarLayout.Advanced, CommandIds.ToolPen, false ) );

        Click( s, "show:tool.pen" );

        Assert.All( Layouts, layout => Assert.True( s.App.State.Toolbar.ShownIn( layout, CommandIds.ToolPen ) ) );

        Click( s, "show:tool.pen" );

        Assert.All( Layouts, layout => Assert.False( s.App.State.Toolbar.ShownIn( layout, CommandIds.ToolPen ) ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ToolbarPen );
    }

    [Fact]
    public void ARowToggleLeavesLayoutsWithoutTheItemAlone( )
    {
        var s = Open( "customize" );

        Click( s, "show:tool.rectangle" );

        Assert.False( s.App.State.Toolbar.ShownIn( ToolbarLayout.Advanced, "tool.rectangle" ) );
        Assert.False( Visual( s, "cell:tool.rectangle:Advanced" ).Checked );
        Assert.Equal( "—", Visual( s, "dash:tool.rectangle:Simple" ).Label );
    }

    [Fact]
    public void RestoreShowsEveryItemInEveryLayoutInTheBuiltInOrderAndIsEnabledOnlyWhenSomethingChanged( )
    {
        var s = Open( "customize" );
        Assert.False( Visual( s, "restore" ).Enabled );

        Click( s, "cell:tool.pen:Advanced" );
        Click( s, "later:tool.select" );

        Assert.True( Visual( s, "restore" ).Enabled );

        Click( s, "restore" );

        var toolbar = s.App.State.Toolbar;
        Assert.All( Layouts, layout => Assert.True( toolbar.ShownIn( layout, CommandIds.ToolPen ) ) );
        Assert.Empty( toolbar.ItemOrder );
        Assert.Null( toolbar.LayoutOverrides );
        Assert.False( Visual( s, "restore" ).Enabled );
    }

    [Fact]
    public void AnItemTheCurrentLayoutLacksCanBeMovedWithTheButtonsAndTheOrderReachesItsLayout( )
    {
        var s = Open( "customize" );
        Assert.True( Visual( s, "earlier:tool.rectangle" ).Enabled );

        Click( s, "earlier:tool.rectangle" );

        var order = s.App.State.Toolbar.ItemOrder;
        Assert.True( order.IndexOf( "tool.rectangle" ) < order.IndexOf( "tool.arrow" ) );
        Assert.Contains( s.Effects, effect => effect is SaveToolbar save && save.Config.ItemOrder.Contains( "tool.rectangle" ) );

        s.Command( CommandNames.ToolbarLayoutAdvanced );
        var advanced = s.App.Build( )
            .Where( node => node.Key.Owner is "toolbar:tool.rectangle" or "toolbar:tool.arrow" )
            .OrderBy( node => node.Bounds.Left )
            .Select( node => node.Key.Owner )
            .ToArray( );

        Assert.Equal( ["toolbar:tool.rectangle", "toolbar:tool.arrow"], advanced );
    }

    [Fact]
    public void DraggingAnItemTheCurrentLayoutLacksReordersTheUnion( )
    {
        var s = Open( "customize" );
        var nodes = s.App.Build( );
        var handle = nodes.Single( node => node.Key.Owner == "toolbar-popup:drag:tool.rectangle" ).Bounds.Center;
        var line = nodes.Single( node => node.Key.Owner == "toolbar-popup:show:tool.line" ).Bounds;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X, line.Center.Y - 4 )
            .Release( );

        var order = s.App.State.Toolbar.ItemOrder;
        Assert.True( order.IndexOf( "tool.rectangle" ) < order.IndexOf( "tool.line" ) );
    }

    [Theory]
    [InlineData( ToolbarLayout.Regular, "Shapes" )]
    [InlineData( ToolbarLayout.Simple, "Shapes" )]
    [InlineData( ToolbarLayout.Advanced, "Shapes" )]
    public void ThePolygonItemHasOneNameInEveryLayout( ToolbarLayout layout, string label )
    {
        var s = Open( "customize", layout );

        Assert.Equal( label, Visual( s, "show:tool.polygon" ).Label );
    }

    [Fact]
    public void AnEditInTheGridIsSavedLikeOtherToolbarChanges( )
    {
        var s = Open( "customize" );

        Click( s, "cell:edit.undo:Simple" );

        var saved = s.Effects.OfType<SaveToolbar>( ).Last( ).Config;
        Assert.Equal( s.App.State.Toolbar, saved );
        Assert.False( saved.ShownIn( ToolbarLayout.Simple, "edit.undo" ) );
        Assert.True( saved.ShownIn( ToolbarLayout.Regular, "edit.undo" ) );
        Assert.Equal( ["edit.undo"], saved.HiddenOverrideOf( ToolbarLayout.Simple )!.Value );
    }
}
