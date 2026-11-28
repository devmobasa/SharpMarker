using System.Runtime.CompilerServices;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// One stroke in passthrough and the tool it draws with: the arm is used by a finished drawing action and nothing else, and passthrough
/// restores the tool and presentation pair from before unless the user chose one meanwhile.
/// </summary>
public sealed class PassthroughStrokeTests
{
    [Fact]
    public void ChoosingPenAfterHighlightLetsTheArmedStrokeDrawAndReturnInput( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawStroke )
            .Command( CommandNames.ToggleHighlightPointer )
            .Press( 200, 300 )
            .Release( );
        Assert.Equal( DrawRequest.OneStroke, s.App.State.Drawing.Requested );
        Assert.Empty( s.Scene.Shapes );

        s.Command( CommandNames.EnterPenMode ).Press( 200, 300 ).Move( 260, 340 ).Release( );

        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
        Assert.Single( s.Scene.Shapes );
        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        Assert.True( s.App.PassingThrough );
    }

    [Fact]
    public void OneStrokeDrawsOneActionThenPassesInputThrough( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawStroke );

        Assert.True( s.App.Passthrough );
        Assert.Null( s.App.InputArea );
        Assert.Equal( "Drawing · one stroke", Label( s ) );
        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        Assert.True( s.App.PassingThrough );
        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void UndoRedoAndACancelledStrokeLeaveTheArm( )
    {
        var s = Supported( )
            .Press( 100, 150 )
            .Move( 160, 140 )
            .Release( )
            .Command( CommandNames.PassthroughDrawStroke );

        s
            .Command( CommandNames.Undo )
            .Command( CommandNames.Redo );

        s
            .Press( 200, 300 )
            .Move( 240, 320 )
            .Key( TestKeys.Escape )
            .Release( );

        Assert.Equal( DrawRequest.OneStroke, s.App.State.Drawing.Requested );
        Assert.Single( s.Scene.Shapes );
        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        Assert.Equal( 2, s.Scene.Shapes.Count( ) );
        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
    }

    [Fact]
    public void ATextIsTheStrokeOnlyOnceItIsFinishedWithContent( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawStroke )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "note" );

        Assert.Equal( DrawRequest.OneStroke, s.App.State.Drawing.Requested );

        // A click elsewhere finishes the text and, with the text tool, starts another; the arm is used once no editor is open.
        s
            .Press( 500, 500 )
            .Release( );

        Assert.Contains( s.Scene.Shapes, shape => shape is TextShape { Text: "note" } );
        Assert.Equal( DrawRequest.OneStroke, s.App.State.Drawing.Requested );

        s.Key( TestKeys.Escape );

        Assert.Null( s.App.Router.TextInput );
        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        Assert.True( s.App.PassingThrough );
    }

    [Fact]
    public void EscapeDisarmsOneStrokeWithoutDrawing( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawStroke )
            .Key( TestKeys.Escape );

        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        Assert.True( s.App.PassingThrough );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ALaserTrailReleasedUsesTheArmAndTheLaserStaysTheLaser( )
    {
        var s = Supported( )
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.TogglePassthrough )
            .Command( CommandNames.PassthroughDrawStroke );

        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
    }

    [Fact]
    public void ALaserClickInAPanelOverTheCanvasLeavesTheArm( )
    {
        var s = Supported( )
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.TogglePassthrough )
            .Command( CommandNames.PassthroughDrawStroke )
            .Command( CommandNames.OpenCommandPalette );

        var panel = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( TestNodeNames.Palette, StringComparison.Ordinal ) ).Bounds;

        s
            .Press( panel.Center.X, panel.Top + 10 )
            .Release( );

        Assert.Equal( DrawRequest.OneStroke, s.App.State.Drawing.Requested );
    }

    /// <summary>A laser press under an arm that drawing then stopped is no trail of the next arm: its release leaves that arm set.</summary>
    [Fact]
    public void ALaserPressUnderAStoppedArmDoesNotUseTheNextArm( )
    {
        var s = Supported( )
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.TogglePassthrough )
            .Command( CommandNames.PassthroughDrawStroke )
            .Press( 200, 300 )
            .Command( CommandNames.PassthroughDrawToggle );

        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );

        s
            .Command( CommandNames.PassthroughDrawStroke )
            .Release( );

        Assert.Equal( DrawRequest.OneStroke, s.App.State.Drawing.Requested );
    }

    [Fact]
    public void EntryDrawsWithThePenAndLeavingRestoresTheToolFromBefore( )
    {
        var s = Supported( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.TogglePassthrough );

        Assert.Equal( Tool.Pen, s.App.State.Session.Tools.CurrentTool );

        s.Command( CommandNames.TogglePassthrough );

        Assert.Equal( Tool.Rectangle, s.App.State.Session.Tools.CurrentTool );
    }

    [Fact]
    public void AToolChosenInPassthroughSurvivesLeavingEvenWhenItIsThePenAgain( )
    {
        var s = Supported( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.PassthroughDrawToggle );

        s
            .Command( CommandNames.EnterHighlighterMode )
            .Command( CommandNames.EnterPenMode )
            .Command( CommandNames.TogglePassthrough );

        Assert.Equal( Tool.Pen, s.App.State.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ThePenChosenWhileTheLaserIsOnDrawsInkAndTheLaserStaysOffAfterLeaving( )
    {
        var s = Supported( )
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.PassthroughDrawToggle );

        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );

        s
            .Command( CommandNames.EnterPenMode )
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
        s.Command( CommandNames.TogglePassthrough );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
    }

    [Fact]
    public void TheLaserTurnedOffOrASpotlightTurnedOnInPassthroughStays( )
    {
        var laser = Supported( )
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.PassthroughDrawToggle )
            .Command( CommandNames.ToggleLaserPointer );

        laser.Command( CommandNames.TogglePassthrough );
        Assert.Equal( PresentationMode.None, laser.App.PresentationMode );

        var spotlight = Supported( )
            .Command( CommandNames.PassthroughDrawToggle )
            .Command( CommandNames.ToggleSpotlight );

        spotlight.Command( CommandNames.TogglePassthrough );
        Assert.Equal( PresentationMode.Spotlight, spotlight.App.PresentationMode );
    }

    [Fact]
    public void AnUntouchedLaserOrSpotlightComesBackAfterLeaving( )
    {
        var s = Supported( )
            .Command( CommandNames.ToggleSpotlight )
            .Command( CommandNames.TogglePassthrough );

        Assert.Equal( PresentationMode.None, s.App.PresentationMode );

        s.Command( CommandNames.TogglePassthrough );

        Assert.Equal( PresentationMode.Spotlight, s.App.PresentationMode );
    }

    /// <summary>An arm left unused keeps no history: once the session that had the steps is replaced, its steps can go.</summary>
    [Fact]
    public void AnArmLeftUnusedKeepsNoHistoryStepAlive( )
    {
        var (scenario, step) = ArmLeaveAndReplaceTheSession( );
        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        GC.Collect( );

        Assert.False( step.IsAlive );
        GC.KeepAlive( scenario );
    }

    [MethodImpl( MethodImplOptions.NoInlining )]
    private static (Scenario Scenario, WeakReference Step) ArmLeaveAndReplaceTheSession( )
    {
        var s = Supported( )
            .Press( 100, 150 )
            .Move( 160, 140 )
            .Release( )
            .Command( CommandNames.PassthroughDrawStroke )
            .Command( CommandNames.TogglePassthrough );

        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        var step = new WeakReference( s.App.State.Session.Histories[s.Scene.Id].Undo[^1] );
        var operation = s.App.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        Assert.True( operation.Accepted );

        s.Complete( operation.Id, OperationCompletion.Of( new SessionFileResolved( Session.Create( "Replacement" ), true, true, "Opened" ) ) );
        s.App.Build( );
        s.Effects.Clear( );

        return (s, step);
    }

    private static string Label( Scenario s ) =>
        (( WidgetVisual ) s
            .App.Build( )
            .Single( node => node.Key.Owner == "passthrough-chip:label" )
            .Payload).Label;

    private static Scenario Supported( )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;

        return s;
    }
}
