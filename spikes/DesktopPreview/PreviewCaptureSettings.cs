using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

/// <summary>Shows help for a permission requested by a capture and watches the grant while its document still owns the request.</summary>
internal static class PreviewCaptureSettings
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds( 300 );

    private static readonly TimeSpan ApprovalWindow = TimeSpan.FromMinutes( 2 );

    internal static async Task OpenAsync( PreviewSession session, Func<bool> current, Func<bool> grant )
    {
        var text = MacCapturePermissionText.For( session.Controller.UiText.Language );
        var capture = session.ScreenCapture;
        try
        {
            using var helper = session.CaptureSettingsHelper?.Invoke( text );
            await session.Links.OpenAsync( PreviewCaptureAccess.SettingsTarget( capture ), PreviewOpenKind.ScreenCaptureSettings );
            if ( capture is null )
            {
                return;
            }

            var found = await WaitForAccessAsync( current, capture );
            if ( found && grant( ) )
            {
                session.Controller.ConfigureTourPermission( null );
                await session.CaptureActivationRequested( );
                if ( current( ) )
                {
                    session.TellHostNotice( text.Granted );
                }
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( current( ) )
            {
                session.TellHostNotice( $"{text.OpenFailed} {text.OpenManually}" );
            }
        }
    }

    private static async Task<bool> WaitForAccessAsync( Func<bool> current, IPreviewScreenCapture capture )
    {
        var time = TimeProvider.System;
        var started = time.GetTimestamp( );
        while ( current( ) && time.GetElapsedTime( started ) < ApprovalWindow )
        {
            if ( capture.HasAccess )
            {
                return true;
            }

            await Task.Delay( PollInterval, time );
        }

        return false;
    }
}
