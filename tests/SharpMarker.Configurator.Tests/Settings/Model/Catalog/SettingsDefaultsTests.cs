using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Defaults, modified settings and page resets, with no window.</summary>
public sealed class SettingsDefaultsTests
{
    private static readonly AppConfig Defaults = new( );

    private static AppConfig Thicker => Defaults with { Drawing = Defaults.Drawing with { DefaultThickness = 12, FontSize = 40 } };

    [Fact]
    public void ADefaultIsWhatANewConfigurationWrites( )
    {
        Assert.Equal( Defaults.Drawing.DefaultThickness, SettingsDefaults.DefaultOf( SettingsCatalogNames.Drawing, "defaultThickness" )!.GetValue<float>( ) );
    }

    [Fact]
    public void OnlySettingsThatDifferFromTheirDefaultAreModified( )
    {
        var snapshot = new ConfigSnapshot( Thicker );

        Assert.True( SettingsDefaults.IsModified( snapshot, SettingsCatalogNames.Drawing, "defaultThickness" ) );
        Assert.True( SettingsDefaults.IsModified( snapshot, SettingsCatalogNames.Drawing, "fontSize" ) );
        Assert.False( SettingsDefaults.IsModified( snapshot, SettingsCatalogNames.Drawing, "minThickness" ) );
        Assert.Equal( 2, SettingsDefaults.Count( new ConfigSnapshot( Thicker ), SettingsCatalogNames.Drawing ) );
        Assert.Equal( 0, SettingsDefaults.Count( new ConfigSnapshot( Thicker ), ConfiguratorSections.Overlay ) );
        Assert.Equal( 0, SettingsDefaults.Count( new ConfigSnapshot( Defaults ), SettingsCatalogNames.Drawing ) );
    }

    [Fact]
    public void ResettingAPageLeavesTheOtherPagesAlone( )
    {
        var config = Thicker with { Overlay = Thicker.Overlay with { ShowStatusBar = false } };

        var reset = SettingsDefaults.Reset( config, SettingsCatalogNames.Drawing );

        Assert.Equal( 0, SettingsDefaults.Count( new ConfigSnapshot( reset ), SettingsCatalogNames.Drawing ) );
        Assert.False( reset.Overlay.ShowStatusBar );
        Assert.Equal( 1, SettingsDefaults.Count( new ConfigSnapshot( reset ), ConfiguratorSections.Overlay ) );
    }

    [Fact]
    public void TheShapeSizeBadgeIsOnByDefaultIsModifiedWhenOffAndResetsToOn( )
    {
        var off = Defaults with { Drawing = Defaults.Drawing with { ShowShapeSize = false } };

        Assert.True( SettingsDefaults.DefaultOf( SettingsCatalogNames.Drawing, "showShapeSize" )!.GetValue<bool>( ) );
        Assert.False( SettingsDefaults.IsModified( new ConfigSnapshot( Defaults ), SettingsCatalogNames.Drawing, "showShapeSize" ) );
        Assert.True( SettingsDefaults.IsModified( new ConfigSnapshot( off ), SettingsCatalogNames.Drawing, "showShapeSize" ) );
        Assert.Equal( 1, SettingsDefaults.Count( new ConfigSnapshot( off ), SettingsCatalogNames.Drawing ) );
        Assert.True( SettingsDefaults.Reset( off, SettingsCatalogNames.Drawing ).Drawing.ShowShapeSize );
    }

    private static AppConfig SharedCtrlNine( ) => Defaults with
    {
        Keybindings = Defaults.Keybindings
            .Add( new CommandId( CommandIds.ToolShapePen ), ["Ctrl+9"] )
            .Add( new CommandId( CommandIds.ToolPen ), ["Ctrl+9"] ),
        KeybindingOrder = [new CommandId( CommandIds.ToolShapePen ), new CommandId( CommandIds.ToolPen )]
    };

    [Fact]
    public void ResettingAPageKeepsWhichCommandOwnsASharedChord( )
    {
        var config = SharedCtrlNine( ) with { Drawing = Defaults.Drawing with { FontSize = 40 } };

        var reset = SettingsDefaults.Reset( config, SettingsCatalogNames.Drawing );

        Assert.Equal( config.KeybindingOrder, reset.KeybindingOrder );
        Assert.Equal( config.Keybindings, reset.Keybindings );
    }

    [Fact]
    public void WritingOneSectionFromJsonKeepsTheBindingOrderAndEveryOtherSection( )
    {
        var config = SharedCtrlNine( );
        var drawing = SettingsJson.Serialize( config, SettingsCatalogNames.Drawing );

        var written = SettingsJson.With( config, SettingsCatalogNames.Drawing, drawing );

        Assert.Equal( config.KeybindingOrder, written.KeybindingOrder );
        Assert.Same( config.Keybindings, written.Keybindings );
        Assert.Same( config.Capture, written.Capture );
        Assert.NotSame( config.Drawing, written.Drawing );
        Assert.True( JsonNode.DeepEquals( drawing, SettingsJson.Serialize( written, SettingsCatalogNames.Drawing ) ) );
    }

    [Fact]
    public void BoardsCountsItsTwoSettingsAndResetsOnlyThemKeepingTemplates( )
    {
        var config = Defaults with
        {
            Boards = Defaults.Boards with { Start = "kanban", MaxCount = 30, Templates = [new( ) { Id = "kanban", Name = "Kanban" }] }
        };

        Assert.Equal( 2, SettingsDefaults.Count( new ConfigSnapshot( config ), ConfiguratorSections.Boards ) );
        var reset = SettingsDefaults.Reset( config, ConfiguratorSections.Boards );

        Assert.Equal( 0, SettingsDefaults.Count( new ConfigSnapshot( reset ), ConfiguratorSections.Boards ) );
        Assert.Equal( "kanban", Assert.Single( reset.Boards.Templates ).Id );
    }

    [Fact]
    public void TheWholeResetCountsSettingsTemplatesAndChangedBindings( )
    {
        var pen = new CommandId( CommandIds.ToolPen );
        var config = Thicker with
        {
            Boards = Thicker.Boards with { Templates = [new( ) { Id = "kanban", Name = "Kanban" }] },
            Keybindings = Thicker.Keybindings.Add( pen, ["Ctrl+Alt+J"] )
        };

        Assert.Equal( 0, SettingsDefaults.CountAll( new ConfigSnapshot( Defaults ) ) );
        Assert.Equal( 2 + 1 + 1, SettingsDefaults.CountAll( new ConfigSnapshot( config ) ) );
    }

    [Fact]
    public void ABindingThatEqualsItsDefaultIsNotAChange( )
    {
        var pen = CommandSpecifications.All.Single( command => command.Id.Value == CommandIds.ToolPen );
        ImmutableArray<string> same = pen.DefaultBindings;

        var config = Defaults with { Keybindings = Defaults.Keybindings.Add( pen.Id, same ) };

        Assert.Equal( 0, SettingsDefaults.CountAll( new ConfigSnapshot( config ) ) );
    }

    [Fact]
    public void TheStampChangesWithAnyEdit( )
    {
        Assert.Equal( SettingsDefaults.Stamp( Defaults ), SettingsDefaults.Stamp( new AppConfig( ) ) );
        Assert.NotEqual( SettingsDefaults.Stamp( Defaults ), SettingsDefaults.Stamp( Thicker ) );
    }

    [Fact]
    public void AReadableDefaultIsShownForEachKindOfControl( )
    {
        var text = ConfiguratorText.English;
        Assert.Equal( "On", SettingMarker.Describe( new Avalonia.Controls.CheckBox( ), "enabled", JsonValue.Create( true ), null, text: text ) );
        Assert.Equal( "Off", SettingMarker.Describe( new Avalonia.Controls.CheckBox( ), "enabled", JsonValue.Create( false ), null, text: text ) );
        Assert.Equal( "4 px", SettingMarker.Describe( new Avalonia.Controls.NumericUpDown( ), "x", JsonValue.Create( 4 ), "px", text: text ) );
        Assert.Equal( "24", SettingMarker.Describe( new Avalonia.Controls.NumericUpDown( ), "x", JsonValue.Create( 24 ), null, text: text ) );
        Assert.Equal( "Red", SettingMarker.Describe( new Avalonia.Controls.ComboBox( ), "defaultColor", JsonValue.Create( "red" ), null, text: text ) );
        Assert.Equal( "PNG", SettingMarker.Describe( new Avalonia.Controls.ComboBox( ), "format", JsonValue.Create( "png" ), null, text: text ) );
        Assert.Equal( "Auto", SettingMarker.Describe( new Avalonia.Controls.ComboBox( ), "strokeHalo", JsonValue.Create( "auto" ), null, text: text ) );
        Assert.Equal( "empty", SettingMarker.Describe( new Avalonia.Controls.TextBox( ), "path", null, null, text: text ) );
        Assert.Equal( "empty", SettingMarker.Describe( new Avalonia.Controls.TextBox( ), "items", new JsonArray( ), null, text: text ) );
        Assert.Equal( "Sans, Serif", SettingMarker.Describe( new Avalonia.Controls.TextBox( ), "items", new JsonArray( "Sans", "Serif" ), null, text: text ) );
    }
}
