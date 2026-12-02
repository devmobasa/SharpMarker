namespace SharpMarker.Config;

public static class MacPreviewProtocol
{
    public const string StartupProbeOption = "--startup-probe";

    public const string SoftwareOption = "--software";

    public const string StartupReady = "Wayscriber Mac startup probe: rendered";

    public const string BackendPrefix = "Active rendering backend: ";

    /// <summary>
    /// Starts the app as a person would, with its real panel and adapters, and quits once the panel has rendered and is ready. It takes the
    /// isolated root whose home the app must run in.
    /// </summary>
    public const string LaunchCheckOption = "--launch-check";

    public const string LaunchReady = "Wayscriber Mac launch check: panel ready";
}
