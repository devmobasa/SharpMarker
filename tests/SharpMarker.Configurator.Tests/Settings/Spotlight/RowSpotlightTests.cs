using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The one spotlight every reveal uses: it arrives, holds and fades on its clock, any input ends it at once, reduced motion keeps a still
/// outline, and it draws above the window without touching the row or taking input. Every timing check runs on a manual clock.
/// </summary>
public sealed class RowSpotlightTests
{
    private const double RowHeight = 56;

    private sealed record Stage( Window Window, ScrollViewer Scroll, StackPanel Rows, ManualSpotlightClock Clock );

    /// <summary>A window of 400 × 300 with a scrolling page of twelve rows, each holding a button, on a manual spotlight clock.</summary>
    private static Stage Open( bool reducedMotion = false )
    {
        var rows = new StackPanel( );
        for ( var index = 0; index < 12; index++ )
        {
            rows.Children.Add( new Border
            {
                Height = RowHeight,
                Background = Brushes.DimGray,
                Child = new Button { Name = "button" + index, Content = "Row " + index }
            } );
        }

        var scroll = new ScrollViewer { Content = rows };
        var window = new Window { Width = 400, Height = 300, Content = scroll };
        window.Show( );
        window.UpdateLayout( );
        var clock = ManualSpotlightClock.Attach( window, reducedMotion );

        return new Stage( window, scroll, rows, clock );
    }

    private static Border Row( Stage stage, int index ) => ( Border ) stage.Rows.Children[index];

    private static Spotlight Spotlight( Stage stage ) => RowSpotlight.Of( stage.Window );

    private static bool LayerShows( Stage stage ) => stage
        .Window.GetVisualDescendants( )
        .OfType<SpotlightLayer>( )
        .Any( layer => layer.Parent is OverlayLayer );

    [AvaloniaFact]
    public void ARevealArrivesHoldsFadesAndEndsOnItsClock( )
    {
        var stage = Open( );
        var row = Row( stage, 1 );

        RowSpotlight.Show( row );

        Assert.Equal( SpotlightPhase.Shown, Spotlight( stage ).Phase );
        Assert.True( RowSpotlight.IsShown( row ) );
        Assert.True( LayerShows( stage ) );
        Assert.Equal( 0, Spotlight( stage ).Layer.Opacity );

        stage.Clock.Advance( SpotlightTimeline.Arrival );
        Assert.Equal( SpotlightPhase.Holding, Spotlight( stage ).Phase );
        Assert.Equal( 1, Spotlight( stage ).Layer.Opacity );

        stage.Clock.Advance( SpotlightTimeline.Hold );
        Assert.Equal( SpotlightPhase.Fading, Spotlight( stage ).Phase );
        stage.Clock.Advance( SpotlightTimeline.Fade / 2 );
        Assert.InRange( Spotlight( stage ).Layer.Opacity, 0.1, 0.9 );
        Assert.True( RowSpotlight.IsShown( row ) );

        stage.Clock.Advance( SpotlightTimeline.Fade / 2 );
        Assert.Equal( SpotlightPhase.Ended, Spotlight( stage ).Phase );
        Assert.False( RowSpotlight.IsShown( row ) );
        Assert.False( LayerShows( stage ) );
        Assert.Equal( 0, stage.Clock.Running );
        stage.Window.Close( );
    }

    [AvaloniaTheory]
    [InlineData( "press" )]
    [InlineData( "key" )]
    [InlineData( "scroll" )]
    public void AnyPointerPressKeyOrScrollEndsItAtOnce( string input )
    {
        var stage = Open( );
        var row = Row( stage, 1 );
        RowSpotlight.Show( row );
        stage.Clock.Advance( SpotlightTimeline.Arrival );

        switch ( input )
        {
            case "press":
                stage.Window.MouseDown( new Point( 10, 10 ), MouseButton.Left );
                stage.Window.MouseUp( new Point( 10, 10 ), MouseButton.Left );

                break;
            case "key":
                stage.Window.KeyPress( Key.A, RawInputModifiers.None, PhysicalKey.A, "a" );

                break;
            default:
                stage.Window.MouseWheel( new Point( 10, 10 ), new Vector( 0, -1 ) );

                break;
        }

        Assert.Equal( SpotlightPhase.Ended, Spotlight( stage ).Phase );
        Assert.False( RowSpotlight.IsShown( row ) );
        Assert.False( LayerShows( stage ) );
        Assert.Equal( 0, stage.Clock.Running );
        stage.Window.Close( );
    }

    [AvaloniaFact]
    public void ReducedMotionKeepsAStillOutlineWithoutTheDimUntilInputEndsIt( )
    {
        var stage = Open( reducedMotion: true );
        var row = Row( stage, 1 );

        RowSpotlight.Show( row );
        stage.Clock.Advance( SpotlightTimeline.Length * 3 );

        Assert.Equal( SpotlightPhase.Still, Spotlight( stage ).Phase );
        Assert.True( Spotlight( stage ).Layer.IsStill );
        Assert.Equal( 1, Spotlight( stage ).Layer.Opacity );
        Assert.Equal( 0, stage.Clock.Running );
        Assert.True( RowSpotlight.IsShown( row ) );

        stage.Window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );

        Assert.Equal( SpotlightPhase.Ended, Spotlight( stage ).Phase );
        Assert.False( LayerShows( stage ) );
        stage.Window.Close( );
    }

    [AvaloniaFact]
    public void TheRowLeavingTheWindowEndsIt( )
    {
        var stage = Open( );
        var row = Row( stage, 1 );
        RowSpotlight.Show( row );

        stage.Rows.Children.Remove( row );

        Assert.Equal( SpotlightPhase.Ended, Spotlight( stage ).Phase );
        Assert.False( LayerShows( stage ) );
        stage.Window.Close( );
    }

    [AvaloniaFact]
    public void ANewRevealMovesTheSpotlightAndStartsItsTimeAgain( )
    {
        var stage = Open( );
        RowSpotlight.Show( Row( stage, 1 ) );
        stage.Clock.Advance( SpotlightTimeline.Arrival + SpotlightTimeline.Hold );

        RowSpotlight.Show( Row( stage, 2 ) );
        stage.Clock.Advance( SpotlightTimeline.Arrival );

        Assert.False( RowSpotlight.IsShown( Row( stage, 1 ) ) );
        Assert.True( RowSpotlight.IsShown( Row( stage, 2 ) ) );
        Assert.Equal( SpotlightPhase.Holding, Spotlight( stage ).Phase );
        Assert.Single( stage.Window.GetVisualDescendants( ).OfType<SpotlightLayer>( ) );
        Assert.Equal( 1, stage.Clock.Running );
        stage.Window.Close( );
    }

    [AvaloniaFact]
    public void TheScrimCoversTheWindowAndItsCutOutFollowsTheRowWithoutChangingIt( )
    {
        var stage = Open( );
        var row = Row( stage, 2 );

        RowSpotlight.Show( row );
        stage.Window.UpdateLayout( );

        var layer = Spotlight( stage ).Layer;
        var hole = layer.Hole( )!.Value;
        Assert.Equal( stage.Window.Bounds.Size, layer.Bounds.Size );
        Assert.Equal( new Rect( row.TranslatePoint( default, layer )!.Value, row.Bounds.Size ), hole.Rect );
        Assert.Equal( CompanionTheme.Metrics.CardRadius, hole.RadiiTopLeft.X );
        Assert.Same( Brushes.DimGray, row.Background );

        stage.Scroll.Offset = new Vector( 0, RowHeight / 2 );
        stage.Window.UpdateLayout( );

        Assert.Equal( 2 * RowHeight - RowHeight / 2, layer.Hole( )!.Value.Rect.Y, 3 );
        stage.Window.Close( );
    }

    [AvaloniaFact]
    public void TheCutOutStopsAtThePageViewport( )
    {
        var stage = Open( );
        var row = Row( stage, 5 );

        RowSpotlight.Show( row );
        stage.Window.UpdateLayout( );

        var hole = Spotlight( stage ).Layer.Hole( )!.Value.Rect;
        Assert.Equal( 5 * RowHeight, hole.Y, 3 );
        Assert.Equal( stage.Scroll.Bounds.Height, hole.Bottom, 3 );
        stage.Window.Close( );
    }

    [AvaloniaFact]
    public void TheSpotlightTakesNoInputSoAClickReachesTheRowAndEndsIt( )
    {
        var stage = Open( );
        var row = Row( stage, 1 );
        var button = ( Button ) row.Child!;
        var clicks = 0;
        button.Click += ( _, _ ) => clicks++;
        RowSpotlight.Show( row );
        stage.Clock.Advance( SpotlightTimeline.Arrival );

        var centre = button.TranslatePoint( new Point( button.Bounds.Width / 2, button.Bounds.Height / 2 ), stage.Window )!.Value;
        stage.Window.MouseDown( centre, MouseButton.Left );
        stage.Window.MouseUp( centre, MouseButton.Left );

        Assert.Equal( 1, clicks );
        Assert.False( Spotlight( stage ).Layer.IsHitTestVisible );
        Assert.False( RowSpotlight.IsShown( row ) );
        stage.Window.Close( );
    }

    [AvaloniaFact]
    public void ARowOutsideAWindowShowsNothing( )
    {
        var row = new Border( );

        RowSpotlight.Show( row );

        Assert.False( RowSpotlight.IsShown( row ) );
    }

    [AvaloniaTheory]
    [InlineData( "drawing.defaultThickness", "drawing_defaultThickness" )]
    [InlineData( "renderProfiles.active", "renderProfiles_active" )]
    [InlineData( "toolbar.idleFade", "toolbar_idleFade" )]
    public async Task ADeepLinkWithAFieldTargetSpotlightsTheFieldsRow( string target, string name )
    {
        var field = ConfiguratorFieldTarget.Parse( target )!;
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            await AboutWindowTests.Settle( );

            var control = AboutWindowTests.Find<Control>( window, name );
            var spotlight = RowSpotlight.Of( window );
            Assert.IsType<Border>( spotlight.Target );
            Assert.Contains( spotlight.Target, control.GetSelfAndVisualAncestors( ) );
            Assert.Equal( SpotlightPhase.Shown, spotlight.Phase );
        }, section: field.Section, field: field );
    }

    [AvaloniaFact]
    public async Task AKeybindingResultSpotlightsItsRowOnTheKeybindingsPage( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            SettingsSearchWindowTests.Search( window, CommandIds.ToolPen );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Command, ConfiguratorSections.Keybindings, CommandIds.ToolPen ) ) );

            await AboutWindowTests.Settle( );

            var row = AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) );
            Assert.True( RowSpotlight.IsShown( row ) );
            Assert.NotNull( RowSpotlight.Of( window ).Layer.Hole( ) );
        } );
    }

    [AvaloniaFact]
    public async Task APaletteCardOpenedBySearchIsSpotlitWithTheSharedHelper( )
    {
        await PresetsTestHost.Run( host =>
        {
            ManualSpotlightClock.Attach( host.Window );
            host.Type( EditorNames.SettingsSearch, "wayscriber" );
            AboutWindowTests.Click( host.Find<Button>( SearchResultsView.ResultName( SearchKind.Palette, ConfiguratorSections.Presets,
                PresetsNames.Key( PresetsNames.PalettePrefix, 0 ) ) ) );

            Assert.Single( host.Window.GetVisualDescendants( ).OfType<Border>( ), RowSpotlight.IsShown );

            return Task.CompletedTask;
        } );
    }
}
