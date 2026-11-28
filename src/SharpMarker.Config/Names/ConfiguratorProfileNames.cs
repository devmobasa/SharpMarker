namespace SharpMarker.Config;

/// <summary>Complete companion profile handoff, separate from the Linux --config override.</summary>
public static class ConfiguratorProfileNames
{
    public const string Argument = "--profile";

    public const string CompanionDirectory = "companion";

    /// <summary>The Settings companion's assembly, and its executable in a Linux release, which the Settings command links to.</summary>
    public const string Executable = "SharpMarker.Configurator";

    /// <summary>
    /// The Settings executable in the Windows and macOS bundles, which Task Manager and Activity Monitor show: the command Linux packages
    /// install for Settings. Their builds rename the published executable to it; the assembly it starts keeps its name.
    /// </summary>
    public const string BundledExecutable = "wayscriber-configurator";

    public const string OwnerPipeArgument = "--owner-pipe";

    public const string AboutArgument = "--about";

    public const string BuildArgument = "--app-build";

    public const string SectionArgument = "--section";
}
