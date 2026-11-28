using System.Globalization;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Updates;

/// <summary>One check's outcome. Available identifies the release or source revision for notification deduplication.</summary>
public sealed record UpdateResult( WorkerNotice Feedback, string? Available = null, bool Failed = false, WorkerNotice? Warning = null );

/// <summary>
/// Compares this build's source revision with <c>main</c> of the checkout it was installed from, through <c>git ls-remote</c>.
/// It never fetches, downloads or installs anything, and credential prompts are off so an unattended check cannot wait.
/// </summary>
public sealed class UpdateCheck( string? checkout, string? revision, string git = "git" )
{
    /// <summary>The file beside the installed executable that names the checkout it was built from.</summary>
    public const string CheckoutFile = "source-checkout";

    private static readonly Dictionary<string, string?> Quiet = new( )
    {
        [LocalNames.GITTERMINALPROMPT] = "0",
        [LocalNames.GITASKPASS] = "true",
        [LocalNames.SSHASKPASS] = "true",
        [LocalNames.GITSSHCOMMAND] = Environment.GetEnvironmentVariable( LocalNames.GITSSHCOMMAND ) ?? "ssh -o BatchMode=yes"
    };

    /// <summary>The checkout recorded beside <paramref name="bundleDirectory"/>, or null when the build recorded none.</summary>
    public static string? RecordedCheckout( string bundleDirectory )
    {
        var file = Path.Combine( bundleDirectory, CheckoutFile );
        if ( !File.Exists( file ) )
        {
            return null;
        }

        try
        {
            var text = Encoding
                .UTF8.GetString( NativeFiles.ReadRegular( file, 4096 ) )
                .Trim( );

            return Path.IsPathFullyQualified( text ) && !text.Any( char.IsControl ) ? text : null;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }

    public async Task<UpdateResult> RunAsync( CancellationToken stop = default )
    {
        if ( revision is null )
        {
            return new( WorkerNoticeId.UpdateSourceRevisionMissing, Failed: true );
        }

        if ( checkout is null || !Directory.Exists( checkout ) )
        {
            return new( WorkerNoticeId.UpdateSourceCheckoutMissing, Failed: true );
        }

        var result = await new ProcessRunner( )
            .RunAsync( git, [LocalNames.C, checkout, LocalNames.LsRemote, LocalNames.Heads, "origin", "main"],
                new( TimeSpan.FromSeconds( 20 ), OutputBytes: 4096, Lifetime: ChildLifetime.Owned ), cancellationToken: stop, environment: Quiet )
            .ConfigureAwait( false );

        var main = result.Success ? MainRevision( result.Text ) : null;
        if ( main is null )
        {
            var reason = FailureReason( result );

            return new( new UpdateFailedNotice( reason ), Failed: true );
        }

        return main == revision
            ? new( new UpdateCurrentNotice( Short( main ) ) )
            : new( new UpdateSourceAvailableNotice( Short( main ), Short( revision ), checkout ), main );
    }

    private static WorkerNotice FailureReason( ProcessResult result )
    {
        var diagnostic = result.Error
            .Split( '\n', StringSplitOptions.RemoveEmptyEntries )
            .FirstOrDefault( )
            ?.Trim( );

        if ( diagnostic is not null )
        {
            return new DiagnosticWorkerNotice( diagnostic );
        }

        if ( result.Success )
        {
            return new FixedWorkerNotice( WorkerNoticeId.UpdateNoMain );
        }

        var reason = ProcessNotices.Exit( result );

        return new GitCheckFailedNotice( reason );
    }

    private static string? MainRevision( string output )
    {
        var line = output
            .Split( '\n' )
            .FirstOrDefault( line => line.EndsWith( "\trefs/heads/main", StringComparison.Ordinal ) );

        var revision = line?[..line.IndexOf( '\t', StringComparison.Ordinal )]
            .ToLowerInvariant( );

        return revision is { Length: BuildInfo.RevisionLength } && revision.All( char.IsAsciiHexDigit ) ? revision : null;
    }

    private static string Short( string revision ) => revision[..BuildInfo.ShortRevisionLength];
}

/// <summary>When the last check ran and which release or source revision was announced, kept in the state folder.</summary>
public sealed class UpdateCheckRecord( string path )
{
    public const string ReleasePrefix = "release:";

    public DateTimeOffset? Checked { get; private set; }

    public string? Announced { get; private set; }

    private string? OtherAnnounced { get; set; }

    public static UpdateCheckRecord Load( string path )
    {
        var record = new UpdateCheckRecord( path );
        try
        {
            var lines = File.Exists( path )
                ? Encoding
                    .UTF8.GetString( NativeFiles.ReadRegular( path, 1024 ) )
                    .Split( '\n' )
                : [];

            if ( lines.Length >= 2 && long.TryParse( lines[0], NumberStyles.None, CultureInfo.InvariantCulture, out var seconds ) )
            {
                record.Checked = DateTimeOffset.FromUnixTimeSeconds( seconds );
                record.Announced = IsNoticeId( lines[1] ) ? lines[1] : null;
                record.OtherAnnounced = lines.Length > 2 && IsNoticeId( lines[2] ) ? lines[2] : null;
            }
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException )
        {
            // An unreadable record only makes the next automatic check due.
        }

        return record;
    }

    public bool Due( DateTimeOffset now, int hours ) => Checked is not { } last || now - last >= TimeSpan.FromHours( hours ) || last > now;

    /// <summary>Feed outages may alternate release and source results. Remember the latest notice from each channel.</summary>
    public bool WasAnnounced( string identity ) => identity == Announced || identity == OtherAnnounced;

    private static bool IsNoticeId( string value ) =>
        (value.Length == BuildInfo.RevisionLength && value.All( char.IsAsciiHexDigit )) ||
        (value.StartsWith( ReleasePrefix, StringComparison.Ordinal ) && ReleaseVersion.Parse( value[ReleasePrefix.Length..] ) is not null);

    /// <summary>Records this check; a record that cannot be written only makes the next automatic check run sooner.</summary>
    public void Save( DateTimeOffset now, string? announced ) => Write( Remember( now, announced ) );

    /// <summary>Records this check in memory, and returns the file's new contents for <see cref="Write"/>, which may run on another thread.</summary>
    public byte[] Remember( DateTimeOffset now, string? announced )
    {
        Checked = now;
        if ( announced is not null && IsRelease( announced ) != IsRelease( Announced ) )
        {
            OtherAnnounced = Announced;
        }

        Announced = announced ?? Announced;

        return EncodeRecord( now );
    }

    /// <summary>Publishes contents from <see cref="Remember"/> durably; a failure leaves the in-memory values, which still hold for this run.</summary>
    public void Write( byte[] encoded )
    {
        try
        {
            FileOperations.Durable.Publish( path, encoded );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // The next automatic check runs sooner, which is all a missing record costs.
        }
    }

    private static bool IsRelease( string? identity ) => identity?.StartsWith( ReleasePrefix, StringComparison.Ordinal ) == true;

    private byte[] EncodeRecord( DateTimeOffset now )
    {
        var seconds = now
            .ToUnixTimeSeconds( )
            .ToString( CultureInfo.InvariantCulture );

        var record = string.Join( '\n', seconds, Announced ?? "", OtherAnnounced ?? "" );

        return Encoding.UTF8.GetBytes( record );
    }
}

file static class LocalNames
{
    internal const string C = "-C";

    internal const string GITASKPASS = "GIT_ASKPASS";

    internal const string GITSSHCOMMAND = "GIT_SSH_COMMAND";

    internal const string GITTERMINALPROMPT = "GIT_TERMINAL_PROMPT";

    internal const string Heads = "--heads";

    internal const string LsRemote = "ls-remote";

    internal const string SSHASKPASS = "SSH_ASKPASS";
}
