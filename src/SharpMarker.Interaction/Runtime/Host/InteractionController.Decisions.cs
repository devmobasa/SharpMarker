using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class InteractionController
{
    public ImmutableArray<AssetId> MissingImages => _runtime.Decisions.MissingAssets;

    public void RemoveMissingImages( ImmutableArray<AssetId> removed )
    {
        _runtime.Decisions.RemoveMissingImages( removed );
        _runtime.SettleWithoutOutcome( );
    }

    public void ObserveSessionLimits( )
    {
        _runtime.Decisions.ObserveSessionLimits( start: true );
        _runtime.SettleWithoutOutcome( );
    }

    public void ShowDecision( DecisionCondition condition, Func<bool>? isCurrent = null )
    {
        _runtime.Decisions.ConditionFound( condition, isCurrent );
        _runtime.SettleWithoutOutcome( );
    }

    public void RemoveDecision( DecisionKind kind )
    {
        _runtime.Decisions.Remove( kind );
        _runtime.SettleWithoutOutcome( );
    }

    public void MissingImagesFound( ImmutableArray<AssetId> assets )
    {
        _runtime.Decisions.MissingImagesFound( assets );
        _runtime.SettleWithoutOutcome( );
    }

    public void ImageRestored( AssetId asset )
    {
        _runtime.Decisions.ImageRestored( asset );
        _runtime.SettleWithoutOutcome( );
    }

    /// <summary>A host without recording metadata still offers the unfinished take.</summary>
    public void RecordingFound( ) => RecordingFound( new( LocalNames.UnfinishedRecording, 1, null, TimeSpan.Zero, 0 ) );

    /// <summary>A worker's inspected recording condition, or no remaining take.</summary>
    public void RecordingFound( RecordingFacts? facts )
    {
        _runtime.Decisions.RecordingFound( facts );
        _runtime.SettleWithoutOutcome( );
    }

    public string? RecordingCondition => State.UnfinishedRecording ? _runtime.Decisions.RecordingCondition : null;

    public void ShowRecoveryNotice( int count, string? condition = null )
    {
        _runtime.Decisions.RecoveriesFound( count, condition );
        _runtime.SettleWithoutOutcome( );
    }
}

file static class LocalNames
{
    internal const string UnfinishedRecording = "unfinished";
}
