using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Recording;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Reads the owner's current facts and coalesces changes before publishing a new caption.</summary>
public sealed class TrayStatus
{
    private readonly record struct Inputs( UiText Ui, Document Document, bool Shown, bool PassingThrough, bool Frozen,
        string Tool, RecordingPhase Recording, long RecordingSeconds, ActivityHistory History, long HistoryVersion );

    public static TimeSpan RefreshInterval { get; } = TimeSpan.FromSeconds( 1 );

    private Inputs _published;

    private long? _updatedAt;

    private string _caption = "";

    public bool ShowHiddenBoardAndPage { get; init; } = true;

    public long? RefreshAt { get; private set; }

    public string Capture( InteractionController controller, bool shown, bool passingThrough )
    {
        var state = controller.State;
        var clock = state.Clock;
        var now = clock.Timestamp;
        var recording = state.Recording;
        var running = state.RecordingStage as RunningRecording;
        var seconds = running is null ? 0 : clock.Elapsed( running.Since, now ).Ticks / TimeSpan.TicksPerSecond;
        var history = state.Operations.History;
        var inputs = new Inputs( controller.UiText, state.Session.Document, shown, passingThrough, state.Viewport.Frozen is not null,
            controller.ToolName, recording, seconds, history, history.Version );

        RefreshAt = null;
        if ( inputs != _published )
        {
            if ( _updatedAt is { } last && CanCoalesce( inputs ) && clock.Elapsed( last, now ) < RefreshInterval )
            {
                RefreshAt = clock.After( last, RefreshInterval );

                return _caption;
            }

            _caption = Caption( inputs ).ReplaceLineEndings( LocalNames.SingleLineSeparator );
            _updatedAt = now;
            _published = inputs;
        }

        if ( running is not null )
        {
            RefreshAt = clock.After( running.Since, TimeSpan.FromSeconds( seconds + 1 ) );
        }

        return _caption;
    }

    private bool CanCoalesce( Inputs next ) =>
        next.Ui.Language == _published.Ui.Language && (ShowHiddenBoardAndPage || next.Shown || !_published.Shown);

    private string Caption( Inputs inputs ) => inputs.Recording switch
    {
        RecordingPhase.Starting => inputs.Ui.TrayStatus.Starting,
        RecordingPhase.Recording => inputs.Ui.TrayStatus.Recording( TimeSpan.FromSeconds( inputs.RecordingSeconds ) ),
        RecordingPhase.Finishing => inputs.Ui.TrayStatus.Finishing,
        _ => OverlayCaption( inputs )
    };

    private string OverlayCaption( Inputs inputs )
    {
        var activity = RunningActivity( inputs.Ui, inputs.History );
        if ( activity is not null )
        {
            return activity;
        }

        if ( !inputs.Shown && !ShowHiddenBoardAndPage )
        {
            return inputs.Ui.TrayStatus.Hidden;
        }

        if ( inputs.Shown && inputs.Frozen )
        {
            return inputs.Ui.TrayStatus.Frozen;
        }

        var document = inputs.Document;
        var board = document.ActiveBoard.Name;
        if ( inputs.Shown && !inputs.PassingThrough )
        {
            return inputs.Ui.TrayStatus.Drawing( inputs.Tool, board );
        }

        var (page, count) = document.PagePlace( document.Active );

        return inputs.Ui.TrayStatus.BoardAndPage( inputs.Shown, board, page + 1, count, document.Active.Name );
    }

    private static string? RunningActivity( UiText ui, ActivityHistory history )
    {
        for ( var index = 0; index < history.Count; index++ )
        {
            var entry = history[index];
            if ( entry.State == ActivityState.Running )
            {
                var name = entry.Kind is { } kind ? ui.Activity.Name( kind ) : entry.Name;
                var label = string.Join( StatusVisual.Separator, name, ui.Activity.State( entry.State ) );

                return entry.Total > 0 ? string.Join( StatusVisual.Separator, label, ui.Activity.Progress( entry.Done, entry.Total ) ) : label;
            }
        }

        return null;
    }
}

file static class LocalNames
{
    internal const string SingleLineSeparator = " ";
}
