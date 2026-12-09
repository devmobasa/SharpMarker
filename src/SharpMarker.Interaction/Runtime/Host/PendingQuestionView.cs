using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>What the overlay displays while the caller is waiting for the user to mark.</summary>
public readonly record struct PendingQuestionView( string Text, long Deadline, bool ChipOnly, Func<UiText, string>? Refusal = null );
