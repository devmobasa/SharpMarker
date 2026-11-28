using SharpMarker.Interaction.Localization;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>Invariant session diagnostics for startup exceptions and logging, separate from selected display catalogues.</summary>
internal static class SessionDiagnosticText
{
    private static SessionFailureText Diagnostic { get; } = new EnglishSessionFailureText( );

    internal static string Describe( LoadError error ) => Diagnostic.LoadErrors[error];

    internal static string Describe( SessionOperationResult result ) => Diagnostic.For( result );

    internal static string DescribeOperation( SessionFileDelivery delivery ) =>
        SessionFailureText.FormatOperation( delivery, UiText.English, Diagnostic );
}
