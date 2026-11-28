using SharpMarker.Interaction.Operations;
namespace SharpMarker.Interaction.Localization;

/// <summary>Invariant diagnostic rendering of structured worker results; the display path uses the owner's selected UiText.</summary>
internal static class WorkerDiagnosticText
{
    internal static string Describe( WorkerNotice notice ) => notice.FormatDiagnostic( UiText.English );
}
