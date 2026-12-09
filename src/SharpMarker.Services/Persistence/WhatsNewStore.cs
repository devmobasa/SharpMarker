using System.Text.Json.Serialization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Updates;

namespace SharpMarker.Services.Persistence;

/// <summary>A profile's newest installed or offered release, without build metadata.</summary>
internal sealed record WhatsNewVersion( string LastSeenVersion );

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false )]
[JsonSerializable( typeof( WhatsNewVersion ) )]
internal partial class WhatsNewJson : JsonSerializerContext;

/// <summary>Seeds first use and admits one automatic What's new card for each newer release visited in Settings.</summary>
public static class WhatsNewStore
{
    private const string RecordName = "whats-new.json";

    /// <summary>Records the current version the first time a profile runs. An upgrade leaves the earlier version for Settings to see.</summary>
    public static void Seed( AppPaths paths, string? build ) => Visit( paths, build, offer: false );

    /// <summary>Records the version before offering the card, so concurrent Settings windows cannot both offer it.</summary>
    public static bool Take( AppPaths paths, string? build ) => Visit( paths, build, offer: true );

    /// <summary>Reads the installed release that an overlay can announce without claiming the Settings card.</summary>
    public static string? PendingNotice( AppPaths paths, string? build, string? lastNotified )
    {
        var current = ReleaseVersion.Parse( BuildInfo.Parse( build ).Version );
        if ( current is null || IsAlreadyNotified( current, lastNotified ) )
        {
            return null;
        }

        var read = FileFor( paths ).Read( );

        return IsNewer( read, current ) ? current.Identity : null;
    }

    private static bool Visit( AppPaths paths, string? build, bool offer )
    {
        var current = ReleaseVersion.Parse( BuildInfo.Parse( build ).Version );
        if ( current is null )
        {
            return false;
        }

        var file = FileFor( paths );
        var read = file.Read( );
        if ( read.Version is null || !ShouldRecord( read, current, offer ) )
        {
            return false;
        }

        var write = file.Save( new( current.Identity ), read.Version );

        return read.Value is not null && write.Success;
    }

    private static SettingsFile<WhatsNewVersion> FileFor( AppPaths paths ) =>
        new( Path.Combine( paths.StateDirectory, RecordName ), WhatsNewJson.Default.WhatsNewVersion, static value => value,
            FileOperations.Durable, StorageLimits.JournalBytes );

    private static bool IsAlreadyNotified( ReleaseVersion current, string? lastNotified ) =>
        lastNotified is not null && ReleaseVersion.Parse( lastNotified ) is { } previous && current.CompareTo( previous ) <= 0;

    private static bool ShouldRecord( SettingsReadResult<WhatsNewVersion> read, ReleaseVersion current, bool offer ) =>
        read.Error == SettingsError.NotFound || offer && IsNewer( read, current );

    private static bool IsNewer( SettingsReadResult<WhatsNewVersion> read, ReleaseVersion current ) =>
        read.Value is { } saved && ReleaseVersion.Parse( saved.LastSeenVersion ) is { } previous && current.CompareTo( previous ) > 0;
}
