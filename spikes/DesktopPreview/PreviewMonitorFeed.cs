using System.Threading.Channels;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// Sends the newest owner-thread monitor snapshot while Windows Settings is open. Each snapshot also names the default session file whose
/// live lease the preview holds as it is sent, and a change to that lease sends one at once, a release before the lease ends.
/// </summary>
internal sealed class PreviewMonitorFeed : IDisposable
{
    private readonly PreviewPanel _panel;

    private readonly PreviewSessionFiles? _files;

    private readonly Channel<MonitorDiscovery> _snapshots = Channel.CreateBounded<MonitorDiscovery>(
        new BoundedChannelOptions( 1 ) { SingleWriter = true, SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest } );

    private IDisposable? _scheduledReport;

    private MonitorDiscovery? _topology;

    internal PreviewMonitorFeed( PreviewPanel panel, PreviewSessionFiles? files = null )
    {
        _panel = panel;
        _files = files;
        _panel.MonitorDiscoveryChanged += Changed;
        _panel.WindowsPreviewReportChanged += ScheduleReport;
        if ( _files is not null )
        {
            _files.HeldDefaultChanged += Publish;
        }

        Publish( );
    }

    /// <summary>
    /// The feed of the Settings window on Windows, which reports the default session file <paramref name="files"/> holds; null for About and on
    /// other systems, where <paramref name="files"/> is not asked for.
    /// </summary>
    internal static PreviewMonitorFeed? ForSettings( PreviewPanel panel, OperationRequest request, Func<PreviewSessionFiles?> files ) =>
        OperatingSystem.IsWindows( ) && request is LaunchConfigurator ? new( panel, files( ) ) : null;

    internal async Task FeedAsync( Stream stream, CancellationToken stop )
    {
        using var output = new StreamWriter( stream, leaveOpen: true );
        await foreach ( var snapshot in _snapshots.Reader.ReadAllAsync( stop ).ConfigureAwait( false ) )
        {
            await output.WriteLineAsync( MonitorDiscoveryProtocol.Write( snapshot ).AsMemory( ), stop ).ConfigureAwait( false );
            await output.FlushAsync( stop ).ConfigureAwait( false );
        }
    }

    private void Changed( object? sender, EventArgs args )
    {
        _topology = null;
        ScheduleReport( );
    }

    private void ScheduleReport( ) => _scheduledReport ??= DispatcherTimer.RunOnce( ( ) =>
    {
        _scheduledReport = null;
        Publish( );
    }, TimeSpan.FromMilliseconds( 250 ) );

    private void Publish( )
    {
        _topology ??= _panel.ReadMonitorDiscovery( );
        _snapshots.Writer.TryWrite( _topology with
        {
            WindowsPreviewReport = _panel.DescribeWindowsPreviewReport( ),
            WindowsHeldSession = _files?.HeldDefaultPath
        } );
    }

    public void Dispose( )
    {
        _panel.MonitorDiscoveryChanged -= Changed;
        _panel.WindowsPreviewReportChanged -= ScheduleReport;
        if ( _files is not null )
        {
            _files.HeldDefaultChanged -= Publish;
        }

        _scheduledReport?.Dispose( );
        _snapshots.Writer.TryComplete( );
    }
}
