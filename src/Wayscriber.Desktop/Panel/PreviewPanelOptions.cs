using Wayscriber.Config.Storage;

namespace Wayscriber.Desktop;

internal sealed record PreviewPanelOptions( bool Windowed )
{
    internal string? SettingsPath { get; init; }

    internal bool ProfileAvailable { get; init; } = true;

    internal bool WindowedSample { get; init; } = true;
}

internal sealed record PreviewPanelServices
{
    internal IPreviewDialogs? Dialogs { get; init; }

    internal IPreviewLifecycleSource? Lifecycle { get; init; }

    internal IPreviewDisplays? Displays { get; init; }

    internal IPreviewComposition? Composition { get; init; }

    internal IPreviewClipboard? Clipboard { get; init; }

    internal PreviewShortcutRegister? ShortcutRegister { get; init; }

    internal PreviewTemporaryShortcutRegister? TemporaryF6 { get; init; }

    internal TimeProvider? Time { get; init; }

    internal FileOperations? Files { get; init; }
}
