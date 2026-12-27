using System.Text.Json;

namespace Wayscriber.Config.Tests;

public sealed class WayscriberSettingsTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HighlightAliasesMergeInSourceOrderAndReportOnlyNewChords( bool reverse )
    {
        const string select = "select_highlight_tool=['F8','F9']";
        const string toggle = "toggle_highlight_tool=['Ctrl+Alt+H','f9']";
        var source = reverse ? $"{toggle}\n{select}" : $"{select}\n{toggle}";
        var result = WayscriberSettings.Read( "[keybindings]\n" + source, new( ) );
        string[] expected = reverse ? ["Ctrl+Alt+H", "f9", "F8"] : ["F8", "F9", "Ctrl+Alt+H"];
        string[][] contributions = reverse ? [["Ctrl+Alt+H", "f9"], ["F8"]] : [["F8", "F9"], ["Ctrl+Alt+H"]];

        Assert.Equal( expected, result.Config.Keybindings[new( "present.toggle-highlight-pointer" )] );
        Assert.Equal( contributions, result.Entries.Select( entry => JsonSerializer.Deserialize<string[]>( entry.Value! )! ) );
        Assert.All( result.Entries, entry => Assert.Equal( ImportDisposition.Mapped, entry.Disposition ) );
    }

    [Theory]
    [InlineData( "select_highlight_tool=[]\ntoggle_highlight_tool=['Ctrl+Alt+H']", false )]
    [InlineData( "toggle_highlight_tool=['Ctrl+Alt+H']\nselect_highlight_tool=[]", false )]
    [InlineData( "select_highlight_tool=[]\ntoggle_highlight_tool=[]", true )]
    public void EmptyAliasesDisableOnlyWhenBothAreEmpty( string source, bool disabled )
    {
        var id = new CommandId( "present.toggle-highlight-pointer" );
        var current = new AppConfig( );
        current = current with { Keybindings = current.Keybindings.Add( id, ["F7"] ) };
        var result = WayscriberSettings.Read( "[keybindings]\n" + source, current );

        Assert.Equal( disabled ? [] : new[] { "Ctrl+Alt+H" }, result.Config.Keybindings[id] );
        Assert.Equal( disabled ? 2 : 1, result.Entries.Count( entry => entry.Value == "[]" ) );
        Assert.All( result.Entries, entry => Assert.Equal( ImportDisposition.Mapped, entry.Disposition ) );
    }

    [Fact]
    public void ACanonicalActionAndItsWayscriberAliasMergeToo( )
    {
        const string source = "[keybindings]\nselect_pen_tool=['F8']\nenter_pen_mode=['F9']";
        var result = WayscriberSettings.Read( source, new( ) );

        Assert.Equal( ["F8", "F9"], result.Config.Keybindings[new( "tool.pen" )] );
        Assert.Equal( ["[\"F8\"]", "[\"F9\"]"], result.Entries.Select( entry => entry.Value ) );
    }

    [Theory]
    [InlineData( "select_highlight_tool" )]
    [InlineData( "toggle_highlight_tool" )]
    public void HighlightBindingsMapToThePointerAndThePersistentRingIsSkipped( string action )
    {
        var source = $"[keybindings]\n{action}=['Ctrl+Alt+H']\n[ui.click_highlight]\nshow_on_highlight_tool=true";
        var result = WayscriberSettings.Read( source, new( ) );

        Assert.Equal( ["Ctrl+Alt+H"], result.Config.Keybindings[new( "present.toggle-highlight-pointer" )] );
        Assert.Collection( result.Entries, entry => Assert.Equal( ImportDisposition.Mapped, entry.Disposition ),
            entry => Assert.Equal( ImportDisposition.Skipped, entry.Disposition ) );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ShowLightModeToastsMapsToPassthroughNotice( bool enabled )
    {
        var source = $"[ui]\nshow_light_mode_toasts = {(enabled ? "true" : "false")}";
        var current = new AppConfig { Passthrough = new( ) { Notice = !enabled } };

        var result = WayscriberSettings.Read( source, current );

        Assert.Equal( enabled, result.Config.Passthrough.Notice );
        var entry = Assert.Single( result.Entries );
        Assert.Equal( ImportDisposition.Mapped, entry.Disposition );
        Assert.Equal( "passthrough.notice", entry.Target );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ScrollPassthroughMapsToPassthroughScrollPassthrough( bool enabled )
    {
        var source = $"[ui]\nscroll_passthrough = {(enabled ? "true" : "false")}";
        var current = new AppConfig { Passthrough = new( ) { ScrollPassthrough = !enabled } };

        var result = WayscriberSettings.Read( source, current );

        Assert.Equal( enabled, result.Config.Passthrough.ScrollPassthrough );
        var entry = Assert.Single( result.Entries );
        Assert.Equal( ImportDisposition.Mapped, entry.Disposition );
        Assert.Equal( "passthrough.scrollPassthrough", entry.Target );
    }

    [Fact]
    public void ShareToolColorIsReportedAsSkipped( )
    {
        var result = WayscriberSettings.Read( "[drawing]\nshare_tool_color = true", new( ) );

        var entry = Assert.Single( result.Entries );
        Assert.Equal( ImportDisposition.Skipped, entry.Disposition );
        Assert.Equal( "drawing.share_tool_color", entry.Source );
    }

    [Fact]
    public void MapsEverydaySettingsAndReportsSkippedUnknownAndInvalidValues( )
    {
        const string fixture = """
                               config_revision = 3
                               [drawing]
                               default_thickness = 7.5
                               marker_opacity = 0.42
                               font_family = 'Noto Sans'
                               pen_smoothing = 5
                               hit_test_linear_threshold = 400
                               future_option = true
                               [ui]
                               language = "zh-CN"
                               theme = 'light'
                               [session]
                               autosave_interval_ms = 45000
                               persist_history = false
                               [keybindings]
                               select_pen_tool = ["F", "Ctrl+P"]
                               undo = []
                               """;
        var result = WayscriberSettings.Read( fixture, new AppConfig( ) );

        Assert.Equal( 7.5f, result.Config.Drawing.DefaultThickness );
        Assert.Equal( 0.42f, result.Config.Drawing.HighlighterOpacity );
        Assert.Equal( "Noto Sans", result.Config.Drawing.FontFamily );
        Assert.Equal( 5, result.Config.Drawing.SmoothingPasses );
        Assert.Equal( "zh-CN", result.Config.Ui.Language );
        Assert.Equal( UiTheme.Light, result.Config.Ui.Theme );
        Assert.Equal( 45, result.Config.Session.AutosaveSeconds );
        Assert.False( result.Config.Session.PersistHistory );
        Assert.Equal( ["F", "Ctrl+P"], result.Config.Keybindings[CommandSpecifications.ByName[CommandNames.EnterPenMode].Id] );
        Assert.Empty( result.Config.Keybindings[CommandSpecifications.ByName["undo"].Id] );
        Assert.Equal( 10, result.Entries.Count( entry => entry.Disposition == ImportDisposition.Mapped ) );
        Assert.Equal( 2, result.Entries.Count( entry => entry.Disposition == ImportDisposition.Skipped ) );
        Assert.Single( result.Entries, entry => entry.Disposition == ImportDisposition.Unknown );
    }

    [Fact]
    public void InvalidValuesKeepCurrentSettingsAndPartialFilesKeepUnmentionedSettings( )
    {
        var original = new AppConfig { Drawing = new( ) { DefaultThickness = 9 }, Ui = new( ) { Theme = UiTheme.Dark } };
        var result = WayscriberSettings.Read( "[drawing]\ndefault_thickness = 'wide'\n[ui]\nlanguage = 'zz'", original );

        Assert.Equal( original, result.Config );
        Assert.Equal( 2, result.Entries.Count( entry => entry.Disposition == ImportDisposition.Invalid ) );
        Assert.Equal( original, WayscriberSettings.Read( "", original ).Config );
    }

    [Fact]
    public void InvalidShortcutChordsAreReportedBeforeTheyReachTheRuntime( )
    {
        var result = WayscriberSettings.Read( "[keybindings]\nundo=['not-a-key']", new( ) );

        Assert.Empty( result.Config.Keybindings );
        Assert.Equal( ImportDisposition.Invalid, Assert.Single( result.Entries ).Disposition );
    }

    [Fact]
    public void AQuotedKeyContainingADotIsNotConfusedWithASection( )
    {
        var result = WayscriberSettings.Read( "'drawing.default_thickness'=20", new( ) );

        Assert.Equal( 6, result.Config.Drawing.DefaultThickness );
        Assert.Equal( ImportDisposition.Unknown, Assert.Single( result.Entries ).Disposition );
    }

    [Theory]
    [InlineData( "'#FFB3BA'" )]
    [InlineData( "[255, 0, 0]" )]
    public void CustomDefaultColorsAreExplicitlySkippedBecauseTheNativeSettingIsNamedOnly( string color )
    {
        var current = new AppConfig { Drawing = new( ) { DefaultColor = "green" } };
        var result = WayscriberSettings.Read( "[drawing]\ndefault_color=" + color, current );

        Assert.Equal( "green", result.Config.Drawing.DefaultColor );
        Assert.Equal( ImportDisposition.Skipped, Assert.Single( result.Entries ).Disposition );
    }

    [Theory]
    [InlineData( "[drawing\ndefault_thickness=4" )]
    [InlineData( "[drawing]\ndefault_thickness=4\ndefault_thickness=5" )]
    [InlineData( "[drawing]\nfont_family='unterminated" )]
    public void MalformedFilesCannotProduceAPartialImport( string source ) =>
        Assert.Throws<FormatException>( ( ) => WayscriberSettings.Read( source, new( ) ) );
}
