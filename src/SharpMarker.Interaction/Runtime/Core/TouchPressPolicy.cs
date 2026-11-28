namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>Whether a canvas press can be retracted, must wait, or belongs to ordinary pointer routing.</summary>
internal enum TouchPressPolicy
{
    Provisional,
    Deferred,
    Ordinary
}
