namespace SharpMarker.Proofs;

internal static partial class RegexPatterns
{
    internal const string CapturePhasePhaseWOpOpDClockClockDNowNsNowDPresentedNsPresentedD =
        "\\[capture\\] phase=(?<phase>\\w+) op=(?<op>\\d+) clock=(?<clock>\\d+) now_ns=(?<now>-?\\d+) presented_ns=(?<presented>-?\\d+)";

    internal const string ViewFrame09N = "\\[view-frame ([0-9:.]+)\\] ([^\\n]+)";

    internal const string WlSurfaceDAttach = "wl_surface[#@](\\d+)\\.attach\\(([^,]+),";

    internal const string WS = "(\\w+)=([^\\s]*)";
}
