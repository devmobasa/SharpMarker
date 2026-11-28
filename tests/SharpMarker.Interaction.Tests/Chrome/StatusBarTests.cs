using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The status line's segments act when clicked, as the chips of wayscriber's status bar do.</summary>
public sealed class StatusBarTests
{
    [Theory]
    [InlineData( StatusAction.Scenes, TestSurfaceNames.Boards )]
    [InlineData( StatusAction.Background, TestSurfaceNames.ToolbarPopup, "BACKGROUND" )]
    [InlineData( StatusAction.Color, TestSurfaceNames.Picker )]
    [InlineData( StatusAction.Tools, TestSurfaceNames.RadialMenu )]
    [InlineData( StatusAction.Style, TestSurfaceNames.RadialMenu )]
    [InlineData( StatusAction.Help, TestSurfaceNames.Help )]
    public void EachSegmentOpensWhatItNames( StatusAction action, string surface, string? popupTitle = null )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.EnterPenMode );

        Assert.DoesNotContain( surface, s.Surfaces );

        Click( s, action );

        Assert.Contains( surface, s.Surfaces );
        if ( popupTitle is not null )
        {
            Assert.Equal( popupTitle, Label( s, "toolbar-popup:title" ) );
            Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:back" );
            var popup = s
                .App.Build( )
                .Where( node => node.Key.Owner.StartsWith( TestNodeNames.ToolbarPopup, StringComparison.Ordinal ) )
                .Max( node => node.Bounds.Bottom );

            Assert.True( popup <=
                         Node( s, TestNodeNames.Status )
                             .Bounds.Top, $"The popup ends at {popup}, above the status band." );
        }

        s.Key( TestKeys.Escape );

        Assert.DoesNotContain( surface, s.Surfaces );
    }

    [Fact]
    public void TheToolAndItsSizeOpenTheRadialMenuAtTheSegment( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.EnterPenMode );

        var tool = Part( s, StatusAction.Tools ).Hit.Center;

        Click( s, StatusAction.Tools );

        var menu = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<RadialMenuVisual>( )
            .Single( );

        Assert.Equal( RadialMenuLayout.Place( tool, new( 1280, 800 ) ), menu.Center );
        Assert.Equal( 800 - RadialMenuLayout.Margin, menu.Center.Y );
    }

    [Fact]
    public void ALetterThatClosesTheRadialMenuGoesIntoTheTextBeingTyped( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "abc" );

        Click( s, StatusAction.Tools );
        Assert.Equal( "radial-menu", s.Surfaces.Last( ) );

        s.Key( TestKeys.F, text: "f" );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        s.Key( TestKeys.Enter );
        Assert.Equal( "abcf", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void AMovedBoardSaysSoAndAClickPutsItBack( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleWhiteboard );

        Assert.DoesNotContain( Line( s )
            .Segments, segment => segment.Action == StatusAction.Board );

        s
            .Key( TestKeys.Space )
            .Press( 600, 400 )
            .Move( 500, 400 )
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        Assert.Contains( "Whiteboard · Moved", Line( s )
            .Text );

        Click( s, StatusAction.Board );

        Assert.Equal( default, s.App.State.Viewport.Offset );
        Assert.DoesNotContain( "Moved", Line( s )
            .Text );
    }

    [Fact]
    public void ClickHighlightsAndAHiddenToolbarAreTurnedBackFromTheStatus( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleClickHighlights )
            .Command( CommandNames.ToggleToolbar );

        Assert.Contains( "Click highlights", Line( s )
            .Text );

        Click( s, StatusAction.ClickHighlights );

        Assert.DoesNotContain( "Click highlights", Line( s )
            .Text );

        Click( s, StatusAction.Toolbar );
        Assert.True( s.App.State.Toolbar.Visible );
        Assert.DoesNotContain( "Toolbar hidden", Line( s )
            .Text );
    }

    [Fact]
    public void TheDotShowsTheToolColourAndToolsWithoutOneKeepThePlainBullet( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterPenMode )
            .Command( CommandNames.SetColorBlue );

        var dot = Line( s )
            .Segments.Single( segment => segment.IsDot );

        Assert.Equal( (StatusAction.Color, s.App.State.Session.Tools.StyleFor( Tool.Pen )
            .Stroke), (dot.Action, dot.Color!.Value) );

        s.Command( CommandNames.EnterSelectMode );

        dot = Line( s )
            .Segments.Single( segment => segment.IsDot );

        Assert.Equal( (StatusAction.None, ( Rgba? ) null), (dot.Action, dot.Color) );
        Assert.Contains( "● Select", Line( s )
            .Text );
    }

    [Fact]
    public void AScenePositionNeedsNoNameUnlessTheSceneWasRenamedAndHelpNamesOneKey( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene );

        Assert.StartsWith( "Page 2/2 · ●", Line( s )
            .Text );

        Assert.EndsWith( "F1 Help", Line( s )
            .Text );

        Assert.Equal( "Every shortcut and command · F1 / F10", Line( s )
            .Segments.Single( segment => segment.Action == StatusAction.Help )
            .Tooltip );

        s.Command( CommandNames.RenameScene, "Agenda" );

        Assert.StartsWith( "Page 2/2 · Agenda · ●", Line( s )
            .Text );
    }

    [Fact]
    public void ASegmentHighlightsUnderThePointerShowsTheHandAndExplainsItselfAfterAPause( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.EnterPenMode );

        var tool = Part( s, StatusAction.Tools ).Hit.Center;

        s.Move( tool.X, tool.Y );

        Assert.Equal( "pointer", s
            .Effects.OfType<SetCursor>( )
            .Last( )
            .Shape );

        Assert.Equal( Index( s, StatusAction.Tools ), Line( s )
            .Hovered );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "status:tooltip" );
        s.Advance( 400 );
        Assert.Equal( "Tool: click to choose another", Assert.IsType<WidgetVisual>( Node( s, "status:tooltip" )
                .Payload )
            .Label );

        s.Move( 600, 300 );

        Assert.Equal( "crosshair", s
            .Effects.OfType<SetCursor>( )
            .Last( )
            .Shape );

        Assert.Null( Line( s )
            .Hovered );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "status:tooltip" );
    }

    [Fact]
    public void APressActsOnlyWhenReleasedOverTheSameSegmentAndNeverDrawsBelowThePill( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.EnterPenMode );

        var tool = Part( s, StatusAction.Tools ).Hit.Center;

        var help = Part( s, StatusAction.Help ).Hit.Center;

        s
            .Press( tool.X, tool.Y )
            .Move( help.X, help.Y )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Empty( s.App.State.Scene.Shapes );
        Assert.Null( Line( s )
            .Pressed );
    }

    [Fact]
    public void RightClickOpensStatusSettingsAndANoticeShownAloneTakesNoClicks( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.EnterPenMode );

        var tool = Part( s, StatusAction.Tools ).Hit.Center;

        s
            .Press( tool.X, tool.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.ToggleStatusBar )
            .Send( new InputNotice( 0, new DiagnosticWorkerNotice( "A notice that names something" ) ) );

        var notice = Node( s, TestNodeNames.Status ).Bounds;

        Assert.Equal( "A notice that names something", Line( s )
            .Notice );

        s
            .Press( notice.Left + 20, notice.Center.Y )
            .Move( notice.Left + 60, notice.Center.Y )
            .Release( );

        Assert.Single( s.App.State.Scene.Shapes );
    }

    private static void Click( Scenario s, StatusAction action )
    {
        var center = Part( s, action ).Hit.Center;

        s
            .Press( center.X, center.Y )
            .Release( );
    }

    private static StatusVisual Line( Scenario s ) => Assert.IsType<StatusVisual>( Node( s, TestNodeNames.Status )
        .Payload );

    private static StatusPart Part( Scenario s, StatusAction action ) => Line( s )
        .Parts.Single( part => part.Segment.Action == action );

    private static int Index( Scenario s, StatusAction action ) => Line( s )
        .Parts.IndexOf( Part( s, action ) );

    private static DisplayNode Node( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner );

    private static string Label( Scenario s, string owner ) => Assert.IsType<WidgetVisual>( Node( s, owner )
            .Payload ).Label;
}
