using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>The grid edits of the per-layout toolbar settings and items, and the fold that keeps only the overrides a layout needs.</summary>
public sealed class ToolbarLayoutGridTests
{
    private static readonly string Pen = ToolbarCatalog.IdOf( CommandNames.EnterPenMode );

    private static readonly string StickyNote = ToolbarCatalog.IdOf( CommandNames.EnterStickyNoteMode );

    private static readonly string Laser = ToolbarCatalog.IdOf( CommandNames.ToggleLaserPointer );

    private static string Json( ToolbarConfig toolbar ) => JsonSerializer.Serialize( toolbar, ConfigJson.Default.ToolbarConfig );

    [Fact]
    public void ACellChangesOnlyItsLayoutAndTheMinorityKeepsTheOverride( )
    {
        var toolbar = new ToolbarConfig( ).WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, false );

        Assert.False( toolbar.ValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets ) );
        Assert.True( toolbar.ValueIn( ToolbarLayout.Regular, ToolbarLayoutSetting.Presets ) );
        Assert.True( toolbar.ValueIn( ToolbarLayout.Advanced, ToolbarLayoutSetting.Presets ) );
        Assert.True( toolbar.Presets );
        Assert.False( toolbar.OverrideOf( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets ) );
        Assert.True( toolbar.Differs( ToolbarLayoutSetting.Presets ) );
    }

    [Fact]
    public void WhenMostLayoutsChangeTheirValueBecomesTheSharedOne( )
    {
        var toolbar = new ToolbarConfig( ).WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.UseIcons, false )
            .WithValueIn( ToolbarLayout.Regular, ToolbarLayoutSetting.UseIcons, false );

        Assert.False( toolbar.UseIcons );
        Assert.Null( toolbar.OverrideOf( ToolbarLayout.Simple, ToolbarLayoutSetting.UseIcons ) );
        Assert.Null( toolbar.OverrideOf( ToolbarLayout.Regular, ToolbarLayoutSetting.UseIcons ) );
        Assert.True( toolbar.OverrideOf( ToolbarLayout.Advanced, ToolbarLayoutSetting.UseIcons ) );
        Assert.True( toolbar.ValueIn( ToolbarLayout.Advanced, ToolbarLayoutSetting.UseIcons ) );
    }

    [Fact]
    public void WhenEveryLayoutAgreesAgainTheFileIsWrittenAsBeforeOverridesExisted( )
    {
        var plain = Json( new ToolbarConfig( ) );
        var toolbar = new ToolbarConfig( ).WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, false )
            .WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, true );

        Assert.Null( toolbar.LayoutOverrides );
        Assert.Equal( plain, Json( toolbar ) );
    }

    [Fact]
    public void TheRowToggleTurnsAMixedRowOnEverywhereAndAFullRowOffEverywhere( )
    {
        var mixed = new ToolbarConfig( ).WithValueIn( ToolbarLayout.Advanced, ToolbarLayoutSetting.QuickColors, false );

        var on = mixed.WithRowToggled( ToolbarLayoutSetting.QuickColors );
        var off = on.WithRowToggled( ToolbarLayoutSetting.QuickColors );

        Assert.True( on.OnEverywhere( ToolbarLayoutSetting.QuickColors ) );
        Assert.Null( on.LayoutOverrides );
        Assert.All( ToolbarConfig.GridLayouts, layout => Assert.False( off.ValueIn( layout, ToolbarLayoutSetting.QuickColors ) ) );
        Assert.False( off.QuickColors );
        Assert.Null( off.LayoutOverrides );
    }

    [Fact]
    public void TheEffectiveViewOfEachLayoutShowsTheGridsValues( )
    {
        var toolbar = new ToolbarConfig( ).WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.ShortcutHints, true )
            .WithValueIn( ToolbarLayout.Regular, ToolbarLayoutSetting.ShortcutHints, true );

        Assert.True( toolbar.ForLayout( ToolbarLayout.Simple ).ShortcutHints );
        Assert.True( toolbar.ForLayout( ToolbarLayout.Regular ).ShortcutHints );
        Assert.False( toolbar.ForLayout( ToolbarLayout.Advanced ).ShortcutHints );
    }

    [Fact]
    public void HidingAnItemInOneLayoutKeepsItShownInTheOthers( )
    {
        var toolbar = new ToolbarConfig( ).WithItemShownIn( ToolbarLayout.Simple, Pen, false );

        Assert.False( toolbar.ShownIn( ToolbarLayout.Simple, Pen ) );
        Assert.True( toolbar.ShownIn( ToolbarLayout.Regular, Pen ) );
        Assert.True( toolbar.ShownIn( ToolbarLayout.Advanced, Pen ) );
        Assert.Empty( toolbar.HiddenItems );
        Assert.Equal( [Pen], toolbar.HiddenOverrideOf( ToolbarLayout.Simple )!.Value );
        Assert.Contains( Pen, toolbar.ForLayout( ToolbarLayout.Simple ).HiddenItems );
        Assert.False( ToolbarCatalog.Hidden( CommandNames.EnterPenMode, toolbar.ForLayout( ToolbarLayout.Advanced ) ) );
    }

    [Fact]
    public void LayoutsWithoutTheItemTakeTheSameChangeSoTheFoldLeavesThemNoListOfTheirOwn( )
    {
        var toolbar = new ToolbarConfig( ).WithItemShownIn( ToolbarLayout.Advanced, StickyNote, false );

        Assert.Equal( [StickyNote], toolbar.HiddenItems );
        Assert.Null( toolbar.LayoutOverrides );
        Assert.Equal( [ToolbarLayout.Advanced], ToolbarConfig.ItemLayouts( StickyNote ) );
        Assert.False( toolbar.ShownEverywhere( StickyNote ) );
    }

    [Fact]
    public void AnItemHiddenInTwoOfTheThreeLayoutsThatHaveItLeavesOneListOfItsOwn( )
    {
        var toolbar = new ToolbarConfig( ).WithItemShownIn( ToolbarLayout.Regular, Laser, false );

        Assert.Equal( [Laser], toolbar.HiddenItems );
        Assert.Empty( toolbar.HiddenOverrideOf( ToolbarLayout.Advanced )!.Value );
        Assert.Null( toolbar.HiddenOverrideOf( ToolbarLayout.Simple ) );
        Assert.True( toolbar.ShownIn( ToolbarLayout.Advanced, Laser ) );
        Assert.False( toolbar.ShownIn( ToolbarLayout.Regular, Laser ) );

        var both = toolbar.WithItemShownIn( ToolbarLayout.Advanced, Laser, false );

        Assert.Null( both.LayoutOverrides );
        Assert.Equal( [Laser], both.HiddenItems );
    }

    [Fact]
    public void TheItemRowToggleShowsAMixedRowEverywhereAndHidesAFullOneEverywhere( )
    {
        var mixed = new ToolbarConfig( ).WithItemShownIn( ToolbarLayout.Simple, Pen, false );

        var shown = mixed.WithItemRowToggled( Pen );
        var hidden = shown.WithItemRowToggled( Pen );

        Assert.True( shown.ShownEverywhere( Pen ) );
        Assert.Null( shown.LayoutOverrides );
        Assert.All( ToolbarConfig.GridLayouts, layout => Assert.False( hidden.ShownIn( layout, Pen ) ) );
        Assert.Equal( [Pen], hidden.HiddenItems );
        Assert.Null( hidden.LayoutOverrides );
    }

    [Fact]
    public void ShowingEveryItemClearsEveryListButKeepsIdsNoItemHas( )
    {
        var toolbar = new ToolbarConfig { HiddenItems = ["from-a-newer-build", Pen] }.WithItemShownIn( ToolbarLayout.Simple, Laser, false )
            .WithItemShownIn( ToolbarLayout.Advanced, StickyNote, true );

        var shown = toolbar.WithAllItemsShown( );

        Assert.Equal( ["from-a-newer-build"], shown.HiddenItems );
        Assert.Null( shown.LayoutOverrides );
        Assert.All( ToolbarConfig.GridLayouts, layout => Assert.True( shown.ShownIn( layout, Pen ) ) );
    }

    [Fact]
    public void ShowingEveryItemKeepsIdsNoItemHasInTheLayoutThatHidThem( )
    {
        var toolbar = new ToolbarConfig { HiddenItems = ["shared-future"] }.WithHiddenOverride( ToolbarLayout.Simple, ["simple-future", Pen] );

        var shown = toolbar.WithAllItemsShown( );

        Assert.Equal( ["simple-future"], shown.HiddenIn( ToolbarLayout.Simple ) );
        Assert.Equal( ["shared-future"], shown.HiddenIn( ToolbarLayout.Regular ) );
        Assert.Equal( ["shared-future"], shown.HiddenIn( ToolbarLayout.Advanced ) );
    }

    [Fact]
    public void HidingAnItemAgainLeavesTheSharedListInItsOrder( )
    {
        var toolbar = new ToolbarConfig { HiddenItems = [Pen, Laser] };

        var again = toolbar.WithItemShownIn( ToolbarLayout.Simple, Pen, true )
            .WithItemShownIn( ToolbarLayout.Simple, Pen, false );

        Assert.Equal( [Pen, Laser], again.HiddenItems );
        Assert.Equal( Json( toolbar ), Json( again ) );
    }

    [Fact]
    public void GridEditsLeaveTheOtherSettingsAndTheOtherLayoutsOverridesAlone( )
    {
        var toolbar = new ToolbarConfig { Pinned = true, ItemOrder = ["text"] }.WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, false )
            .WithItemShownIn( ToolbarLayout.Regular, Pen, false )
            .WithValueIn( ToolbarLayout.Advanced, ToolbarLayoutSetting.UseIcons, false );

        Assert.True( toolbar.Pinned );
        Assert.Equal( ["text"], toolbar.ItemOrder );
        Assert.False( toolbar.ValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets ) );
        Assert.False( toolbar.ShownIn( ToolbarLayout.Regular, Pen ) );
        Assert.False( toolbar.ValueIn( ToolbarLayout.Advanced, ToolbarLayoutSetting.UseIcons ) );
        Assert.True( toolbar.ValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.UseIcons ) );
    }
}
