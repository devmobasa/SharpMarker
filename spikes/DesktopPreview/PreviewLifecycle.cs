namespace SharpMarker.DesktopPreview;

internal enum PreviewLifecycleSignal
{
    MachineSleep,
    MachineWake,
    DisplaysSleep,
    DisplaysWake,
    SessionInactive,
    SessionActive,
    SpaceChanged,
    FocusLost,
    ApplicationDeactivated
}

internal interface IPreviewLifecycleSource : IDisposable
{
    event Action<PreviewLifecycleSignal> Changed;
}

internal enum PreviewLifecycleAction
{
    CancelContact,
    CancelSpaceContact,
    Hide
}
