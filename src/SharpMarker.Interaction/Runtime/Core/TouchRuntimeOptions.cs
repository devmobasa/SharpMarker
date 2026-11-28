namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>A sequence's immutable touch settings, translated at Interaction's configuration boundary.</summary>
public sealed record TouchRuntimeOptions( bool Gestures = false, bool TwoFingerTapUndo = true, bool ThreeFingerTapRedo = false,
    bool OneFingerMovesView = false, bool ReducedMotion = false );
