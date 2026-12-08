using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Recording;

/// <summary>
/// A recording's stages: said what it is, started, running, and saved. It runs beside the document and never changes it. Its stage is a closed
/// <see cref="RecordingStage"/>, which this drives through <see cref="AppState.ChangeRecording"/>; the chrome a recording hides follows it.
/// </summary>
internal sealed class RecordingLifecycle( InteractionRuntime owner )
{
    private AppState State => owner.State;

    private RecordingStage Stage => State.RecordingStage;

    /// <summary>The commands that deal with recordings, or none for any other.</summary>
    internal Outcome? Command( string name ) => name switch
    {
        CommandNames.RecordScreen => RecordScreen( ),
        CommandNames.RecoverRecording => RecoverRecording( ),
        CommandNames.DiscardRecording => DiscardRecording( ),
        _ => null
    };

    /// <summary>Record screen: offers to start, or ends the one running. Asked again while the offer is open, it keeps that one offer.</summary>
    private Outcome RecordScreen( )
    {
        if ( owner.Publisher.Question is not null )
        {
            State.Notices.Tell( owner.UiText.Capture.QuestionFinishFirst );

            return Outcome.Consumed;
        }

        if ( State.Recording == RecordingPhase.Recording )
        {
            return StopRecording( );
        }

        if ( State.Surfaces.Contains( new( RecordingStartSurface.Name ) ) )
        {
            return Outcome.Consumed;
        }

        // The open card is the offer, so it ends however the card leaves.
        State.Surfaces.Push( new RecordingStartSurface( owner.Panels ) );

        return Outcome.Consumed;
    }

    internal Outcome CancelRecording( )
    {
        State.Surfaces.Remove( new( RecordingStartSurface.Name ) );

        return Outcome.Consumed;
    }

    /// <summary>
    /// The chrome goes before the recorder starts, so that the first frame after the chooser has none of it. A start that is refused changes nothing, as no
    /// completion would ever put it back. The setting is read again, as it may have changed since this was offered.
    /// </summary>
    internal Outcome StartRecording( )
    {
        if ( State.Recording != RecordingPhase.Ready )
        {
            return Outcome.Consumed;
        }

        if ( !State.Config.Capture.Enabled )
        {
            State.Notices.Tell( owner.UiText.Refusals.CaptureIsDisabledInConfig );

            return CancelRecording( );
        }

        State.Surfaces.Remove( new( RecordingStartSurface.Name ) );
        var outcome = owner.Chrome.StartOperation( new RecordingStartCommand( ) { Choosing = true } );
        var start = outcome.Effects
            .OfType<StartScreenRecording>( )
            .FirstOrDefault( );

        if ( start is null )
        {
            return outcome;
        }

        return HideChromeForRecording( start.Operation ).Combine( outcome );
    }

    /// <summary>Another chrome mode ends first, as leaving it does; then the start's stage hides the chrome.</summary>
    private Outcome HideChromeForRecording( OperationId start )
    {
        var outcome = owner.Chrome.LeaveChromeMode( null );
        owner.Chrome.CloseContextSurfaces( );
        owner.CloseToast( );
        State.Notices.Clear( );
        State.ChangeRecording( new RecordingEvent.Started( start ) );
        owner.Toolbar.Refresh( );

        return outcome;
    }

    /// <summary>The first frame arrived. A recorder that has already ended is saved at once rather than shown as running.</summary>
    internal Outcome RecordingStarted( )
    {
        var ended = Stage is StartingRecording { RecorderEnded: true };
        State.ChangeRecording( new RecordingEvent.FirstFrame( State.Clock.Timestamp ) );
        State.Surfaces.Push( new RecordingChipSurface( owner.Panels ) );

        return ended ? StopRecording( ) : Outcome.Consumed;
    }

    /// <summary>The recorder ended by itself. Its take is saved, now or when its start completes. The report of an earlier recording changes nothing.</summary>
    internal Outcome RecorderEnded( OperationId start )
    {
        var running = Stage is RunningRecording;
        State.ChangeRecording( new RecordingEvent.RecorderEnded( start ) );

        return running && Stage is FinishingRecording ? SaveTake( ) : Outcome.Ignored;
    }

    /// <summary>Nothing is recording any more, so the chrome comes back. It stays away until now, as all that shows goes in the video.</summary>
    internal void RecordingOver( )
    {
        var hidden = Stage.HidesChrome;
        State.ChangeRecording( RecordingEvent.Over );
        if ( hidden )
        {
            owner.Chrome.ShowChromeAfterRecording( );
        }
    }

    /// <summary>
    /// Hiding the overlay ends a start: its completion no longer counts, so nothing else would end the recorder. It stays busy until that is done, as a new
    /// recording started meanwhile would share the recorder with the one going. The chrome comes back as the start ends, before the stage waits.
    /// </summary>
    internal Outcome AbandonRecordingStart( )
    {
        if ( Stage is not StartingRecording )
        {
            return Outcome.Ignored;
        }

        RecordingOver( );
        State.ChangeRecording( RecordingEvent.Abandon );

        return Outcome.With( new AbandonScreenRecording( ) );
    }

    internal void RecordingAbandoned( ) => State.ChangeRecording( RecordingEvent.AbandonEnded );

    /// <summary>An operation out of time has no completion that counts, so a recording it left behind is put right here.</summary>
    internal Outcome SettleExpiredRecording( )
    {
        if ( Stage is StartingRecording && !State.Operations.IsBusy( OperationSlot.RecordingStart ) )
        {
            return AbandonRecordingStart( );
        }

        if ( Stage is FinishingRecording { Kind: not RecordingFinish.Abandon } && !State.Operations.IsBusy( OperationSlot.RecordingFinish ) )
        {
            RecordingOver( );
        }

        return Outcome.Ignored;
    }

    internal Outcome StopRecording( )
    {
        State.ChangeRecording( RecordingEvent.Stop );

        return SaveTake( );
    }

    /// <summary>The mark goes, and the take is saved while the chrome stays away.</summary>
    private Outcome SaveTake( )
    {
        State.Surfaces.Remove( new( RecordingChipSurface.Name ) );

        return owner.Chrome.StartOperation( new RecordingFinishCommand( false ) );
    }

    private Outcome RecoverRecording( )
    {
        State.Surfaces.Remove( new( RecordingStartSurface.Name ) );
        owner.Decisions.Remove( Notices.DecisionKind.UnfinishedRecording );
        State.UnfinishedRecording = false;
        State.ChangeRecording( RecordingEvent.Recover );

        return owner.Chrome.StartOperation( new RecordingFinishCommand( true ) );
    }

    private Outcome DiscardRecording( ) => owner.Decisions.ConfirmRecordingDiscard( );

    internal Outcome DeleteRecording( )
    {
        owner.Decisions.Remove( Notices.DecisionKind.UnfinishedRecording );
        State.UnfinishedRecording = false;

        return Outcome.With( new DiscardScreenRecording( ) { Condition = owner.Decisions.RecordingCondition } );
    }
}
