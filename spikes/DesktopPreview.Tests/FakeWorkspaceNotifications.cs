using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>Workspace notifications a test publishes by hand, in place of AppKit's.</summary>
internal sealed class FakeWorkspaceNotifications : IMacWorkspaceNotifications
{
    internal Action<PreviewLifecycleSignal>? Publish { get; private set; }

    internal int Registrations { get; private set; }

    internal int Removals { get; private set; }

    public void Register( Action<PreviewLifecycleSignal> publish )
    {
        Registrations++;
        Publish = publish;
    }

    public void Dispose( ) => Removals++;
}
