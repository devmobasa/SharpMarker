using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A layout can show its own presets, quick colours, key captions, icons and hidden items; the shared values stay the default.</summary>
public sealed class ToolbarLayoutOverrideTests
{
    private static readonly ToolbarLayout[] Layouts = [ToolbarLayout.Simple, ToolbarLayout.Regular, ToolbarLayout.Advanced];

    public static TheoryData<ToolbarLayout> EachLayout => [.. Layouts];

    [Theory]
    [MemberData( nameof( EachLayout ) )]
    public void APresetsOverrideHidesTheSlotsAndTheNamedPresetButtonOnlyInThatLayout( ToolbarLayout layout )
    {
        var s = Start( layout, new ToolbarConfig( ).WithOverride( layout, ToolbarLayoutSetting.Presets, false ) );
        s.Command( PresetSlotCommands.Save( 1 ) );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner is "toolbar:slot:2" or "toolbar:style.choose-style-preset" );

        var other = Layouts.First( candidate => candidate != layout );
        s.Command( LayoutCommand( other ) );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner is "toolbar:slot:2" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner is "toolbar:style.choose-style-preset" );
    }

    [Theory]
    [MemberData( nameof( EachLayout ) )]
    public void AQuickColorsOverrideRemovesTheSwatchesOnlyInThatLayout( ToolbarLayout layout )
    {
        var s = Start( layout, new ToolbarConfig( ).WithOverride( layout, ToolbarLayoutSetting.QuickColors, false ) );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "toolbar:swatch:", StringComparison.Ordinal ) );

        s.Command( LayoutCommand( Layouts.First( candidate => candidate != layout ) ) );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner.StartsWith( "toolbar:swatch:", StringComparison.Ordinal ) );
    }

    [Theory]
    [MemberData( nameof( EachLayout ) )]
    public void AShortcutKeysOverrideShowsCaptionsOnlyInThatLayout( ToolbarLayout layout )
    {
        var s = Start( layout, new ToolbarConfig( ).WithOverride( layout, ToolbarLayoutSetting.ShortcutHints, true ) );

        Assert.Equal( "F", Visual( s, TestNodeNames.ToolbarPen )
            .Shortcut );

        s.Command( LayoutCommand( Layouts.First( candidate => candidate != layout ) ) );

        Assert.Null( Visual( s, TestNodeNames.ToolbarPen )
            .Shortcut );
    }

    [Theory]
    [MemberData( nameof( EachLayout ) )]
    public void AnIconsOverrideShowsLabelsInsteadOfIconsOnlyInThatLayout( ToolbarLayout layout )
    {
        var s = Start( layout, new ToolbarConfig( ).WithOverride( layout, ToolbarLayoutSetting.UseIcons, false ) );

        Assert.Null( Visual( s, TestNodeNames.ToolbarPen )
            .IconKey );

        s.Command( LayoutCommand( Layouts.First( candidate => candidate != layout ) ) );

        Assert.NotNull( Visual( s, TestNodeNames.ToolbarPen )
            .IconKey );
    }

    [Fact]
    public void WithoutOverridesTheSharedTogglesDecideInEveryLayout( )
    {
        var s = Start( ToolbarLayout.Simple, new ToolbarConfig { ShortcutHints = true, UseIcons = false } );

        foreach ( var layout in Layouts )
        {
            s.Command( LayoutCommand( layout ) );

            Assert.Equal( "F", Visual( s, TestNodeNames.ToolbarPen )
                .Shortcut );

            Assert.Null( Visual( s, TestNodeNames.ToolbarPen )
                .IconKey );
        }
    }

    [Fact]
    public void ALayoutsOwnHiddenListHidesAnItemOnlyThere( )
    {
        var toolbar = new ToolbarConfig( ).WithHiddenOverride( ToolbarLayout.Simple, [CommandIds.ToolPen] );
        var s = Start( ToolbarLayout.Simple, toolbar );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ToolbarPen );

        s.Command( LayoutCommand( ToolbarLayout.Advanced ) );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ToolbarPen );
    }

    internal static Scenario Start( ToolbarLayout layout, ToolbarConfig toolbar ) =>
        Scenario.Start( new AppConfig { Toolbar = toolbar with { Layout = layout } }, size: new( 1920, 1080 ) );

    private static string LayoutCommand( ToolbarLayout layout ) => layout switch
    {
        ToolbarLayout.Simple => CommandNames.ToolbarLayoutSimple,
        ToolbarLayout.Regular => CommandNames.ToolbarLayoutRegular,
        _ => CommandNames.ToolbarLayoutAdvanced
    };

    private static WidgetVisual Visual( Scenario s, string owner ) =>
        Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == owner )
            .Payload );
}
