using System.Collections.Immutable;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// How a row's label is drawn besides plain: a font picker row's sample in its own face, or a palette row's search matches. A row has at
/// most one, so one slot holds either and every widget visual, allocated on each frame of a toolbar drag, keeps its size.
/// </summary>
public abstract record LabelDecoration;

/// <summary>A row's label in pieces, the parts a search matched emphasised.</summary>
public sealed record LabelEmphasis( ImmutableArray<LabelRun> Runs ) : LabelDecoration;

/// <summary>A piece of a row's label: the pieces a search matched are emphasised, the rest are drawn as usual.</summary>
public readonly record struct LabelRun( string Text, bool Emphasised );
