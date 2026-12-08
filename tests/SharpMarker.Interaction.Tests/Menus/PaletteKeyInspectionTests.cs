using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PaletteKeyInspectionTests
{
    [Theory]
    [InlineData( false, "The system can intercept shortcuts. On Hyprland, check Settings › Keybindings." )]
    [InlineData( true, "系统可能截获快捷键。使用 Hyprland 时，请在设置 › 快捷键中检查。" )]
    public void TheWaitingPromptExplainsInterceptionAndMakesTheHyprlandCheckConditional( bool chinese, string hint )
    {
        var s = Scenario.StartCanvas( );
        s.App.ApplyConfiguration( s.App.State.Config, chinese ? UiText.SimplifiedChinese : UiText.English );

        s.Command( CommandNames.InspectShortcut );

        var footer = Assert.Single( s.App.Build( ), node => node.Key.Owner == "palette:hint" );
        Assert.Contains( hint, Assert.IsType<WidgetVisual>( footer.Payload ).Label, StringComparison.Ordinal );
    }

    [Fact]
    public void AModifierAloneWaitsForTheRestOfTheChord( )
    {
        const KeyCode leftControl = ( KeyCode ) 0xffe3;
        var s = Scenario.StartCanvas( ).Command( CommandNames.OpenCommandPalette ).Text( "What does this key do" ).Key( TestKeys.Enter );

        s.Send( new KeyEvent( 0, leftControl, "", true, false, Modifiers.Ctrl ) );
        s.Key( TestKeys.CtrlK );

        Assert.Contains( s.Surfaces, surface => surface == "palette" );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Open command palette…", Detail: "Default" } );
    }

    [Fact]
    public void TheNextChordIsConsumedAndReportsItsDefaultCommand( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.OpenCommandPalette ).Text( "What does this key do" ).Key( TestKeys.Enter );
        var tool = s.Session.Tools.CurrentTool;

        s.Key( "V" );

        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Select tool", Detail: "Default" } );
        s.Key( "Ctrl+E" );
        Assert.Contains( s.Surfaces, surface => surface.Contains( "shortcut", StringComparison.Ordinal ) );
    }

    [Fact]
    public void InspectionNamesTheConfiguredWinnerAndConflict( )
    {
        var config = new AppConfig { Keybindings = new AppConfig( ).Keybindings.SetItem( new( CommandIds.ToolPen ), ["V"] ) };
        var s = Scenario.StartCanvas( config ).Command( CommandNames.OpenCommandPalette ).Text( "What does this key do" ).Key( TestKeys.Enter );

        s.Key( "V" );

        var row = Assert.Single( s.App.Build( ).Select( node => node.Payload ).OfType<WidgetVisual>( ), row => row.Label == "Pen tool" );
        Assert.Contains( "config.json", row.Detail );
        Assert.Contains( "Select tool", row.Detail );
        s.Key( TestKeys.Escape );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "What does this key do", Kind: WidgetKinds.TextField } );
    }
}
