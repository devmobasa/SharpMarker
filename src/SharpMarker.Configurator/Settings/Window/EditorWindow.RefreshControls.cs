using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// Bringing the window up to date after an edit. The controls follow at once, but only those an edit can have changed; the status, markers
/// and counts follow at once for the first edit of a frame, and once more for the edits after it in the same frame, as a slider drag or a
/// colour wheel sends many.
/// </summary>
public sealed partial class EditorWindow
{
    /// <summary>The snapshot the controls show, which the next refresh compares with to find the sections that changed.</summary>
    private ConfigSnapshot? _shown;

    private bool _statusQueued;

    private bool _statusStale;

    /// <summary>The snapshot of the document's current configuration, which every refresh after an edit shares; the session keeps it.</summary>
    internal ConfigSnapshot Snapshot => _session.Snapshot;

    /// <summary>After an edit of the draft: the controls at once, and the status as soon as the frame's edits allow.</summary>
    private void RefreshAfterEdit( )
    {
        RefreshControls( );
        RefreshStatusSoon( );
    }

    /// <summary>
    /// Brings the controls up to date with the draft. A plain control shows only its own setting, so only those of the sections that changed
    /// since the last refresh are written. A field with its own show runs it after every change, as such a field can draw other sections,
    /// as a position picker draws the other chrome, and compares what it shows itself.
    /// </summary>
    private void RefreshControls( )
    {
        var snapshot = Snapshot;
        var shown = _shown;
        _shown = snapshot;
        if ( ReferenceEquals( shown, snapshot ) )
        {
            return;
        }

        _quiet.Run( ( ) => ShowFields( shown, snapshot ) );
        _toolbar?.ShowLayouts( snapshot.Config.Toolbar );
        _monitors.Show( snapshot.Config.Overlay );
        _drawingPreview?.Refresh( );
        RefreshPrerequisites( snapshot, section => SettingsJson.HasChanged( shown, snapshot, section ) );
        foreach ( var preview in _chromePreviews )
        {
            preview.Refresh( );
        }
    }

    /// <summary>The controls of the generated pages whose section changed since <paramref name="shown"/>, and every field with a show of its own.</summary>
    private void ShowFields( ConfigSnapshot? shown, ConfigSnapshot snapshot )
    {
        foreach ( var page in GeneratedPages )
        {
            page.ShowFields( snapshot, SettingsJson.HasChanged( shown, snapshot, page.Section ) );
        }
    }

    /// <summary>
    /// Dims each row of the generated pages that does nothing now, from one snapshot; a row depends on its own section's settings alone, so
    /// only the pages of the sections that <paramref name="changed"/> picks are looked at again.
    /// </summary>
    private void RefreshPrerequisites( ConfigSnapshot snapshot, Func<string, bool> changed )
    {
        foreach ( var page in GeneratedPages )
        {
            if ( changed( page.Section ) )
            {
                page.RefreshPrerequisites( snapshot );
            }
        }
    }


    /// <summary>
    /// The status after an edit. The first edit of a frame refreshes it at once; the edits after it in the same frame mark it stale and share
    /// one refresh when the dispatcher next runs its background work, after the input it has queued.
    /// </summary>
    private void RefreshStatusSoon( )
    {
        Saving.Bar.WithdrawQuestion( );
        if ( _statusQueued )
        {
            _statusStale = true;

            return;
        }

        // Queued first, so an edit that the refresh itself causes marks the status stale rather than refreshing it inside this refresh.
        _statusQueued = true;
        Dispatcher.UIThread.Post( RefreshQueuedStatus, DispatcherPriority.Background );
        RefreshStatus( );
    }

    private void RefreshQueuedStatus( )
    {
        _statusQueued = false;
        if ( _statusStale )
        {
            RefreshStatus( );
        }
    }
}
