using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Notices;

/// <summary>
/// A button a notice offers: the name its display node is keyed by, its label, and what pressing it does. A button only reaches what the
/// overlay already does: a command, run as its key would run it, or on the saved toast copying the file's path or opening its folder.
/// </summary>
internal sealed record NoticeAction( string Name, string Label, Func<Outcome> Run );
