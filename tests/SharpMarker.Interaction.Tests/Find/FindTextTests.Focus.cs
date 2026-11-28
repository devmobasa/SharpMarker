using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FindTextTests
{
    [Fact]
    public void FocusedButtonsDoNotOwnTextInputOrChangeTheQuery( )
    {
        var s = Start( [Text( "hello", 200, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( "hello" )
            .Key( TestKeys.Tab );

        Assert.False( s.App.Router.AcceptsText );
        Assert.Null( s.App.Router.TextInput );
        s.Text( "ignored" );
        Assert.Equal( "hello", Field( s ).Text );
        s.Key( TestKeys.ShiftTab );
        Assert.True( s.App.Router.AcceptsText );
        Assert.Equal( "hello", s.App.Router.TextInput?.Text );
    }

    [Fact]
    public void EscapeFinishesTheCanvasTextEditBeforeClosingUnfocusedFind( )
    {
        var s = EditWhileFinding( );
        s.Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Contains( "find-text", s.Surfaces );
        Assert.Equal( "world", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
        Assert.Equal( "No matches", Count( s ) );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( "find-text", s.Surfaces );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReopeningFindCommitsTheCanvasEditAndSelectsTheExistingQuery( bool pointer )
    {
        var s = EditWhileFinding( );
        if ( pointer )
        {
            Click( s, "find-text:field" );
            s.Key( TestKeys.CtrlA );
        }
        else
        {
            s.Key( TestKeys.CtrlF );
        }

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "world", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
        Assert.Equal( "No matches", Count( s ) );
        s.Text( "world" );
        Assert.Equal( "world", Field( s ).Text );
        Assert.Equal( "1/1", Count( s ) );
    }

    [Fact]
    public void ImeCursorFollowsTheDodgedFieldExactlyOnce( )
    {
        var s = Start( [Text( "hello", 200, 200 )] )
            .Key( TestKeys.CtrlF );

        var bar = Node( s, "find-text" );
        s
            .Press( bar.Bounds.Center.X, bar.Bounds.Bottom + 15 )
            .Move( bar.Bounds.Center.X, bar.Bounds.Center.Y )
            .Advance( 200 )
            .Release( );
        Click( s, "find-text:field" );
        var field = Node( s, "find-text:field" );

        Assert.NotEqual( default, field.Offset );
        Assert.Equal( field.Bounds.Translate( field.Offset ), s.App.Router.TextInput?.CursorRect );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void LosingInputCancelsCompositionButKeepsTheQuery( bool focusLost )
    {
        var s = Start( [Text( "hello", 200, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( "hello" )
            .Send( new TextPreedit( 0, "中文", 2, 2 ) { CandidateRect = new( 100, 100, 200, 150 ) } );
        if ( focusLost )
        {
            s.Send( new FocusChanged( 0, Keyboard: true, Pointer: false, Gained: false ) );
        }
        else
        {
            s.Send( new InteractionCanceled( 0, "Canceled" ) );
        }

        Assert.Equal( "", Field( s ).Preedit );
        Assert.Null( s.App.Router.TextInput?.CandidateRect );
        Assert.Equal( "hello", Field( s ).Text );
        Assert.Equal( "1/1", Count( s ) );
    }

    private static Scenario EditWhileFinding( ) => Start( [Text( "hello", 200, 200 )] )
        .Key( TestKeys.CtrlF )
        .Text( "hello" )
        .Command( "enter_select_mode" )
        .Press( 220, 210 )
        .Release( )
        .Advance( 100 )
        .Press( 220, 210 )
        .Release( )
        .Key( TestKeys.CtrlA )
        .Text( "world" );
}
