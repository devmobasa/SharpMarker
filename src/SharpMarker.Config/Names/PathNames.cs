namespace SharpMarker.Config;

public static partial class PathNames
{
    public const string ConfigJson = "config.json";

    /// <summary>The .NET host's file name, which runs a managed build of either executable.</summary>
    public const string Dotnet = "dotnet";

    public const string Local = ".local";

    public const string Lock = ".lock";

    public const string OnboardingJson = "onboarding.json";

    public const string CaptureRecentsJson = "capture-recents.json";

    public const string PaletteRecentsJson = "palette-recents.json";

    public const string Owner = ".owner";

    public const string Sessions = "sessions";

    /// <summary>
    /// The recent-session list's file name. It is not Wayscriber 0.9's own <c>sessions.json</c>, so the two never share a file even when the
    /// state folder is its data folder.
    /// </summary>
    public const string RecentSessionsJson = "recent-sessions.json";

    public const string Wayscriber = "wayscriber";

    public const string WayscriberDesktop = "wayscriber.desktop";

    public const string WayscriberService = "wayscriber.service";

    /// <summary>A saved session's file extension.</summary>
    public const string SessionExtension = ".wayscriber";

    public const string StylesJson = "styles.json";

    public const string UiJson = "ui.json";
}
