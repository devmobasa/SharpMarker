namespace SharpMarker.Configurator;

/// <summary>How Settings presents one setting: an optional label replacing the key's caption, a one-line description and a unit.</summary>
public sealed record SettingText( string Description, string? Unit = null, string? Label = null, string? Note = null );
