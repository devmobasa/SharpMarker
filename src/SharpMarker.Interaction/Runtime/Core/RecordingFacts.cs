namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>A worker's snapshot of the unfinished takes. The condition identity changes when their set or facts change.</summary>
public sealed record RecordingFacts( string Condition, int Count, DateTimeOffset? Started, TimeSpan Duration, long Bytes );
