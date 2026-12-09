using System.Collections.Immutable;
using System.Text.Json.Serialization;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config;

/// <summary>Where the first-run tour stands.</summary>
public enum TourProgress
{
    Pending, Completed, Skipped
}

/// <summary>
/// The first-run tour and the shortcut tips as the state directory keeps them: the tour's step and the goals met so far, so a tour left
/// by hiding the overlay goes on where it was, and how many tips have been shown, so they stop.
/// </summary>
public sealed record OnboardingDocument( int SchemaVersion = 1 )
{
    public TourProgress Tour { get; init; }

    /// <summary>The tour's step, counted from 0.</summary>
    public int Step { get; init; }

    /// <summary>The tour's goals met, by name, whichever step showed them.</summary>
    public ImmutableArray<string> Goals { get; init; } = [];

    /// <summary>Shortcut tips shown in all runs; three is the most there will ever be.</summary>
    public int TipsShown { get; init; }

    /// <summary>How often the palette has been opened, up to the most that is counted: the status line's hint for it stops soon after.</summary>
    public int PaletteOpens { get; init; }

    /// <summary>"Got it" on a tip: no more tips.</summary>
    public bool TipsAcknowledged { get; init; }

    public DiscoveryProgress Discovery { get; init; } = new( );

    public bool BackgroundAnswered { get; init; }

    public bool ImportAnswered { get; init; }

    public bool BackgroundEnabled { get; init; }

    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public string? LastNotifiedRelease { get; init; }

    [JsonIgnore]
    public bool Unavailable { get; init; }

    /// <summary>A tour and tips that never show: for a file that cannot be read, so it never starts the tour on every run.</summary>
    public static OnboardingDocument Seen => new( ) { Tour = TourProgress.Completed, TipsAcknowledged = true, Unavailable = true };

    public OnboardingDocument Normalize( ) => this with
    {
        SchemaVersion = 1,
        Tour = Enum.IsDefined( Tour ) ? Tour : TourProgress.Completed,
        Step = Math.Clamp( Step, 0, 32 ),
        Goals = Goals.IsDefault
            ? []
            :
            [
                .. Goals
                    .Where( goal => !string.IsNullOrWhiteSpace( goal ) && goal.Length <= 32 )
                    .Distinct( )
                    .Take( 32 )
            ],
        TipsShown = Math.Clamp( TipsShown, 0, 100 ),
        PaletteOpens = Math.Clamp( PaletteOpens, 0, 100 ),
        Discovery = Discovery.Normalize( )
    };
}

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, RespectNullableAnnotations = true,
    WriteIndented = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false )]
[JsonSerializable( typeof( OnboardingDocument ) )]
public partial class OnboardingJson : JsonSerializerContext;

/// <summary><c>onboarding.json</c> in the state directory, read and written with the shared settings guards.</summary>
public sealed class OnboardingStore( string path, FileOperations? files = null )
{
    private readonly SettingsFile<OnboardingDocument> _file = new( path, OnboardingJson.Default.OnboardingDocument, document => document.Normalize( ),
        files ?? FileOperations.Durable, StorageLimits.OnboardingBytes );

    /// <summary>
    /// The saved state. With no file, a profile used before the tour existed counts as toured, and a new one starts the tour; either is
    /// saved at once, so a new profile whose first run leaves only a session behind still gets its tour next time. A file that cannot be
    /// read shows neither the tour nor tips, and stays in place.
    /// </summary>
    public OnboardingDocument Load( bool existingProfile )
    {
        var read = _file.Read( );
        if ( read.Value is { } document )
        {
            return document;
        }

        if ( read.Error != SettingsError.NotFound )
        {
            return OnboardingDocument.Seen;
        }

        var first = existingProfile ? new OnboardingDocument { Tour = TourProgress.Completed } : new OnboardingDocument( );
        _file.Save( first );

        return first;
    }

    /// <summary>
    /// Writes the tour and tips. A file that changed since this store last read or wrote it is written over once when it holds the bytes
    /// this store last wrote, as after a write whose publication was not confirmed; an edit from outside is kept, and the save conflicts.
    /// </summary>
    public SettingsWriteResult Save( OnboardingDocument document )
    {
        var write = document.Normalize( );
        var result = _file.Save( write );
        if ( result.Error != SettingsError.Conflict )
        {
            return result;
        }

        var own = _file.OwnVersion( );
        if ( own is null )
        {
            return result;
        }

        return _file.Save( write, own );
    }
}
