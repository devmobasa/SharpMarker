using SharpMarker.Domain;

namespace SharpMarker.Interaction.Capture;

/// <summary>
/// A listed window's bounds on its monitor's own desktop at 100%, as the frozen desktop has them, and, when the compositor told it, its
/// whole size in logical pixels.
/// </summary>
public readonly record struct PickerWindow( Rect2 Bounds, Size2? LogicalSize = null );
