namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>What a name prompt asks for.</summary>
/// <param name="Label">The label that stays above the field.</param>
/// <param name="Hint">What the status line says as the prompt opens, unless <see cref="Announce"/> is off.</param>
/// <param name="Current">The present name, which the prompt opens with selected; keeping it changes nothing.</param>
internal sealed record NameRequest( string Label, string Hint, string Current = "" )
{
    internal Func<string, bool>? Validate { get; init; }

    /// <summary>A press outside keeps what was typed, as Enter does.</summary>
    internal bool AcceptOutside { get; init; } = true;

    /// <summary>Enter on an empty field keeps the prompt open and says that a name needs a character.</summary>
    internal bool Required { get; init; }

    internal bool Announce { get; init; } = true;
}
