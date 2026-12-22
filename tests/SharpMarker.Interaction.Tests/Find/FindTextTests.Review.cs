using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FindTextTests
{
    [Fact]
    public void FieldNavigationNeverNudgesTheSelectedNoteOrAddsHistory( )
    {
        var note = Text( "hello", 200, 200 ) with { TextStyle = new( "Sans", 20, Background: new Rgba( 255, 220, 90 ) ) };
        var other = Text( "hello", 400, 200 );
        var s = Start( [note, other] )
            .Command( "enter_select_mode" )
            .Press( 220, 210 )
            .Release( )
            .Key( TestKeys.CtrlF )
            .Text( "hello" );

        Assert.Contains( note.Id, s.App.State.Selection );
        var before = s.Session;
        s.Key( TestKeys.Down );
        Assert.Equal( other.Id, CurrentShape( s ) );
        s.Key( TestKeys.Up );
        Assert.Equal( note.Id, CurrentShape( s ) );
        s
            .Key( TestKeys.PageDown )
            .Key( TestKeys.PageUp );

        Assert.Same( before, s.Session );
        Assert.Equal( 0, s.UndoCount );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ButtonFocusClearsCompositionAndCandidateBounds( bool keyboard )
    {
        var s = Start( [Text( "hello", 200, 200 ), Text( "hello", 400, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( "hello" )
            .Send( new TextPreedit( 0, "中文", 2, 2 ) { CandidateRect = new( 100, 100, 200, 150 ) } );
        if ( keyboard )
        {
            s.Key( TestKeys.Tab );
            Assert.False( s.App.Router.AcceptsText );
            s.Key( TestKeys.ShiftTab );
        }
        else
        {
            Click( s, "find-text:next" );
        }

        Assert.Equal( "", Field( s ).Preedit );
        Assert.Null( s.App.Router.TextInput?.CandidateRect );
        s
            .Key( TestKeys.CtrlA )
            .Text( "missing" );

        Assert.Equal( "missing", Field( s ).Text );
        Assert.Equal( "No matches", Count( s ) );
    }

    [Fact]
    public void CurrentMatchSurvivesTextEditsAndDraggingAtThreeOfFive( )
    {
        var shapes = Enumerable.Range( 0, 5 )
            .Select( index => ( Shape ) Text( "hello", 200 + index * 100, 200 ) )
            .ToImmutableArray( );
        var s = Start( shapes )
            .Key( TestKeys.CtrlF )
            .Text( "hello" )
            .Key( TestKeys.Enter )
            .Key( TestKeys.Enter );

        var current = shapes[2].Id;
        Assert.Equal( "3/5", Count( s ) );
        s
            .Command( "enter_select_mode" )
            .Press( 420, 210 )
            .Release( )
            .Command( "edit_selection_text" )
            .Key( TestKeys.CtrlA )
            .Text( "hello edited" )
            .Key( TestKeys.Enter );

        Assert.Equal( "hello edited", Assert.IsType<TextShape>( s.Scene.Shapes[2] ).Text );
        Assert.Equal( "3/5", Count( s ) );
        Assert.Equal( current, CurrentShape( s ) );
        s
            .Press( 420, 210 )
            .Move( 470, 210 )
            .Release( );
        Assert.NotEqual( shapes[2].Placement, s.Scene.Shapes[2].Placement );
        Assert.Equal( "3/5", Count( s ) );
        Assert.Equal( current, CurrentShape( s ) );
    }

    [Fact]
    public void AllBoardsStartsOnTheShownPageAndManualSwitchesReanchorNavigation( )
    {
        var session = Session.Create( );
        var first = session.Document.Active.Id;
        session = DocumentEdits.Create( session ).Value;
        var second = session.Document.Active.Id;
        session = WithText( session, first, Text( "hello", 200, 200 ) );
        session = WithText( session, second, Text( "hello", 200, 200 ) );
        var s = Scenario.Start( session: session )
            .Key( TestKeys.CtrlF );

        Click( s, "find-text:scope" );
        s.Text( "hello" );
        Assert.Equal( second, s.Scene.Id );
        Assert.Equal( "2/2", Count( s ) );
        s
            .Key( TestKeys.CtrlA )
            .Text( "hell" );

        Assert.Equal( second, s.Scene.Id );
        Assert.Equal( "2/2", Count( s ) );
        s.Command( "previous_scene" );
        Assert.Equal( first, s.Scene.Id );
        Assert.Equal( "1/2", Count( s ) );
        s.Key( TestKeys.Enter );
        Assert.Equal( second, s.Scene.Id );
        Assert.Equal( "2/2", Count( s ) );
    }

    [Fact]
    public void ANewAllBoardsQueryStartsAtTheCurrentBoardView( )
    {
        var session = Session.Create( start: BoardId.Whiteboard );
        var first = Text( "hello", 200, 200 );
        var shown = Text( "hello", 200, 1200 );
        var page = session.Document.Active with { Shapes = [first, shown] };
        session = session with
        {
            Document = session.Document with { Scenes = [page] },
            PageOffsets = session.PageOffsets.Add( page.Id, new( 0, 1000 ) )
        };
        var s = Scenario.Start( session: session )
            .Key( TestKeys.CtrlF );

        Click( s, "find-text:scope" );
        s.Text( "hello" );
        Assert.Equal( "2/2", Count( s ) );
        Assert.Equal( shown.Id, CurrentShape( s ) );
        Assert.Equal( new Vector2( 0, 1000 ), s.App.State.Viewport.Offset );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void FindReleasesLightModeInputWhenTheBarLosesFocus( bool keyboardLeft )
    {
        var s = Start( [Text( "hello", 200, 200 )] );
        s.App.PassthroughSupported = true;
        s
            .Command( "toggle_passthrough" )
            .Command( "find_text" )
            .Text( "hello" );
        Assert.True( s.App.DrawingKeyboard );
        var before = s.Session;
        if ( keyboardLeft )
        {
            s.Send( new FocusChanged( 0, Keyboard: true, Pointer: false, Gained: false ) );
        }
        else
        {
            s
                .Press( 600, 400 )
                .Move( 630, 430 )
                .Release( );
        }

        Assert.Contains( "find-text", s.Surfaces );
        Assert.True( s.App.PassingThrough );
        Assert.False( s.App.DrawingKeyboard );
        Assert.NotNull( s.App.InputArea );
        Assert.Same( before, s.Session );
    }

    [Fact]
    public void MatchingFoldsFullWidthAsciiAndWhitespaceOnBothSides( )
    {
        var callout = new CalloutShape { Id = ShapeId.New( ), Placement = new( new( 200, 300 ), 0 ), Style = Style, Number = 12 };
        var note = Text( "Ｈｅｌｌｏ\n  world", 200, 200 ) with { TextStyle = new( "Sans", 20, Background: new Rgba( 255, 220, 90 ) ) };
        var s = Start( [callout, note] )
            .Key( TestKeys.CtrlF )
            .Text( "１２" );

        Assert.Equal( callout.Id, CurrentShape( s ) );
        s
            .Key( TestKeys.CtrlA )
            .Text( "hello \t world" );

        Assert.Equal( note.Id, CurrentShape( s ) );
        s
            .Key( TestKeys.CtrlA )
            .Text( "ＨＥＬＬＯ　world" );

        Assert.Equal( note.Id, CurrentShape( s ) );
    }

    [Theory]
    [InlineData( "resume" )]
    [InlineData( "RÉSUMÉ" )]
    [InlineData( "re\u0301sume\u0301" )]
    public void MatchingIgnoresAccentsAndHowTheyAreWritten( string query )
    {
        var composed = Text( "My résumé", 200, 200 );
        var decomposed = Text( "My re\u0301sume\u0301", 200, 300 );
        var plain = Text( "My resume", 200, 400 );
        var other = Text( "My rest", 200, 500 );
        var s = Start( [composed, decomposed, plain, other] )
            .Key( TestKeys.CtrlF )
            .Text( query );

        Assert.Equal( "1/3", Count( s ) );
        Assert.Equal( new[] { composed.Id, decomposed.Id, plain.Id }, HighlightedShapes( s ) );
    }

    [Fact]
    public void EyedropperFramesNeverContainFindHighlightsEvenAfterMotionOrSample( )
    {
        var s = Start( [Text( "hello", 200, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( "hello" );

        Assert.NotEmpty( HighlightedShapes( s ) );
        s.Command( "pick_screen_color" );
        Assert.Contains( "find-text", s.Surfaces );
        Assert.Contains( TestSurfaceNames.Eyedropper, s.Surfaces );
        Assert.Empty( HighlightedShapes( s ) );
        s.Move( 220, 210 );
        Assert.Empty( HighlightedShapes( s ) );
        s
            .Press( 220, 210 )
            .Release( );
        Assert.Single( s.Effects.OfType<SampleScreen>( ) );
        Assert.Empty( HighlightedShapes( s ) );
        s.Key( TestKeys.Escape );
        Assert.NotEmpty( HighlightedShapes( s ) );
    }
}
