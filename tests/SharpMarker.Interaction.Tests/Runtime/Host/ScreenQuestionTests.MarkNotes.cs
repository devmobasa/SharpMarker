using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    [Fact]
    public void InlinePromptStillCommitsAfterHistoryOverflows( )
    {
        var s = Scenario.Start( );
        Open( s, QuestionTarget.Screen );
        s.Press( 250, 220 )
            .Move( 360, 260 )
            .Release( )
            .Key( "N" );

        for ( var step = 0; step < 110; step++ )
        {
            s.Text( "x" )
                .Key( TestKeys.Backspace );
        }

        s.Text( "final" )
            .Key( TestKeys.Enter );

        Assert.Equal( "final", Assert.Single( s.Scene.QuestionNotes ).Value );
    }

    [Fact]
    public void EnterSavesOnlyTheNoteAndEscapeCancelsOnlyTheDraft( )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Screen );
        s.Press( 250, 220 ).Move( 360, 260 ).Release( );
        var mark = Assert.Single( s.Scene.Shapes ).Id;
        var before = s.UndoCount;

        s.Key( "N" ).Text( "wrong colour" ).Key( TestKeys.Enter );
        var saved = s.Scene.QuestionNotes[mark];
        s.Key( "N" ).Key( "Ctrl+A" ).Text( "cancelled" ).Key( TestKeys.Escape );

        Assert.Equal( "wrong colour", saved );
        Assert.Equal( saved, s.Scene.QuestionNotes[mark] );
        Assert.Equal( before + 1, s.UndoCount );
        Assert.Null( question.Result );

        s.Key( TestKeys.Enter );

        Assert.IsType<QuestionResult.Send>( question.Result );
    }

    [Fact]
    public void EditingAndRemovingNotesEachCreateOneUndoStep( )
    {
        var s = Scenario.Start( );
        Open( s, QuestionTarget.Screen );
        s.Press( 250, 220 ).Move( 360, 260 ).Release( );
        var mark = Assert.Single( s.Scene.Shapes ).Id;

        s.Key( "N" ).Text( "first" ).Key( TestKeys.Enter );
        s.Key( "N" ).Key( "Ctrl+A" ).Text( "second" ).Key( TestKeys.Enter );
        s.Key( "N" ).Key( "Ctrl+A" ).Key( "Backspace" ).Key( TestKeys.Enter );

        Assert.Empty( s.Scene.QuestionNotes );

        s.Command( CommandNames.Undo );

        Assert.Equal( "second", s.Scene.QuestionNotes[mark] );

        s.Command( CommandNames.Undo );

        Assert.Equal( "first", s.Scene.QuestionNotes[mark] );

        s.Command( CommandNames.Redo ).Command( CommandNames.Redo );

        Assert.Empty( s.Scene.QuestionNotes );
    }

    [Fact]
    public void AReboundNoteKeyTargetsTheSelectionWithoutLiveBadges( )
    {
        var config = new AppConfig { Daemon = new( ) { ShowQuestionMarkNumbers = false } };
        config = config with { Keybindings = config.Keybindings.Add( new( CommandIds.InputQuestionMarkNote ), ["F8"] ) };
        var s = Scenario.Start( config );
        Open( s, QuestionTarget.Screen );
        s.Press( 250, 220 ).Move( 360, 260 ).Release( );
        s.Press( 450, 420 ).Move( 560, 460 ).Release( );
        var first = s.Scene.Shapes[0].Id;
        s.Command( CommandNames.EnterSelectMode ).Press( 248, 220 ).Release( );

        s.Key( "F8" ).Text( "selected" ).Key( TestKeys.Enter );

        Assert.Equal( "selected", s.Scene.QuestionNotes[first] );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is QuestionMarksVisual );
    }

    [Theory]
    [InlineData( false, "Add or edit mark note…", "Mark note" )]
    [InlineData( true, "添加或编辑标记备注…", "标记备注" )]
    public void PaletteOpensTheLocalizedEditorAndEnforcesTheLimit( bool chinese, string command, string placeholder )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: text );
        var question = Open( s, QuestionTarget.Screen );
        s.Press( 250, 220 ).Move( 360, 260 ).Release( );
        var mark = Assert.Single( s.Scene.Shapes ).Id;
        var limit = ScreenQuestion.MaximumNoteCharacters;

        s.Key( "Ctrl+K" ).Text( command ).Key( TestKeys.Enter );

        Assert.Contains( s.App.Build( ), node => node.Payload is InlineTextFieldVisual field && field.Placeholder == placeholder );

        s.Text( new string( 'x', limit + 1 ) ).Key( TestKeys.Enter );

        Assert.Empty( s.Scene.QuestionNotes );
        Assert.Null( question.Result );
        Assert.Equal( text.Capture.MarkNoteLengthLimit( limit ), s.App.State.Notices.Text );

        s.Key( "Backspace" ).Key( TestKeys.Enter );

        Assert.Equal( limit, s.Scene.QuestionNotes[mark].Length );
        Assert.Null( question.Result );
    }

    [Fact]
    public void CheckingAPaintedBadgeAddsNoManagedAllocations( )
    {
        var s = Scenario.Start( );
        Open( s, QuestionTarget.Screen );
        s.Command( CommandNames.EnterRectangleMode ).Press( 300, 220 ).Move( 400, 320 ).Release( );
        var node = Assert.Single( s.App.Build( ), node => node.Payload is QuestionMarksVisual );
        var visual = Assert.IsType<QuestionMarksVisual>( node.Payload );
        var plate = visual.ToScreen.Transform( Assert.Single( visual.Badges ).Bounds );
        var input = Assert.Single( s.App.State.Surfaces.Items, surface => surface.Id == ScreenQuestion.Surface );
        var point = plate.Center;

        var bytes = HotPathMeasurement.AllocatedBytes( ( ) => input.ClaimPointer( point, MouseButton.Left ) );

        Assert.Equal( 0, bytes );
        Assert.Equal( Claim.Capture, input.ClaimPointer( point, MouseButton.Left ) );
    }
}
