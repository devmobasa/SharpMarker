using System.Security.Cryptography;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Processes;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Services.Clipboard;

public sealed record ClipboardContent( string Mime, byte[] Bytes );

/// <summary>What a look at the clipboard found. The last two are certain answers without contents; unknown covers a timeout and every other failure.</summary>
internal enum ClipboardFinding { Unknown, Filled, Empty, HelperMissing }

internal sealed record ClipboardObservation( ClipboardFinding Finding, string? Fingerprint = null );

public sealed record ClipboardReadResult( ClipboardContent? Value, WorkerNotice? Failure = null );

/// <summary>Clipboard tools run as helpers bounded on the given clock; a successful writer may leave its clipboard owner detached.</summary>
public sealed class ClipboardService( TimeProvider time, IProcessRunner? runner = null, string writer = LocalNames.WlCopy, string reader = LocalNames.WlPaste )
{
    /// <summary>How long one read of the clipboard may take, from listing its types to reading the chosen one, on the given clock.</summary>
    internal static readonly TimeSpan ReadBudget = TimeSpan.FromSeconds( 5 );

    private readonly IProcessRunner _runner = runner ?? new ProcessRunner( time );

    /// <summary>The clock this clipboard measures its read budget on; a channel over it measures on the same one.</summary>
    internal TimeProvider Time { get; } = time;

    private async Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits,
        ReadOnlyMemory<byte>? input = null, CancellationToken cancellationToken = default )
    {
        var result = await _runner.RunAsync( executable, arguments, limits, input, cancellationToken )
            .ConfigureAwait( false );
        if ( result.ExecutableMissing || result.ExitCode == LocalNames.CommandNotFoundExit )
        {
            return result with { Feedback = new FixedWorkerNotice( WorkerNoticeId.ClipboardHelperMissing ) };
        }

        return result;
    }

    public Task<ProcessResult> WriteAsync( ReadOnlyMemory<byte> bytes, string format, CancellationToken stop )
    {
        if ( bytes.IsEmpty )
        {
            return Task.FromResult( new ProcessResult( -1, [], "The clipboard payload is empty", ProcessFailure.Input ) );
        }

        var normalized = format
            .Trim( )
            .TrimStart( '.' )
            .ToLowerInvariant( );

        var mime = normalized.Contains( '/', StringComparison.Ordinal )
            ? normalized
            : normalized switch
            {
                LocalNames.Text or LocalNames.Txt => "text/plain;charset=utf-8",
                TokenNames.Jpg or TokenNames.Jpeg => DomainTokens.ProtocolNames.ImageJpeg,
                _ => LocalNames.Image + normalized
            };

        if ( mime == LocalNames.TextPlain )
        {
            mime = "text/plain;charset=utf-8";
        }

        var color = mime.StartsWith( LocalNames.TextPlain, StringComparison.Ordinal );
        if ( bytes.Length > (color ? 1024 * 1024 : 32 * 1024 * 1024) )
        {
            return Task.FromResult( new ProcessResult( -1, [], "Clipboard payload exceeds its byte limit", ProcessFailure.Input ) );
        }

        return RunAsync( LocalNames.Setsid, [LocalNames.Wait, writer, LocalNames.Type, mime],
            new( TimeSpan.FromSeconds( color ? 2 : 5 ), OutputBytes: 4096, DetachedAfterSuccess: true, Lifetime: ChildLifetime.SurviveParent ), bytes, stop );
    }

    public async Task<string?> FingerprintAsync( CancellationToken stop )
    {
        var observed = await ObserveAsync( stop )
            .ConfigureAwait( false );

        return observed.Fingerprint;
    }

    internal async Task<ClipboardObservation> ObserveAsync( CancellationToken stop )
    {
        var listed = await RunAsync( reader, [LocalNames.ListTypes],
                new( TimeSpan.FromSeconds( 2 ), 16 * 1024, Lifetime: ChildLifetime.Owned ), cancellationToken: stop )
            .ConfigureAwait( false );

        if ( !listed.Success )
        {
            return new( FindingWithoutTypes( listed ) );
        }

        var types = listed
            .Text.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        var contents = Array.Empty<byte>( );
        if ( types.Length > 0 )
        {
            var read = await RunAsync( reader, [LocalNames.Type, types[0], LocalNames.NoNewline],
                    new( TimeSpan.FromSeconds( 2 ), ShapeClipboardCodec.MaximumBytes, Lifetime: ChildLifetime.Owned ),
                    cancellationToken: stop )
                .ConfigureAwait( false );

            if ( !read.Success )
            {
                return new( ClipboardFinding.Unknown );
            }

            contents = read.Output;
        }

        return new( ClipboardFinding.Filled, string.Join( "\n", types ) + ":" + Convert.ToHexStringLower( SHA256.HashData( contents ) ) );
    }

    /// <summary>Why the types could not be listed. The reader fails on an empty clipboard too, and only its message tells that apart.</summary>
    private static ClipboardFinding FindingWithoutTypes( ProcessResult listed )
    {
        if ( listed.Feedback is FixedWorkerNotice { Kind: WorkerNoticeId.ClipboardHelperMissing } )
        {
            return ClipboardFinding.HelperMissing;
        }

        return listed.Failure is null && listed.Error.Trim( ) == LocalNames.NothingCopied ? ClipboardFinding.Empty : ClipboardFinding.Unknown;
    }

    public Task<ProcessResult> ReadColorAsync( CancellationToken stop ) =>
        RunAsync( reader, [LocalNames.NoNewline, LocalNames.Type, "text"],
            new( TimeSpan.FromSeconds( 2 ), 256, Lifetime: ChildLifetime.Owned ), cancellationToken: stop );

    public async Task<ClipboardContent?> ReadAsync( IReadOnlyList<string> preferred, CancellationToken stop )
    {
        var result = await ReadDetailedAsync( preferred, stop )
            .ConfigureAwait( false );

        return result.Value;
    }

    public async Task<ClipboardReadResult> ReadDetailedAsync( IReadOnlyList<string> preferred, CancellationToken stop )
    {
        using var budget = Deadline.Start( ReadBudget, Time, stop );
        var types = await ListTypesAsync( budget.Token )
            .ConfigureAwait( false );

        if ( !types.Success )
        {
            return new( null, types.Feedback );
        }

        var offered = types.Text.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
        var mime = preferred.FirstOrDefault( type => offered.Contains( type, StringComparer.Ordinal ) );
        if ( mime is null || IsShapeText( mime, offered ) )
        {
            return new( null );
        }

        var content = await RunAsync( reader, [LocalNames.Type, mime, LocalNames.NoNewline], new( TimeSpan.FromSeconds( 5 ), Lifetime: ChildLifetime.Owned ),
                cancellationToken: budget.Token )
            .ConfigureAwait( false );

        if ( !content.Success || IsShapePayloadAsText( mime, content.Output ) )
        {
            return new( null, content.Feedback );
        }

        return new( new( mime, content.Output ) );
    }

    public async Task<ProcessResult> ReadTextAsync( CancellationToken stop )
    {
        using var budget = Deadline.Start( ReadBudget, Time, stop );
        var types = await ListTypesAsync( budget.Token )
            .ConfigureAwait( false );

        if ( !types.Success )
        {
            return types;
        }

        var offered = types.Text.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
        if ( offered.Any( ShapeClipboardCodec.IsShapesMime ) )
        {
            return new( -1, [], string.Empty, ProcessFailure.Input );
        }

        var content = await RunAsync( reader, [LocalNames.Type, LocalNames.Text, LocalNames.NoNewline],
                new( TimeSpan.FromSeconds( 5 ), OutputBytes: LocalNames.MaximumTextBytes, Lifetime: ChildLifetime.Owned ), cancellationToken: budget.Token )
            .ConfigureAwait( false );

        if ( content.Success && ShapeClipboardCodec.IsShapesPayload( content.Output ) )
        {
            return new( -1, [], string.Empty, ProcessFailure.Input );
        }

        return content;
    }

    private Task<ProcessResult> ListTypesAsync( CancellationToken stop ) =>
        RunAsync( reader, [LocalNames.ListTypes], new( TimeSpan.FromSeconds( 5 ), 16 * 1024, Lifetime: ChildLifetime.Owned ), cancellationToken: stop );

    private static bool IsShapeText( string mime, string[] offered ) =>
        IsPlainText( mime ) && offered.Any( ShapeClipboardCodec.IsShapesMime );

    private static bool IsShapePayloadAsText( string mime, ReadOnlySpan<byte> bytes ) => IsPlainText( mime ) && ShapeClipboardCodec.IsShapesPayload( bytes );

    private static bool IsPlainText( string mime ) => mime is DomainTokens.ProtocolNames.TextPlainUtf8 or DomainTokens.ProtocolNames.TextPlain;
}

file static class LocalNames
{
    internal const int CommandNotFoundExit = 127;

    internal const int MaximumTextBytes = 40000;

    internal const string Image = "image/";

    internal const string ListTypes = "--list-types";

    internal const string NoNewline = "--no-newline";

    internal const string NothingCopied = "Nothing is copied";

    internal const string Setsid = "setsid";

    internal const string Text = "text";

    internal const string TextPlain = "text/plain";

    internal const string Txt = "txt";

    internal const string Type = "--type";

    internal const string Wait = "--wait";

    internal const string WlCopy = "wl-copy";

    internal const string WlPaste = "wl-paste";
}
