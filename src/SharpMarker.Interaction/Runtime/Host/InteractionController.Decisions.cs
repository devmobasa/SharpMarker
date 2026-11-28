using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Notices;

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
}
