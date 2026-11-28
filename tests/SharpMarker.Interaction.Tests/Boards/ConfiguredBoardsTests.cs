using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Board templates from the configuration: one for a built-in board sets it in a new session, any other is offered in New board ›; and the
/// most boards a session holds.
/// </summary>
public sealed class ConfiguredBoardsTests
{
    private static readonly AppConfig Config = new( )
    {
        Boards = new( )
        {
            MaxCount = 4,
            Templates =
            [
                new( )
                {
                    Id = "whiteboard",
                    Name = "Paper",
                    Color = "#fdf6e3",
                    Paper = "lines",
                    Spacing = 32
                },
                new( ) { Id = "overlay", Name = "Desktop", Pinned = true },
                new( )
                {
                    Id = "kanban",
                    Name = "Kanban",
                    Color = "#203040",
                    Paper = "grid",
                    Spacing = 48,
                    Pinned = true,
                    Persist = false
                }
            ]
        }
    };

    /// <summary>A template for a built-in board sets it in a new session; the live desktop's keeps its look.</summary>
    [Fact]
    public void ATemplateForABuiltInBoardSetsItInANewSession( )
    {
        var document = Scenario.Start( Config ).Session.Document;

        var paper = document.FindBoard( BoardId.Whiteboard )!;
        Assert.Equal( ("Paper", new Rgba( 253, 246, 227 ), new Paper( PaperKind.Lines, 32 )), (paper.Name, paper.Look.Color!.Value, paper.Look.Paper) );
        var desktop = document.FindBoard( BoardId.Overlay )!;
        Assert.Equal( ("Desktop", true, BoardLook.Transparent), (desktop.Name, desktop.Pinned, desktop.Look) );
    }

    /// <summary>
    /// New board › offers the built-in boards, the whiteboard as its template sets it, then each other template, which makes a board as it
    /// says.
    /// </summary>
    [Fact]
    public void NewBoardOffersTheTemplatesAfterTheBuiltInBoards( )
    {
        var s = Scenario
            .Start( Config )
            .Press( 300, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Press( s, "Board" );
        Press( s, "New board" );

        Assert.Equal( ["Paper", "Blackboard", "Graph paper", "Blueprint", "Kanban"], Rows( s )
            .TakeLast( 5 ) );

        Press( s, "Kanban" );

        var board = s.Session.Document.ActiveBoard;
        Assert.Equal( ("Kanban", new Rgba( 32, 48, 64 ), new Paper( PaperKind.Grid, 48 ), true, false),
            (board.Name, board.Look.Color!.Value, board.Look.Paper, board.Pinned, board.Persist) );
    }

    [Fact]
    public void ASessionHoldsNoMoreBoardsThanConfigured( )
    {
        var s = Scenario
            .Start( Config )
            .Command( CommandNames.NewBoard );

        Assert.Equal( 4, s.Session.Document.Boards.Length );

        s.Command( CommandNames.NewBoard );

        Assert.Equal( 4, s.Session.Document.Boards.Length );
        Assert.Equal( "Board limit of 4 reached", s.App.State.Notices.Text );
    }

    /// <summary>Bringing a deleted built-in board back keeps to the configured limit too.</summary>
    [Fact]
    public void BringingBackABuiltInBoardKeepsToTheLimit( )
    {
        var s = Scenario
            .Start( Config with { Boards = Config.Boards with { MaxCount = 3 } } )
            .Command( CommandNames.DeleteBoard, BoardId.Blackboard )
            .Command( CommandNames.NewBoard )
            .Command( CommandNames.ReturnToTransparent );

        s.Command( CommandNames.ToggleBlackboard );

        Assert.Equal( 3, s.Session.Document.Boards.Length );
        Assert.Equal( "Board limit of 3 reached", s.App.State.Notices.Text );
    }

    /// <summary>A template with the longest name makes boards again and again, each name cut short for its number.</summary>
    [Fact]
    public void ATemplateWithTheLongestNameMakesBoardsAgain( )
    {
        var name = new string( 'x', 64 );
        var config = Config with { Boards = new( ) { Templates = [new( ) { Id = "long", Name = name }] } };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.NewBoard, ConfiguredBoards( config ) )
            .Command( CommandNames.NewBoard, ConfiguredBoards( config ) );

        Assert.Equal( [name, new string( 'x', 62 ) + " 2"], s
            .Session.Document.Boards.Select( board => board.Name )
            .Where( item => item.StartsWith( 'x' ) ) );
    }

    private static Board ConfiguredBoards( AppConfig config ) => BoardTemplates.Whiteboard with { Name = config.Boards.Templates[0].Name };

    /// <summary>A launch on a template's id makes that board once, under the template's id, and opens the same board after.</summary>
    [Fact]
    public void ALaunchOnATemplateMakesItsBoardOnceAndOpensItAfter( )
    {
        var s = Scenario.Start( Config );
        s.App.ApplyStart( "kanban" );
        Assert.Equal( ("kanban", "Kanban"), (s.Session.Document.ActiveBoard.Id.Value, s.Session.Document.ActiveBoard.Name) );
        var boards = s.Session.Document.Boards.Length;

        s.Command( CommandNames.ReturnToTransparent );
        s.App.ApplyStart( "kanban" );

        Assert.Equal( "kanban", s.Session.Document.ActiveBoard.Id.Value );
        Assert.Equal( boards, s.Session.Document.Boards.Length );
    }

    [Fact]
    public void ALaunchOnABoardThatIsNowhereLandsOnTheLiveDesktopAndSaysSo( )
    {
        var s = Scenario
            .Start( Config )
            .Command( CommandNames.ToggleWhiteboard );

        s.App.ApplyStart( "nowhere" );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        Assert.Equal( "No board nowhere; showing the live desktop", s.App.State.Notices.Text );
    }

    /// <summary>boards.start chooses the board a new session opens on, a built-in one or one made from a template.</summary>
    [Theory]
    [InlineData( "blackboard" )]
    [InlineData( "kanban" )]
    public void BoardsStartChoosesTheBoardANewSessionOpensOn( string start )
    {
        var config = Config with { Boards = Config.Boards with { Start = start } };

        var s = Scenario.Start( config );

        Assert.Equal( start, s.Session.Document.ActiveBoard.Id.Value );
        Assert.Equal( start, s.App.CreateSession( "Next" )
            .Document.ActiveBoard.Id.Value );
    }

    /// <summary>
    /// A new session on a board that gives the pen a colour of its own, such as Blueprint, starts with that colour, and the live desktop gives
    /// the configured one back.
    /// </summary>
    [Theory]
    [InlineData( "blackboard" )]
    [InlineData( "blueprint" )]
    public void ANewSessionTakesItsStartBoardsPen( string start )
    {
        var s = Scenario.Start( WithBlackPenStartingOn( start ) );

        Assert.Equal( DrawingColors.Named( "white" ), Pen( s.Session ) );
        Assert.Equal( DrawingColors.Named( "white" ), Pen( s.App.CreateSession( "Next" ) ) );
        s.Command( CommandNames.ReturnToTransparent );
        Assert.Equal( DrawingColors.Named( "black" ), Pen( s.Session ) );
    }

    /// <summary>
    /// A new session from the sessions panel on such a board also gives the configured colour back on the live desktop; an opened one keeps
    /// no colour from before, so the desktop keeps the board's, as on Wayscriber.
    /// </summary>
    [Theory]
    [InlineData( true, "black" )]
    [InlineData( false, "white" )]
    public void ASessionFromThePanelGivesTheConfiguredColourBackOnlyWhenNew( bool created, string desktop )
    {
        var s = Scenario
            .Start( WithBlackPenStartingOn( "blackboard" ) )
            .Command( CommandNames.ReturnToTransparent );

        s.App.ConfigureSessions( new( "Demonstration", FileOperationsAvailable: true ) );
        s.Command( CommandNames.OpenSessionPanel );
        var open = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Open…" } ).Bounds.Center;

        s
            .Press( open.X, open.Y )
            .Release( );

        s.Complete( s
            .Effects.OfType<SessionFileRequest>( )
            .Last( ), new SessionFileResolved( s.App.CreateSession( "Next" ), true, true, "Created" ) { Created = created } );

        Assert.Equal( DrawingColors.Named( "white" ), Pen( s.Session ) );
        s.Command( CommandNames.ReturnToTransparent );

        Assert.Equal( DrawingColors.Named( desktop ), Pen( s.Session ) );
    }

    /// <summary>A template with a shipped board's id, such as Blueprint, takes its place, in New board › and as a board to start on.</summary>
    [Fact]
    public void ATemplateTakesTheShippedBoardOfItsIdsPlace( )
    {
        var config = Config with
        {
            Boards = new( )
            {
                Templates =
                [
                    new( )
                    {
                        Id = "blueprint",
                        Name = "My blueprint",
                        Color = "#102040",
                        Persist = false
                    }
                ]
            }
        };

        var s = Scenario.Start( config );

        s.App.ApplyStart( "blueprint" );

        var board = s.Session.Document.ActiveBoard;
        Assert.Equal( ("blueprint", "My blueprint", false), (board.Id.Value, board.Name, board.Persist) );
        s
            .Press( 300, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Press( s, "Board" );
        Press( s, "New board" );
        Assert.Equal( ["Whiteboard", "Blackboard", "Graph paper", "My blueprint"], Rows( s )
            .TakeLast( 4 ) );
    }

    private static AppConfig WithBlackPenStartingOn( string start ) => Config with
    {
        Boards = new( ) { Start = start },
        Drawing = Config.Drawing with { DefaultColor = "black" }
    };

    private static Rgba? Pen( Session session ) => session.Tools.StyleFor( Tool.Pen ).Stroke;

    /// <summary>The shipped boards the configuration lists for the Settings page are Domain's, by id and name, in order.</summary>
    [Fact]
    public void TheConfigurationsShippedBoardsAreDomains( ) => Assert.Equal( [
        .. BoardTemplates
            .BuiltIns.Concat( BoardTemplates.Definitions )
            .DistinctBy( board => board.Id )
            .Select( board => (board.Id.Value, board.Name) )
    ], BoardsConfig.Shipped );

    private static string[] Rows( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Select( visual => visual.Label )
    ];

    private static void Press( Scenario s, string label )
    {
        var row = s
            .App.Build( )
            .Last( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual visual && visual.Label == label ).Bounds.Center;

        s
            .Press( row.X, row.Y )
            .Release( );
    }
}
