using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Updates;

namespace SharpMarker.Desktop;

/// <summary>
/// Opens a session's links, folders and settings pages through its launcher, and stops that work when the session ends. It also keeps
/// the log folder that the session's engine offers as a link, and the place where the session's failures are reported.
/// </summary>
internal sealed class PreviewSessionLinks( PreviewSession session, IPreviewLauncher launcher, string? logFolder, PreviewFailures failures ) : IDisposable
{
    private readonly CancellationTokenSource _linkLifetime = new( );

    internal string? LogFolder => logFolder;

    internal PreviewFailures Failures => failures;

    /// <summary>The release check of a running app; null for a session that no app composed.</summary>
    internal PreviewUpdateCheck? Updates { get; set; }

    internal Func<long?>? ReadShowingEpoch { get; set; }

    internal Func<string, bool> FileExists { get; set; } = File.Exists;

    internal Func<OperationRequest, CancellationToken, Task<OperationCompletion>>? CompanionRequested { get; set; }

    internal Task CompanionWork { get; private set; } = Task.CompletedTask;

    /// <summary>Cancelled when the session is disposed.</summary>
    internal CancellationToken Lifetime => _linkLifetime.Token;

    internal void RunCompanionEffect( OperationRequest request )
    {
        CompanionWork = session.RunOperation( request, stop =>
        {
            var companion = CompanionRequested;
            if ( companion is null )
            {
                return Task.FromResult( request.Fail( "The Settings/About companion is unavailable." ) );
            }

            return companion( request, stop );
        }, suppress: true );
    }

    internal void CheckUpdates( )
    {
        if ( Updates is { } updates )
        {
            updates.Check( manual: true );

            return;
        }

        session.TellHostNotice( session.Controller.UiText.HostNotices.UpdatesUnavailable( PreviewBuild.BuildName, ReleaseFeedClient.DefaultPage ) );
    }

    internal string DescribeUpdateChecks( ) => Updates switch
    {
        null => $"unavailable in {PreviewBuild.BuildName}",
        { ChecksAutomatically: true } => "automatic",
        _ => "on request"
    };

    /// <summary>Opens the page of the release that the last check found.</summary>
    internal Task OpenReleasePageAsync( )
    {
        if ( Updates?.Available is not { } release )
        {
            return Task.CompletedTask;
        }

        var controller = session.Controller;
        var admission = controller.State.Operations.Admit( OperationSlot.TrayLink, controller.UiText.Operations );
        if ( !admission.Accepted )
        {
            session.TellHostNotice( admission.Refusal ?? controller.UiText.Operations.Finish );

            return Task.CompletedTask;
        }

        return RunLaunchEffect( new LaunchTrayLink( admission.Id, LinkNames.ReleaseLink, release.Page ) );
    }

    internal Task RunLaunchEffect( OperationRequest request )
    {
        session.CheckOwner( );

        return session.RunOperation( request, async stop =>
        {
            var (target, kind) = await Task
                .Run( ( ) => ResolveLaunch( request, stop ), stop )
                .ConfigureAwait( false );
            using var directory = OperatingSystem.IsWindows( ) && request is LaunchTrayLink { Link: CommandNames.OpenLogFolder }
                ? NativeFiles.OpenDirectory( target )
                : null;
            await launcher
                .OpenAsync( target, kind, stop )
                .ConfigureAwait( false );

            return OperationCompletion.Of( new OperationMessage( string.Empty ) );
        } );
    }

    private static (string Target, PreviewOpenKind Kind) ResolveLaunch( OperationRequest request, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( request is OpenCaptureDirectory folder )
        {
            var directory = PreviewExportService.ResolveDirectory( folder.Directory, PreviewExportService.UserHome( ) );
            var full = OperatingSystem.IsWindows( ) ? Directory.CreateDirectory( directory ).FullName : CaptureFileSaver.PrepareDirectory( directory );

            return (full, PreviewOpenKind.Folder);
        }

        var link = ( LaunchTrayLink ) request;
        switch ( link.Link )
        {
            case LinkNames.ReleaseLink:
                return (link.Target, PreviewOpenKind.Page);
            case CommandNames.OpenLogFolder:
                return (link.Target, PreviewOpenKind.Folder);
            case LinkNames.ConfigFileLink:
                return (link.Target, PreviewOpenKind.File);
            default:
                throw new ArgumentException( "Unknown tray link." );
        }
    }

    internal Task OpenAsync( string target, PreviewOpenKind kind ) => launcher.OpenAsync( target, kind, _linkLifetime.Token );

    internal async Task OpenSavedFolderAsync( string file )
    {
        session.CheckOwner( );

        // The session's end cancels and then disposes the lifetime, so a folder that its shutdown effects ask for opens nothing.
        if ( _linkLifetime.IsCancellationRequested )
        {
            return;
        }

        var controller = session.Controller;
        var readEpoch = ReadShowingEpoch;
        var epoch = readEpoch?.Invoke( );
        var fileExists = FileExists;
        var stop = _linkLifetime.Token;

        try
        {
            await Task
                .Run( CheckAndOpenAsync, stop )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( !stop.IsCancellationRequested )
            {
                Failures.Report( PreviewFailureNames.SavedFolder, error );
            }
        }

        async Task CheckAndOpenAsync( )
        {
            var exists = fileExists( file );
            var open = await Dispatcher.UIThread
                .InvokeAsync( ( ) => ApplyFolderCheck( exists, IsCurrent( ) ) )
                .GetTask( )
                .ConfigureAwait( false );

            if ( open )
            {
                await launcher
                    .OpenAsync( file, PreviewOpenKind.RevealFile, stop )
                    .ConfigureAwait( false );
            }
        }

        bool IsCurrent( ) => !stop.IsCancellationRequested && ReferenceEquals( controller, session.Controller ) &&
            (readEpoch is null || epoch is not null && readEpoch( ) == epoch);
    }

    private bool ApplyFolderCheck( bool exists, bool current )
    {
        if ( !current )
        {
            Failures.Report( PreviewFailureNames.StaleSavedFolder );

            return false;
        }

        if ( !exists )
        {
            var controller = session.Controller;
            controller.Tell( controller.UiText.Workers.Messages[WorkerNoticeId.FolderNotOpened] );
            session.NotifyOperationChanged( );

            return false;
        }

        session.RequestHide( );

        return true;
    }

    public void Dispose( )
    {
        ReadShowingEpoch = null;
        Updates?.Dispose( );
        _linkLifetime.Cancel( );
        _linkLifetime.Dispose( );
    }

    private static class LinkNames
    {
        internal const string ReleaseLink = "open_release_page";

        internal const string ConfigFileLink = "open_config_file";
    }
}
