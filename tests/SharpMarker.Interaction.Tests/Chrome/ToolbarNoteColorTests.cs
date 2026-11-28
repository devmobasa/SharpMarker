using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Choosing any note colour from the toolbar: the Note colour button that leads the note colours opens the picker on the background.</summary>
public sealed class ToolbarNoteColorTests
{
    [Fact]
    public void InNoteModeThePickerChoosesTheNextNotesColor( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterStickyNoteMode );

        Assert.Equal( SoftYellow, Visual( s, "toolbar:background-color" )
            .Color );

        Click( s, "toolbar:background-color" );
        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        s.Text( "#123456" );

        // The button follows the picker live, and no preset colour stays ticked for a colour of its own.
        Assert.Equal( Hex( "#123456" ), Visual( s, "toolbar:background-color" )
            .Color );

        Assert.False( Visual( s, "toolbar:note-yellow" )
            .Checked );

        // Until Done the preview stays apart from the colour in use, so the tour and the next note see no change yet.
        Assert.Equal( SoftYellow, s.App.State.NextNoteColor );

        s.Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Equal( Hex( "#123456" ), s.App.State.NextNoteColor );
        Assert.Equal( 0, s.UndoCount );

        s
            .Press( 300, 200 )
            .Release( )
            .Text( "Ship it" )
            .Key( TestKeys.Escape );

        var note = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( Hex( "#123456" ), note.TextStyle.Background );
    }

    [Fact]
    public void EscapePutsTheNextNotesColorBack( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterStickyNoteMode );

        Click( s, "toolbar:background-color" );
        s
            .Text( "#123456" )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Equal( SoftYellow, s.App.State.NextNoteColor );
        Assert.Equal( SoftYellow, Visual( s, "toolbar:background-color" )
            .Color );
    }

    /// <summary>The picker's own buttons decide as Enter and Escape do: Done keeps the next note's colour and Revert puts it back.</summary>
    [Theory]
    [InlineData( "picker:done", "#123456" )]
    [InlineData( "picker:revert", "#FFF08C" )]
    public void ThePickersButtonsKeepOrRevertTheNextNotesColor( string button, string expected )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterStickyNoteMode );

        Click( s, "toolbar:background-color" );
        s.Text( "#123456" );
        Click( s, button );

        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Equal( Hex( expected ), s.App.State.NextNoteColor );
    }

    [Fact]
    public void ASelectedNoteIsRecoloredInOneStepAndTheNextNoteFollows( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 300, 200 )
            .Release( )
            .Text( "Ship it" )
            .Key( TestKeys.Escape )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var steps = s.UndoCount;
        Click( s, "toolbar:background-color" );
        s.Text( "#123456" );
        Assert.Equal( Hex( "#123456" ), Visual( s, "toolbar:background-color" )
            .Color );

        Assert.False( Visual( s, "toolbar:note-yellow" )
            .Checked );

        s.Key( TestKeys.Enter );

        var note = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( Hex( "#123456" ), note.TextStyle.Background );
        Assert.Equal( "Ship it", note.Text );
        Assert.Equal( steps + 1, s.UndoCount );
        Assert.Equal( Hex( "#123456" ), s.App.State.NextNoteColor );

        s.Command( CommandNames.Undo );
        Assert.Equal( SoftYellow, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .TextStyle.Background );
    }

    /// <summary>A colour no selected note takes, as when the note is locked, changes nothing and is not kept for the next note.</summary>
    [Fact]
    public void AColorNoNoteTookIsNotKeptForTheNextNote( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 700, 500 )
            .Move( 900, 650 )
            .Release( )
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 300, 200 )
            .Release( )
            .Text( "Ship it" )
            .Key( TestKeys.Escape )
            .Command( CommandNames.EnterSelectMode )
            .Press( 320, 220 )
            .Release( )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.SelectAllObjects );

        var steps = s.UndoCount;
        Click( s, "toolbar:background-color" );
        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        s
            .Text( "#123456" )
            .Key( TestKeys.Enter );

        Assert.Equal( SoftYellow, s.App.State.NextNoteColor );
        Assert.Equal( steps, s.UndoCount );
        Assert.All( s.Scene.Shapes.OfType<TextShape>( ), note => Assert.Equal( SoftYellow, note.TextStyle.Background ) );
    }

    private static readonly Rgba SoftYellow = new( 255, 240, 140 );

    private static void Click( Scenario s, string owner )
    {
        var center = Bounds( s, owner ).Center;
        s
            .Press( center.X, center.Y )
            .Release( );
    }

    private static Rect2 Bounds( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner ).Bounds;

    private static Rgba Hex( string text )
    {
        if ( !Rgba.TryParseHex( text, out var color ) )
        {
            throw new ArgumentException( text );
        }

        return color;
    }

    private static WidgetVisual Visual( Scenario s, string owner ) =>
        Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == owner )
            .Payload );
}
