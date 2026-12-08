using System.Text.Json;
using Avalonia.Input;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The global drawing shortcuts: their saved settings and registrations, the choice the controls record before Apply, and the hold that a
/// held shortcut keeps on the engine. The panel shows the choices and turns a press into Draw or Pass through.
/// </summary>
internal sealed class PreviewShortcuts : IDisposable
{
    private readonly IPreviewShortcutsHost _host;

    private readonly PreviewSession _session;

    private readonly TimeProvider _readinessTime;

    private readonly string _settingsPath;

    private readonly PreviewShortcutRegister? _registerShortcut;

    private readonly Dictionary<PreviewShortcutAction, IPreviewShortcutRegistration> _registrations = [];

    private readonly Dictionary<PreviewShortcutAction, PreviewShortcut?> _pendingShortcuts = [];

    private PreviewSettings _shortcutSettings = PreviewSettings.Default;

    private bool _loadingShortcut;

    private bool _initializedShortcuts;

    private PreviewShortcutAction? _recordingAction;

    private object? _shortcutPress;

    private ITimer? _holdDeadline;

    private (InteractionController Controller, long Generation)? _shortcutHold;

    internal PreviewShortcuts( IPreviewShortcutsHost host, PreviewSession session, string settingsPath, PreviewShortcutRegister? shortcutRegister,
        TimeProvider readinessTime )
    {
        _host = host;
        _session = session;
        _settingsPath = settingsPath;
        _registerShortcut = shortcutRegister;
        _readinessTime = readinessTime;
    }

    internal PreviewShortcut DrawingShortcut => _shortcutSettings.Shortcut;

    internal PreviewShortcut? ShortcutFor( PreviewShortcutAction action ) => _shortcutSettings.Get( action );

    /// <summary>The action whose shortcut the controls are recording; null while none is.</summary>
    internal PreviewShortcutAction? RecordingAction => _recordingAction;

    /// <summary>The shortcut recorded for <paramref name="action"/>, which Apply saves.</summary>
    internal PreviewShortcut? PendingShortcut( PreviewShortcutAction action ) => _pendingShortcuts[action];

    internal async Task InitializeShortcutAsync( bool readSaved = true )
    {
        if ( _loadingShortcut || _initializedShortcuts || _host.Quitting )
        {
            return;
        }

        _loadingShortcut = true;
        var settings = PreviewSettings.Default;
        try
        {
            if ( readSaved )
            {
                settings = await Task.Run( ( ) => PreviewFileIO.LoadShortcuts( _settingsPath ) );
            }
        }
        catch ( Exception error ) when ( error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException )
        {
            _host.ReportStatus( "Could not load shortcut settings. Using the default. " + error.Message );
        }
        finally
        {
            _loadingShortcut = false;
        }

        if ( _host.Quitting )
        {
            return;
        }

        _initializedShortcuts = true;
        _shortcutSettings = settings;
        var reports = new List<string>( );
        foreach ( var action in Enum.GetValues<PreviewShortcutAction>( ) )
        {
            _pendingShortcuts[action] = settings.Get( action );
            reports.Add( RegisterInitialShortcut( action ) );
            RefreshShortcutChoice( action );
        }

        _host.ReportShortcutStatus( string.Join( Environment.NewLine, reports ) );
        _host.RefreshPassthroughNotice( );
    }

    private string RegisterInitialShortcut( PreviewShortcutAction action )
    {
        var gesture = ShortcutFor( action );
        if ( gesture is null )
        {
            return $"{ShortcutCaption( action )} · not set";
        }

        var registration = RegisterShortcut( action, gesture.Value, out var status );
        if ( registration is null )
        {
            return $"{ShortcutCaption( action )} · {DisplayShortcut( gesture )} unavailable ({ShortcutFailure( status )}).";
        }

        _registrations.Add( action, registration );

        return $"{ShortcutCaption( action )} · {DisplayShortcut( gesture )}";
    }

    internal Task<bool> ApplyShortcutAsync( PreviewShortcut gesture ) => ApplyShortcutAsync( PreviewShortcutAction.Toggle, gesture );

    internal async Task<bool> ApplyShortcutAsync( PreviewShortcutAction action, PreviewShortcut? gesture )
    {
        if ( _host.Busy || _host.Quitting || _loadingShortcut || !TryValidateShortcut( action, gesture ) )
        {
            return false;
        }

        if ( OperatingSystem.IsWindows( ) && !_host.HasProfile )
        {
            _host.ShowShortcutStatus( "The Windows settings profile is unavailable." );

            return false;
        }

        _host.BeginBusy( );
        CancelDrawingShortcut( );
        _recordingAction = null;
        IPreviewShortcutRegistration? candidate = null;
        try
        {
            var changed = gesture != ShortcutFor( action ) || !_registrations.ContainsKey( action );
            if ( gesture is { } chosen && changed )
            {
                candidate = RegisterShortcut( action, chosen, out var status );
                if ( candidate is null )
                {
                    var reason = ShortcutFailure( status );
                    _host.ShowShortcutStatus( $"{DisplayShortcut( chosen )} is unavailable ({reason}). The previous shortcut is unchanged." );

                    return false;
                }
            }

            var settings = _shortcutSettings.With( action, gesture );
            await Task.Run( ( ) => PreviewFileIO.SaveShortcuts( _settingsPath, settings ) );
            if ( _host.Quitting )
            {
                return false;
            }

            AcceptShortcut( action, settings, candidate );
            candidate = null;

            return true;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            _host.ShowShortcutStatus( "Could not save the shortcut. The previous shortcut is unchanged. " + error.Message );

            return false;
        }
        finally
        {
            candidate?.Dispose( );
            _host.EndBusy( );
        }
    }

    private void AcceptShortcut( PreviewShortcutAction action, PreviewSettings settings, IPreviewShortcutRegistration? candidate )
    {
        var gesture = settings.Get( action );
        if ( candidate is not null || gesture is null )
        {
            if ( _registrations.Remove( action, out var previous ) )
            {
                previous.Dispose( );
            }

            if ( candidate is not null )
            {
                _registrations.Add( action, candidate );
            }
        }

        _shortcutSettings = settings;
        _pendingShortcuts[action] = gesture;
        RefreshShortcutChoice( action );
        _host.ReportShortcutStatus( $"{ShortcutCaption( action )} · {DisplayShortcut( gesture )}" );
        _host.RefreshPassthroughNotice( );
    }

    internal PreviewShortcut? RegisteredShortcut( PreviewShortcutAction action ) =>
        _registrations.ContainsKey( action ) ? ShortcutFor( action ) : null;

    public void Dispose( )
    {
        foreach ( var shortcut in _registrations.Values )
        {
            shortcut.Dispose( );
        }

        _registrations.Clear( );
    }

    /// <summary>Ends a held shortcut and any recording, as Hide, mode changes, suspension and shutdown do.</summary>
    internal void CancelInput( )
    {
        CancelDrawingShortcut( );
        foreach ( var shortcut in _registrations.Values )
        {
            shortcut.ResetHeld( );
        }

        _recordingAction = null;
    }

    internal void ResetForLifecycle( )
    {
        foreach ( var shortcut in _registrations.Values )
        {
            shortcut.ResetForLifecycle( );
        }
    }

    internal void PressShortcut( PreviewShortcutAction action )
    {
        if ( _recordingAction is not null )
        {
            if ( ShortcutFor( action ) is { } gesture )
            {
                RecordShortcut( gesture );
            }

            return;
        }

        if ( action == PreviewShortcutAction.Toggle )
        {
            _host.ToggleDrawing( );

            return;
        }

        var repeated = action == PreviewShortcutAction.Hold && _shortcutPress is not null;
        if ( repeated )
        {
            return;
        }

        _host.BeginDrawingShortcut( action );
    }

    internal void ReleaseHoldShortcut( ) => CancelDrawingShortcut( );

    /// <summary>Starts a press; a later press of the hold shortcut replaces it.</summary>
    internal object BeginPress( PreviewShortcutAction action )
    {
        var press = new object( );
        if ( action == PreviewShortcutAction.Hold )
        {
            _shortcutPress = press;
        }

        return press;
    }

    internal bool IsCurrentPress( PreviewShortcutAction action, object press ) =>
        action != PreviewShortcutAction.Hold || ReferenceEquals( press, _shortcutPress );

    internal void ApplyShortcutHold( )
    {
        var controller = _session.Controller;
        var (outcome, generation) = controller.HoldDrawing( );
        if ( generation is { } held )
        {
            _shortcutHold = (controller, held);
            StartHoldDeadline( controller, held );
        }

        _session.Apply( outcome );
    }

    private void StartHoldDeadline( InteractionController controller, long generation )
    {
        _holdDeadline?.Dispose( );
        _holdDeadline = _readinessTime.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) =>
        {
            if ( _shortcutHold == (controller, generation) && controller.AcquiringInput )
            {
                EndShortcutHold( );
            }
        } ), null, TimeSpan.FromSeconds( HoldAcquireSeconds ), Timeout.InfiniteTimeSpan );
    }

    private void CancelDrawingShortcut( )
    {
        _shortcutPress = null;
        EndShortcutHold( );
    }

    private void EndShortcutHold( )
    {
        var hold = _shortcutHold;
        _shortcutHold = null;
        _holdDeadline?.Dispose( );
        _holdDeadline = null;
        if ( hold is { } held && ReferenceEquals( held.Controller, _session.Controller ) )
        {
            _session.Apply( held.Controller.ReleaseDrawing( held.Generation ) );
            _host.RequestFrame( );
        }
    }

    /// <summary>Shows the saved shortcut of <paramref name="action"/> as its recorded choice again.</summary>
    internal void ResetChoice( PreviewShortcutAction action )
    {
        _pendingShortcuts[action] = ShortcutFor( action );
        RefreshShortcutChoice( action );
    }

    internal void StartRecordingShortcut( PreviewShortcutAction action )
    {
        if ( _host.Busy || _loadingShortcut || _host.Quitting )
        {
            return;
        }

        _host.HideOverlay( );
        _recordingAction = action;
        _host.ShowChoice( action, OperatingSystem.IsWindows( )
            ? $"{ShortcutCaption( action )}. {ShortcutRecordingHint} Press Escape to cancel."
            : $"{ShortcutLabel( action )}: press a letter with Control or Command; Escape cancels." );
    }

    internal void CaptureShortcut( KeyEventArgs args, bool pressed )
    {
        if ( _recordingAction is not { } action )
        {
            return;
        }

        args.Handled = true;
        if ( !pressed )
        {
            return;
        }

        if ( args.Key == Key.Escape )
        {
            _recordingAction = null;
            RefreshShortcutChoice( action );

            return;
        }

        var gesture = new PreviewShortcut( args.Key, args.KeyModifiers );
        if ( gesture.IsValid )
        {
            RecordShortcut( gesture );
        }
    }

    internal void RecordShortcut( PreviewShortcut gesture )
    {
        if ( _recordingAction is not { } action )
        {
            return;
        }

        _pendingShortcuts[action] = gesture;
        _host.ShowChoice( action, OperatingSystem.IsWindows( )
            ? $"{ShortcutCaption( action )} · {DisplayShortcut( gesture )}. Choose Apply to save."
            : $"{ShortcutLabel( action )}: {gesture.Display} — choose Apply shortcut" );
        _recordingAction = null;
    }

    internal void StopRecording( ) => _recordingAction = null;

    private void RefreshShortcutChoice( PreviewShortcutAction action )
    {
        if ( action == PreviewShortcutAction.Toggle )
        {
            var registered = RegisteredShortcut( action );
            _session.Profile.RegisteredToggle = registered is null ? null : DisplayShortcut( registered );
        }

        _host.ShowChoice( action, $"{ShortcutCaption( action )} · {DisplayShortcut( _pendingShortcuts[action] )}" );
    }

    internal string DisplayShortcut( PreviewShortcut? gesture ) => gesture is { } shortcut
        ? OperatingSystem.IsWindows( ) ? shortcut.WindowsDisplay : shortcut.Display
        : "not set";

    internal static string ShortcutError( int status ) => OperatingSystem.IsWindows( ) ? $"Windows error {status}" : $"OSStatus {status}";

    /// <summary>Why a shortcut could not be registered: the system's own error, or that this build was composed without global shortcuts.</summary>
    private string ShortcutFailure( int status )
    {
        if ( _registerShortcut is null )
        {
            return $"global shortcuts are not available yet in {PreviewBuild.BuildName}";
        }

        return ShortcutError( status );
    }

    private bool TryValidateShortcut( PreviewShortcutAction action, PreviewShortcut? gesture )
    {
        if ( gesture is { IsValid: false } || action == PreviewShortcutAction.Toggle && gesture is null )
        {
            _host.ShowShortcutStatus( ShortcutRecordingHint );

            return false;
        }

        if ( !_shortcutSettings.With( action, gesture ).IsValid( ) )
        {
            _host.ShowShortcutStatus( "That shortcut is already assigned. The previous shortcut is unchanged." );

            return false;
        }

        return true;
    }

    /// <summary>Registers the shortcut through the platform's registrar; a build composed without one registers nothing.</summary>
    private IPreviewShortcutRegistration? RegisterShortcut( PreviewShortcutAction action, PreviewShortcut gesture, out int status )
    {
        if ( _registerShortcut is not { } register )
        {
            status = 0;

            return null;
        }

        Action? release = action == PreviewShortcutAction.Hold ? ReleaseHoldShortcut : null;

        return register( gesture, ( ) => PressShortcut( action ), out status, release );
    }

    private static string ShortcutRecordingHint => OperatingSystem.IsWindows( )
        ? "Use a letter with Ctrl or Win, optionally Shift and Alt."
        : "Use a letter with Control or Command, optionally Shift and Option.";

    private static string ShortcutCaption( PreviewShortcutAction action ) => $"{ShortcutLabel( action )} (global)";

    internal static string ShortcutLabel( PreviewShortcutAction action ) => action switch
    {
        PreviewShortcutAction.Toggle => "Toggle drawing",
        PreviewShortcutAction.Hold => "Hold to draw",
        PreviewShortcutAction.Stroke => "Draw one stroke",
        PreviewShortcutAction.Passthrough => "Toggle passthrough",
        _ => throw new ArgumentOutOfRangeException( nameof( action ) )
    };

    private const int HoldAcquireSeconds = 1;
}
