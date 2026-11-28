using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class AcquisitionOperationTests
{
    [AvaloniaFact]
    public async Task PendingAcquisitionCompletesWhileHiddenThenRestoresThroughAFreshFrame( )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        var worker = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
        var policy = host.Session.Controller.State.Operations;
        var admitted = policy.Admit( OperationSlot.Capture, UiText.English.Operations, choosing: true );

        var delivery = host.Session.RunOperation( new CaptureScreen( admitted.Id, "region", "clipboard" ), _ => worker.Task );

        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.True( policy.IsBusy( OperationSlot.Capture ) );
        worker.SetResult( OperationCompletion<OperationMessage>.Failed( "Fake capture denied" ) );
        await delivery;
        EditingTestHost.Pump( );
        Assert.False( policy.IsBusy( OperationSlot.Capture ) );
        Assert.False( host.Panel.IsDrawing );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task LifecycleTransitionsDuringAcquisitionPreventALateReveal( bool sleep )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var source = new LifecycleSource( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), lifecycleSource: source );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            var worker = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
            var admitted = session.Controller.State.Operations.Admit( OperationSlot.Capture, UiText.English.Operations, choosing: true );
            var delivery = session.RunOperation( new CaptureScreen( admitted.Id, "region", "clipboard" ), _ => worker.Task );
            source.Send( sleep ? PreviewLifecycleSignal.MachineSleep : PreviewLifecycleSignal.SpaceChanged );
            source.Send( PreviewLifecycleSignal.MachineWake );
            EditingTestHost.Pump( );

            worker.SetResult( OperationCompletion<OperationMessage>.Failed( "Retired acquisition" ) );
            await delivery;
            EditingTestHost.Pump( );
            Assert.False( panel.IsInkVisible );
            Assert.False( panel.IsDrawing );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }
}
