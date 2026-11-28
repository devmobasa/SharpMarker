namespace SharpMarker.Services.Capture;

/// <summary>Workers await owner acknowledgement before opening interactive UI or delivering acquired pixels.</summary>
public sealed record AcquisitionLifecycle( Func<CancellationToken, Task> PixelsAcquired, Func<CancellationToken, Task> InteractiveRequested );
