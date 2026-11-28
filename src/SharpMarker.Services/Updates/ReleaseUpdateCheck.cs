using SharpMarker.Config;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Updates;

/// <summary>A valid feed response wins, even without a newer release. Source provenance is the fallback after a feed failure.</summary>
public sealed class ReleaseUpdateCheck( HttpClient http, string version, DaemonConfig settings, UpdateCheck? source = null )
{
    public const string DisableEnvironmentVariable = "WAYSCRIBER_DISABLE_UPDATE_CHECK";

    private const string UpdateSettingPrefix = "daemon.update";

    public static bool IsDisabled => Environment.GetEnvironmentVariable( DisableEnvironmentVariable ) == "1";

    public static bool HasInvalidConfiguration( ConfigLoadResult loaded ) => loaded.HasFileError || loaded.Issues.Any( IsInvalidUpdateIssue );

    private static bool IsInvalidUpdateIssue( ConfigIssue issue ) => issue.Key?.StartsWith( UpdateSettingPrefix, StringComparison.Ordinal ) == true;

    public async Task<UpdateResult> RunAsync( CancellationToken stop = default )
    {
        if ( IsDisabled )
        {
            return new( WorkerNoticeId.UpdateDisabled );
        }

        var url = string.IsNullOrWhiteSpace( settings.UpdateFeedUrl ) ? ReleaseFeedClient.DefaultUrl : settings.UpdateFeedUrl;
        var feed = await new ReleaseFeedClient( http )
            .RunAsync( url, version, settings.UpdateIncludePreReleases, stop )
            .ConfigureAwait( false );

        if ( !feed.Failed || source is null || stop.IsCancellationRequested )
        {
            return feed;
        }

        var fallback = await source
            .RunAsync( stop )
            .ConfigureAwait( false );

        return fallback with { Warning = feed.Feedback };
    }
}
