using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A toggle's palette row says what running it does next, and says the opposite once it has run.</summary>
public sealed class ToggleLabelTests
{
    private static readonly AssetId Pixels = new( new string( 'f', 64 ) );

    /// <summary>Every toggle, with the label its palette row shows on a fresh overlay.</summary>
    public static TheoryData<string, string> Toggles { get; } = new( )
    {
        { CommandNames.ToggleTextBold, "Bold" },
        { CommandNames.ToggleTextItalic, "Italic" },
        { CommandNames.ToggleTextHalo, "Turn off text halo" },
        { CommandNames.ToggleToolbar, "Hide toolbar" },
        { CommandNames.ToggleStatusBar, "Hide status bar" },
        { CommandNames.ToggleFloatingBadge, "Hide floating board/page badge" },
        { CommandNames.ToggleZoomChip, "Hide zoom pill" },
        { CommandNames.TogglePresenterTimer, "Show presenter timer" },
        { CommandNames.PausePresenterTimer, "Start presenter timer" },
        { CommandNames.ToggleInputHud, "Show input HUD" },
        { CommandNames.ToggleClickHighlights, "Show click highlights" },
        { CommandNames.ToggleLaserPointer, "Turn on laser pointer" },
        { CommandNames.ToggleSpotlight, "Turn on spotlight" },
        { CommandNames.ToggleHighlightPointer, "Turn on highlight pointer" },
        { CommandNames.TogglePresenterMode, "Enter presenter mode" },
        { CommandNames.ToggleFocusMode, "Enter focus mode" },
        { CommandNames.TogglePassthrough, "Turn on passthrough" },
        { CommandNames.PassthroughDrawToggle, "Draw while passing through" },
        { CommandNames.ToggleStrokeHalo, "Turn on halo around ink" },
        { CommandNames.ToggleSmartGuides, "Turn off smart guides" },
        { CommandNames.ToggleFreeze, "Freeze screen" },
        { CommandNames.ToggleFreezeMonitor, "Freeze this monitor" },
        { CommandNames.ToggleZoomLock, "Lock zoom" },
        { CommandNames.ToggleWhiteboard, "Go to whiteboard" },
        { CommandNames.ToggleBlackboard, "Go to blackboard" },
        { CommandNames.PinBoard, "Pin board" },
        { CommandNames.ToggleEraserMode, "Use pixel eraser" },
        { CommandNames.ToggleShapePen, "Shape Pen tool" },
        { CommandNames.ToggleFill, "Turn on fill" },
        { CommandNames.ToggleNumberedArrows, "Turn on numbered arrows" },
        { PaletteCommandNames.MultiMonitor, "Disable monitor switching" },
        { PaletteCommandNames.PagePerMonitor, "Choose pages separately on each monitor" },
        { PaletteCommandNames.Motion, "Reduce motion" },
        { PaletteCommandNames.Landing, "Turn off palette landing" },
        { PaletteCommandNames.Notices, "Turn on palette notices" }
    };

    [Fact]
    public void EveryToggleIsCoveredHere( )
    {
        var covered = Toggles
            .Select( row => ( string ) row.Data.Item1 )
            .Order( StringComparer.Ordinal );

        var toggles = CommandSpecifications.All
            .Where( command => command.Toggle is not null )
            .Select( command => command.Name )
            .Order( StringComparer.Ordinal );

        Assert.Equal( toggles, covered );
    }

    [Theory]
    [MemberData( nameof( Toggles ) )]
    public void TheRowNamesWhatRunningItDoesAndTheOppositeOnceItHasRun( string name, string before )
    {
        var toggle = Toggle( name );
        var s = Prepared( name );

        Assert.Equal( before, MenuLabel( s, name ) );

        Run( s, name );

        var after = before == toggle.WhileOff ? toggle.WhileOn : toggle.WhileOff;
        Assert.Equal( after, MenuLabel( s, name ) );
    }

    [Fact]
    public void PaletteRowsShowTheCurrentStateWithoutACheckWhileHelpKeepsTheStableLabel( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );

        var row = PaletteRow( s, "status bar", "Hide status bar" );
        Assert.Null( row.Checked );

        s.Command( CommandNames.ToggleStatusBar );

        Assert.Null( PaletteRow( s, "status bar", "Show status bar" ).Checked );
        Assert.True( PaletteRow( s, "rectangle tool", "Rectangle tool" ).Checked is false );

        s
            .Command( CommandNames.ToggleHelp )
            .Text( "status" );

        Assert.Contains( Labels( s, TestNodeNames.HelpRow ), label => label == "Status bar" );
        Assert.DoesNotContain( Labels( s, TestNodeNames.HelpRow ), label => label.EndsWith( "status bar", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( "toggle" )]
    [InlineData( "status bar" )]
    [InlineData( "hide" )]
    [InlineData( "show" )]
    [InlineData( "hide status" )]
    public void SearchFindsAToggleByItsStableLabelEitherStateLabelOrTheWordToggle( string query )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );

        Assert.Contains( s.App.Commands.Search( query ), command => command.Name == CommandNames.ToggleStatusBar );
    }

    [Fact]
    public void TheLabelForTheCurrentStateRanksAboveTheOtherStatesLabel( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleStatusBar )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "hide" );

        var labels = Labels( s, TestNodeNames.PaletteRow );

        Assert.Contains( "Hide toolbar", labels );
        Assert.Contains( "Show status bar", labels );
        Assert.True( Array.IndexOf( labels, "Hide toolbar" ) < Array.IndexOf( labels, "Show status bar" ), string.Join( " | ", labels ) );
    }

    [Fact]
    public void TheRightClickMenuNamesTogglesForWhatTheyDoNextWithoutChecks( )
    {
        var s = Scenario.Start( size: new( 1280, 1000 ) );
        OpenPane( s, "Presentation" );
        Assert.Contains( Labels( s, TestNodeNames.MenuRow ), label => label == "Turn on laser pointer" );

        OpenRow( s, "View" );
        Assert.Null( MenuRow( s, "Hide status bar" ).Checked );

        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape )
            .Command( CommandNames.ToggleLaserPointer );

        OpenPane( s, "Presentation" );

        Assert.Null( MenuRow( s, "Turn off laser pointer" ).Checked );
    }

    [Fact]
    public void AToolbarCycledToHiddenIsShownByItsToggle( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        while ( s.App.State.Toolbar.Display != ToolbarDisplay.Hidden )
        {
            s.Command( CommandNames.CycleToolbarDisplay );
        }

        Assert.Equal( "Show toolbar", MenuLabel( s, CommandNames.ToggleToolbar ) );

        s.Command( CommandNames.ToggleToolbar );

        Assert.True( s.App.State.Toolbar is { Visible: true, Display: ToolbarDisplay.Full } );
        Assert.Equal( "Hide toolbar", MenuLabel( s, CommandNames.ToggleToolbar ) );
    }

    [Fact]
    public void ChineseRowsUseTheTranslatedStateLabels( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ), uiText: UiText.SimplifiedChinese );

        PaletteRow( s, "状态栏", "隐藏状态栏" );
        s.Command( CommandNames.ToggleStatusBar );
        PaletteRow( s, "状态栏", "显示状态栏" );
        PaletteRow( s, "切换 状态栏", "显示状态栏" );
    }

    private static ToggleLabels Toggle( string name ) => CommandSpecifications.All
        .Single( command => command.Name == name ).Toggle!;

    private static Scenario Prepared( string name )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        s.App.PassthroughSupported = true;
        s.App.ConfigureOutputs( "A", 2 );
        if ( name == PaletteCommandNames.PagePerMonitor )
        {
            var config = s.App.State.Config;
            s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { UseSeveralMonitors = true } } );
        }

        if ( name == CommandNames.PassthroughDrawToggle )
        {
            s.Command( CommandNames.TogglePassthrough );
        }

        if ( name == CommandNames.ToggleZoomLock )
        {
            s.Command( CommandNames.ZoomIn );
        }

        if ( name == CommandNames.ToggleFill )
        {
            s.Command( CommandNames.EnterRectangleMode );
        }

        return s;
    }

    private static void Run( Scenario s, string name )
    {
        s.Effects.Clear( );
        s.Command( name );
        if ( name is CommandNames.ToggleFreeze or CommandNames.ToggleFreezeMonitor )
        {
            s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        }
    }

    /// <summary>The label the command's palette row shows now, found by searching its stable label.</summary>
    private static string MenuLabel( Scenario s, string name )
    {
        var command = CommandSpecifications.All.Single( command => command.Name == name );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( command.Label );

        var rows = Rows( s, TestNodeNames.PaletteRow ).Where( row => row.Decoration is not TextWeightVisual );
        var label = rows.Single( row => row.Label == command.Toggle!.WhileOff || row.Label == command.Toggle.WhileOn ).Label;

        s.Key( TestKeys.Escape );

        return label;
    }

    private static WidgetVisual PaletteRow( Scenario s, string query, string label )
    {
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( query );

        var row = Rows( s, TestNodeNames.PaletteRow )
            .First( row => row.Label == label );

        s.Key( TestKeys.Escape );

        return row;
    }

    private static void OpenPane( Scenario s, string pane )
    {
        s
            .Press( 600, 500, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        OpenRow( s, pane );
    }

    private static void OpenRow( Scenario s, string pane )
    {
        var row = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Opens: true } widget && widget.Label == pane );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );
    }

    private static WidgetVisual MenuRow( Scenario s, string label ) => Rows( s, TestNodeNames.MenuRow )
        .First( row => row.Label == label );

    private static string[] Labels( Scenario s, string owner ) => [.. Rows( s, owner ).Select( row => row.Label )];

    private static WidgetVisual[] Rows( Scenario s, string owner ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner == owner )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
    ];
}
