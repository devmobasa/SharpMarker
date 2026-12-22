namespace SharpMarker.Configurator;

/// <summary>
/// How Settings presents one setting: an optional label replacing the key's caption, a one-line description and a unit. The keywords are
/// words people search for that neither the label nor the description uses. Settings never shows them.
/// </summary>
public sealed record SettingText( string Description, string? Unit = null, string? Label = null, string? Note = null, string? Keywords = null );
