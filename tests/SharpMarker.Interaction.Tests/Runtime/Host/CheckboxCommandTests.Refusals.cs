using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class CheckboxCommandTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ToggleRefusesToTruncateTextAtTheCharacterLimit( bool editing )
    {
        var text = new string( 'a', 10000 );
        var s = Start( Box( text ) )
            .Command( CommandNames.SelectAllObjects );

        if ( editing )
        {
            s.Key( TestKeys.Enter );
        }

        s.Command( Toggle );
        Assert.Contains( "text limit", s.App.State.Notices.Text );
        Assert.Equal( 0, s.UndoCount );
        Assert.Equal( text, editing ? s.App.Router.TextInput!.Text : Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }

    [Fact]
    public void CompositionRefusesTogglingUntilThePreeditIsCleared( )
    {
        var s = Scenario.Start( )
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "task" );

        s.Command( Toggle );
        Assert.Equal( "☐ task", s.App.Router.TextInput!.Text );
        s.Send( new TextPreedit( 0, "候选", 0, 2 ) )
            .Command( Toggle );

        Assert.Equal( "☐ task", s.App.Router.TextInput!.Text );
        Assert.Contains( "compos", s.App.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
        s.Send( new TextPreedit( 0, "", 0, 0 ) )
            .Command( Toggle );

        Assert.Equal( "☑ task", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void EmptyTextAndNonTextSelectionsExplainWhatToSelect( )
    {
        var empty = Box( " \n " );
        var other = new RectangleShape { Id = ShapeId.New( ), Placement = default, Style = empty.Style, Size = new( 40, 40 ) };
        var s = Start( empty, other )
            .Command( CommandNames.SelectAllObjects )
            .Command( Toggle );

        Assert.Equal( "Select text boxes or notes to toggle checkboxes", s.App.State.Notices.Text );
        Assert.Equal( 0, s.UndoCount );
    }
}
