using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class BoardsPanelInteractionTests
{

    [Fact]
    public void SceneRenameReorderAndRefusalPreservePanelsAndZoomCapture( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleSceneList );

        var count = s
            .Effects.OfType<CaptureBackground>( )
            .Count( );

        s
            .Command( CommandNames.RenameScene, "Renamed" )
            .Command( CommandNames.MoveSceneEarlier )
            .Command( CommandNames.MoveSceneEarlier );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.Equal( count, s
            .Effects.OfType<CaptureBackground>( )
            .Count( ) );

        Assert.Equal( "Already at the first page", s.App.State.Notices.Text );
    }

    /// <summary>The boards panel opened over text being typed keeps and finishes it, and takes the typing after as its filter.</summary>
    [Fact]
    public void BoardsPanelOverTextKeepsTheTextAndTakesTheTypingAfter( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "one" )
            .Command( CommandNames.ToggleSceneList );

        s.Text( "page" );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "one", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "boards:header" && node.Payload is WidgetVisual { Detail: "Filter: page" } );
    }

    [Fact]
    public void TextDraftDoesNotStealABoardsPanelPress( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.EnterTextMode )
            .Press( 500, 400 )
            .Release( )
            .Text( "kept" )
            .Command( CommandNames.ToggleSceneList );

        s.App.SettleVisualTransitions( );
        var row = s
            .App.Build( )
            .Single( node => node.Key is { Owner: TestNodeNames.BoardsCard, Local: 1 } );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.Equal( "Page 2", s.Scene.Name );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "kept", Assert.IsType<TextShape>( Assert.Single( s.Session.Document.Scenes[0].Shapes ) )
            .Text );

        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void BoardsPanelFocusesTheShownPageAndReflowsBeforePainting( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        var cards = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.BoardsCard )
            .ToArray( );

        Assert.True( (( WidgetVisual ) cards[1].Payload).Focused );
        Assert.True( (( WidgetVisual ) cards[1].Payload).Checked );
        s.Command( CommandNames.RenameScene, "Changed scene" );
        Assert.Contains( s.App.Build( ),
            node => node.Payload is WidgetVisual visual && visual.Label.StartsWith( "2. Changed scene", StringComparison.Ordinal ) );

        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void TheBoardsPanelOwnsEveryKeyAsTypingFiltersIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList );

        var editing = new KeyEvent( 0, KeyCode.Delete, "", true, false, Modifiers.None );
        var navigation = editing with { Key = KeyCode.ArrowDown };
        Assert.Equal( "boards", s.App.Router.ResolveKeyOwner( editing )
            .Surface!.Value.Value );

        Assert.Equal( "boards", s.App.Router.ResolveKeyOwner( navigation )
            .Surface!.Value.Value );
    }
}
