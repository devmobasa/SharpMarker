using System.Collections.Immutable;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// A footer drawn as keys: an optional lead at its start, such as why the chosen row cannot run, then at its end each action's name
/// with its key in a keycap. The footer's label still holds the same words as one line, for a narrow panel and for tests.
/// </summary>
public sealed record KeyHints( string? Lead, ImmutableArray<KeyHint> Hints ) : LabelDecoration;

/// <summary>An action a key does from a footer, such as Run and Enter.</summary>
public readonly record struct KeyHint( string Label, string Key );
