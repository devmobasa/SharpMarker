namespace SharpMarker.Services;

/// <summary>The external names the diagnostics report asks for: portal interfaces, bus names, helper programs and their JSON fields.</summary>
internal static class DoctorNames
{
    internal const string PortalPath = "/org/freedesktop/portal/desktop";

    internal const string FileChooser = "org.freedesktop.portal.FileChooser";

    internal const string OpenUri = "org.freedesktop.portal.OpenURI";

    internal const string GlobalShortcuts = "org.freedesktop.portal.GlobalShortcuts";

    internal const string Bus = "org.freedesktop.DBus";

    internal const string StatusNotifierWatcher = "org.kde.StatusNotifierWatcher";

    internal const string ServiceUnknown = "org.freedesktop.DBus.Error.ServiceUnknown";

    internal const string VersionProperty = "version";

    internal const string TwoStrings = "ss";

    internal const string Tesseract = "tesseract";

    internal const string Ffmpeg = "ffmpeg";

    internal const string Pdftoppm = "pdftoppm";

    internal const string Pdfinfo = "pdfinfo";

    internal const string ScreenRecorder = "gpu-screen-recorder";

    internal const string WlCopy = "wl-copy";

    internal const string WlPaste = "wl-paste";

    internal const string Hyprctl = "hyprctl";

    internal const string Swaymsg = "swaymsg";

    internal const string HyprlandVersion = "version";

    internal const string HyprlandTag = "tag";

    internal const string SwayVersion = "human_readable";

    internal const string OcrLanguageSeparator = "+";

    internal const string ParentDirectory = "..";

    internal const string Proc = "/proc";

    internal const string ProcessDescriptors = "fd";
}
