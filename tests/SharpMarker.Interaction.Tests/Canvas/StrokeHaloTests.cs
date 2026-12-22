using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The halo around ink is a view, as colour profiles are: Halo around ink turns it on or off for this run, the configuration decides how the
/// overlay starts, the renderer and exports take it with the colours, and the session never changes.
/// </summary>
public sealed class StrokeHaloTests
{
    [Fact]
    public void ItIsOffByDefaultAndTheToggleTurnsAutoOnAndOffWithoutChangingTheDrawing( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        var drawn = s.Session;
        Assert.Equal( StrokeHalo.Off, s.App.State.StrokeHalo );
        Assert.Same( InkColors.AsDrawn, s.App.Colors );

        s.Command( CommandNames.ToggleStrokeHalo );

        Assert.Equal( StrokeHalo.Auto, s.App.State.StrokeHalo );
        Assert.Same( InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ), s.App.Colors );
        Assert.Equal( "Halo around ink: where the ink is hard to see", s.App.State.Notices.Text );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleStrokeHalo ) );
        Assert.Same( drawn, s.Session );

        s.Command( CommandNames.ToggleStrokeHalo );

        Assert.Equal( StrokeHalo.Off, s.App.State.StrokeHalo );
        Assert.Equal( "Halo around ink off", s.App.State.Notices.Text );
        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleStrokeHalo ) );
    }

    /// <summary>Configured on, the overlay starts with it on everywhere, the toggle turns it off and then back to on, not to auto.</summary>
    [Fact]
    public void TheConfigurationStartsTheHaloAndTheToggleReturnsToIt( )
    {
        var config = new AppConfig { Drawing = new( ) { StrokeHalo = StrokeHalo.On } };
        var s = Scenario.Start( config, size: new( 1280, 800 ) );
        Assert.Same( InkColors.For( ColorProfile.Normal, StrokeHalo.On ), s.App.Colors );

        s
            .Command( CommandNames.ToggleStrokeHalo )
            .Command( CommandNames.ToggleStrokeHalo );

        Assert.Equal( StrokeHalo.On, s.App.State.StrokeHalo );
        Assert.Equal( "Halo around ink: on every stroke and shape", s.App.State.Notices.Text );
    }

    /// <summary>A reload that leaves the setting as it was keeps the halo chosen since; one that changes it replaces it.</summary>
    [Fact]
    public void OnlyAChangedSettingReplacesTheHaloChosen( )
    {
        var config = new AppConfig( );
        var s = Scenario
            .Start( config, size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleStrokeHalo );

        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { ReplayStepMs = 900 } } );
        Assert.Equal( StrokeHalo.Auto, s.App.State.StrokeHalo );

        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { StrokeHalo = StrokeHalo.On } } );
        Assert.Equal( StrokeHalo.On, s.App.State.StrokeHalo );
    }

    /// <summary>The colour profile and the halo make one view, and a drawing taken off its board keeps both.</summary>
    [Fact]
    public void TheHaloGoesWithTheProfileAndOffTheBoard( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ColorProfilePrint )
            .Command( CommandNames.ToggleStrokeHalo );

        Assert.Same( InkColors.For( ColorProfile.Print, StrokeHalo.Auto ), s.App.Colors );
        Assert.Equal( StrokeHalo.Auto, s.App.Colors.Over( new( new Rgba( 10, 10, 10 ), null ) )
            .Halo );

        Assert.Equal( ColorProfile.Print, s.App.Colors.Over( new( new Rgba( 10, 10, 10 ), null ) )
            .Profile );
    }

    [Fact]
    public void ThePresentationMenuTogglesItAndSaysWhatItDoesNext( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );

        Row( s, "Turn on halo around ink" );
        Assert.Equal( StrokeHalo.Auto, s.App.State.StrokeHalo );

        Row( s, "Turn off halo around ink" );
        Assert.Equal( StrokeHalo.Off, s.App.State.StrokeHalo );
    }

    /// <summary>Turning the halo on mid-stroke changes only how the ink is shown: the stroke goes on and is kept whole.</summary>
    [Fact]
    public void TurningItOnMidStrokeKeepsTheStroke( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Press( 100, 100 )
            .Move( 150, 130 );

        s
            .Command( CommandNames.ToggleStrokeHalo )
            .Move( 220, 170 )
            .Release( );

        Assert.Equal( StrokeHalo.Auto, s.App.State.StrokeHalo );
        var stroke = Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.True( stroke.Placement.Origin.X + stroke.Points.Max( point => point.X ) >= 215, "The stroke reaches where it was released" );
    }

    /// <summary>As the colour profiles, it waits while text is typed, so the key that runs it types instead.</summary>
    [Fact]
    public void ItWaitsWhileTextIsTyped( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "note" );

        s.Command( CommandNames.ToggleStrokeHalo );

        Assert.Equal( StrokeHalo.Off, s.App.State.StrokeHalo );
        Assert.Equal( "Finish typing first", s.App.State.Notices.Text );
    }

    private static void Row( Scenario s, string label )
    {
        s.Command( CommandNames.OpenSelectionProperties );
        Open( s, "Presentation" );
        Open( s, "View" );

        var row = Assert.Single( s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual visual && visual.Label == label
                && visual.Checked is null ) );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );
    }

    private static void Open( Scenario s, string label )
    {
        var submenu = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Opens: true } visual && visual.Label == label );

        s
            .Press( submenu.Bounds.Center.X, submenu.Bounds.Center.Y )
            .Release( );
    }
}
