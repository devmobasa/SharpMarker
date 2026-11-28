namespace SharpMarker.Interaction.Notices;

/// <summary>
/// The button a failure notice offers, after Wayscriber's Settings, Shortcuts and Edit buttons on its failure toasts. Each opens Settings
/// where the failure can be put right, through the command that opens that place.
/// </summary>
public enum SettingsButton
{
    /// <summary>Settings: a configuration that could not be read or applied.</summary>
    Settings,

    /// <summary>Shortcuts, on the Keybindings page: a configuration whose only invalid values are keybindings.</summary>
    Shortcuts,

    /// <summary>Edit, on the Keybindings page: a changed shortcut that could not be saved.</summary>
    EditShortcuts,

    /// <summary>Edit, on the Presets and colours page: a style library that could not be saved or read.</summary>
    EditPresets,

    /// <summary>Settings, on the Session page: a session, or a session setting, that could not be saved or read.</summary>
    Session
}
