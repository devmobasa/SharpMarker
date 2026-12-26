using Wayscriber.Config;
using Wayscriber.Interaction.Notices;
using Wayscriber.Interaction.Operations;

namespace Wayscriber.Interaction.Runtime.Host;

/// <summary>The owner supplies facts, a stable identity and the existing action that resolves a lasting condition.</summary>
public sealed record DecisionCondition( DecisionKind Kind, string Identity, WorkerNotice Notice, DecisionResolution Resolution,
    ConfiguratorFieldTarget? Field = null );

public enum DecisionResolution
{
    Settings, Sessions, SaveAs, Presets, Shortcuts
}
