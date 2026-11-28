using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TextFormattingCommandTests
{
    [Theory]
    [InlineData( CommandNames.ToggleTextBold, null, 700, false, false, "Bold" )]
    [InlineData( CommandNames.ToggleTextItalic, null, 400, true, false, "Italic" )]
    [InlineData( CommandNames.ToggleTextHalo, null, 400, false, true, "Turn on text halo" )]
    [InlineData( CommandNames.SetTextWeight, 600, 600, false, false, "Semibold" )]
    public void FormattingUpdatesTheWholeEditedBoxAndTheNextBoxWithoutSavingSettings(
        string command, int? value, int weight, bool italic, bool halo, string notice )
    {
        var s = Start( );
        var config = s.App.State.Config;
        BeginText( s, 300 );
        s.Text( "whole box" ).Key( "Ctrl+A" ).Command( command, value );

        AssertStyle( Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle, weight, italic, halo );
        Assert.Equal( "whole box", s.App.Router.TextInput!.Text );
        Assert.Equal( notice, s.App.State.Notices.Text );
        AssertStyle( s.Session.Tools.Text, weight, italic, halo );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
        s.Key( TestKeys.Enter );
        AssertStyle( Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).TextStyle, weight, italic, halo );

        BeginText( s, 500 );
        s.Text( "next" ).Key( TestKeys.Enter );
        AssertStyle( Assert.IsType<TextShape>( s.Scene.Shapes[^1] ).TextStyle, weight, italic, halo );
        Assert.Same( config, s.App.State.Config );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    [Theory]
    [InlineData( CommandNames.ToggleTextBold, null, 700, false, false )]
    [InlineData( CommandNames.ToggleTextItalic, null, 400, true, false )]
    [InlineData( CommandNames.ToggleTextHalo, null, 400, false, true )]
    [InlineData( CommandNames.SetTextWeight, 900, 900, false, false )]
    public void SelectionChangesOnceUndoRestoresBothBoxesAndNewTextKeepsTheSessionStyle(
        string command, int? value, int weight, bool italic, bool halo )
    {
        var s = SelectedPair( );
        var before = s.Scene;
        var undo = s.UndoCount;
        s.Command( command, value );

        Assert.Equal( undo + 1, s.UndoCount );
        Assert.All( s.Scene.Shapes.OfType<TextShape>( ), shape => AssertStyle( shape.TextStyle, weight, italic, halo ) );
        AssertStyle( s.Session.Tools.Text, weight, italic, halo );
        s.Command( CommandNames.Undo );
        Assert.Equal( before, s.Scene );
        s.Command( CommandNames.Redo );
        Assert.All( s.Scene.Shapes.OfType<TextShape>( ), shape => AssertStyle( shape.TextStyle, weight, italic, halo ) );

        s.Command( CommandNames.EnterTextMode );
        BeginText( s, 600 );
        s.Text( "next" ).Key( TestKeys.Enter );
        AssertStyle( Assert.IsType<TextShape>( s.Scene.Shapes[^1] ).TextStyle, weight, italic, halo );
    }

    [Fact]
    public void FormattingWithoutTargetsChoosesOnlyTheStartingStyle( )
    {
        var s = Start( ).Command( CommandNames.ToggleTextBold ).Command( CommandNames.ToggleTextItalic ).Command( CommandNames.ToggleTextHalo );

        AssertStyle( s.Session.Tools.Text, 700, true, true );
        Assert.Equal( 0, s.UndoCount );
        Assert.Empty( s.Scene.Shapes );
        BeginText( s, 300 );
        s.Text( "new" ).Key( TestKeys.Enter );
        AssertStyle( Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).TextStyle, 700, true, true );
    }

    [Fact]
    public void KeyboardFormattingTogglesBackToRegularAndPreservesBlackboardOutsideEditing( )
    {
        var s = Start( );
        s.Key( "Ctrl+B" ).Key( "Ctrl+B", pressed: false );
        Assert.Equal( BoardId.Blackboard, s.Session.Document.ActiveBoard.Id );
        var before = s.Session;
        s.Key( "Ctrl+I" ).Key( "Ctrl+I", pressed: false );
        Assert.Same( before, s.Session );
        BeginText( s, 300 );
        s.Text( "typing" ).Key( "Ctrl+B" ).Key( "Ctrl+B", pressed: false ).Key( "Ctrl+I" ).Key( "Ctrl+I", pressed: false );

        AssertStyle( Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle, 700, true, false );
        Assert.Equal( BoardId.Blackboard, s.Session.Document.ActiveBoard.Id );
        s.Key( "Ctrl+B" ).Key( "Ctrl+B", pressed: false );
        Assert.Equal( "Not bold", s.App.State.Notices.Text );
        s.Key( "Ctrl+I" );
        Assert.Equal( "Not italic", s.App.State.Notices.Text );
        AssertStyle( Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle, 400, false, false );
    }

    [Theory]
    [InlineData( "Ctrl+B" )]
    [InlineData( "Ctrl+I" )]
    public void FormattingKeysLeaveCompositionTextSelectionStyleAndNoticeAlone( string key )
    {
        var s = Start( );
        BeginText( s, 300 );
        s.Text( "selected" ).Key( "Ctrl+A" ).Send( new TextPreedit( 0, "拼音", 0, 2 ) );
        var input = s.App.Router.TextInput;
        var draft = s.App.Widgets.TypedShape;
        var session = s.Session;
        var notice = s.App.State.Notices.Text;
        s.Key( key ).Key( key, pressed: false );

        Assert.Equal( input, s.App.Router.TextInput );
        Assert.Equal( draft, s.App.Widgets.TypedShape );
        Assert.Same( session, s.Session );
        Assert.Equal( notice, s.App.State.Notices.Text );
        s.Send( new TextPreedit( 0, "", 0, 0 ) ).Text( "你好" ).Key( TestKeys.Enter );
        Assert.Equal( "你好", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }

    [Theory]
    [InlineData( CommandIds.StyleTextBold, "Ctrl+B", 700, false )]
    [InlineData( CommandIds.StyleTextItalic, "Ctrl+I", 400, true )]
    public void CustomBindingsReplaceTheTypingShortcutWithoutTakingBlackboard( string id, string oldKey, int weight, bool italic )
    {
        var config = InitialConfig( );
        config = config with { Keybindings = config.Keybindings.Add( new( id ), ["Ctrl+Alt+J"] ) };
        var s = Scenario.StartCanvas( config );
        Assert.Empty( s.App.Commands.BindingIssues );
        BeginText( s, 300 );
        s.Text( "typing" ).Key( oldKey ).Key( oldKey, pressed: false );
        AssertStyle( Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle, 400, false, false );
        s.Key( "Ctrl+Alt+J" );
        AssertStyle( Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle, weight, italic, false );
        s.Key( "Ctrl+Alt+J", pressed: false ).Key( TestKeys.Enter );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        var before = s.Scene;
        var undo = s.UndoCount;
        s.Key( "Ctrl+Alt+J" );
        AssertStyle( Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).TextStyle, 400, false, false );
        AssertStyle( s.Session.Tools.Text, 400, false, false );
        Assert.Equal( undo + 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( before, s.Scene );
    }

    [Theory]
    [InlineData( CommandNames.ToggleTextBold )]
    [InlineData( CommandNames.ToggleTextItalic )]
    public void ExternallyDispatchedTypingShortcutsRespectEditingAndComposition( string command )
    {
        var s = Start( );
        var before = s.Session;
        s.App.ExecuteShortcut( command );
        Assert.Same( before, s.Session );
        BeginText( s, 300 );
        s.Text( "typing" ).Send( new TextPreedit( 0, "拼音", 0, 2 ) );
        var draft = s.App.Widgets.TypedShape;
        var input = s.App.Router.TextInput;
        s.App.ExecuteShortcut( command );
        Assert.Equal( draft, s.App.Widgets.TypedShape );
        Assert.Equal( input, s.App.Router.TextInput );
        s.Send( new TextPreedit( 0, "", 0, 0 ) );
        s.App.ExecuteShortcut( command );
        var formatted = Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle;
        Assert.True( command == CommandNames.ToggleTextBold ? formatted.Weight == 700 : formatted.Italic );
    }

    [Theory]
    [InlineData( CommandNames.ToggleTextBold, 700, false, false )]
    [InlineData( CommandNames.ToggleTextItalic, 400, true, false )]
    [InlineData( CommandNames.ToggleTextHalo, 400, false, true )]
    public void FormattingSkipsLockedTextAndNonTextInAMixedSelection( string command, int weight, bool italic, bool halo )
    {
        var s = SelectedPair( ).Key( TestKeys.Escape ).Press( 305, 300 ).Release( );
        s.Command( CommandNames.ToggleTextBold ).Command( CommandNames.ToggleTextItalic ).Command( CommandNames.ToggleTextHalo );
        s.Command( CommandNames.LockSelection );
        s.Command( CommandNames.EnterRectangleMode ).Press( 550, 400 ).Move( 650, 500 ).Release( );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        var locked = Assert.Single( s.Scene.Shapes.OfType<TextShape>( ), shape => shape.Locked );
        var rectangle = Assert.IsType<RectangleShape>( s.Scene.Shapes[^1] );
        s.Command( PaletteCommandNames.TextWeight );
        AssertWeightMark( s, "400" );

        s.Key( TestKeys.Escape );
        s.Command( command );

        Assert.Contains( locked, s.Scene.Shapes );
        Assert.Contains( rectangle, s.Scene.Shapes );
        AssertStyle( Assert.Single( s.Scene.Shapes.OfType<TextShape>( ), shape => !shape.Locked ).TextStyle, weight, italic, halo );
        Assert.Contains( "locked", s.App.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
    }

    internal static AppConfig InitialConfig( ) => new( ) { Drawing = new( ) { FontWeight = 400, FontItalic = false, TextHalo = false } };

    internal static Scenario Start( ) => Scenario.StartCanvas( InitialConfig( ), size: new( 1000, 1200 ) );

    internal static void BeginText( Scenario s, float x ) => s.Command( CommandNames.EnterTextMode ).Press( x, 300 ).Release( );

    internal static Scenario SelectedPair( )
    {
        var s = Start( );
        BeginText( s, 300 );
        s.Text( "first" ).Key( TestKeys.Enter );
        BeginText( s, 450 );
        s.Text( "second" ).Key( TestKeys.Enter );

        return s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
    }

    private static void AssertWeightMark( Scenario s, string weight )
    {
        var rows = s.App
            .Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( );

        Assert.Equal( weight, Assert.Single( rows, row => row.Decoration is TextWeightVisual && row.Checked == true ).Detail );
    }

    private static void AssertStyle( TextStyle style, int weight, bool italic, bool halo )
    {
        Assert.Equal( weight, style.Weight );
        Assert.Equal( italic, style.Italic );
        Assert.Equal( halo, style.Halo );
    }
}
