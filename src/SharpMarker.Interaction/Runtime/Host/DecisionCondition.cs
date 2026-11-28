using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>The owner supplies facts, a stable identity and the existing action that resolves a lasting condition.</summary>
public sealed record DecisionCondition( DecisionKind Kind, string Identity, WorkerNotice Notice, DecisionResolution Resolution,
    ConfiguratorFieldTarget? Field = null );

public enum DecisionResolution
{
    Settings, Sessions, SaveAs, Presets, Shortcuts
}
