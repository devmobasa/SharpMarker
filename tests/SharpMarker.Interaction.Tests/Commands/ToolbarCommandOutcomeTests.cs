using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Toolbar commands change the visible toolbar surface, not only the stored preference.</summary>
public sealed class ToolbarCommandOutcomeTests
{
    // Wide enough that no layout drops inline tools into the overflow menu.
    private static readonly Size2 WideViewport = new( 1600, 900 );

    [Fact]
    public void ShiftF9HidesTheToolbarAndASecondPressShowsItAgain( )
    {
        var s = Scenario.Start( );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );

        s.PressDefaultKey( CommandNames.ToggleToolbar, "Shift+F9" );

        Assert.False( s.App.State.Toolbar.Visible );
        Assert.Empty( ToolbarControls( s ) );

        s.PressDefaultKey( CommandNames.ToggleToolbar, "Shift+F9" );

        Assert.True( s.App.State.Toolbar.Visible );
        Assert.Equal( ToolbarDisplay.Full, s.App.State.Toolbar.Display );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
    }

    [Fact]
    public void ShiftF9ShowsAnInvisibleHiddenDisplayToolbarAtFullDisplay( )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false, Display = ToolbarDisplay.Hidden } };
        var s = Scenario.Start( config );
        Assert.Empty( ToolbarControls( s ) );

        s.PressDefaultKey( CommandNames.ToggleToolbar, "Shift+F9" );

        Assert.True( s.App.State.Toolbar.Visible );
        Assert.Equal( ToolbarDisplay.Full, s.App.State.Toolbar.Display );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
    }

    [Fact]
    public void CtrlF9CyclesFullMicroHiddenAndBackToFullAndMakesTheToolbarVisible( )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Visible = false } } );

        s.PressDefaultKey( CommandNames.CycleToolbarDisplay, "Ctrl+F9" );

        Assert.True( s.App.State.Toolbar.Visible );
        Assert.Equal( ToolbarDisplay.Micro, s.App.State.Toolbar.Display );
        Assert.Equal( ["toolbar:recover"], ToolbarControls( s ) );

        s.PressDefaultKey( CommandNames.CycleToolbarDisplay, "Ctrl+F9" );

        Assert.Equal( ToolbarDisplay.Hidden, s.App.State.Toolbar.Display );
        Assert.Empty( ToolbarControls( s ) );

        s.PressDefaultKey( CommandNames.CycleToolbarDisplay, "Ctrl+F9" );

        Assert.Equal( ToolbarDisplay.Full, s.App.State.Toolbar.Display );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
    }

    [Fact]
    public void ShiftF8RestoresAHiddenToolbarAndGivesItKeyboardFocusUntilEscape( )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Display = ToolbarDisplay.Hidden } } );
        Assert.Empty( ToolbarControls( s ) );

        s.PressDefaultKey( CommandNames.FocusToolbar, "Shift+F8" );

        Assert.Equal( ToolbarDisplay.Full, s.App.State.Toolbar.Display );
        Assert.True( s.App.State.Toolbar.Visible );
        var first = FocusedToolbarControl( s );
        Assert.NotNull( first );

        s.Key( TestKeys.ArrowRight );

        var second = FocusedToolbarControl( s );
        Assert.NotNull( second );
        Assert.NotEqual( first, second );

        s.Key( TestKeys.Escape );

        Assert.Null( FocusedToolbarControl( s ) );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );

        s
            .Advance( 400 )
            .Key( TestKeys.Escape );

        Assert.Contains( s.Effects, effect => effect is Exit );
    }

    public static TheoryData<string, ToolbarLayout, ToolbarLayout, string[], string[]> Layouts => new( )
    {
        {
            "toolbar_layout_simple", ToolbarLayout.Advanced, ToolbarLayout.Simple,
            ["tool.select", CommandIds.ToolPen, "tool.highlighter", "tool.callout", "tool.eraser", "tool.text"],
            ["present.toggle-laser-pointer", "present.toggle-highlight-pointer", "tool.line", "tool.arrow", "tool.rectangle", "tool.ellipse",
                "present.toggle-spotlight"]
        },
        {
            "toolbar_layout_regular", ToolbarLayout.Simple, ToolbarLayout.Regular, [
                "tool.select", CommandIds.ToolPen, "tool.highlighter", "tool.callout", "tool.eraser", "tool.text", "present.toggle-laser-pointer",
                "present.toggle-highlight-pointer", "tool.line", "tool.arrow"
            ],
            ["tool.rectangle", "tool.ellipse", "present.toggle-spotlight"]
        },
        {
            "toolbar_layout_advanced", ToolbarLayout.Simple, ToolbarLayout.Advanced, [
                "tool.select", CommandIds.ToolPen, "tool.highlighter", "tool.callout", "tool.eraser", "tool.text", "present.toggle-laser-pointer",
                "tool.line", "tool.arrow", "tool.rectangle", "tool.ellipse", "present.toggle-spotlight", "present.toggle-highlight-pointer"
            ],
            []
        }
    };

    [Theory]
    [MemberData( nameof( Layouts ) )]
    public void LayoutCommandsSetTheLayoutAndShowExactlyThatLayoutsInlineTools( string command, ToolbarLayout start, ToolbarLayout expected, string[] shown,
        string[] absent )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Layout = start } }, size: WideViewport );

        s.RunById( command );

        Assert.Equal( expected, s.App.State.Toolbar.Layout );
        Assert.Equal( expected, Assert.Single( s.Effects.OfType<SaveToolbar>( ) )
            .Config.Layout );

        var controls = ToolbarControls( s );
        foreach ( var tool in shown )
        {
            Assert.Contains( "toolbar:" + tool, controls );
        }

        foreach ( var tool in absent )
        {
            Assert.DoesNotContain( "toolbar:" + tool, controls );
        }
    }

    [Fact]
    public void ResetToolbarPositionReturnsAMovedToolbarToTheTopCentre( )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Pinned = false } } );
        var home = Grip( s );

        s
            .Press( home.Center.X, home.Center.Y )
            .Move( home.Center.X + 40, 300 )
            .Move( home.Center.X + 60, 400 )
            .Release( );

        Assert.NotEqual( home, Grip( s ) );
        Assert.NotEqual( 0, s.App.State.Toolbar.PositionY );

        s.RunById( CommandNames.ResetToolbarPosition );

        Assert.Equal( 0.5f, s.App.State.Toolbar.PositionX );
        Assert.Equal( 0, s.App.State.Toolbar.PositionY );
        Assert.Equal( home, Grip( s ) );
    }

    private static string[] ToolbarControls( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Payload is WidgetVisual { Kind: not WidgetKind.Panel } && node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) )
            .Select( node => node.Key.Owner )
    ];

    private static string? FocusedToolbarControl( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && node.Payload is WidgetVisual { Focused: true } )
        .Select( node => node.Key.Owner )
        .SingleOrDefault( );

    private static Rect2 Grip( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds;
}
