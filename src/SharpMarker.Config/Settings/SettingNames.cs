namespace SharpMarker.Config;

public static class SettingNames
{
    /// <summary>The editor hint that names the schema file. Wayscriber reads nothing from it and keeps it on a save.</summary>
    internal const string Schema = "$schema";

    public const string SchemaVersion = "schemaVersion";

    internal const int CurrentSchemaVersion = 1;

    public const string Boards = "boards";

    public const string Session = "session";

    public const string FontSize = "fontSize";

    public const string ToolbarLayout = "toolbar.layout";

    public const string Pdf = "pdf";
}
