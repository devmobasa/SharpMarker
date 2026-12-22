using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Colour profiles are a view: the Present menu's three entries choose one for this run, the status line names it and a click on it shows
/// normal colours again, the renderer takes its colours, and the session keeps every colour it was drawn in.
/// </summary>
public sealed class ColorProfileTests
{
    [Theory]
    [InlineData( CommandNames.ColorProfilePrint, ColorProfile.Print, "Print colours: the drawing as on white paper, and so exported" )]
    [InlineData( CommandNames.ColorProfileHighContrast, ColorProfile.HighContrast, "High-contrast colours: ink stands out from its board, and so exported" )]
    public void APresentEntryChoosesTheProfileForTheRendererWithoutChangingTheDrawing( string command, ColorProfile profile, string notice )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleBlackboard )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        var drawn = s.Session;

        s.Command( command );

        Assert.Equal( profile, s.App.State.ColorProfile );
        Assert.Same( InkColors.For( profile ), s.App.Colors );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.True( s.App.Widgets.IsChecked( command ) );
        Assert.False( s.App.Widgets.IsChecked( CommandNames.ColorProfileNormal ) );
        Assert.Same( drawn, s.Session );

        s.Command( CommandNames.ColorProfileNormal );

        Assert.Same( InkColors.AsDrawn, s.App.Colors );
        Assert.Equal( "Normal colours", s.App.State.Notices.Text );
    }

    [Fact]
    public void TheStatusLineNamesTheProfileAndAClickShowsNormalColoursAgain( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ColorProfilePrint );

        var part = Line( s )
            .Parts.Single( candidate => candidate.Segment.Action == StatusAction.Colors );

        Assert.Equal( "Print colours", part.Segment.Label );

        s
            .Press( part.Hit.Center.X, part.Hit.Center.Y )
            .Release( );

        Assert.Equal( ColorProfile.Normal, s.App.State.ColorProfile );
        Assert.DoesNotContain( Line( s )
            .Parts, candidate => candidate.Segment.Action == StatusAction.Colors );
    }

    /// <summary>The configuration decides how the overlay starts; a reload that leaves the setting as it was keeps the profile chosen since.</summary>
    [Fact]
    public void TheConfigurationStartsAProfileAndOnlyAChangedSettingReplacesTheOneChosen( )
    {
        var config = new AppConfig { Overlay = new( ) { ColorProfile = ColorProfile.Print } };
        var s = Scenario.Start( config, size: new( 1280, 800 ) );
        Assert.Equal( ColorProfile.Print, s.App.State.ColorProfile );

        s.Command( CommandNames.ColorProfileHighContrast );
        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { ReplayStepMs = 900 } } );
        Assert.Equal( ColorProfile.HighContrast, s.App.State.ColorProfile );

        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ColorProfile = ColorProfile.Normal } } );
        Assert.Equal( ColorProfile.Normal, s.App.State.ColorProfile );
    }

    [Fact]
    public void ThePresentationMenuChoosesAProfileAndChecksIt( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );

        Row( s, "Print colours", chosen: false );

        Assert.Equal( ColorProfile.Print, s.App.State.ColorProfile );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        Row( s, "Print colours", chosen: true );
        Assert.Equal( ColorProfile.Print, s.App.State.ColorProfile );
    }

    /// <summary>Opens View in the Presentation menu, finds the row checked or not, and clicks it.</summary>
    private static void Row( Scenario s, string label, bool chosen )
    {
        s.Command( CommandNames.OpenSelectionProperties );
        Open( s, "Presentation" );
        Open( s, "View" );

        var row = Assert.Single( s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual visual && visual.Label == label
                && visual.Checked == chosen ) );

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

    private static StatusVisual Line( Scenario s ) => Assert.IsType<StatusVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.Status )
        .Payload );
}
