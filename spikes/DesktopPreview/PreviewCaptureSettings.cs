using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

/// <summary>Shows help for a permission requested by a capture and watches the grant while its document still owns the request.</summary>
internal sealed class PreviewCaptureSettings
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds( 300 );

    private static readonly TimeSpan ApprovalWindow = TimeSpan.FromMinutes( 2 );

    private Task _watch = Task.CompletedTask;

    internal Func<MacCapturePermissionText, PreviewPermissionHelper>? ShowHelper { get; set; }

    internal Func<bool> MayReturnFocus { get; set; } = static ( ) => true;

    internal Task OpenAsync( PreviewSession session, Func<bool> current, Func<bool> grant )
    {
        if ( _watch.IsCompleted )
        {
            _watch = WatchAsync( session, current, grant );
        }

        return _watch;
    }

    private async Task WatchAsync( PreviewSession session, Func<bool> current, Func<bool> grant )
    {
        var text = MacCapturePermissionText.For( session.Controller.UiText.Language );
        var capture = session.ScreenCapture;
        using var closed = new CancellationTokenSource( );
        PreviewPermissionHelper? helper = null;
        try
        {
            helper = ShowHelper?.Invoke( text );
            if ( helper is not null )
            {
                helper.Closed += ( _, _ ) => closed.Cancel( );
            }

            await session.Links.OpenAsync( PreviewCaptureAccess.SettingsTarget( capture ), PreviewOpenKind.ScreenCaptureSettings );
            if ( capture is null )
            {
                return;
            }

            var found = await WaitForAccessAsync( current, capture, closed.Token );
            if ( found && !closed.IsCancellationRequested && current( ) && grant( ) )
            {
                session.Controller.ConfigureTourPermission( null );
                if ( MayReturnFocus( ) )
                {
                    await session.CaptureActivationRequested( );
                }

                if ( !closed.IsCancellationRequested && current( ) )
                {
                    session.TellHostNotice( text.Granted );
                }
            }
        }
        catch ( OperationCanceledException ) when ( closed.IsCancellationRequested )
        {
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( !closed.IsCancellationRequested && current( ) )
            {
                session.TellHostNotice( $"{text.OpenFailed} {text.OpenManually}" );
            }
        }
        finally
        {
            helper?.Dispose( );
        }
    }

    private static async Task<bool> WaitForAccessAsync( Func<bool> current, IPreviewScreenCapture capture, CancellationToken closed )
    {
        var time = TimeProvider.System;
        var started = time.GetTimestamp( );
        while ( !closed.IsCancellationRequested && current( ) && time.GetElapsedTime( started ) < ApprovalWindow )
        {
            if ( capture.HasAccess )
            {
                return true;
            }

            await Task.Delay( PollInterval, time, closed );
        }

        return false;
    }
}
