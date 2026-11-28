using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Diagnostics;

/// <summary>
/// Asks a helper program for its version, and Tesseract for its installed languages. An absent program is missing; other start errors,
/// failed exits and timeouts are reported with the reason.
/// </summary>
internal static class ToolProbe
{
    private const int OutputBytes = 64 * 1024;

    internal static readonly ImmutableArray<DoctorFeature> TesseractFeatures = [DoctorFeature.CopyTextFromScreen];

    internal static readonly ImmutableArray<DoctorFeature> ClipboardFeatures = [DoctorFeature.Clipboard];

    internal static readonly ImmutableArray<DoctorFeature> ReplayFeatures = [DoctorFeature.ReplayExport];

    internal static readonly ImmutableArray<DoctorFeature> PdfImportFeatures = [DoctorFeature.PdfImport];

    internal static readonly ImmutableArray<DoctorFeature> RecordingFeatures = [DoctorFeature.ScreenRecording];

    internal static readonly ImmutableArray<DoctorFeature> NotificationFeatures = [DoctorFeature.DesktopNotifications];

    /// <summary>An optional program that answers <paramref name="argument"/> with its version, on its output or on its error stream.</summary>
    internal static async Task<DoctorTool> OptionalAsync( IProcessRunner runner, string program, string argument, ImmutableArray<DoctorFeature> features,
        TimeSpan deadline, CancellationToken stop )
    {
        var version = await RunAsync( runner, program, [argument], deadline, stop )
            .ConfigureAwait( false );

        return Tool( program, version, features );
    }

    internal static async Task<DoctorTool> ClipboardAsync( IProcessRunner runner, string program, TimeSpan deadline, CancellationToken stop )
    {
        var version = await RunAsync( runner, program, ["--version"], deadline, stop )
            .ConfigureAwait( false );

        return Tool( program, version, ClipboardFeatures );
    }

    /// <param name="configured">The configured OCR languages, such as <c>eng+deu</c>; each one without installed data is reported.</param>
    /// <returns>
    /// Tesseract as found; when it answers with its version but not its languages, it stays found and <see cref="DoctorTool.Detail"/>
    /// says why the languages are unknown.
    /// </returns>
    internal static async Task<DoctorTool> TesseractAsync( IProcessRunner runner, string program, string configured, TimeSpan deadline,
        CancellationToken stop )
    {
        var version = RunAsync( runner, program, ["--version"], deadline, stop );
        var languages = RunAsync( runner, program, ["--list-langs"], deadline, stop );
        var versionResult = await version.ConfigureAwait( false );
        var languagesResult = await languages.ConfigureAwait( false );

        var tool = Tool( DoctorNames.Tesseract, versionResult, TesseractFeatures );
        if ( tool.State != DoctorToolState.Found )
        {
            return tool;
        }

        if ( !languagesResult.Success )
        {
            return tool with { Detail = FailureDetail( languagesResult ) };
        }

        var installed = Languages( languagesResult );

        return tool with { Languages = installed, MissingLanguages = MissingLanguages( configured, installed ) };
    }

    private static Task<ProcessResult> RunAsync( IProcessRunner runner, string program, IReadOnlyList<string> arguments, TimeSpan deadline,
        CancellationToken stop ) => runner.RunAsync( program, arguments, new( deadline, OutputBytes, Lifetime: ChildLifetime.Owned ), cancellationToken: stop );

    private static DoctorTool Tool( string program, ProcessResult result, ImmutableArray<DoctorFeature> features )
    {
        if ( result.ExecutableMissing )
        {
            return new( program, DoctorToolState.Missing, null, [], [], features, null );
        }

        if ( !result.Success )
        {
            return new( program, DoctorToolState.Failed, null, [], [], features, FailureDetail( result ) );
        }

        return new( program, DoctorToolState.Found, Version( program, FirstLine( result ) ), [], [], features, null );
    }

    /// <summary>A version line that starts with the program's own name, as Tesseract's does, is shown without it.</summary>
    private static string? Version( string program, string? line )
    {
        var prefix = program + ' ';

        return line?.StartsWith( prefix, StringComparison.Ordinal ) is true ? line[prefix.Length..] : line;
    }

    private static string FailureDetail( ProcessResult result )
    {
        if ( result.Failure == ProcessFailure.Start && FirstLine( result ) is { } reason )
        {
            return reason;
        }

        return result.Failure?.ToString( ) ?? FirstLine( result ) ?? result.ExitCode.ToString( CultureInfo.InvariantCulture );
    }

    /// <summary>Older Tesseract releases print their version on standard error, so either stream may hold it.</summary>
    internal static string? FirstLine( ProcessResult result ) => Lines( result.Text )
        .Concat( Lines( result.Error ) )
        .FirstOrDefault( );

    /// <summary>
    /// <c>--list-langs</c> prints a heading that names the data folder, then one language per line. Language names have no spaces, so a line
    /// with one is the heading, whichever stream it is on.
    /// </summary>
    internal static ImmutableArray<string> Languages( ProcessResult result ) =>
    [
        .. Lines( result.Text )
            .Where( line => !line.Any( char.IsWhiteSpace ) )
            .Order( StringComparer.Ordinal )
    ];

    internal static ImmutableArray<string> MissingLanguages( string configured, ImmutableArray<string> installed ) =>
    [
        .. configured
            .Split( DoctorNames.OcrLanguageSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
            .Where( language => !installed.Contains( language, StringComparer.Ordinal ) )
    ];

    private static IEnumerable<string> Lines( string text ) => text
        .Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
}
