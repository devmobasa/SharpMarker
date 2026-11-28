using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class CheckboxCommandTests
{
    private const string Toggle = "toggle_checkbox";

    private const string Shortcut = "Ctrl+Alt+X";

    [Theory]
    [InlineData( "first\n  ☐ task", "first\n  ☑ task" )]
    [InlineData( "first\n  ☑ task", "first\n  ☐ task" )]
    [InlineData( "first\n  task", "first\n  ☐ task" )]
    [InlineData( "first\n  • task", "first\n  ☐ • task" )]
    public void ShortcutChangesOnlyTheCaretLineAndEditorUndoRestoresIt( string input, string expected )
    {
        var s = Scenario.Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( input );

        s.Key( Shortcut );
        Assert.Equal( expected, s.App.Router.TextInput!.Text );
        Assert.Equal( 0, s.UndoCount );
        s.Key( TestKeys.CtrlZ );
        Assert.Equal( input, s.App.Router.TextInput!.Text );
        s.Key( TestKeys.CtrlShiftZ )
            .Key( TestKeys.Enter );

        Assert.Equal( expected, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }

    [Theory]
    [InlineData( "☑ one\n  ☑ two\nprose", "☐ one\n  ☐ two\nprose" )]
    [InlineData( "☐ one\n  ☑ two", "☑ one\n  ☑ two" )]
    [InlineData( "one\n\n  two", "☐ one\n\n  ☐ two" )]
    public void SelectedTextAndNotesTogglePerShapeAsOneUndoStepAndSkipOtherKinds( string input, string expected )
    {
        var box = Box( input );
        var note = box with
        {
            Id = ShapeId.New( ),
            Text = "☑ done",
            WrapWidth = 220,
            TextStyle = box.TextStyle with { Background = StickyNotes.DefaultColor }
        };

        var other = new RectangleShape { Id = ShapeId.New( ), Placement = default, Style = box.Style, Size = new( 40, 40 ) };
        var s = Start( box, note, other )
            .Command( CommandNames.SelectAllObjects )
            .Command( Toggle );

        Assert.Equal( [expected, "☐ done"], s.Scene.Shapes.OfType<TextShape>( ).Select( shape => shape.Text ) );
        Assert.Equal( other, s.Scene.Shapes[2] );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( [box, note, other], s.Scene.Shapes );
        s.Command( CommandNames.Redo );
        Assert.Equal( expected, Assert.IsType<TextShape>( s.Scene.Shapes[0] ).Text );
    }

    [Fact]
    public void LockedTextAndLockedGroupsAreSkippedWithTheExistingNotice( )
    {
        var group = Guid.NewGuid( );
        var locked = Box( "☐ locked" ) with { Locked = true, Group = new( group ) };
        var member = Box( "☐ member" ) with { Group = locked.Group };
        var editable = Box( "☐ editable" );
        var s = Start( locked, member, editable )
            .Command( CommandNames.SelectAllObjects )
            .Command( Toggle );

        Assert.Equal( ["☐ locked", "☐ member", "☑ editable"], s.Scene.Shapes.OfType<TextShape>( ).Select( shape => shape.Text ) );
        Assert.Contains( "locked", s.App.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
        Assert.Equal( 1, s.UndoCount );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void NoUsableSelectionShowsANoticeWithoutHistory( bool locked )
    {
        var s = Start( Box( "task" ) with { Locked = locked } );
        if ( locked )
        {
            s.Command( CommandNames.SelectAllObjects );
        }

        s.Command( Toggle );
        Assert.False( string.IsNullOrWhiteSpace( s.App.State.Notices.Text ) );
        Assert.Equal( 0, s.UndoCount );
        Assert.Equal( "task", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }

    [Theory]
    [InlineData( false, "toggle checkbox", "Toggle checkbox" )]
    [InlineData( true, "复选框", "切换复选框" )]
    public void CommandHasAFreeShortcutAndAppearsInSearchEditMenuAndBothHelpViews( bool chinese, string query, string label )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( size: new( 1800, 3200 ), uiText: ui );
        var command = s.App.Commands.Get( Toggle );
        Assert.Equal( label, command.Label );
        Assert.Equal( [Shortcut], command.Specification.DefaultBindings );
        Assert.Empty( s.App.Commands.BindingIssues );
        Assert.Contains( command, s.App.Commands.Search( query ) );
        Assert.Contains( MenuEntries.For( "selection", ui.Menus ), row => row.Command == Toggle );

        foreach ( var help in new[] { CommandNames.ToggleHelp, CommandNames.ToggleQuickHelp } )
        {
            s.Command( help );
            Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual row && row.Detail?.Contains( label, StringComparison.Ordinal ) == true );
            s.Command( help );
        }
    }

    private static Scenario Start( params Shape[] shapes )
    {
        var session = Session.Create( );
        var scene = session.Document.Active with { Shapes = [.. shapes] };

        return Scenario.Start( session: session with { Document = session.Document with { Scenes = session.Document.Scenes.SetItem( 0, scene ) } } )
            .Command( CommandNames.EnterSelectMode );
    }

    private static TextShape Box( string text ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = new( new( 30, 30, 30 ), 2, null, 1, LineCap.Round, LineJoin.Round ),
        Text = text,
        TextStyle = new( "Sans", 20 )
    };
}
