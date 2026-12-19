using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PaletteRecentsTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "wayscriber-recents-" );

    [Fact]
    public void RecentCommandsAndPagesSurviveAStoreAndEngineRestart( )
    {
        var first = Scenario.StartCanvas( );
        var page = first.Scene.Id;
        first.Command( CommandNames.NewScene );
        first.Command( CommandNames.OpenCommandPalette ).Text( "Rectangle tool" ).Key( TestKeys.Enter );
        var paths = AppPaths.ForProfile( _root.FullName );
        var store = new PaletteRecentsStore( paths );
        var saved = first.Effects.OfType<SavePaletteRecents>( ).Last( ).Recents;
        Assert.True( store.Save( saved ).Success );

        var restarted = Scenario.StartCanvas( session: first.Session );
        restarted.App.RestorePaletteRecents( new PaletteRecentsStore( paths ).Load( ) );
        restarted.Command( CommandNames.OpenCommandPalette ).Advance( 700 );

        var rows = restarted.App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
            .ToList( );
        Assert.Equal( "Rectangle tool", rows[rows.IndexOf( "Recent" ) + 1] );
        Assert.True( restarted.App.Availability( CommandNames.BackToLastPage ).Available );
        restarted.Key( TestKeys.Escape ).Command( CommandNames.BackToLastPage );
        Assert.Equal( page, restarted.Scene.Id );
        Assert.True( File.Exists( Path.Combine( _root.FullName, "palette-recents.json" ) ) );
    }

    [Fact]
    public void RestoreDropsUnknownIdsAndKeepsOnlyFiveCommandsInOrder( )
    {
        var s = Scenario.StartCanvas( );
        var commands = new[]
        {
            CommandNames.EnterRectangleMode, CommandNames.EnterEllipseMode, CommandNames.EnterLineMode,
            CommandNames.EnterArrowMode, CommandNames.EnterPenMode, CommandNames.EnterHighlighterMode
        };
        var ids = commands.Select( name => s.App.Commands.Get( name ).Id.Value ).ToArray( );
        var recents = new PaletteRecents( ["removed.command", ids[0], .. ids], [Guid.NewGuid( ).ToString( ), "invalid"] );

        s.App.RestorePaletteRecents( recents );
        s.Command( CommandNames.NewScene );

        var saved = Assert.Single( s.Effects.OfType<SavePaletteRecents>( ) ).Recents;
        Assert.Equal( ids.Take( 5 ), saved.Commands );
        Assert.Single( saved.Pages );
        Assert.Equal( s.Session.Document.Scenes[0].Id, new SceneId( Guid.Parse( saved.Pages[0] ) ) );
    }

    [Fact]
    public void ThePageTrailKeepsTheEightMostRecentlyLeftPages( )
    {
        var s = Scenario.StartCanvas( );

        for ( var page = 0; page < 10; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        var expected = s.Session.Document.Scenes.Reverse( ).Skip( 1 ).Take( 8 ).Select( page => page.Id.Value.ToString( ) );
        var latest = s.Effects.OfType<SavePaletteRecents>( ).Last( );
        Assert.Equal( expected, latest.Recents.Pages );
    }

    [Fact]
    public void AQuestionKeepsAFullPageTrailThroughBothSessionSwaps( )
    {
        var s = Scenario.StartCanvas( );
        for ( var page = 0; page < PaletteRecents.PageLimit; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        var current = s.Scene.Id;
        var before = s.Effects.OfType<SavePaletteRecents>( ).Last( ).Recents.Pages;
        Assert.Equal( PaletteRecents.PageLimit, before.Length );
        s.Effects.Clear( );
        s.App.DirectCapture = true;

        var question = Assert.IsType<ScreenQuestion>( s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );

        Assert.Empty( question.Opening.Effects.OfType<SavePaletteRecents>( ) );

        s.Key( TestKeys.Escape );
        var closed = s.App.EndScreenQuestion( question );

        Assert.Empty( s.Effects.OfType<SavePaletteRecents>( ) );
        Assert.Empty( closed.Effects.OfType<SavePaletteRecents>( ) );
        Assert.Equal( current, s.Scene.Id );

        s.Command( CommandNames.NewScene );
        var after = Assert.Single( s.Effects.OfType<SavePaletteRecents>( ) ).Recents.Pages;

        Assert.Equal( [current.Value.ToString( ), .. before.Take( PaletteRecents.PageLimit - 1 )], after );
    }

    [Fact]
    public void PageAndBoardChangesSaveRecentPagesOutsideTourPractice( )
    {
        var s = Scenario.StartCanvas( );
        var first = s.Scene.Id;

        var newPage = s.App.Execute( CommandNames.NewScene );

        var drawing = s.Session.Document;
        var second = drawing.Active.Id;
        var pageDeparture = Assert.Single( newPage.Effects.OfType<SavePaletteRecents>( ) );
        Assert.Equal( [first.Value.ToString( )], pageDeparture.Recents.Pages );

        var replay = s.App.Execute( CommandNames.ReplayTour );

        var sample = s.Scene.Id;
        Assert.NotEqual( second, sample );
        Assert.Same( drawing, s.App.DrawingBeforeTour?.Document );
        Assert.Empty( replay.Effects.OfType<SavePaletteRecents>( ) );

        var practicePage = s.App.Execute( CommandNames.NewScene );

        Assert.NotEqual( sample, s.Scene.Id );
        Assert.Empty( practicePage.Effects.OfType<SavePaletteRecents>( ) );

        s.Key( TestKeys.ShiftEscape );

        Assert.Same( drawing, s.Session.Document );
        Assert.Empty( s.Effects.OfType<SavePaletteRecents>( ) );

        var nextBoard = s.App.Execute( CommandNames.NextBoard );

        Assert.Equal( BoardId.Whiteboard, s.Session.Document.ActiveBoard.Id );
        var boardDeparture = Assert.Single( nextBoard.Effects.OfType<SavePaletteRecents>( ) );
        Assert.Equal( [second.Value.ToString( ), first.Value.ToString( )], boardDeparture.Recents.Pages );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReplayingTheTourKeepsEveryRecentPage( bool quitFromPractice )
    {
        var s = Scenario.StartCanvas( size: new( 1280, 800 ) );
        s.App.ConfigureOnboarding( OnboardingDocument.Seen );
        for ( var page = 0; page < PaletteRecents.PageLimit; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        var document = s.Session.Document;
        var before = s.Effects.OfType<SavePaletteRecents>( ).Last( ).Recents.Pages;
        Assert.Equal( PaletteRecents.PageLimit, before.Length );

        s.Command( CommandNames.ReplayTour );
        Assert.Same( document, s.App.DrawingBeforeTour?.Document );

        if ( !quitFromPractice )
        {
            var sample = s.Scene.Id;
            s.Command( CommandNames.NewScene );
            Assert.NotEqual( sample, s.Scene.Id );

            s.Key( TestKeys.ShiftEscape );
            Assert.Same( document, s.Session.Document );
        }

        s.Effects.Clear( );
        s.Command( CommandNames.OpenCommandPalette ).Text( "Rectangle tool" ).Key( TestKeys.Enter );
        if ( quitFromPractice )
        {
            Assert.Same( document, s.App.DrawingBeforeTour?.Document );
            s.Effects.AddRange( s.App.PrepareShutdown( ).Effects );
        }

        var saved = Assert.Single( s.Effects.OfType<SavePaletteRecents>( ) ).Recents;

        Assert.Equal( before, saved.Pages );
    }

    public void Dispose( ) => _root.Delete( recursive: true );
}
