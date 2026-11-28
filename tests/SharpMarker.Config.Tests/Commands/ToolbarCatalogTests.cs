using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class ToolbarCatalogTests
{
    [Theory]
    [InlineData( ToolbarLayout.Simple, 7 )]
    [InlineData( ToolbarLayout.Regular, 12 )]
    [InlineData( ToolbarLayout.Advanced, 18 )]
    public void EachLayoutListsItsBuiltInTools( ToolbarLayout layout, int count )
    {
        var tools = ToolbarCatalog.LayoutTools( layout );

        Assert.Equal( count, tools.Length );
        Assert.Equal( CommandNames.EnterSelectMode, tools[0] );
        Assert.Equal( CommandNames.EnterTextMode, layout == ToolbarLayout.Advanced ? tools[^2] : tools[^1] );
    }

    [Fact]
    public void GroupsAreToolsHistoryAndWindowInBuiltInOrderWithoutASavedOrder( )
    {
        var groups = ToolbarCatalog.Groups( new ToolbarConfig( ) );

        Assert.Equal( ["Tools", "History", "Window"], groups.Select( group => group.Title ) );
        Assert.Equal( ToolbarCatalog.LayoutTools( ToolbarLayout.Regular ), groups[0].Names );
        Assert.Equal( [CommandNames.Undo, CommandNames.Redo, CommandNames.CaptureClipboardRegion], groups[1].Names );
        Assert.Equal( [CommandNames.OpenCommandPalette, CommandNames.CycleToolbarDisplay, CommandNames.Exit], groups[2].Names );
    }

    [Fact]
    public void TheSavedOrderComesFirstAndTheRestKeepTheirBuiltInOrder( )
    {
        var toolbar = new ToolbarConfig { ItemOrder = [ToolbarCatalog.IdOf( CommandNames.EnterTextMode ), ToolbarCatalog.IdOf( CommandNames.EnterPenMode )] };

        var tools = ToolbarCatalog.Groups( toolbar )[0].Names;

        Assert.Equal( [CommandNames.EnterTextMode, CommandNames.EnterPenMode, CommandNames.EnterSelectMode], tools.Take( 3 ) );
        Assert.Equal( ToolbarCatalog.LayoutTools( ToolbarLayout.Regular ).Length, tools.Length );
    }

    [Fact]
    public void ItemsAreSavedByCommandIdAndFoundByNameOrId( )
    {
        Assert.Equal( "tool.pen", ToolbarCatalog.IdOf( CommandNames.EnterPenMode ) );
        Assert.Equal( "tool.pen", ToolbarCatalog.IdOf( CommandIds.ToolPen ) );
        Assert.Equal( "Pen tool", ToolbarCatalog.LabelOf( CommandNames.EnterPenMode ) );
    }

    [Fact]
    public void HiddenIsCheckedByTheCommandId( )
    {
        var toolbar = new ToolbarConfig { HiddenItems = [CommandIds.ToolPen] };

        Assert.True( ToolbarCatalog.Hidden( CommandNames.EnterPenMode, toolbar ) );
        Assert.False( ToolbarCatalog.Hidden( CommandNames.EnterTextMode, toolbar ) );
    }

    [Fact]
    public void IdsNoLayoutHasAreUnknown( )
    {
        var unknown = ToolbarCatalog.Unknown( [CommandIds.ToolPen, "tool.removed-in-a-later-build", "tool.rectangle", "edit.undo"] );

        Assert.Equal( ["tool.removed-in-a-later-build"], unknown );
    }
}
