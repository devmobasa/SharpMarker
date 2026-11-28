namespace SharpMarker.DesktopPreview;

/// <summary>
/// Records a failure that nothing awaits in the host's diagnostic log under an event name. The host keeps only metadata, such as the
/// error's type, never paths or drawing content. Without a log, the preview writes the failure to standard error.
/// </summary>
internal delegate void PreviewDiagnosticLog( string name, Exception error );
