using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Capture;
using Wayscriber.Interaction.Operations;
using Wayscriber.Services.Clipboard;
using Wayscriber.Services.Processes;

namespace Wayscriber.Services.Capture;

public enum ScreenTextOutcome
{
    Copied, Empty, NoPixels, EngineMissing, LanguageMissing, TimedOut, TooMuchText, EngineFailed, ClipboardFailed
}

/// <summary>What reading a region reports: its outcome and how many characters went to the clipboard, never the text.</summary>
public sealed record ScreenTextResult( ScreenTextOutcome Outcome, int Characters = 0, bool Unreadable = false )
{
    public WorkerNotice? Feedback { get; init; }
}

/// <summary>Transient OCR text for a host that owns clipboard delivery. Callers keep it out of notices and diagnostics.</summary>
public sealed class ScreenTextRead( string? text, ScreenTextOutcome? failure = null, bool unreadable = false )
{
    public string? Text { get; } = text;

    public ScreenTextOutcome? Failure { get; } = failure;

    public bool Unreadable { get; } = unreadable;
}

/// <summary>Reads text from a frozen screen with Tesseract and can deliver it directly to the Linux clipboard.</summary>
public sealed class ScreenTextService(
    ILogger logger,
    TimeProvider time,
    IProcessRunner? runner = null,
    string engine = "tesseract",
    ClipboardService? clipboard = null,
    string? searchPath = null,
    string? tessdataDirectory = null )
{
    /// <summary>The clipboard's text limit; more recognized text is refused whole rather than copied cut short.</summary>
    internal const int OutputLimit = 1024 * 1024;

    private static readonly UTF8Encoding Strict = new( false, true );

    private static readonly string[] MissingLanguage =
        ["failed loading language", "couldn't load any languages", "could not load any languages", "error opening data file"];

    private readonly IProcessRunner _runner = runner ?? new ProcessRunner( );

    private readonly ClipboardService _clipboard = clipboard ?? new( time, runner );

    public async Task<ScreenTextResult> CopyAsync( ReadOnlyMemory<byte> screen, Rect2 region, Size2 viewport, string languages, CancellationToken stop )
    {
        if ( !OnPath( engine, searchPath ) )
        {
            return new( ScreenTextOutcome.EngineMissing );
        }

        var info = SKBitmap.DecodeBounds( screen.Span );
        if ( PixelRegion( region, viewport, info.Width, info.Height ) is not { } pixels )
        {
            return new( ScreenTextOutcome.NoPixels );
        }

        byte[] crop;
        try
        {
            crop = ExportPixels.Crop( screen, pixels );
        }
        catch ( ArgumentException )
        {
            return new( ScreenTextOutcome.NoPixels );
        }

        return await CopyCropAsync( crop, languages, stop )
            .ConfigureAwait( false );
    }

    public async Task<ScreenTextResult> CopyAsync( RasterPixels screen, Rect2 region, Size2 viewport, string languages, CancellationToken stop )
    {
        if ( !OnPath( engine, searchPath ) )
        {
            return new( ScreenTextOutcome.EngineMissing );
        }

        if ( PixelRegion( region, viewport, screen.Width, screen.Height ) is not { } pixels )
        {
            return new( ScreenTextOutcome.NoPixels );
        }

        if ( screen.Bgra.Length != ( long ) screen.Width * screen.Height * CapturePixels.BytesPerPixel ||
             CapturePixels.Crop( screen, pixels ) is not { } cropped ||
             CapturePixels.Png( cropped ) is not { } crop )
        {
            return new( ScreenTextOutcome.NoPixels );
        }

        return await CopyCropAsync( crop, languages, stop )
            .ConfigureAwait( false );
    }

    private async Task<ScreenTextResult> CopyCropAsync( byte[] crop, string languages, CancellationToken stop )
    {
        var read = await RecognizePngAsync( crop, languages, stop )
            .ConfigureAwait( false );

        if ( read.Failure is { } failure )
        {
            return new( failure );
        }

        if ( read.Text is not { Length: > 0 } text )
        {
            return new( ScreenTextOutcome.Empty );
        }

        var copied = await _clipboard
            .WriteAsync( Encoding.UTF8.GetBytes( text ), LocalNames.Text, stop )
            .ConfigureAwait( false );

        if ( !copied.Success )
        {
            logger.LogWarning( "Copying recognized text failed: exit {ExitCode}, failure {Failure}, stderr {Error}.", copied.ExitCode, copied.Failure,
                copied.Error );

            return new( ScreenTextOutcome.ClipboardFailed ) { Feedback = copied.Feedback };
        }

        return new( ScreenTextOutcome.Copied, new StringInfo( text ).LengthInTextElements, read.Unreadable );
    }

    public async Task<ScreenTextRead> RecognizePngAsync( ReadOnlyMemory<byte> crop, string languages, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( crop.IsEmpty )
        {
            return new( null, ScreenTextOutcome.NoPixels );
        }

        if ( !CaptureConfig.ValidOcrLanguages( languages ) )
        {
            return new( null, ScreenTextOutcome.LanguageMissing );
        }

        // --psm 6 reads one block of text. The DPI hint does not resample the crop.
        List<string> arguments =
        [
            "stdin", "stdout", LocalNames.Oem, "1", LocalNames.Psm, "6", LocalNames.L, languages.Trim( ), LocalNames.Dpi, "300",
            LocalNames.C, "preserve_interword_spaces=1"
        ];
        if ( tessdataDirectory is not null )
        {
            arguments.Add( LocalNames.TessdataDirectory );
            arguments.Add( tessdataDirectory );
        }

        var workingDirectory = tessdataDirectory is not null ? Path.GetDirectoryName( engine ) : null;
        var result = await _runner
            .RunAsync( engine, arguments, new( TimeSpan.FromSeconds( 30 ), OutputLimit, 64 * 1024, CreateNoWindow: true,
                WorkingDirectory: workingDirectory ), crop, stop )
            .ConfigureAwait( false );

        stop.ThrowIfCancellationRequested( );
        if ( Failure( result ) is { } failure )
        {
            return new( null, failure );
        }

        try
        {
            return new( Strict.GetString( result.Output ).Trim( ) );
        }
        catch ( DecoderFallbackException )
        {
            return new( Encoding.UTF8.GetString( result.Output ).Trim( ), unreadable: true );
        }
    }

    /// <summary>
    /// Tesseract writes text only to stdout, so its stderr names the failure and is safe to log. With one of several languages missing
    /// it still reads with the rest and exits 0, saying so only on stderr; that counts as missing language data, never as a result.
    /// </summary>
    private ScreenTextOutcome? Failure( ProcessResult result )
    {
        switch ( result.Failure )
        {
            case ProcessFailure.Start:
                return ScreenTextOutcome.EngineMissing;
            case ProcessFailure.Timeout:
                return ScreenTextOutcome.TimedOut;
            case ProcessFailure.OutputLimit:
                return ScreenTextOutcome.TooMuchText;
        }

        var missing = MissingLanguage.Any( text => result.Error.Contains( text, StringComparison.OrdinalIgnoreCase ) );
        if ( result.Success && !missing )
        {
            return null;
        }

        logger.LogWarning( "Tesseract failed: exit {ExitCode}, failure {Failure}.", result.ExitCode, result.Failure );

        return missing ? ScreenTextOutcome.LanguageMissing : ScreenTextOutcome.EngineFailed;
    }

    /// <summary>
    /// The screen pixels under <paramref name="region"/>, in the coordinates of the frozen desktop, which spans the viewport. A pixel the
    /// region only partly covers is read; a region with no pixel inside the image reads nothing.
    /// </summary>
    public static PixelCrop? PixelRegion( Rect2 region, Size2 viewport, int width, int height )
    {
        if ( viewport is { Width: <= 0 } or { Height: <= 0 } || width <= 0 || height <= 0 )
        {
            return null;
        }

        var x = width / viewport.Width;
        var y = height / viewport.Height;

        // The small margin keeps an edge that falls on a pixel boundary, such as 100 × 1.5, from taking in the next pixel.
        var left = Math.Clamp( ( int ) MathF.Floor( region.Left * x + 0.001f ), 0, width );
        var top = Math.Clamp( ( int ) MathF.Floor( region.Top * y + 0.001f ), 0, height );
        var right = Math.Clamp( ( int ) MathF.Ceiling( region.Right * x - 0.001f ), 0, width );
        var bottom = Math.Clamp( ( int ) MathF.Ceiling( region.Bottom * y - 0.001f ), 0, height );

        return right > left && bottom > top ? new( left, top, right, bottom ) : null;
    }

    /// <summary>Whether <paramref name="program"/> can start: a path names one file, a bare name is looked up on the search path.</summary>
    internal static bool OnPath( string program, string? searchPath = null )
    {
        if ( program.Contains( '/', StringComparison.Ordinal ) )
        {
            return Executable( program );
        }

        var folders = (searchPath ?? Environment.GetEnvironmentVariable( LocalNames.PATH ) ?? "").Split( ':', StringSplitOptions.RemoveEmptyEntries );

        return folders.Any( folder => Executable( Path.Combine( folder, program ) ) );
    }

    private static bool Executable( string file ) => OperatingSystem.IsLinux( ) &&
                                                     File.Exists( file ) &&
                                                     (File.GetUnixFileMode( file ) &
                                                      (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) !=
                                                     0;
}

file static class LocalNames
{
    internal const string C = "-c";

    internal const string Dpi = "--dpi";

    internal const string L = "-l";

    internal const string Oem = "--oem";

    internal const string PATH = "PATH";

    internal const string Psm = "--psm";

    internal const string TessdataDirectory = "--tessdata-dir";

    internal const string Text = "text";
}
