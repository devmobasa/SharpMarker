using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FindTextTests
{
    [Fact]
    public void FindUndoStopsAtTheOldestRetainedQuery( )
    {
        var query = new string( 'a', 210 );
        var s = Start( [Text( "hello", 200, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( query );

        for ( var step = 0; step < 200; step++ )
        {
            s.Key( TestKeys.Backspace );
        }

        for ( var step = 0; step <= 200; step++ )
        {
            s.Key( TestKeys.CtrlZ );
        }

        Assert.Equal( query, Field( s ).Text );
    }

    [Fact]
    public void CompositionIsVisibleButOnlyACommitSearchesAndEscapeFirstCancelsComposition( )
    {
        var s = Start( [Text( "中文测试", 200, 200 )] )
            .Key( TestKeys.CtrlF );

        s.Send( new TextPreedit( 0, "中文", 2, 2 ) { CandidateRect = new( 100, 100, 200, 150 ) } );
        Assert.Equal( "中文", Field( s ).Preedit );
        Assert.Equal( "", Field( s ).Text );
        Assert.Empty( HighlightedShapes( s ) );
        Assert.Equal( new Rect2( 100, 100, 200, 150 ), s.App.Router.TextInput?.CandidateRect );
        s.Key( TestKeys.Escape );
        Assert.Contains( "find-text", s.Surfaces );
        Assert.Equal( "", Field( s ).Preedit );
        Assert.Null( s.App.Router.TextInput?.CandidateRect );
        s
            .Send( new TextPreedit( 0, "文测", 2, 2 ) )
            .Text( "文测" );
        Assert.Equal( "1/1", Count( s ) );
        Assert.Equal( "文测", s.App.Router.TextInput?.Text );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( "find-text", s.Surfaces );
        Assert.False( s.App.Router.AcceptsText );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is FindHighlightVisual );
    }

    [Fact]
    public void FieldSupportsCaretSelectionSurroundingDeletionAndLocalUndoWithoutChangingShapes( )
    {
        var s = Start( [Text( "hello", 200, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( "hlo" );

        var before = s.Session;
        s
            .Key( TestKeys.Home )
            .Key( TestKeys.Right )
            .Text( "el" );

        Assert.Equal( "hello", Field( s ).Text );
        s.Send( new TextCommit( 0, "i", 2, 2 ) );
        Assert.Equal( "hi", Field( s ).Text );
        s.Key( TestKeys.CtrlZ );
        Assert.Equal( "hello", Field( s ).Text );
        s
            .Key( TestKeys.CtrlA )
            .Text( "🙂" )
            .Key( TestKeys.Backspace );

        Assert.Equal( "", Field( s ).Text );
        Assert.Same( before, s.Session );
    }

    [Fact]
    public void KeyboardButtonsAndPointerButtonsWrapAndClosingReleasesTheField( )
    {
        var s = Start( [Text( "hello", 200, 200 ), Text( "hello", 400, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( "hello" );

        Click( s, "find-text:next" );
        Assert.Equal( "2/2", Count( s ) );
        s
            .Key( TestKeys.Tab )
            .Key( TestKeys.Space );

        Assert.Equal( "1/2", Count( s ) );
        s
            .Key( TestKeys.Tab )
            .Key( TestKeys.Space );

        Assert.Equal( "2/2", Count( s ) );
        s
            .Key( TestKeys.ShiftTab )
            .Key( TestKeys.Space );

        Assert.Equal( "1/2", Count( s ) );
        Click( s, "find-text:field" );
        s
            .Key( TestKeys.CtrlA )
            .Text( "missing" );

        Assert.Equal( "No matches", Count( s ) );
        Assert.True( Field( s ).Error );
        Click( s, "find-text:close" );
        Assert.DoesNotContain( "find-text", s.Surfaces );
    }

    [Fact]
    public void CanvasInputReturnsOnAnOutsidePressAndAnotherContextSurfaceClosesFind( )
    {
        var s = Start( [Text( "hello", 200, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( "hello" );

        s
            .Press( 600, 400 )
            .Move( 630, 430 )
            .Release( );
        Assert.Contains( "find-text", s.Surfaces );
        Assert.False( s.App.Router.AcceptsText );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        Click( s, "find-text:field" );
        Assert.True( s.App.Router.AcceptsText );
        s.Command( "open_command_palette" );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.DoesNotContain( "find-text", s.Surfaces );
    }

    [Theory]
    [InlineData( "toggle_focus_mode" )]
    [InlineData( "toggle_presenter_mode" )]
    [InlineData( "toggle_passthrough" )]
    public void ModesHideFindUntilItIsExplicitlyOpened( string command )
    {
        var s = Start( [Text( "hello", 200, 200 )] );
        s.App.PassthroughSupported = true;
        s
            .Key( TestKeys.CtrlF )
            .Command( command );

        Assert.DoesNotContain( "find-text", s.Surfaces );
        s
            .Command( "find_text" )
            .Text( "hello" );
        Assert.Contains( "find-text", s.Surfaces );
        Assert.Equal( "1/1", Count( s ) );
    }

    [Fact]
    public void PaletteHelpAndQuickHelpExposeTheCommandAndItsBinding( )
    {
        var s = Scenario.Start( );
        var owners = s.App.Commands.Matches( new( 0, KeyCode.F, "", true, false, Modifiers.Ctrl ) );
        Assert.Equal( "find_text", Assert.Single( owners ).Name );
        Assert.Empty( s.App.Commands.BindingIssues );
        s
            .Command( "open_command_palette" )
            .Text( "Find text" );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Find text…", Shortcut: "Ctrl+F" } );
        s.Key( TestKeys.Enter );
        Assert.Contains( "find-text", s.Surfaces );
        s
            .Key( TestKeys.Escape )
            .Command( "toggle_help" )
            .Text( "Find text" );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Find text…", Shortcut: "Ctrl+F" } );
        s.Key( TestKeys.Escape );
        s.App.ResizeViewport( new( 800, 1200 ) );
        s.Command( "toggle_quick_help" );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Find text…", Shortcut: "Ctrl+F" } );
    }
}
