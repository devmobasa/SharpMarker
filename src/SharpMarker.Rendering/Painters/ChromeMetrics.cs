using Tessera.Tokens;

namespace SharpMarker.Rendering.Painters;

/// <summary>Only metrics matching the existing chrome geometry are shared in this palette experiment.</summary>
internal static class ChromeMetrics
{
    internal static readonly float ControlRadius = ( float ) NeutralTokens.Metrics.ControlRadius;

    internal static readonly float SmallRadius = ( float ) NeutralTokens.Metrics.SmallRadius;

    internal static readonly float PreviewPanelRadius = ( float ) NeutralTokens.Metrics.WindowRadius;
}
