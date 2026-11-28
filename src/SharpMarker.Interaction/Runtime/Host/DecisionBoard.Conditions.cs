using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class DecisionBoard
{
    private readonly Dictionary<DecisionKind, OwnedCondition> _conditions = [];

    internal void ConditionFound( DecisionCondition condition, Func<bool>? isCurrent )
    {
        if ( condition is { Kind: DecisionKind.SessionStorage, Notice: StorageDecisionNotice storage } )
        {
            var identity = string.Create( CultureInfo.InvariantCulture, $"{owner.State.Session.Info.Id}:{storage.ThresholdMiB}" );
            condition = condition with { Identity = identity };
        }

        _conditions[condition.Kind] = new( condition, isCurrent );
        Offer( ConditionDecision( condition ) );
    }

    private Decision ConditionDecision( DecisionCondition condition )
    {
        var text = owner.UiText;
        var label = condition.Resolution switch
        {
            DecisionResolution.Sessions => text.Decisions.OpenSessions,
            DecisionResolution.SaveAs => text.Sessions.SaveAs,
            DecisionResolution.Presets => text.Feedback.Edit,
            DecisionResolution.Shortcuts => text.Feedback.Shortcuts,
            _ => text.Feedback.Settings
        };

        DecisionAction action = new( condition.Resolution.ToString( ), label, DecisionRole.Primary,
            ( ) => Resolve( condition ), Answers: false );

        return new( condition.Kind, condition.Identity, condition.Notice.Format( text ), [action] );
    }

    private Outcome Resolve( DecisionCondition condition ) => condition.Resolution switch
    {
        DecisionResolution.Sessions => owner.Execute( CommandNames.OpenSessionPanel ),
        DecisionResolution.SaveAs => owner.Sessions.Request( SessionFileAction.SaveAs, saveOriginal: false ),
        DecisionResolution.Presets => owner.Execute( CommandNames.OpenConfiguratorPresets ),
        DecisionResolution.Shortcuts => owner.Execute( CommandNames.OpenConfiguratorKeybindings ),
        _ => owner.Chrome.OpenConfigurator( condition.Field?.Section, condition.Field )
    };

    private void RetireConditions( )
    {
        foreach ( var (kind, condition) in _conditions )
        {
            if ( condition.IsCurrent?.Invoke( ) == false )
            {
                Remove( kind );
            }
        }

        RefreshDocumentConditions( );
    }

    private sealed record OwnedCondition( DecisionCondition Value, Func<bool>? IsCurrent );
}
