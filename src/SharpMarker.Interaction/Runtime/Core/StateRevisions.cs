namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// The state revisions at one moment. Each counts the changes of the state it covers, so a retained surface keys what it built on the few
/// it reads instead of copying every input it shows; <c>AppState.Revisions</c> says what each covers.
/// </summary>
internal readonly record struct StateRevisions( long Session, long Tools, long Selection, long Toolbar, long Chrome, long View );
