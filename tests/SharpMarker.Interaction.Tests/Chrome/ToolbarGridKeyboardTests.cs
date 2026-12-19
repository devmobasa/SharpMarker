using SharpMarker.Config;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.ToolbarGridSupport;
using SharpMarker.Interaction.Names;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

/// <summary>In a grid the arrow keys move along a row and keep their column between rows; every other pane keeps the linear order.</summary>
public sealed class ToolbarGridKeyboardTests
{
    [Fact]
    public void LeftAndRightMoveAlongASettingsRowAndStopAtItsEnds( )
    {
        var s = Open( TokenNames.Settings );
        FocusByTab( s, "setting-label:presets" );

        s.Key( TestKeys.ArrowLeft );

        Assert.Equal( "setting-label:presets", Focused( s ) );

        s.Key( TestKeys.ArrowRight );
        Assert.Equal( "setting:presets:Simple", Focused( s ) );

        s.Key( TestKeys.ArrowRight );
        s.Key( TestKeys.ArrowRight );
        Assert.Equal( "setting:presets:Advanced", Focused( s ) );

        s.Key( TestKeys.ArrowRight );
        Assert.Equal( "setting:presets:Advanced", Focused( s ) );

        s.Key( TestKeys.ArrowLeft );
        Assert.Equal( "setting:presets:Regular", Focused( s ) );
    }

    [Fact]
    public void UpAndDownKeepTheColumnAcrossSettingsRows( )
    {
        var s = Open( TokenNames.Settings );
        FocusByTab( s, "setting:presets:Regular" );

        s.Key( TestKeys.ArrowDown );
        Assert.Equal( "setting:colors:Regular", Focused( s ) );

        s.Key( TestKeys.ArrowDown );
        Assert.Equal( "setting:history:Regular", Focused( s ) );

        s.Key( TestKeys.ArrowDown );
        s.Key( TestKeys.ArrowDown );
        Assert.Equal( "setting:icons:Regular", Focused( s ) );

        s.Key( TestKeys.ArrowUp );
        Assert.Equal( "setting:keys:Regular", Focused( s ) );

        FocusByTab( s, "setting-label:colors" );
        s.Key( TestKeys.ArrowDown );
        Assert.Equal( "setting-label:history", Focused( s ) );
    }

    [Fact]
    public void LeavingTheGridUpOrDownContinuesTheNormalOrder( )
    {
        var s = Open( TokenNames.Settings );
        FocusByTab( s, "setting:icons:Advanced" );

        s.Key( TestKeys.ArrowDown );
        Assert.Equal( "customize", Focused( s ) );

        FocusByTab( s, "setting:presets:Simple" );
        s.Key( TestKeys.ArrowUp );
        Assert.Equal( "preset-toasts", Focused( s ) );
    }

    [Fact]
    public void EnterAndSpaceActivateTheFocusedCellAndTheRowLabel( )
    {
        var s = Open( TokenNames.Settings );
        FocusByTab( s, "setting:icons:Regular" );

        s.Key( TestKeys.Enter );
        Assert.False( s.App.State.Toolbar.ValueIn( ToolbarLayout.Regular, ToolbarLayoutSetting.UseIcons ) );
        Assert.Equal( "setting:icons:Regular", Focused( s ) );

        s.Key( TestKeys.ArrowLeft );
        s.Key( TestKeys.ArrowLeft );
        s.Key( TestKeys.Space );
        Assert.All( ToolbarConfig.GridLayouts, layout => Assert.True( s.App.State.Toolbar.ValueIn( layout, ToolbarLayoutSetting.UseIcons ) ) );
    }

    [Fact]
    public void ADownArrowFromACellSkipsADashToTheNearestCheckbox( )
    {
        var s = Open( "customize" );
        FocusByTab( s, "cell:tool.eraser:Simple" );

        s.Key( TestKeys.ArrowDown );

        Assert.Equal( "cell:present.toggle-laser-pointer:Regular", Focused( s ) );

        s.Key( TestKeys.ArrowUp );
        Assert.Equal( "cell:tool.eraser:Regular", Focused( s ) );
    }

    [Fact]
    public void ArrowsStillWalkOtherPanesInTheNormalOrder( )
    {
        var s = Open( "overflow" );
        var first = Focused( s );

        s.Key( TestKeys.ArrowDown );
        var second = Focused( s );
        s.Key( TestKeys.ArrowRight );

        Assert.NotEqual( first, second );
        Assert.NotEqual( second, Focused( s ) );
    }
}
