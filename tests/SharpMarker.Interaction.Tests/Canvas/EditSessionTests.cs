using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class EditSessionTests
{
    [Fact]
    public void SelectionPreviewIsNotSavedCancelIsExactAndCommitIsOneStep( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Move( 250, 230 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var saved = s.Session;
        var edit = s.App.BeginStyleEdit( )!;
        Assert.Equal( StyleTarget.Selection, edit.Target );
        Assert.True( edit.Preview( "width", new PropertyValue.Number( 12 ) ) );
        Assert.Same( saved, s.Session );
        Assert.Equal( 12, Assert.Single( s.App.State.Preview!.Shapes )
            .Style.Width );

        edit.Cancel( );
        Assert.Null( s.App.State.Preview );
        Assert.Same( saved, s.Session );
        edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "width", new PropertyValue.Number( 8 ) );
        edit.Preview( "width", new PropertyValue.Number( 15 ) );
        edit.Commit( );
        edit.Commit( );
        Assert.Equal( 2, s.UndoCount );
        Assert.Equal( 15, Assert.Single( s.Scene.Shapes )
            .Style.Width );

        s.Command( CommandNames.Undo );
        Assert.Equal( saved
            .Document.Scenes[0]
            .Shapes[0].Style, s.Scene.Shapes[0].Style );
    }

    [Fact]
    public void DefaultsPreviewIsSeparateAndFrozenSelectionSkipsLockedGroups( )
    {
        var s = Scenario.Start( );
        var tools = s.Session.Tools;
        var edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "width", new PropertyValue.Number( 18 ) );
        Assert.Same( tools, s.Session.Tools );
        Assert.Equal( 18, s.App.State.PreviewTools!.StyleFor( Tool.Pen )
            .Width );

        edit.Cancel( );
        Assert.Null( s.App.State.PreviewTools );
        s
            .Press( 200, 200 )
            .Move( 240, 220 )
            .Release( )
            .Press( 300, 300 )
            .Move( 340, 320 )
            .Release( );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.GroupSelection )
            .Command( CommandNames.LockSelection );

        Assert.Null( s.App.BeginStyleEdit( ) );
        Assert.Null( s.App.State.Preview );
    }

    [Fact]
    public void TypedTextRestylesLiveWithoutHistoryUntilFinishedAndEscapeGuardExpires( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello" );

        Assert.Empty( s.Scene.Shapes );
        var edit = s.App.BeginStyleEdit( )!;
        Assert.Equal( StyleTarget.TypedText, edit.Target );
        edit.Preview( "fontSize", new PropertyValue.Number( 48 ) );
        edit.Cancel( );
        Assert.Equal( 20, (( TextShape ) Assert.Single( s.App.State.Preview!.Shapes )).TextStyle.Size );
        edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "fontSize", new PropertyValue.Number( 32 ) );
        edit.Commit( );
        Assert.Equal( 0, s.UndoCount );
        s.Key( TestKeys.Escape );
        var text = ( TextShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( "hello", text.Text );
        Assert.Equal( 32, text.TextStyle.Size );
        Assert.Equal( 1, s.UndoCount );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        s
            .Advance( 801 )
            .Key( TestKeys.Escape );

        Assert.Contains( s.Effects, effect => effect is Exit );
    }

    /// <summary>
    /// Hiding while a colour is only previewed on the text being typed reverts the preview, as Escape and a scene change do: the text keeps
    /// its own colour, and no preview of it stays behind.
    /// </summary>
    [Fact]
    public void HidingDuringATypedTextPreviewKeepsTheTextsOwnColourAndLeavesNoPreview( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello" );

        var own = s.Session.Tools.StyleFor( Tool.Text )
            .Stroke;

        var edit = s.App.BeginStyleEdit( )!;
        Assert.Equal( StyleTarget.TypedText, edit.Target );
        Assert.True( edit.Preview( "stroke", new PropertyValue.Color( new Rgba( 20, 140, 60 ) ) ) );

        s.App.Suspend( );

        var text = ( TextShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( "hello", text.Text );
        Assert.Equal( own, text.Style.Stroke );
        Assert.False( s.App.State.HasPreview );
    }

    /// <summary>
    /// A style edit that outlives the text it was begun on, as one begun through the controller and left open while Escape finishes the text,
    /// neither previews nor reverts anything on the finished editor: no preview of the finished text comes back over the document.
    /// </summary>
    [Fact]
    public void AStyleEditThatOutlivesItsTextLeavesNoPreviewOfTheFinishedText( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello" );

        var edit = s.App.BeginStyleEdit( )!;
        Assert.Equal( StyleTarget.TypedText, edit.Target );

        s.Key( TestKeys.Escape );
        var text = ( TextShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( "hello", text.Text );
        Assert.False( s.App.State.HasPreview );

        edit.Preview( "stroke", new PropertyValue.Color( new Rgba( 20, 140, 60 ) ) );
        Assert.False( s.App.State.HasPreview );

        edit.Cancel( );
        Assert.False( s.App.State.HasPreview );
    }

    [Fact]
    public void TextNewlineClickAwayAndExistingIdentityAreTransactional( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "one" )
            .Key( TestKeys.ShiftEnter )
            .Text( "two" );

        s
            .Press( 400, 400 )
            .Release( );

        var first = ( TextShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( "one\ntwo", first.Text );
        s
            .Text( "three" )
            .Key( TestKeys.Enter );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        s
            .Command( CommandNames.EnterSelectMode )
            .Key( TestKeys.Tab )
            .Command( CommandNames.EditSelectionText )
            .Text( "!" )
            .Key( TestKeys.Enter );

        Assert.Equal( first.Id, s.Scene.Shapes[0].Id );
        Assert.Equal( "one\ntwo!", (( TextShape ) s.Scene.Shapes[0]).Text );
        s.Command( CommandNames.Undo );
        Assert.Equal( "one\ntwo", (( TextShape ) s.Scene.Shapes[0]).Text );
    }

    [Fact]
    public void UndoWhileTypingFirstUndoesTheBufferThenDiscardsOnlyTheDraft( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Release( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Press( 400, 400 )
            .Release( );

        s
            .Text( "discard" )
            .Key( TestKeys.CtrlZ );

        Assert.Equal( "", s.App.Router.TextInput!.Text );
        s.Key( TestKeys.CtrlZ );
        Assert.Single( s.Scene.Shapes );
        Assert.Equal( 1, s.UndoCount );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
    }

    [Fact]
    public void CancelingATypedStyleEditKeepsCharactersArrivingThroughIme( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "a" );

        var edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "fontSize", new PropertyValue.Number( 48 ) );
        s.Text( "b" );
        edit.Preview( "fontSize", new PropertyValue.Number( 32 ) );
        edit.Cancel( );
        s.Key( TestKeys.Enter );
        var text = ( TextShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( "ab", text.Text );
        Assert.Equal( 20, text.TextStyle.Size );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void PartialLockedSelectionIsSkippedAndReportsTheCount( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Move( 260, 260 )
            .Release( )
            .Press( 300, 300 )
            .Move( 360, 360 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 230, 230 )
            .Release( )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.SetSelectionThickness, 12 );

        Assert.Equal( 6, s.Scene.Shapes[0].Style.Width );
        Assert.Equal( 12, s.Scene.Shapes[1].Style.Width );
        Assert.Equal( "Skipped 1 locked object(s).", s.App.State.Notices.Text );
        Assert.Equal( 4, s.UndoCount );
    }

    [Fact]
    public void StyleTransactionAndPresetRepeatsUseTheCapturedAction( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Move( 260, 260 )
            .Release( )
            .Press( 300, 300 )
            .Move( 360, 360 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 230, 230 )
            .Release( );

        var edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "width", new PropertyValue.Number( 12 ) );
        edit.Commit( );
        s
            .Press( 330, 330 )
            .Release( )
            .Command( CommandNames.RepeatLastObjectAction );

        Assert.Equal( 12, s.Scene.Shapes[1].Style.Width );
        Assert.Equal( 4, s.UndoCount );
        s
            .Command( CommandNames.ChooseStylePreset, s.App.State.StyleLibrary.Presets[0].Id )
            .Command( CommandNames.ApplyStylePreset )
            .Command( CommandNames.SetColorBlue )
            .Press( 230, 230 )
            .Release( )
            .Command( CommandNames.RepeatLastObjectAction );

        Assert.Null( s.App.State.StyleLibrary.ChosenPreset );
        Assert.Equal( 0.35f, s.Scene.Shapes[0].Style.Opacity );
        Assert.Equal( 18, s.Scene.Shapes[0].Style.Width );
    }

    [Fact]
    public void ChoosingDrawingPresetWhileSelectingAppliesToTheNextDrawingTool( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.ChooseStylePreset, null )
            .Command( CommandNames.EnterPenMode )
            .Press( 200, 200 )
            .Move( 260, 240 )
            .Release( );

        var stroke = Assert.Single( s.Scene.Shapes );
        Assert.Equal( 18, stroke.Style.Width );
        Assert.Equal( 0.35f, stroke.Style.Opacity );
        Assert.Equal( new Rgba( 255, 230, 70 ), stroke.Style.Stroke );
    }
}
