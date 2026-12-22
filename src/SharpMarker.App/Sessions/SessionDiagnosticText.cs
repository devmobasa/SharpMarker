using SharpMarker.Interaction.Localization;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>Invariant session diagnostics for logging, separate from selected display catalogues.</summary>
internal static class SessionDiagnosticText
{
    private static SessionFailureText Diagnostic { get; } = new EnglishSessionFailureText( );

    internal static string Describe( LoadResult result ) => Diagnostic.For( SessionFailureReason.Of( result ) );

    internal static string Describe( SessionOperationResult result ) => Diagnostic.For( SessionFailureReason.Of( result ) );

    internal static string DescribeOperation( SessionFileDelivery delivery ) =>
        SessionFailureText.FormatOperation( delivery, UiText.English, Diagnostic );
}
