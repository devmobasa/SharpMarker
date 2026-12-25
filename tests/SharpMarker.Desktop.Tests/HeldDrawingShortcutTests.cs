using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop.Tests;

public sealed class HeldDrawingShortcutTests
{
    [AvaloniaTheory]
    [InlineData( "FocusLost" )]
    [InlineData( "SpaceChanged" )]
    [InlineData( "MachineSleep" )]
    public void InterruptedHoldKeepsTypedTextOnceAndDropsPreedit( string signal )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        host.Complete( );
        PreviewTestSteps.BeginText( host.Session );
        var before = host.Session.Snapshot;
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( signal ) );
        EditingTestHost.Pump( );
        host.Deliver( false );
        Assert.Equal( "typed", Assert.Single( host.Session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) ).Text );
        Assert.Equal( before.Histories[before.Document.ActiveScene].Undo.Length + 1,
            host.Session.Snapshot.Histories[before.Document.ActiveScene].Undo.Length );
        Assert.False( host.Session.Controller.HasGesture );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaFact]
    public void HoldOverExistingDrawUsesTheEnginesReleasePolicy( )
    {
        using var host = new HeldShortcutHost( );
        host.Panel.ToggleDrawing( );
        host.Complete( );
        host.BeginHold( );
        Assert.Equal( DrawRequest.Held, host.Session.Controller.State.Drawing.Requested );
        Assert.True( host.Panel.IsDrawing );
        host.Deliver( false );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaFact]
    public void OldAcquisitionCallbackCannotEndANewerHold( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        var oldDeadline = host.Time.CaptureDeadlineCallback( );
        host.Deliver( false );
        host.Session.Handle( new FocusChanged( host.Session.Now, true, true, false ) );
        host.BeginHold( );
        Assert.True( host.Session.Controller.AcquiringInput );
        var drawing = host.Session.Controller.State.Drawing;
        oldDeadline( );
        EditingTestHost.Pump( );
        Assert.Equal( drawing, host.Session.Controller.State.Drawing );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public void UnrelatedDisplayChangeKeepsHoldAndContactButSelectedLossCancelsBoth( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        host.Complete( );
        host.Session.Execute( CommandNames.EnterRectangleMode );
        host.Session.Handle( new PointerButton( host.Session.Now, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) );
        var before = host.Session.Snapshot;
        host.Displays.Items = [DisplayTestHost.BuiltIn];
        host.Panel.RefreshDisplays( );
        Assert.Equal( DrawRequest.Held, host.Session.Controller.State.Drawing.Requested );
        Assert.True( host.Session.Controller.HasGesture );
        host.Displays.Items = [DisplayTestHost.External];
        host.Panel.RefreshDisplays( );
        host.Deliver( false );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Session.Controller.HasGesture );
        Assert.Equal( DrawRequest.Off, host.Session.Controller.State.Drawing.Requested );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );
    }

    [AvaloniaFact]
    public void ImmediateReleaseEndsTheHoldWithoutToggling( )
    {
        using var host = new HeldShortcutHost( );
        host.Deliver( true );
        host.Deliver( false );
        EditingTestHost.Pump( );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaFact]
    public void AHoldThatHasKeyboardSurvivesItsAcquisitionDeadline( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        host.Complete( );
        host.Time.Advance( HeldShortcutTestTiming.HoldAcquireMilliseconds );
        EditingTestHost.Pump( );
        Assert.Equal( DrawRequest.Held, host.Session.Controller.State.Drawing.Requested );
        Assert.True( host.Panel.IsDrawing );
        host.Deliver( false );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaFact]
    public void BoardRefusalDoesNotLeaveAHoldOrTurnItsReleaseIntoATap( )
    {
        using var host = new HeldShortcutHost( );
        host.Session.Execute( CommandNames.ToggleWhiteboard );
        host.BeginHold( );
        host.Complete( );
        Assert.NotEqual( DrawRequest.Held, host.Session.Controller.State.Drawing.Requested );
        var visible = host.Panel.IsInkVisible;
        host.Deliver( false );
        Assert.Equal( visible, host.Panel.IsInkVisible );
        Assert.False( host.Session.Controller.Passthrough );
    }

    [AvaloniaFact]
    public void ControllerReplacementCannotReceiveTheOldHoldRelease( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        host.Complete( );
        host.Session.Restore( host.Session.Snapshot );
        var replacement = host.Session.Controller;
        var drawing = replacement.State.Drawing;
        host.Deliver( false );
        Assert.Equal( drawing, replacement.State.Drawing );
    }

    [AvaloniaFact]
    public void RepeatedHoldPressDoesNotCreateAnotherGeneration( )
    {
        using var host = new HeldShortcutHost( );
        host.Deliver( true );
        var drawing = host.Session.Controller.State.Drawing;
        host.Deliver( true );
        host.Complete( );
        Assert.Equal( drawing, host.Session.Controller.State.Drawing );
        Assert.True( host.Panel.IsDrawing );
        host.Deliver( false );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void HoldRequestsKeyboardThroughReadinessAndReleasePassesThrough( bool visible )
    {
        using var host = new HeldShortcutHost( );
        if ( visible )
        {
            host.Panel.PassThrough( );
        }

        host.BeginHold( );
        Assert.Equal( DrawRequest.Held, host.Session.Controller.State.Drawing.Requested );
        Assert.True( host.Session.Controller.DrawingKeyboard );
        Assert.False( host.Displays.HasInput );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.False( host.Session.Controller.PassingThrough );
        host.Deliver( false );
        Assert.Equal( DrawRequest.Off, host.Session.Controller.State.Drawing.Requested );
        Assert.True( host.Panel.IsInkVisible );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaFact]
    public void ReleaseBeforePresentationRevokesThePendingKeyboardRequest( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        EditingTestHost.Pump( );
        Assert.NotEmpty( host.Composition.Pending );
        host.Deliver( false );
        host.Complete( );
        Assert.False( host.Panel.IsDrawing );
        Assert.False( host.Displays.HasInput );
        Assert.True( host.Session.Controller.PassingThrough );
    }

    [AvaloniaFact]
    public void HoldThatCannotAcquireInputExpiresAndLatePresentationCannotDraw( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        EditingTestHost.Pump( );
        host.Time.Advance( HeldShortcutTestTiming.HoldAcquireMilliseconds );
        EditingTestHost.Pump( );
        host.Complete( );
        Assert.Equal( DrawRequest.Off, host.Session.Controller.State.Drawing.Requested );
        Assert.False( host.Displays.HasInput );
        host.Deliver( false );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaFact]
    public void ReleaseUsesItsGenerationAndCannotEndANewerStickyRequest( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        host.Complete( );
        var controller = host.Session.Controller;
        var stopped = controller.Execute( CommandNames.PassthroughDrawToggle );
        var sticky = controller.Execute( CommandNames.PassthroughDrawToggle );
        host.Session.Apply( stopped.Combine( sticky ) );
        Assert.Equal( DrawRequest.Sticky, host.Session.Controller.State.Drawing.Requested );
        host.Deliver( false );
        Assert.Equal( DrawRequest.Sticky, host.Session.Controller.State.Drawing.Requested );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public void ARepeatedPressAfterFocusCancellationMustWaitForTheHeldKeysRelease( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        host.Complete( );
        host.Source.Send( PreviewLifecycleSignal.FocusLost );
        EditingTestHost.Pump( );
        host.Delivery.Reset( );
        host.Deliver( true );
        EditingTestHost.Pump( );
        Assert.Equal( DrawRequest.Off, host.Session.Controller.State.Drawing.Requested );
        host.Deliver( false );
        host.BeginHold( );
        host.Complete( );
        Assert.Equal( DrawRequest.Held, host.Session.Controller.State.Drawing.Requested );
    }

    [AvaloniaFact]
    public void PointerContactRetainsEngineInputAfterShortcutReleaseUntilItEnds( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        host.Complete( );
        host.Session.Execute( CommandNames.EnterRectangleMode );
        host.Session.Handle( new PointerButton( host.Session.Now, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) );
        host.Deliver( false );
        Assert.True( host.Panel.IsDrawing );
        host.Session.Handle( new PointerButton( host.Session.Now, new( 400, 400 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
        Assert.Single( host.Session.Snapshot.Histories[host.Session.Snapshot.Document.ActiveScene].Undo );
    }

    [AvaloniaTheory]
    [InlineData( "FocusLost" )]
    [InlineData( "SpaceChanged" )]
    public void InterruptionEndsTheHoldOnceAndLateReleaseDoesNotToggle( string signal )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        host.Complete( );
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( signal ) );
        EditingTestHost.Pump( );
        var drawing = host.Session.Controller.State.Drawing;
        Assert.Equal( DrawRequest.Off, drawing.Requested );
        Assert.False( host.Displays.HasInput );
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( signal ) );
        EditingTestHost.Pump( );
        host.Deliver( false );
        Assert.Equal( drawing, host.Session.Controller.State.Drawing );
        Assert.True( host.Panel.IsInkVisible );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void SleepEndsHoldAndWakeCannotReplayAnOldEdgeOrAHeldChord( bool heldThroughWake )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        host.Complete( );
        host.Delivery.Post( true );
        host.Delivery.Post( false );
        host.Source.Send( PreviewLifecycleSignal.MachineSleep );
        EditingTestHost.Pump( );
        host.Delivery.ResetForLifecycle( heldThroughWake );
        host.Source.Send( PreviewLifecycleSignal.MachineWake );
        EditingTestHost.Pump( );
        host.Delivery.ResetForLifecycle( heldThroughWake );
        while ( host.Queued.TryDequeue( out var stale ) )
        {
            stale( );
        }

        Assert.False( host.Panel.IsInkVisible );
        Assert.Equal( DrawRequest.Off, host.Session.Controller.State.Drawing.Requested );
        if ( heldThroughWake )
        {
            host.Deliver( true );
            host.Time.Advance( HeldShortcutTestTiming.HoldAcquireMilliseconds );
            EditingTestHost.Pump( );
            Assert.False( host.Panel.IsInkVisible );
            host.Deliver( false );
        }

        host.Deliver( true );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        host.Deliver( false );
    }

    [AvaloniaFact]
    public void CancelledAndDisposedHoldsCannotRevealInk( )
    {
        using var host = new HeldShortcutHost( );
        host.Deliver( true );
        host.Source.Send( PreviewLifecycleSignal.SpaceChanged );
        EditingTestHost.Pump( );
        host.Time.Advance( HeldShortcutTestTiming.HoldAcquireMilliseconds );
        EditingTestHost.Pump( );
        host.Deliver( false );
        Assert.False( host.Panel.IsInkVisible );
        host.Deliver( true );
        host.Panel.Dispose( );
        host.Time.Advance( HeldShortcutTestTiming.HoldAcquireMilliseconds );
        EditingTestHost.Pump( );
        host.Deliver( false );
        Assert.False( host.Panel.IsInkVisible );
    }
}

internal sealed class HeldShortcutHost : IDisposable
{
    private readonly PreviewTemporaryDirectory _directory = new( );

    internal HeldShortcutHost( bool toggle = false )
    {
        Session = new( new PreviewSessionServices { Time = Time } );
        Panel = new( new PreviewPanelOptions( Windowed: false ) { SettingsPath = _directory.File( "settings.json" ) }, ( ) => { }, Session,
            new PreviewPanelServices
            {
                Lifecycle = Source,
                Displays = Displays,
                Composition = Composition,
                Time = Time
            } );
        var action = toggle ? PreviewShortcutAction.Toggle : PreviewShortcutAction.Hold;
        Action? release = toggle ? null : Panel.Shortcuts.ReleaseHoldShortcut;
        Delivery = new( ( ) => Panel.Shortcuts.PressShortcut( action ), Queued.Enqueue, release );

        Panel.Show( );
    }

    internal ReadinessTestTime Time { get; } = new( );

    internal PreviewSession Session { get; }

    internal PreviewPanel Panel { get; }

    internal FakeDisplays Displays { get; } = new( );

    internal DeferredComposition Composition { get; } = new( );

    internal LifecycleSource Source { get; } = new( );

    internal Queue<Action> Queued { get; } = new( );

    internal PreviewShortcutDelivery Delivery { get; }

    internal void Deliver( bool pressed )
    {
        Delivery.Post( pressed );
        Queued.Dequeue( )( );
    }

    internal void BeginHold( )
    {
        Deliver( true );
        EditingTestHost.Pump( );
    }

    internal void Complete( )
    {
        EditingTestHost.Pump( );
        while ( Composition.Pending.TryDequeue( out var frame ) )
        {
            frame.SetResult( );
            EditingTestHost.Pump( );
        }
    }

    public void Dispose( )
    {
        Delivery.Dispose( );
        Panel.Dispose( );
        Panel.Close( );
        _directory.Dispose( );
    }
}

file static class HeldShortcutTestTiming
{
    internal const int HoldAcquireMilliseconds = 1000;
}
