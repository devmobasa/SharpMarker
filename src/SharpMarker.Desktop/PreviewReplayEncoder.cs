using SharpMarker.Services.Capture;

namespace SharpMarker.Desktop;

internal static class PreviewReplayEncoder
{
    private const string Executable = "ffmpeg";

    private const string HomebrewExecutable = "/opt/homebrew/bin/ffmpeg";

    internal static ReplayExportService CreateExporter( ) => new( new PreviewProcessRunner( ), encoder: Resolve( File.Exists ) );

    internal static string Resolve( Func<string, bool> exists ) => exists( HomebrewExecutable ) ? HomebrewExecutable : Executable;
}
