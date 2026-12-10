namespace SharpMarker.Config;

/// <summary>Complete companion profile handoff, separate from the Linux --config override.</summary>
public static class ConfiguratorProfileNames
{
    public const string Argument = "--profile";

    public const string CompanionDirectory = "companion";

    /// <summary>The Settings companion's assembly, and the name `dotnet publish` gives its executable; every release renames that file.</summary>
    public const string Executable = "SharpMarker.Configurator";

    /// <summary>
    /// The Settings executable in every release: the Linux release folder and package, where the overlay starts it and the Settings command
    /// links to it, and the Windows and macOS bundles, whose Task Manager and Activity Monitor show it. Each build renames the published
    /// executable to it; the assembly it starts keeps its name.
    /// </summary>
    public const string BundledExecutable = "wayscriber-configurator";

    public const string OwnerPipeArgument = "--owner-pipe";

    public const string AboutArgument = "--about";

    public const string BuildArgument = "--app-build";

    public const string SectionArgument = "--section";

    public const string SearchArgument = "--search";
}
