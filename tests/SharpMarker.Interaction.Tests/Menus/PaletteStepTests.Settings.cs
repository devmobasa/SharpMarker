using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PaletteStepTests
{
    [Fact]
    public void HeldEnterDoesNotActivateTheLandingRowAfterShowingAllCommands( )
    {
        var s = Ready( );
        var recent = s.App.Commands.Get( CommandNames.EnterRectangleMode );
        s.App.RestorePaletteRecents( new( [recent.Id.Value], [] ) );
        s.Command( CommandNames.OpenCommandPalette ).Text( "zzzzzznotacommand" ).Key( TestKeys.End );
        Assert.Equal( "Show all commands", Focused( s ).Label );

        s.Key( TestKeys.Enter );
        Assert.Equal( recent.Label, Focused( s ).Label );
        s.Key( TestKeys.Enter, repeat: true );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( recent.Label, Focused( s ).Label );
    }

    [Fact]
    public void HeldEnterDoesNotConfirmTheChoiceAfterOpeningAValueStep( )
    {
        var s = Ready( ).Command( CommandNames.OpenCommandPalette ).Text( "Interface theme" );

        s.Key( TestKeys.Enter ).Key( TestKeys.Enter, repeat: true );

        Assert.NotNull( Chip( s ) );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    [Fact]
    public void AThemeAndRowCountReloadRefreshesTheOpenThemeChoices( )
    {
        var s = Step( PaletteCommandNames.Theme );
        Assert.True( Focused( s ).Checked );
        Assert.False( Rows( s ).Single( row => row.Label == "Light" ).Checked );
        var light = RowNode( s, "Light" ).Bounds.Center;
        s.Move( light.X, light.Y );
        Assert.Equal( "Light", Focused( s ).Label );
        var config = s.App.State.Config;
        var changed = config with { Ui = config.Ui with { Theme = UiTheme.Light }, Overlay = config.Overlay with { PaletteRows = 6 } };

        s.App.ApplyConfiguration( changed );

        Assert.True( Rows( s ).Single( row => row.Label == "Light" ).Checked );
        Assert.Single( Rows( s ), row => row.Checked is true );
        Assert.Equal( "Light", Focused( s ).Label );
    }

    [Fact]
    public void ShowInSettingsAlsoWorksInsideTheAllCommandsStep( )
    {
        var s = Ready( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "toolbar" );
        var all = Rows( s ).Single( row => row.Label.StartsWith( "All ", StringComparison.Ordinal ) &&
            row.Label.EndsWith( " commands ›", StringComparison.Ordinal ) );
        var target = RowNode( s, all.Label ).Bounds.Center;
        s
            .Press( target.X, target.Y )
            .Release( );

        // The step keeps the search it narrows; emptying it leaves the whole catalogue to search.
        for ( var index = 0; index < "toolbar".Length; index++ )
        {
            s.Key( TestKeys.Backspace );
        }

        Assert.NotNull( Chip( s ) );
        s.Text( "Status bar" );
        var hint = ( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "palette:hint" ).Payload;
        Assert.Contains( "Ctrl+, Show in Settings", hint.Label, StringComparison.Ordinal );
        s.Key( TestKeys.CtrlComma );
        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( new( "overlay", "showStatusBar" ), launch.Field );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration or SaveOverlayPreferences );
    }

    [Fact]
    public void EscapeFromANestedStepRestoresItsImmediateParent( )
    {
        var s = Ready( ).Command( CommandNames.OpenCommandPalette ).Text( "toolbar" );
        var all = Rows( s ).Single( row => row.Label.StartsWith( "All ", StringComparison.Ordinal ) &&
            row.Label.EndsWith( " commands ›", StringComparison.Ordinal ) );
        var target = RowNode( s, all.Label ).Bounds.Center;
        s.Press( target.X, target.Y ).Release( );
        s.Key( "Ctrl+U" ).Text( "Toolbar layout…" );
        var parentTitle = Chip( s )!.Label;
        var focused = Focused( s ).Label;
        s.Key( TestKeys.Enter );

        s.Key( TestKeys.Escape );

        Assert.Equal( parentTitle, Chip( s )!.Label );
        Assert.Equal( focused, Focused( s ).Label );
        Assert.Equal( "Toolbar layout…", Query( s ).Label );
    }

    [Theory]
    [InlineData( CommandNames.ToggleToolbar, "toolbar", "visible" )]
    [InlineData( CommandNames.CycleToolbarDisplay, "toolbar", "display" )]
    [InlineData( CommandNames.CycleInputHudPosition, "inputHud", "position" )]
    [InlineData( CommandNames.OpenFontPicker, DragSettingNames.Drawing, "fontFamily" )]
    [InlineData( CommandNames.IncreaseFontSize, DragSettingNames.Drawing, "fontSize" )]
    [InlineData( CommandNames.IncreaseThickness, DragSettingNames.Drawing, "defaultThickness" )]
    [InlineData( CommandNames.EraserShapeRectangle, DragSettingNames.Drawing, "eraserShape" )]
    public void ExistingSettingRowsOfferTheirFieldLinkWithoutExecutingTheCommand( string command, string section, string key )
    {
        var s = Ready( );
        var session = s.Session;
        var config = s.App.State.Config;
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( s.App.Commands.Get( command ).Label );
        var hint = ( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "palette:hint" ).Payload;
        Assert.Contains( "Ctrl+, Show in Settings", hint.Label, StringComparison.Ordinal );
        s.Key( TestKeys.CtrlComma );
        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( new( section, key ), launch.Field );
        Assert.NotNull( ConfiguratorFieldTarget.Parse( launch.Field!.ToString( ) ) );
        Assert.Same( session, s.Session );
        Assert.Same( config, s.App.State.Config );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration or SaveOverlayPreferences or SaveToolbar );
    }

    [Theory]
    [InlineData( "白板", "白板" )]
    [InlineData( "Whiteboard", "白板" )]
    [InlineData( "方格纸", "方格纸" )]
    [InlineData( "Graph paper", "方格纸" )]
    public void ShippedTemplatesUseChineseCaptionsAndKeepEnglishAliases( string query, string label )
    {
        var s = Ready( );
        s.App.ApplyConfiguration( s.App.State.Config, UiText.SimplifiedChinese );
        s
            .Command( PaletteCommandNames.Template )
            .Text( query );
        Assert.Equal( label, Focused( s ).Label );
        s.Key( TestKeys.Enter );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    /// <summary>"All N commands ›" carries the palette's own command; the shortcut keys on it change no shortcut, and its footer offers none.</summary>
    [Theory]
    [InlineData( TestKeys.CtrlDelete )]
    [InlineData( TestKeys.CtrlR )]
    [InlineData( TestKeys.CtrlE )]
    public void ShortcutKeysOnAResultRowChangeNoShortcut( string chord )
    {
        var s = Ready( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "toolbar" );
        var all = Rows( s ).Single( row => row.Label.StartsWith( "All ", StringComparison.Ordinal ) &&
            row.Label.EndsWith( " commands ›", StringComparison.Ordinal ) );
        var target = RowNode( s, all.Label ).Bounds.Center;
        s.Move( target.X, target.Y );
        Assert.Equal( all.Label, Focused( s ).Label );
        var palette = s.App.Commands.Bindings( new( CommandIds.InputOpenCommandPalette ) );

        var hint = ( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "palette:hint" ).Payload;
        s.Key( chord );

        Assert.DoesNotContain( "Ctrl+Delete", hint.Label, StringComparison.Ordinal );
        Assert.Equal( palette, s.App.Commands.Bindings( new( CommandIds.InputOpenCommandPalette ) ) );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
    }

    /// <summary>A held Backspace empties the step's filter and stops; only a fresh press leaves the step, so the search it left is kept.</summary>
    [Fact]
    public void AHeldBackspaceStaysInTheStepSoTheSearchItLeftIsKept( )
    {
        var s = Step( PaletteCommandNames.Board );
        var query = s.App.Commands.Get( PaletteCommandNames.Board ).Label;

        s.Key( TestKeys.Backspace, repeat: true );
        Assert.NotNull( Chip( s ) );

        s.Key( TestKeys.Backspace );
        Assert.Null( Chip( s ) );
        Assert.Equal( query, Query( s ).Label );
    }
}
