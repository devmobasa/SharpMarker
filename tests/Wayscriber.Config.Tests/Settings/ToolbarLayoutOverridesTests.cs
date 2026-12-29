using System.Collections.Immutable;
using System.Text.Json;
using Wayscriber.Config;

namespace Wayscriber.Config.Tests;

/// <summary>The model of per-layout toolbar overrides: the JSON shape, omission when empty, normalisation, the effective view and the helpers.</summary>
public sealed class ToolbarLayoutOverridesTests
{
    private static readonly string DefaultToolbarJson = """
                                                        {
                                                          "enabled": true,
                                                          "layout": "Regular",
                                                          "display": "Full",
                                                          "visible": true,
                                                          "pinned": false,
                                                          "showAtStart": true,
                                                          "scale": 1,
                                                          "idleFade": true,
                                                          "useIcons": true,
                                                          "shortcutHints": false,
                                                          "quickColors": true,
                                                          "strokeControls": "panel",
                                                          "presets": true,
                                                          "history": true,
                                                          "stepSection": false,
                                                          "stepDelay": false,
                                                          "showToolPreview": false,
                                                          "showPresetToasts": true,
                                                          "rememberState": true,
                                                          "positionX": 0.5,
                                                          "positionY": 0,
                                                          "hiddenItems": [],
                                                          "itemOrder": []
                                                        }
                                                        """.ReplaceLineEndings( "\n" );

    private static readonly string CustomToolbarJson = """
                                                       {
                                                         "enabled": true,
                                                         "layout": "Advanced",
                                                         "display": "Micro",
                                                         "visible": false,
                                                         "pinned": true,
                                                         "showAtStart": true,
                                                         "scale": 1.5,
                                                         "idleFade": false,
                                                         "useIcons": false,
                                                         "shortcutHints": true,
                                                         "quickColors": false,
                                                         "strokeControls": "panel",
                                                         "presets": false,
                                                         "history": false,
                                                         "stepSection": false,
                                                         "stepDelay": false,
                                                         "showToolPreview": true,
                                                         "showPresetToasts": true,
                                                         "rememberState": false,
                                                         "positionX": 0.25,
                                                         "positionY": 0.75,
                                                         "hiddenItems": [
                                                           "pen",
                                                           "text"
                                                         ],
                                                         "itemOrder": [
                                                           "text"
                                                         ]
                                                       }
                                                       """.ReplaceLineEndings( "\n" );

    private static readonly ToolbarLayout[] Layouts = [ToolbarLayout.Simple, ToolbarLayout.Regular, ToolbarLayout.Advanced];

    private static readonly ToolbarLayoutSetting[] Settings =
        [ToolbarLayoutSetting.Presets, ToolbarLayoutSetting.QuickColors, ToolbarLayoutSetting.ShortcutHints, ToolbarLayoutSetting.UseIcons];

    public static TheoryData<ToolbarLayout, ToolbarLayoutSetting> EveryLayoutAndSetting( )
    {
        var data = new TheoryData<ToolbarLayout, ToolbarLayoutSetting>( );
        foreach ( var layout in Layouts )
        {
            foreach ( var setting in Settings )
            {
                data.Add( layout, setting );
            }
        }

        return data;
    }

    private static string Json( ToolbarConfig toolbar ) => JsonSerializer
        .Serialize( toolbar, ConfigJson.Default.ToolbarConfig )
        .ReplaceLineEndings( "\n" );

    private static ToolbarConfig Read( string json ) => JsonSerializer.Deserialize( json, ConfigJson.Default.ToolbarConfig )!;

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void WithoutOverridesTheToolbarKeepsItsFlatWireShape( )
    {
        Assert.Equal( DefaultToolbarJson, Json( new ToolbarConfig( ) ) );

        var custom = new ToolbarConfig
        {
            Layout = ToolbarLayout.Advanced,
            Display = ToolbarDisplay.Micro,
            Visible = false,
            Pinned = true,
            Scale = 1.5f,
            IdleFade = false,
            UseIcons = false,
            ShortcutHints = true,
            QuickColors = false,
            Presets = false,
            History = false,
            ShowToolPreview = true,
            RememberState = false,
            PositionX = 0.25f,
            PositionY = 0.75f,
            HiddenItems = ["pen", "text"],
            ItemOrder = ["text"]
        };

        Assert.Equal( CustomToolbarJson, Json( custom ) );
        Assert.DoesNotContain( "layoutOverrides", Json( custom.Normalize( ) ), StringComparison.Ordinal );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void EmptyEntriesAndAnEmptyOverridesObjectAreNotWritten( )
    {
        var empty = new ToolbarConfig { LayoutOverrides = new( ) { Simple = new( ), Advanced = new( ) } };

        Assert.Equal( DefaultToolbarJson, Json( empty.Normalize( ) ) );
        Assert.Equal( DefaultToolbarJson, Json( new ToolbarConfig( ).WithOverride( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, false )
            .WithOverride( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, null ) ) );
    }

    [Fact]
    public void OnlyTheFieldsThatAreSetAreWrittenUnderTheirLayoutsCamelCaseName( )
    {
        var overrides = new ToolbarLayoutOverrides { Simple = new( ) { Presets = false }, Advanced = new( ) { HiddenItems = [] } };
        var toolbar = new ToolbarConfig { LayoutOverrides = overrides };

        var node = JsonSerializer.SerializeToNode( toolbar, ConfigJson.Default.ToolbarConfig )!["layoutOverrides"]!.AsObject( );

        Assert.Equal( """{"simple":{"presets":false},"advanced":{"hiddenItems":[]}}""", node.ToJsonString( ) );
    }

    [Fact]
    public void EveryFieldOfEveryLayoutRoundTrips( )
    {
        var entry = new ToolbarLayoutOverride
        {
            Presets = false,
            QuickColors = true,
            ShortcutHints = true,
            UseIcons = false,
            History = false,
            HiddenItems = ["pen", "text"]
        };

        var overrides = new ToolbarLayoutOverrides { Simple = entry, Regular = entry with { Presets = true }, Advanced = entry with { HiddenItems = [] } };
        var toolbar = new ToolbarConfig { LayoutOverrides = overrides };

        var back = Read( Json( toolbar ) );

        Assert.Equal( entry with { HiddenItems = null }, back.LayoutOverrides!.Simple! with { HiddenItems = null } );
        Assert.Equal( ["pen", "text"], back.LayoutOverrides!.Simple!.HiddenItems!.Value );
        Assert.True( back.LayoutOverrides.Regular!.Presets );
        Assert.Equal( ["pen", "text"], back.LayoutOverrides.Regular.HiddenItems!.Value );
        Assert.Empty( back.LayoutOverrides.Advanced!.HiddenItems!.Value );
        Assert.Equal( Json( toolbar ), Json( back ) );
    }

    [Fact]
    public void AnUnknownLayoutKeyOrFieldIsRefusedByTheStrictReader( )
    {
        Assert.Throws<JsonException>( ( ) => Read( """{"layoutOverrides":{"expert":{"presets":false}}}""" ) );
        Assert.Throws<JsonException>( ( ) => Read( """{"layoutOverrides":{"simple":{"colour":false}}}""" ) );
    }

    [Fact]
    public void NormalizeCleansHiddenListsAndCollapsesEmptyEntries( )
    {
        var toolbar = new ToolbarConfig
        {
            LayoutOverrides = new( )
            {
                Simple = new( ) { HiddenItems = ["pen", " pen ", "", "text"] },
                Regular = new( ),
                Advanced = new( ) { HiddenItems = [] }
            }
        };

        var normalized = toolbar.Normalize( ).LayoutOverrides!;

        Assert.Equal( ["pen", "text"], normalized.Simple!.HiddenItems!.Value );
        Assert.Null( normalized.Regular );
        Assert.Empty( normalized.Advanced!.HiddenItems!.Value );
        Assert.Null( new ToolbarConfig { LayoutOverrides = new( ) { Simple = new( ) } }.Normalize( ).LayoutOverrides );
        var unset = new ToolbarConfig { LayoutOverrides = new( ) { Simple = new( ) { HiddenItems = default( ImmutableArray<string> ) } } };

        Assert.Empty( unset.Normalize( ).LayoutOverrides!.Simple!.HiddenItems!.Value );
    }

    [Theory]
    [MemberData( nameof( EveryLayoutAndSetting ) )]
    public void EachLayoutShowsTheSharedValueUnlessItsOverrideSetsIt( ToolbarLayout layout, ToolbarLayoutSetting setting )
    {
        var shared = new ToolbarConfig { Presets = true, QuickColors = false, ShortcutHints = true, UseIcons = false };

        Assert.Equal( shared.Shared( setting ), shared.ForLayout( layout ).Shared( setting ) );

        var flipped = shared.WithOverride( layout, setting, !shared.Shared( setting ) );

        Assert.Equal( !shared.Shared( setting ), flipped.ForLayout( layout ).Shared( setting ) );
        Assert.Equal( shared.Shared( setting ), flipped.Shared( setting ) );
        foreach ( var other in Layouts.Where( other => other != layout ) )
        {
            Assert.Equal( shared.Shared( setting ), flipped.ForLayout( other ).Shared( setting ) );
        }
    }

    [Fact]
    public void AnOverrideHiddenListReplacesTheSharedListForThatLayoutOnly( )
    {
        var toolbar = new ToolbarConfig { HiddenItems = ["pen"] }.WithHiddenOverride( ToolbarLayout.Simple, ["text"] )
            .WithHiddenOverride( ToolbarLayout.Advanced, [] );

        Assert.Equal( ["text"], toolbar.ForLayout( ToolbarLayout.Simple ).HiddenItems );
        Assert.Equal( ["pen"], toolbar.ForLayout( ToolbarLayout.Regular ).HiddenItems );
        Assert.Empty( toolbar.ForLayout( ToolbarLayout.Advanced ).HiddenItems );
        Assert.Equal( ["pen"], toolbar.HiddenItems );
    }

    [Fact]
    public void TheCurrentLayoutViewUsesLayoutAndKeepsEverythingElse( )
    {
        var toolbar = new ToolbarConfig { Layout = ToolbarLayout.Simple, Pinned = true, PositionX = 0.2f }.WithOverride( ToolbarLayout.Simple,
            ToolbarLayoutSetting.Presets, false );

        var view = toolbar.ForCurrentLayout( );

        Assert.False( view.Presets );
        Assert.Equal( ToolbarLayout.Simple, view.Layout );
        Assert.True( view.Pinned );
        Assert.Equal( 0.2f, view.PositionX );
        Assert.Equal( ToolbarLayout.Regular, toolbar.ForLayout( ToolbarLayout.Regular ).Layout );
        Assert.True( toolbar.ForLayout( ToolbarLayout.Regular ).Presets );
        Assert.Equal( view, view.ForCurrentLayout( ) );
    }

    [Fact]
    public void HelpersSetAndClearOverridesWithoutChangingTheSharedValues( )
    {
        var shared = new ToolbarConfig { HiddenItems = ["pen", "text"] };
        var set = shared.WithOverride( ToolbarLayout.Simple, ToolbarLayoutSetting.QuickColors, false );

        Assert.False( set.OverrideOf( ToolbarLayout.Simple, ToolbarLayoutSetting.QuickColors ) );
        Assert.Null( set.OverrideOf( ToolbarLayout.Regular, ToolbarLayoutSetting.QuickColors ) );
        Assert.Null( set.OverrideOf( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets ) );
        Assert.NotNull( set.LayoutOverrides!.Simple );
        Assert.Null( set.LayoutOverrides.Regular );
        Assert.Equal( shared with { LayoutOverrides = null }, set with { LayoutOverrides = null } );

        var cleared = set.WithOverride( ToolbarLayout.Simple, ToolbarLayoutSetting.QuickColors, null );

        Assert.Null( cleared.LayoutOverrides );
    }

    [Fact]
    public void HiddenListHelpersSetAndClearALayoutsOwnList( )
    {
        var shared = new ToolbarConfig { HiddenItems = ["pen", "text"] };

        var edited = shared.WithHiddenOverride( ToolbarLayout.Simple, ["text"] );

        Assert.Equal( ["text"], edited.HiddenOverrideOf( ToolbarLayout.Simple ) );
        Assert.Null( edited.HiddenOverrideOf( ToolbarLayout.Regular ) );
        Assert.Equal( ["pen", "text"], edited.HiddenItems );

        var shareAgain = edited.WithHiddenOverride( ToolbarLayout.Simple, null );

        Assert.Null( shareAgain.HiddenOverrideOf( ToolbarLayout.Simple ) );
        Assert.Null( shareAgain.LayoutOverrides );
    }

    [Fact]
    public void TheCatalogReadsTheToolbarItIsGivenSoCallersPassTheEffectiveView( )
    {
        var pen = ToolbarCatalog.IdOf( CommandNames.EnterPenMode );
        var toolbar = new ToolbarConfig { HiddenItems = [pen] }.WithHiddenOverride( ToolbarLayout.Simple, [] );

        Assert.True( ToolbarCatalog.Hidden( CommandNames.EnterPenMode, toolbar ) );
        Assert.True( ToolbarCatalog.Hidden( CommandNames.EnterPenMode, toolbar.ForLayout( ToolbarLayout.Regular ) ) );
        Assert.False( ToolbarCatalog.Hidden( CommandNames.EnterPenMode, toolbar.ForLayout( ToolbarLayout.Simple ) ) );
        Assert.Equal( ToolbarCatalog.LayoutTools( ToolbarLayout.Simple ), ToolbarCatalog.Groups( toolbar.ForLayout( ToolbarLayout.Simple ) )[0].Names );
    }
}
