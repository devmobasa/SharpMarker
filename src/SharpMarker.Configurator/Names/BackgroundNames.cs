using SharpMarker.Services.Integration;

namespace SharpMarker.Configurator;

/// <summary>Control names on the Background page: one button for each setup action, and the status text.</summary>
internal static class BackgroundNames
{
    internal const string OpenShortcuts = "BackgroundOpenShortcuts";

    internal const string Prefix = "background_";

    internal const string Status = "background_status";

    /// <summary>What ends the name of an action's button that only does the action, without enabling the service.</summary>
    internal const string OnlySuffix = "_only";

    /// <summary>The name of an action's button.</summary>
    internal static string Action( SetupAction action, bool enable = true ) => Prefix + action + (enable ? "" : OnlySuffix);
}
