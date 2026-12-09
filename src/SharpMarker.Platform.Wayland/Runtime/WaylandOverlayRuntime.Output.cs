using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Platform.Wayland;

public sealed partial class WaylandOverlayRuntime
{
    private const int MaximumOutputLabelCharacters = 32;

    private bool? _pendingOutput;

    private WaylandConnection.OutputHost? _labelledOutput;

    private string? _labelledName;

    private string? _outputLabel;

    private string? _labelledLanguage;

    /// <summary>Queues a move for after native dispatch, so the current input callback never destroys its surface.</summary>
    public void FocusOutput( bool next )
    {
        _pendingOutput ??= next;
        RequestFrame( );
    }

    public string? QuestionOutputUnderPointer( Point2? desktopPointer = null )
    {
        if ( desktopPointer is not { } point )
        {
            return _monitors.PointedOutput;
        }

        string? selected = null;
        foreach ( var output in _connection.Outputs )
        {
            if ( output.Committed is { Name: { } name, Logical: { } logical } && logical.Contains( point ) )
            {
                if ( selected is not null )
                {
                    return null;
                }

                selected = name;
            }
        }

        return selected;
    }

    /// <summary>Moves an admitted question to its selected output. Null means its first configured frame is still due.</summary>
    public bool? PrepareQuestionOutput( string name )
    {
        if ( Toolbar.Surface.CaptureOutput?.Name == name )
        {
            return Toolbar.Mapped ? true : null;
        }

        var target = _connection.Outputs.FirstOrDefault( output => output.Committed?.Name == name );
        if ( target is null || IsOutputBusy )
        {
            return false;
        }

        if ( _monitors.AcrossShowing )
        {
            return _monitors.MoveToQuestionOutput( target ) ? null : false;
        }

        Perform( _controller.PrepareOutputMove( ) );
        _capture.AbandonRestoreWait( );
        ReplaceSurface( Toolbar, target, KeyboardMode( ) );
        RefreshOutputs( );
        RequestFrame( );

        return null;
    }

    private IWaylandShellAdapter CreateShell( string? activationToken = null )
    {
        if ( _protocol == WaylandShellProtocol.LayerShell )
        {
            return new LayerShellAdapter( _logger );
        }

        if ( _protocol == WaylandShellProtocol.XdgShell )
        {
            return new XdgShellAdapter( _logger, _gnome, activationToken );
        }

        throw new InvalidOperationException( "The requested shell protocol is unavailable." );
    }

    /// <summary>Runs on every loop pass, so the label is rebuilt only when the output or its committed name changes.</summary>
    private void RefreshOutputs( )
    {
        // A shared canvas counts only the monitors taking part: Next and Previous monitor never take it to a monitor without a role.
        var connected = _connection.Outputs.Count( );
        var count = _monitors.AcrossShowing ? _monitors.MonitorCount : connected;
        var output = Toolbar.Surface.CaptureHost;
        var name = output?.Committed?.Name;
        if ( !ReferenceEquals( output, _labelledOutput ) || name != _labelledName || _labelledLanguage != _controller.UiText.Language )
        {
            _labelledOutput = output;
            _labelledName = name;
            _labelledLanguage = _controller.UiText.Language;
            _outputLabel = OutputLabel( output, name );
        }

        var label = _outputLabel;
        if ( _controller.State.ActiveOutputName != label || _controller.State.OutputCount != count )
        {
            RequestFrame( );
        }

        _controller.ConfigureOutputs( label, count, _protocol == WaylandShellProtocol.LayerShell || !_gnome, _monitors.MonitorCount, connected );
        _monitors.JoinNewMonitors( );
        _monitors.FollowLayout( );
        _monitors.Policy.KeepActivePage( );
    }

    private string? OutputLabel( WaylandConnection.OutputHost? output, string? name )
    {
        var label = output is not null && string.IsNullOrWhiteSpace( name ) ? _controller.OutputDisplayName( output.GlobalId ) : name;

        return label is { Length: > MaximumOutputLabelCharacters } ? label[..(MaximumOutputLabelCharacters - 1)] + "…" : label;
    }

    /// <summary>
    /// Something under way ties the toolbar to its monitor, so neither Next and Previous monitor nor the pointer moves it: its surface is
    /// closed or unmapped for a dialog, a capture holds the overlay or a direct read runs, an effect waits for a sharp frame, or the
    /// controller holds an operation tied to the monitor, such as a paste still on its way.
    /// </summary>
    private bool IsOutputBusy => Toolbar.Surface is { Closed: true } or { HiddenForDialog: true } ||
                                 _capture.Busy ||
                                 _sharpEffects.Count > 0 ||
                                 _controller.HoldsItsMonitor;

    private void MoveOutput( )
    {
        if ( _pendingOutput is not { } next )
        {
            return;
        }

        _pendingOutput = null;
        RefreshOutputs( );
        var availability = _controller.OutputMoveAvailability( next );
        if ( !availability.Available )
        {
            Perform( _controller.ExecuteOutputMove( next ) );
            RequestFrame( );

            return;
        }

        if ( IsOutputBusy )
        {
            _controller.ReportPlatformNotice( PlatformNoticeId.MonitorMoveBusy );
            RequestFrame( );

            return;
        }

        if ( _monitors.AcrossShowing )
        {
            _monitors.MoveAcross( next );
            RequestFrame( );

            return;
        }

        var outputs = _connection
            .Outputs.OrderBy( output => output.GlobalId )
            .ToArray( );

        var current = Math.Max( 0, Array.IndexOf( outputs, Toolbar.Surface.CaptureHost ) );
        var target = outputs[(current + (next ? 1 : outputs.Length - 1)) % outputs.Length];

        Perform( _controller.PrepareOutputMove( ) );
        ReplaceOutputSurface( target );
        RefreshOutputs( );

        _controller.ReportOutputMoved( _controller.State.ActiveOutputName );
        RequestFrame( );
    }

    private void RecoverDialogRemaps( )
    {
        foreach ( var host in _monitors.Hosts )
        {
            if ( host.Surface.NeedsRemapReplacement )
            {
                _logger.LogInformation( "Replacing overlay surface after a dialog remap received no configure." );
                ReplaceSurface( host, host.Surface.CaptureHost, ReferenceEquals( host, Toolbar ) ? KeyboardMode( ) : OverlayKeyboard.None );
                RequestFrame( );
            }
        }
    }

    private void ReplaceOutputSurface( WaylandConnection.OutputHost target )
    {
        _capture.AbandonRestoreWait( );
        ReplaceSurface( Toolbar, target, _controller.Passthrough && !_controller.DrawingKeyboard ? OverlayKeyboard.None : OverlayKeyboard.Exclusive );
    }

    private void ReplaceSurface( OverlayHost host, WaylandConnection.OutputHost? target, OverlayKeyboard keyboard )
    {
        var replacement = new OverlaySurface( _connection, target, CreateShell( ), _logger, _time, host.Surface.Size );

        var previous = host.ReplaceSurface( replacement, _connection, _options.Fractional, RequestFrame );
        host.Surface.ConfigurePacing( _options.FrameCallbacks );
        _monitors.Watch( host );
        host.Surface.Keyboard( keyboard );
        if ( ReferenceEquals( host, Toolbar ) )
        {
            _seat.ReplaceSurface( host.Surface );
            _capture.DisposeDesktop( );
        }

        previous.Dispose( );
    }
}
