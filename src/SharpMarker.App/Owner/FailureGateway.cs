using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.App;

internal enum FailureKind { Configuration, StyleLibrary, SessionSave, SettingsWrite }

/// <summary>Owner-thread conditions wait through opening commands, then enter the independent Decision queue.</summary>
internal sealed class FailureGateway( InteractionController controller, Func<bool> openingFinished )
{
    private sealed record HeldFailure( DecisionCondition Condition, Func<bool> IsCurrent );

    private readonly Dictionary<FailureKind, HeldFailure> _held = [];

    internal bool OpeningFinished => openingFinished( );

    internal void Tell( WorkerNotice notice, SettingsButton button, FailureKind kind, Func<bool> isCurrent,
        ConfiguratorFieldTarget? field = null, DecisionResolution? resolution = null )
    {
        var action = resolution ?? Resolution( button );
        var condition = new DecisionCondition( Kind( kind ), notice.ToString( ), notice, action, field );
        _held.Remove( kind );
        if ( OpeningFinished )
        {
            controller.ShowDecision( condition, isCurrent );

            return;
        }

        _held[kind] = new( condition, isCurrent );
    }

    internal void Withdraw( FailureKind kind )
    {
        _held.Remove( kind );
        controller.RemoveDecision( Kind( kind ) );
    }

    internal void AnnounceHeld( )
    {
        foreach ( var (_, failure) in _held.OrderBy( pair => pair.Key ) )
        {
            if ( failure.IsCurrent( ) )
            {
                controller.ShowDecision( failure.Condition, failure.IsCurrent );
            }
        }

        _held.Clear( );
    }

    private static DecisionKind Kind( FailureKind kind ) => kind switch
    {
        FailureKind.Configuration => DecisionKind.Configuration,
        FailureKind.StyleLibrary => DecisionKind.StyleLibrary,
        FailureKind.SessionSave => DecisionKind.SessionSave,
        _ => DecisionKind.SettingsWrite
    };

    private static DecisionResolution Resolution( SettingsButton button ) => button switch
    {
        SettingsButton.Shortcuts or SettingsButton.EditShortcuts => DecisionResolution.Shortcuts,
        SettingsButton.EditPresets => DecisionResolution.Presets,
        _ => DecisionResolution.Settings
    };
}
