using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ChromeMenuTests
{
    [Fact]
    public void AToolMenuHidesOnlyThisLayoutAndReusesShortcutRecordingAndOptions( )
    {
        var s = Start( );
        Open( s, Node( s, "toolbar:" + CommandIds.ToolPen ).Bounds.Center );
        Click( s, "chrome:shortcut:" + CommandNames.EnterPenMode );
        Assert.Contains( "shortcut-capture", s.Surfaces );
        s.Key( TestKeys.Escape );
        Open( s, Node( s, "toolbar:" + CommandIds.ToolPen ).Bounds.Center );
        Click( s, "chrome:options" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner.StartsWith( "toolbar-popup:", StringComparison.Ordinal ) &&
            node.Payload is WidgetVisual { Slider: not null } );
        s.Key( TestKeys.Escape );
        Open( s, Node( s, "toolbar:" + CommandIds.ToolPen ).Bounds.Center );
        Click( s, "chrome:hide-item:" + CommandIds.ToolPen );
        Assert.False( s.App.State.Toolbar.ShownIn( ToolbarLayout.Regular, CommandIds.ToolPen ) );
        Assert.True( s.App.State.Toolbar.ShownIn( ToolbarLayout.Simple, CommandIds.ToolPen ) );
        Assert.True( s.App.State.Toolbar.ShownIn( ToolbarLayout.Advanced, CommandIds.ToolPen ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:" + CommandIds.ToolPen );
        Assert.Contains( s.Effects, effect => effect is SaveToolbar );
    }

    [Theory]
    [InlineData( ToolbarLayout.Simple, CommandIds.ToolbarToolbarLayoutSimple )]
    [InlineData( ToolbarLayout.Regular, CommandIds.ToolbarToolbarLayoutRegular )]
    [InlineData( ToolbarLayout.Advanced, CommandIds.ToolbarToolbarLayoutAdvanced )]
    public void ToolbarBackgroundOffersLayoutsAndKeepsTheExistingLayoutCommands( ToolbarLayout layout, string id )
    {
        var s = Start( );
        OpenToolbar( s );
        Click( s, id );
        Assert.Equal( layout, s.App.State.Toolbar.Layout );
        OpenToolbar( s );
        Assert.True( Visual( s, id ).Checked );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ToolbarPreferencesKeepTheirExistingScopesAndSizeLimits( )
    {
        var s = Start( );
        OpenToolbar( s );
        Click( s, "chrome:icons" );
        Click( s, "chrome:hints" );
        Click( s, "fade" );
        Click( s, "remember" );
        Assert.False( s.App.State.Toolbar.ForCurrentLayout( ).UseIcons );
        Assert.True( s.App.State.Toolbar.ForCurrentLayout( ).ShortcutHints );
        Assert.False( s.App.State.Toolbar.IdleFade );
        Assert.False( s.App.State.Toolbar.RememberState );
        Click( s, "chrome:display:Micro" );
        Assert.Equal( ToolbarDisplay.Micro, s.App.State.Toolbar.Display );
        Click( s, "chrome:display:Full" );
        Assert.Equal( ToolbarDisplay.Full, s.App.State.Toolbar.Display );
        Click( s, "pane:customize" );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "SHOWN IN" } );
    }

    [Theory]
    [InlineData( TestKeys.Enter )]
    [InlineData( TestKeys.Space )]
    public void KeyboardCanChooseAChromeMenuRowAndEscapeClosesIt( string activation )
    {
        var s = Start( );
        Open( s, Node( s, TestNodeNames.ZoomPill ).Bounds.Center );
        s.Key( TestKeys.Down ).Key( TestKeys.Down ).Key( TestKeys.Tab ).Key( TestKeys.ShiftTab ).Key( activation );
        Assert.Equal( 1.5f, s.App.State.Viewport.Zoom );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    [Fact]
    public void OptionsSelectAnotherToolAndKeepAnAlreadySelectedToggleToolOn( )
    {
        var s = Start( ).Command( CommandNames.EnterLineMode );
        Open( s, Node( s, "toolbar:" + CommandIds.ToolPen ).Bounds.Center );
        Click( s, "chrome:options" );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        s.Key( TestKeys.Escape ).Command( CommandNames.ToggleLaserPointer );
        var laser = s.App.Widgets.Commands.Get( CommandNames.ToggleLaserPointer ).Id.Value;
        Open( s, Node( s, "toolbar:" + laser ).Bounds.Center );
        Click( s, "chrome:options" );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleLaserPointer ) );
    }

    private static void OpenToolbar( Scenario s ) => Open( s, Node( s, TestNodeNames.ToolbarGrip ).Bounds.Center );
}
