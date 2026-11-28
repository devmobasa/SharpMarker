using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TextDraftCommandTests
{

    [Fact]
    public void FontSizeAccumulatesInDraftAndDefaultsAndClamps( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "draft" );

        s
            .Command( CommandNames.IncreaseFontSize )
            .Command( CommandNames.IncreaseFontSize );

        var draft = Assert.IsType<TextShape>( Assert.Single( s.App.State.Preview!.Shapes ) );
        Assert.Equal( 24.9f, draft.TextStyle.Size, 3 );
        Assert.Equal( draft.TextStyle.Size, s.Session.Tools.Text.Size );
        s.Command( CommandNames.SetDrawingFontSize, 1000f );
        Assert.Equal( 200, Assert.IsType<TextShape>( Assert.Single( s.App.State.Preview!.Shapes ) )
            .TextStyle.Size );

        Assert.Equal( 200, s.Session.Tools.Text.Size );
    }

    [Fact]
    public void ExistingTextClickDoesNotStartAnotherDraftAndEnterPreservesSelect( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "before" )
            .Key( TestKeys.Enter );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.EditSelectionText )
            .Text( " after" );

        s
            .Press( 500, 400 )
            .Release( )
            .Key( TestKeys.Enter );

        Assert.Equal( "before after", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void TextUndoKeepsTextToolRedoDoesNotDiscardDraftAndGuardCoversQuit( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "draft" )
            .Key( TestKeys.CtrlShiftZ );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        s.Key( TestKeys.CtrlZ );
        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "", s.App.Router.TextInput!.Text );
        s.Key( TestKeys.CtrlZ );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        s
            .Press( 200, 200 )
            .Release( )
            .Text( "keep" )
            .Key( TestKeys.Escape )
            .Key( TestKeys.CtrlQ );

        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        s
            .Advance( 801 )
            .Key( TestKeys.CtrlQ );

        Assert.Contains( s.Effects, effect => effect is Exit );
    }

    [Fact]
    public void CommittingTextSizeKeepsTheLiveDraftVisible( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 500, 400 )
            .Release( )
            .Text( "draft" );

        var font = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:font" );

        s
            .Press( font.Bounds.Right - 8, font.Bounds.Center.Y )
            .Release( )
            .Text( "40" )
            .Key( TestKeys.Enter );

        var text = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<TextShape>( )
            .Single( );

        Assert.Equal( "draft", text.Text );
        Assert.Equal( 40, text.TextStyle.Size );
        s.Key( TestKeys.Enter );
        Assert.Equal( 40, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .TextStyle.Size );
    }
}
