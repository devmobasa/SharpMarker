using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Chrome that shows whether the tool commands can run follows Presenter mode's lock as it starts and ends, by the mode or a reload: the
/// toolbar and its popups, which keep their built rows, and the palette and the canvas menu, which ask as they are drawn. The radial
/// menu, whose command the lock refuses, opens from no status segment while it holds and closes when a reload brings it.
/// </summary>
public sealed class PresenterChromeAvailabilityTests
{
    private const string Rectangle = "Rectangle tool";

    private const string SelectButton = "toolbar:tool.select";

    private const string RadialMenu = "radial-menu";

    private const string LockRefusal = "Presenter mode keeps the Laser; leave it to choose another tool";

    [Fact]
    public void TheToolbarsToolButtonsComeBackWhenPresenterModeEnds( )
    {
        var s = Presenting( keep: true );
        Assert.False( ToolbarButton( s ).Enabled );

        // A frame is drawn after the Laser goes off, as the overlay does after every input, so leaving changes only the lock.
        s.Command( CommandNames.ToggleLaserPointer );
        Assert.False( ToolbarButton( s ).Enabled );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.True( ToolbarButton( s ).Enabled );
    }

    [Fact]
    public void TheToolbarsToolButtonsFollowAReloadThatLocksOrUnlocksTheLaser( )
    {
        var s = Presenting( keep: true, PresenterToolBehavior.Laser );
        Assert.True( ToolbarButton( s ).Enabled );

        Reload( s, PresenterToolBehavior.LaserLocked );
        Assert.False( ToolbarButton( s ).Enabled );

        Reload( s, PresenterToolBehavior.Laser );
        Assert.True( ToolbarButton( s ).Enabled );
    }

    [Fact]
    public void AToolbarPopupsToolRowsComeBackWhenAReloadEndsTheLock( )
    {
        var s = Presenting( );
        s.App.OpenToolbarMenu( "shapes", new( 250, 84, 280, 100 ) );
        Assert.False( Row( s, TestNodeNames.ToolbarPopup, Rectangle ).Enabled );

        Reload( s, PresenterToolBehavior.Laser );

        Assert.True( Row( s, TestNodeNames.ToolbarPopup, Rectangle ).Enabled );
    }

    [Fact]
    public void ThePalettesToolRowsFollowTheLock( )
    {
        var s = Presenting( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "rectangle" );

        Assert.False( Row( s, TestNodeNames.Palette, Rectangle ).Enabled );

        Reload( s, PresenterToolBehavior.Laser );

        Assert.True( Row( s, TestNodeNames.Palette, Rectangle ).Enabled );
    }

    [Fact]
    public void TheCanvasMenusToolRowsFollowTheLock( )
    {
        var s = Presenting( )
            .Command( CommandNames.OpenSelectionProperties );

        var tool = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Tool" } ).Bounds.Center;

        s
            .Press( tool.X, tool.Y )
            .Release( );

        Assert.False( Row( s, TestNodeNames.Menu, "Select tool" ).Enabled );

        Reload( s, PresenterToolBehavior.Laser );

        Assert.True( Row( s, TestNodeNames.Menu, "Select tool" ).Enabled );
    }

    [Theory]
    [InlineData( StatusAction.Tools )]
    [InlineData( StatusAction.Style )]
    public void TheStatusLinesToolAndSizeOpenNoRadialMenuWhileLocked( StatusAction action )
    {
        // The segments act only once the Laser is off; while it is on, the line names it instead.
        var s = Presenting( keep: true )
            .Command( CommandNames.ToggleLaserPointer );

        ClickStatus( s, action );

        Assert.DoesNotContain( RadialMenu, s.Surfaces );
        Assert.Equal( LockRefusal, s.App.State.Notices.Text );
    }

    [Fact]
    public void AReloadThatLocksTheLaserClosesTheRadialMenu( )
    {
        var s = Presenting( keep: true, PresenterToolBehavior.Laser )
            .Command( CommandNames.ToggleLaserPointer );

        ClickStatus( s, StatusAction.Tools );
        Assert.Contains( RadialMenu, s.Surfaces );

        Reload( s, PresenterToolBehavior.LaserLocked );

        Assert.DoesNotContain( RadialMenu, s.Surfaces );
    }

    /// <summary>With <paramref name="keep"/>, the status line stays and no notice shows, so leaving changes nothing else the toolbar would notice.</summary>
    private static Scenario Presenting( bool keep = false, PresenterToolBehavior behavior = PresenterToolBehavior.LaserLocked )
    {
        var overlay = new PresentationConfig
        {
            PresenterHideToolbar = false,
            PresenterHideStatusBar = !keep,
            PresenterToolBehavior = behavior,
            PresenterNotice = !keep
        };

        return Scenario
            .Start( new AppConfig { Overlay = overlay } )
            .Command( CommandNames.TogglePresenterMode );
    }

    private static void Reload( Scenario s, PresenterToolBehavior behavior )
    {
        var overlay = s.App.State.Config.Overlay with { PresenterToolBehavior = behavior };
        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = overlay } );
    }

    private static void ClickStatus( Scenario s, StatusAction action )
    {
        var line = Assert.IsType<StatusVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.Status )
            .Payload );

        var at = line
            .Parts.Single( part => part.Segment.Action == action ).Hit.Center;

        s
            .Press( at.X, at.Y )
            .Release( );
    }

    private static WidgetVisual ToolbarButton( Scenario s ) => Assert.IsType<WidgetVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == SelectButton )
        .Payload );

    private static WidgetVisual Row( Scenario s, string surface, string label ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( surface, StringComparison.Ordinal ) )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Single( visual => visual.Label == label );
}
