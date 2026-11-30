using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.DesktopPreview;
using SharpMarker.Services.Capture;

namespace SharpMarker.WindowsProof;

internal sealed class WindowsTextRecognition( ScreenTextService service, HashSet<string> installedLanguages ) : IPreviewDisplayTextRecognizer
{
    internal const string EngineEnvironment = "WAYSCRIBER_TESSERACT_PATH";

    internal static WindowsTextRecognition? Create( string? explicitEngine, string bundleDirectory )
    {
        var engine = string.IsNullOrWhiteSpace( explicitEngine ) ? Path.Combine( bundleDirectory, BundleDirectory, EngineName ) : explicitEngine;
        if ( !IsLocalEngine( engine ) )
        {
            return null;
        }

        var fullPath = Path.GetFullPath( engine );
        var data = Path.Combine( Path.GetDirectoryName( fullPath )!, DataDirectory );

        return new( new ScreenTextService( NullLogger.Instance, TimeProvider.System, engine: fullPath, tessdataDirectory: data ), ReadLanguages( data ) );
    }

    private static bool IsLocalEngine( string path ) =>
        Path.IsPathFullyQualified( path ) && !IsUncPath( path ) &&
        string.Equals( Path.GetFileName( path ), EngineName, StringComparison.OrdinalIgnoreCase ) && File.Exists( path );

    private static bool IsUncPath( string path ) => path is ['\\' or '/', '\\' or '/', ..];

    private static HashSet<string> ReadLanguages( string data )
    {
        var found = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        try
        {
            foreach ( var path in Directory.EnumerateFiles( data, DataPattern ) )
            {
                found.Add( Path.GetFileNameWithoutExtension( path ) );
            }
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            found.Clear( );
        }

        return found;
    }

    public bool HasLanguages( string languages ) => CaptureConfig.ValidOcrLanguages( languages ) &&
                                                   languages.Trim( ).Split( '+' ).All( installedLanguages.Contains );

    public Task<ScreenTextRead> RecognizePngAsync( ReadOnlyMemory<byte> png, string languages, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        return HasLanguages( languages )
            ? service.RecognizePngAsync( png, languages, stop )
            : Task.FromResult( new ScreenTextRead( null, ScreenTextOutcome.LanguageMissing ) );
    }

    private const string BundleDirectory = "ocr";

    private const string EngineName = "tesseract.exe";

    private const string DataDirectory = "tessdata";

    private const string DataPattern = "*.traineddata";
}
