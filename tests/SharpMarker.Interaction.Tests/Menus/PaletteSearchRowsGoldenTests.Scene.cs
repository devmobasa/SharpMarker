using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PaletteSearchRowsGoldenTests
{
    private static readonly string[] FontNames =
    [
        "Lecture Sans", "Lecture Serif", "Inter", "Noto Sans", "Noto Serif", "Fira Code", "JetBrains Mono", "Source Sans", "Roboto",
        "Ubuntu", "DejaVu Sans", "Liberation Serif"
    ];

    /// <summary>
    /// Twelve fonts, three boards with named pages (one board named like a command), two sessions, a hidden status bar, motion off and,
    /// when asked, one selected rectangle.
    /// </summary>
    private static Scenario Ready( UiText language, bool selected )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { AnimatePalette = false },
            Toolbar = new( ) { IdleFade = false },
            Ui = new( ) { ReducedMotion = ReducedMotion.On }
        };

        var s = Scenario.Start( config, size: new( 1280, 800 ), uiText: language );
        AddBoards( s );

        // fonts and sessions
        s.App.ConfigureFonts( new( FontNames.Select( name => new FontFamily( name ) ) ) );
        RecentSessionItem[] recent = [new( "Lecture session", "lecture-session" ), new( "Workshop", "workshop" )];
        s.App.ConfigureSessions( new( "Current", Recent: [.. recent], FileOperationsAvailable: true ) );

        // a toggle in a fixed state
        s.Command( CommandNames.ToggleStatusBar );

        if ( selected )
        {
            Select( s );
        }

        s.Effects.Clear( );

        return s;
    }

    private static void AddBoards( Scenario s )
    {
        // Lecture board
        s.Command( CommandNames.NewBoard, BoardTemplates.Whiteboard with { Name = "Lecture board" } );
        s.Command( CommandNames.RenameScene, "Intro" );
        s.Command( CommandNames.NewScene ).Command( CommandNames.RenameScene, "Summary" );

        // Sketches
        s.Command( CommandNames.NewBoard, BoardTemplates.Blackboard with { Name = "Sketches" } );
        s.Command( CommandNames.NewScene );

        // a board named like a command
        s.Command( CommandNames.NewBoard, BoardTemplates.Whiteboard with { Name = "Undo" } );
        s.Command( CommandNames.RenameScene, "Rectangle tool" );
    }

    private static void Select( Scenario s )
    {
        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 300 )
            .Move( 200, 350 )
            .Release( );

        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 150, 325 )
            .Release( );

        Assert.Single( s.App.State.Selection );
    }
}
