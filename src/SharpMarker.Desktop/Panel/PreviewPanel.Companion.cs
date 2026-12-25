using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    private CancellationTokenSource? _windowsCompanionStop;

    private bool _windowsCompanionClosing;

    internal void OpenSettings( ) => Command( SharpMarker.Config.CommandNames.OpenConfigurator );

    internal Task OpenSettingsWhenIdleAsync( ) => _gate.RunWhenIdleAsync( ( ) =>
    {
        OpenSettings( );

        return Task.CompletedTask;
    } );

    private async Task<OperationCompletion> OpenCompanionAsync( OperationRequest request, CancellationToken stop )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            await (_windowsProfileStartup ?? Task.CompletedTask);
            if ( _profile is null )
            {
                return request.Fail( "The Windows settings profile is unavailable." );
            }
        }

        // Finish pending preview writes before the editor takes its conflict baseline.
        await SettingsSaved;

        stop.ThrowIfCancellationRequested( );
        if ( _windowsCompanionClosing )
        {
            return request.Fail( WorkerNoticeId.SettingsCanceled );
        }

        if ( OperatingSystem.IsWindows( ) )
        {
            HideControls( );
        }

        using var monitors = PreviewMonitorFeed.ForSettings( this, request, ( ) => _profileAvailable ? SessionFiles : null );
        var companion = new PreviewCompanion( StateDirectory, keepText: KeepCompanionTextAsync, monitorFeed: monitors is null ? null : monitors.FeedAsync );

        using var owner = OperatingSystem.IsWindows( ) ? CancellationTokenSource.CreateLinkedTokenSource( stop ) : null;
        _windowsCompanionStop = owner;
        OperationCompletion result;
        try
        {
            result = await companion.RunAsync( request, _session.Controller.UiText.Language, owner?.Token ?? stop );
        }
        finally
        {
            if ( ReferenceEquals( _windowsCompanionStop, owner ) )
            {
                _windowsCompanionStop = null;
            }
        }

        if ( !stop.IsCancellationRequested && owner?.IsCancellationRequested != true && !_gate.Quitting )
        {
            await ReloadProfileAsync( );
        }

        return result;
    }

    private async Task CloseWindowsCompanionAsync( )
    {
        _windowsCompanionClosing = OperatingSystem.IsWindows( );
        if ( _windowsCompanionStop is { } stop )
        {
            await stop.CancelAsync( );
            await _session.CompanionWork;
        }
    }

    internal Task KeepCompanionTextAsync( string text, CancellationToken stop ) => _canvas
        .WriteTextAsync( text, stop )
        .WaitAsync( TimeSpan.FromSeconds( CompanionTiming.ClipboardHandoffTimeoutSeconds ), stop );
}

file static class CompanionTiming
{
    internal const int ClipboardHandoffTimeoutSeconds = 5;
}
