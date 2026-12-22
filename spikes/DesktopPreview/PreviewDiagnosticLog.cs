namespace SharpMarker.DesktopPreview;

/// <summary>
/// Records a failure the user sees no cause for, or only a general notice of, in the host's own log. The host keeps only metadata, the event
/// name and the error's type, because an error's message can hold a path or text from a drawing. A failure without an exception has no type.
/// </summary>
internal delegate void PreviewDiagnosticLog( string name, Exception? error );
