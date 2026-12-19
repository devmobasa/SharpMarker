using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.ToolbarGridSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

/// <summary>The Settings pane shows the five per-layout settings as a grid of plain checkboxes, one column per layout.</summary>
public sealed class ToolbarGridSettingsTests
{
    private static readonly ToolbarLayout[] Layouts = [ToolbarLayout.Simple, ToolbarLayout.Regular, ToolbarLayout.Advanced];

    private static readonly string[] Settings = ["presets", "colors", "history", "keys", "icons"];

    private static readonly string[] InheritanceStarts = ["Default", "Only"];

    public static TheoryData<ToolbarLayout> EachLayout => [.. Layouts];

    [Fact]
    public void ThePaneHasTheGridAndNoInheritanceOrSharedPerLayoutToggles( )
    {
        var s = Open( TokenNames.Settings );

        foreach ( var setting in Settings )
        {
            Assert.True( Has( s, "setting-label:" + setting ), setting );
            foreach ( var layout in Layouts )
            {
                Assert.True( Has( s, "setting:" + setting + ':' + layout ), setting + layout );
            }

            Assert.False( Has( s, setting ), "the shared " + setting + " toggle is gone" );
        }

        Assert.Equal( ["Simple", "Regular", "Advanced"], Layouts.Select( layout => Visual( s, "head:" + layout ).Label ) );
        Assert.Equal( "Shown in", Visual( s, "grid-shown-in" ).Label );
        Assert.All( new[] { "pin", "fade", "remember", "customize" }, id => Assert.True( Has( s, id ), id ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Label: var label } && IsInheritanceText( label ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.Contains( "only", StringComparison.Ordinal ) );
        Assert.False( Has( s, "reset-layout" ) );
    }

    [Theory]
    [MemberData( nameof( EachLayout ) )]
    public void ACellEditsOnlyItsLayoutAndTheToolbarUpdatesAtOnceInTheCurrentLayout( ToolbarLayout layout )
    {
        var s = Open( TokenNames.Settings );
        Assert.NotNull( ToolbarVisual( s, CommandIds.ToolPen ).IconKey );

        Click( s, "setting:icons:" + layout );

        var toolbar = s.App.State.Toolbar;
        Assert.All( Layouts, other => Assert.Equal( other != layout, toolbar.ValueIn( other, ToolbarLayoutSetting.UseIcons ) ) );
        Assert.Equal( layout != ToolbarLayout.Simple, ToolbarVisual( s, CommandIds.ToolPen ).IconKey is not null );
        Assert.False( Visual( s, "setting:icons:" + layout ).Checked );
        Assert.Equal( Layouts.Where( other => other != layout ), Layouts.Where( other => Visual( s, "setting:icons:" + other ).Checked == true ) );
    }

    [Fact]
    public void ARowTogglesMixedToAllOnAndAllOnToAllOff( )
    {
        var s = Open( TokenNames.Settings, toolbar: new ToolbarConfig( ).WithValueIn( ToolbarLayout.Regular, ToolbarLayoutSetting.Presets, false ) );
        Assert.Equal( "Turn Presets on in every layout", HintOf( s, "setting-label:presets" ) );

        Click( s, "setting-label:presets" );

        Assert.All( Layouts, layout => Assert.True( s.App.State.Toolbar.ValueIn( layout, ToolbarLayoutSetting.Presets ) ) );
        Assert.Equal( "Turn Presets off in every layout", HintOf( s, "setting-label:presets" ) );

        Click( s, "setting-label:presets" );

        Assert.All( Layouts, layout => Assert.False( s.App.State.Toolbar.ValueIn( layout, ToolbarLayoutSetting.Presets ) ) );
        Assert.Null( s.App.State.Toolbar.LayoutOverrides );
    }

    [Fact]
    public void TheCurrentLayoutsColumnIsHighlightedAndFollowsTheLayout( )
    {
        var s = Open( TokenNames.Settings );

        AssertCurrentColumn( s, ToolbarLayout.Simple );

        AssertCurrentColumn( Open( TokenNames.Settings, ToolbarLayout.Advanced ), ToolbarLayout.Advanced );
    }

    [Fact]
    public void TheReopenedPaneHighlightsTheLayoutThatWasChosen( )
    {
        var s = Open( TokenNames.Settings );

        Click( s, CommandIds.ToolbarToolbarLayoutRegular );
        s.App.OpenToolbarMenu( TokenNames.Settings, new( 1000, 50, 1040, 84 ) );

        AssertCurrentColumn( s, ToolbarLayout.Regular );
    }

    [Fact]
    public void AnEditIsSavedWithTheOverridesThatDifferAndRememberedLikeOtherToolbarChanges( )
    {
        var s = Open( TokenNames.Settings );

        Click( s, "setting:keys:Advanced" );

        var saved = s
            .Effects.OfType<SaveToolbar>( )
            .Last( ).Config;

        Assert.Equal( s.App.State.Toolbar, saved );
        Assert.False( saved.ShortcutHints );
        Assert.True( saved.ValueIn( ToolbarLayout.Advanced, ToolbarLayoutSetting.ShortcutHints ) );
        Assert.True( saved.OverrideOf( ToolbarLayout.Advanced, ToolbarLayoutSetting.ShortcutHints ) );
        Assert.Null( saved.LayoutOverrides!.Simple );

        Click( s, "setting:keys:Advanced" );

        Assert.Null( s.Effects.OfType<SaveToolbar>( ).Last( ).Config.LayoutOverrides );
    }

    [Fact]
    public void TheSharedPreferencesStayPlainCheckboxes( )
    {
        var s = Open( TokenNames.Settings );

        Click( s, "pin" );
        Click( s, "fade" );

        Assert.True( s.App.State.Toolbar.Pinned );
        Assert.NotEqual( new ToolbarConfig( ).IdleFade, s.App.State.Toolbar.IdleFade );
        Assert.Equal( 2, s.Effects.OfType<SaveToolbar>( ).Count( ) );
    }

    [Fact]
    public void AToolbarWithNoOverridesRendersExactlyAsBefore( )
    {
        var plain = Open( TokenNames.Settings );
        var folded = Open( TokenNames.Settings, toolbar: new ToolbarConfig( )
            .WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, true )
            .WithItemShownIn( ToolbarLayout.Regular, CommandIds.ToolPen, true ) );

        Assert.Null( folded.App.State.Toolbar.LayoutOverrides );
        Assert.Equal( Snapshot( plain, "toolbar:" ), Snapshot( folded, "toolbar:" ) );
    }

    private static bool IsInheritanceText( string label ) =>
        InheritanceStarts.Any( start => label.StartsWith( start, StringComparison.Ordinal ) );

    private static string[] Snapshot( Scenario s, string prefix ) =>
    [
        .. s.App.Build( )
            .Where( node => node.Key.Owner.StartsWith( prefix, StringComparison.Ordinal ) )
            .Select( node => node.Key.Owner + node.Bounds + node.Payload )
    ];

    private static void AssertCurrentColumn( Scenario s, ToolbarLayout current )
    {
        foreach ( var layout in Layouts )
        {
            Assert.Equal( layout == current, Visual( s, "head:" + layout ).Current );
            foreach ( var setting in Settings )
            {
                Assert.Equal( layout == current, Visual( s, "setting:" + setting + ':' + layout ).Current );
            }
        }
    }
}
