using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>
/// Another monitor taking part, as a capture of it draws the overlay's drawing over it: its output's name, the viewport it shows the
/// canvas in, at 100% and at its own place, and the page it keeps of its own, if any.
/// </summary>
public sealed record MonitorView( string Output, Viewport Viewport, SceneId? Page );
