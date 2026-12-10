namespace SharpMarker.Config;

/// <summary>Command-line tokens of the executable that other code passes to it: the compositor bind builders and Settings' doctor reader.</summary>
public static class CommandLineNames
{
    public const string DaemonToggle = "--daemon-toggle";

    public const string DaemonAction = "--daemon-action";

    public const string Doctor = "--doctor";

    public const string Version = "--version";

    public const string VersionShort = "-V";

    /// <summary>With <see cref="Doctor"/>, the report as JSON.</summary>
    public const string Json = "--json";
}
