namespace SharpMarker.Configurator;

/// <summary>Control names of the generated setting rows: the section and the key name the main control, and its parts add a suffix.</summary>
internal static class FieldNames
{
    internal const string ModifiedPrefix = "modified_";

    internal const string ResetPrefix = "reset_";

    /// <summary>What a font list's name adds to its setting's name.</summary>
    internal const string ListSuffix = "_list";

    /// <summary>What the add button of a font list adds to its setting's name.</summary>
    internal const string AddSuffix = "_add";

    /// <summary>The name of a setting's main control, from its section and its key in the section.</summary>
    internal static string Of( string section, string key ) => section + NameParts.Separator + key;

    /// <summary>The name of the dot that shows a setting differs from its default, from the name of the setting's control.</summary>
    internal static string Modified( string field ) => ModifiedPrefix + field;

    /// <summary>The name of the button that resets a setting, from the name of the setting's control.</summary>
    internal static string Reset( string field ) => ResetPrefix + field;
}
