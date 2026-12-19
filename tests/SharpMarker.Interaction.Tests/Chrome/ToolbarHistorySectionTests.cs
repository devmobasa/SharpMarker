using SharpMarker.Config;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.ToolbarGridSupport;
using SharpMarker.Interaction.Names;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The History section switch, this version's counterpart of Wayscriber 0.9's <c>show_actions_section</c>: it shows or hides the toolbar's
/// History island, Undo, Redo and the region screenshot, per layout, and More lists what it hid.
/// </summary>
public sealed class ToolbarHistorySectionTests
{
    private static readonly string[] HistoryIds = [CommandIds.EditUndo, CommandIds.EditRedo, CommandIds.ShareCaptureClipboardRegion];

    [Fact]
    public void TheHistoryIslandShowsByDefaultAndTheSwitchHidesItWhileMoreListsItsCommands( )
    {
        var shown = ToolbarLayoutOverrideTests.Start( ToolbarLayout.Regular, new ToolbarConfig( ) );

        Assert.All( HistoryIds, id => Assert.True( OnToolbar( shown, id ), id ) );

        var hidden = ToolbarLayoutOverrideTests.Start( ToolbarLayout.Regular, new ToolbarConfig { History = false } );
        hidden.App.OpenToolbarMenu( "overflow", new( 1000, 50, 1040, 84 ) );

        Assert.All( HistoryIds, id => Assert.False( OnToolbar( hidden, id ), id ) );
        Assert.All( HistoryIds, id => Assert.True( Has( hidden, id ), id ) );
        Assert.True( OnToolbar( hidden, CommandIds.AppExit ) );
        Assert.True( OnToolbar( hidden, "overflow" ) );
    }

    [Fact]
    public void TheSettingsGridSwitchesHistoryInOneLayoutAndTheCurrentToolbarFollows( )
    {
        var s = Open( TokenNames.Settings, ToolbarLayout.Regular );

        Assert.Equal( "History", Visual( s, "setting-label:history" ).Label );
        Click( s, "setting:history:Regular" );

        var toolbar = s.App.State.Toolbar;
        Assert.False( toolbar.ValueIn( ToolbarLayout.Regular, ToolbarLayoutSetting.History ) );
        Assert.True( toolbar.ValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.History ) );
        Assert.True( toolbar.ValueIn( ToolbarLayout.Advanced, ToolbarLayoutSetting.History ) );
        Assert.False( toolbar.LayoutOverrides!.Regular!.History );
        Assert.False( OnToolbar( s, CommandIds.EditUndo ) );

        s.Command( CommandNames.ToolbarLayoutSimple );

        Assert.True( OnToolbar( s, CommandIds.EditUndo ) );
    }

    [Fact]
    public void AReloadAppliesTheAuthoredHistorySwitch( )
    {
        var s = ToolbarLayoutOverrideTests.Start( ToolbarLayout.Regular, new ToolbarConfig( ) );

        s.App.ApplyConfiguration( new AppConfig { Toolbar = new ToolbarConfig { Layout = ToolbarLayout.Regular, History = false } } );

        Assert.False( OnToolbar( s, CommandIds.EditUndo ) );
    }

    private static bool OnToolbar( Scenario s, string id ) => s
        .App.Build( )
        .Any( node => node.Key.Owner == "toolbar:" + id );
}
