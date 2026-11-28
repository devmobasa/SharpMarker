using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PressRetractionTests
{
    public static TheoryData<Tool> DrawingTools
    {
        get
        {
            var tools = new TheoryData<Tool>( );
            foreach ( var row in TouchPressToolTable.Cases )
            {
                if ( row.Data.Item2 )
                {
                    tools.Add( row.Data.Item1 );
                }
            }

            return tools;
        }
    }

    [Theory]
    [MemberData( nameof( DrawingTools ) )]
    public void EveryProvisionalDrawingAbandonsItsPreviewWithoutPublishingOrUndo( Tool tool )
    {
        var drawn = Scenario
            .StartCanvas( )
            .Press( 600, 450 )
            .Move( 650, 470 )
            .Release( );

        var session = drawn.Session with { Tools = drawn.Session.Tools with { CurrentTool = tool } };
        var s = Scenario.StartCanvas( session: session );

        RetractAndAssertUnchanged( s );
    }

    [Fact]
    public void PixelErasingRetractsWithoutRemovingAnyPixels( )
    {
        var s = Scenario
            .StartCanvas( )
            .Press( 600, 450 )
            .Move( 650, 470 )
            .Release( );

        s
            .Command( CommandNames.EnterObjectEraserMode )
            .Command( CommandNames.EraserModePixel );

        RetractAndAssertUnchanged( s );
    }

    [Theory]
    [InlineData( CommandNames.ToggleLaserPointer )]
    [InlineData( CommandNames.ToggleSpotlight )]
    [InlineData( CommandNames.ToggleClickHighlights )]
    public void OnlyPointingRetractsItsOwnInkAndClickHighlight( string command )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( command );

        RetractAndAssertUnchanged( s );
    }

    [Fact]
    public void ALockedPresenterPressKeepsTheSelectionAndTool( )
    {
        var config = new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } };
        var s = Scenario
            .StartCanvas( config )
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.TogglePresenterMode );

        s.App.State.Selection = [s.Scene.Shapes[0].Id];
        Assert.NotEmpty( s.App.State.Selection );

        RetractAndAssertUnchanged( s );
    }

    [Fact]
    public void AModifierMappedDragRetractsTheResolvedTool( )
    {
        var config = new AppConfig { Drawing = new( ) { ShiftDragTool = DragTool.Rectangle } };
        var s = Scenario.StartCanvas( config );

        RetractAndAssertUnchanged( s, Modifiers.Shift );
    }

    [Fact]
    public void RetractionPreservesEarlierLaserStrokesAndTheirFadeDeadline( )
    {
        var config = new AppConfig { Overlay = new( ) { LaserHoldMs = 100, LaserFadeMs = 100 } };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.ToggleLaserPointer );

        s
            .Press( 200, 300 )
            .Move( 230, 330 )
            .Release( )
            .Advance( 120 );

        var ink = Ink( s );
        var canvas = TouchPressPolicyTests.Canvas( s );
        s
            .Press( 600, 450 )
            .Move( 603, 453 );

        Assert.Equal( 2, Ink( s ).Length );

        s.App.Router.RetractPress( );

        Assert.Equal( ink, Ink( s ) );
        Assert.False( canvas.Presentation.Drawing );
        s.Advance( 80 );
        Assert.Empty( Ink( s ) );
    }

    [Fact]
    public void RetractionPreservesFourEarlierClickPulses( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.ToggleClickHighlights );

        for ( var index = 0; index < 4; index++ )
        {
            s
                .Press( 200 + index * 20, 300 )
                .Release( );
        }

        var clicks = Clicks( s );
        Assert.Equal( 4, clicks.Length );
        s
            .Press( 600, 450 )
            .Move( 603, 453 );

        s.App.Router.RetractPress( );

        Assert.Equal( clicks, Clicks( s ) );
    }

    [Fact]
    public void TheRetractionReasonDoesNotCancelAPolygonDraft( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterFreeformPolygonMode );

        s
            .Press( 200, 300 )
            .Release( )
            .Press( 300, 300 )
            .Release( );

        var canvas = TouchPressPolicyTests.Canvas( s );
        var notice = s.App.State.Notices.Text;
        var display = s.DisplayText( );

        canvas.Handle( new InteractionCanceled( 0, InteractionCanceled.Retracted ) );

        Assert.True( canvas.HasFreeformDraft );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( display, s.DisplayText( ) );
        s
            .Press( 250, 400 )
            .Release( )
            .Key( TestKeys.Enter );

        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void RetractingAnUnexpectedSelectSessionCancelsItsGestureAndPreview( )
    {
        var s = Scenario
            .StartCanvas( )
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Press( 220, 313 )
            .Move( 230, 323 );

        var canvas = TouchPressPolicyTests.Canvas( s );
        var selection = s.App.State.Selection;
        var scene = s.Scene;
        Assert.NotNull( s.App.State.Overlay );
        Assert.True( canvas.HasPointerGesture );

        s.App.Router.RetractPress( );

        Assert.Equal( selection, s.App.State.Selection );
        Assert.Same( scene, s.Scene );
        Assert.Null( s.App.State.Overlay );
        Assert.False( canvas.HasPointerGesture );
        Assert.Null( s.App.Router.Captured );
        s.Release( );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void TheRetractionReasonDoesNotCancelATextEditor( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterTextMode )
            .Press( 600, 450 )
            .Release( )
            .Text( "draft" );

        var text = s.App.Router.TextInput;
        var canvas = TouchPressPolicyTests.Canvas( s );
        canvas.Handle( new InteractionCanceled( 0, InteractionCanceled.Retracted ) );
        Assert.Equal( text, s.App.Router.TextInput );
        s.Text( " kept" );
        Assert.Contains( "draft kept", s.App.Router.TextInput!.Text, StringComparison.Ordinal );
    }

    private static void RetractAndAssertUnchanged( Scenario s, Modifiers mods = Modifiers.None )
    {
        var canvas = TouchPressPolicyTests.Canvas( s );
        Assert.Equal( TouchPressPolicy.Provisional, s.App.ClassifyTouchPress( new( 600, 450 ), mods ) );
        var scene = s.Scene;
        var history = s.Session.Histories[scene.Id];
        var selection = s.App.State.Selection;
        var primary = s.App.State.Primary;
        var draft = canvas.HasFreeformDraft;
        var notice = s.App.State.Notices.Text;
        var clicks = Clicks( s );
        var ink = Ink( s );
        s
            .Press( 600, 450, mods )
            .Move( 603, 453, mods );

        Assert.NotNull( s.App.Router.Captured );

        s.App.Router.RetractPress( );

        Assert.Same( scene, s.Scene );
        Assert.Same( history, s.Session.Histories[scene.Id] );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.Equal( primary, s.App.State.Primary );
        Assert.Equal( draft, canvas.HasFreeformDraft );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Null( s.App.State.Overlay );
        Assert.False( canvas.HasPointerGesture );
        Assert.Equal( clicks, Clicks( s ) );
        Assert.Equal( ink, Ink( s ) );
        Assert.Null( s.App.Router.Captured );
        Assert.False( s.App.Router.ButtonsHeld );
        s.Release( mods );
        Assert.Same( scene, s.Scene );

        // A normal pointer sequence after retraction still draws and publishes exactly one history step.
        if ( s.App.State.PresenterToolLocked )
        {
            s.Command( CommandNames.TogglePresenterMode );
        }

        if ( s.App.PresentationMode == PresentationMode.Laser )
        {
            s.Command( CommandNames.ToggleLaserPointer );
        }

        if ( s.App.PresentationMode == PresentationMode.Spotlight )
        {
            s.Command( CommandNames.ToggleSpotlight );
        }

        var count = s.UndoCount;
        s
            .Command( CommandNames.EnterPenMode )
            .Press( 400, 350 )
            .Move( 440, 390 )
            .Release( );

        Assert.Equal( count + 1, s.UndoCount );
        Assert.Equal( scene.Shapes.Length + 1, s.Scene.Shapes.Length );
    }

    private static DisplayNode[] Ink( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Payload is PresentationVisual { Kind: PresentationKind.LaserInk } )
        .ToArray( );

    private static DisplayNode[] Clicks( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Payload is PresentationVisual { Kind: PresentationKind.Click } )
        .ToArray( );
}
