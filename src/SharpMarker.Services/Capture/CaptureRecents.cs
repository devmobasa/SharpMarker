using System.Collections.Immutable;
using System.Text.Json.Serialization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Capture;

public sealed record RecentCapture( DateTimeOffset CapturedAt, string Path, bool Drawings, string? App = null, string? Window = null,
    CaptureBundle? Bundle = null );

internal sealed record RecordedCapture( RecentCapture Capture, string Root, FileIdentity Identity, FileIdentity? MarksIdentity );

internal sealed record RecentCaptureList( ImmutableArray<RecordedCapture> Captures )
{
    internal static RecentCaptureList Empty { get; } = new( [] );
}

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase )]
[JsonSerializable( typeof( RecentCaptureList ) )]
internal sealed partial class RecentCapturesJson : JsonSerializerContext;

/// <summary>A bounded profile list of screenshots that reached disk. Capture does not depend on the list being writable.</summary>
public sealed class CaptureRecents( AppPaths paths )
{
    public const int MenuLimit = 5;

    private const int HistoryLimit = 50;

    private const long MaximumClipboardImageMiB = 32;

    public event Action<RecentCapture>? Recorded;

    private const int RecordAttempts = 5;

    private const int MaximumHistoryKiB = 512;

    public ImmutableArray<RecentCapture> Read( ) =>
    [
        .. ReadHistory( ).Captures
            .Select( ReadVerified )
            .OfType<RecordedCapture>( )
            .Select( record => Describe( record.Capture ) )
    ];

    public RecentCapture? ReadExisting( string path ) => ReadRecorded( path ) is { } record ? Describe( record.Capture ) : null;

    public void Record( RecentCapture capture )
    {
        var stamp = ReadStamp( capture.Path );
        if ( stamp is not { } image )
        {
            return;
        }

        var described = Describe( capture );
        var record = new RecordedCapture( described, image.Root, image.Identity, ReadMarksIdentity( described.Bundle, image.Root ) );
        var file = HistoryFile( );
        for ( var attempt = 0; attempt < RecordAttempts; attempt++ )
        {
            var read = file.Read( );
            if ( read.Error == SettingsError.Conflict )
            {
                continue;
            }

            if ( read.Version is null )
            {
                return;
            }

            var list = WithCapture( read.Value ?? RecentCaptureList.Empty, record );
            var saved = file.Save( list, read.Version );
            if ( saved.Success )
            {
                Recorded?.Invoke( described );
            }

            if ( saved.Error != SettingsError.Conflict )
            {
                return;
            }
        }
    }

    public byte[] ReadImage( string path )
    {
        var record = ReadRecorded( path );
        if ( record is null )
        {
            throw new FileNotFoundException( null, path );
        }

        return NativeFiles.ReadExport( path, MaximumClipboardImageMiB * 1024 * 1024, record.Identity );
    }

    public byte[] ReadMarks( RecentCapture capture )
    {
        var record = ReadRecorded( capture.Path );
        var bundle = BundleAt( capture );
        if ( record is null || bundle is null || record.Capture.Bundle != bundle )
        {
            throw new FileNotFoundException( null, bundle?.Marks );
        }

        var identity = ReadMarksIdentity( bundle, record.Root );
        if ( identity is null || identity != record.MarksIdentity )
        {
            throw new FileNotFoundException( null, bundle.Marks );
        }

        return NativeFiles.ReadExport( bundle.Marks, Array.MaxLength - 1L, identity.Value );
    }

    private RecentCaptureList ReadHistory( ) => HistoryFile( ).Read( ).Value ?? RecentCaptureList.Empty;

    private RecordedCapture? ReadRecorded( string path )
    {
        var row = ReadHistory( ).Captures.FirstOrDefault( record => record.Capture.Path == path );

        return row is null ? null : ReadVerified( row );
    }

    private static RecordedCapture? ReadVerified( RecordedCapture record )
    {
        var stamp = ReadStamp( record.Capture.Path );

        return stamp == (record.Root, record.Identity) ? record : null;
    }

    private static FileIdentity? ReadMarksIdentity( CaptureBundle? bundle, string root )
    {
        var stamp = bundle is null ? null : ReadStamp( bundle.Marks );

        return stamp is { } marks && marks.Root == root ? marks.Identity : null;
    }

    private static (string Root, FileIdentity Identity)? ReadStamp( string path )
    {
        if ( !Path.IsPathFullyQualified( path ) )
        {
            return null;
        }

        try
        {
            var export = NativeFiles.IdentifyExport( path );
            if ( export is not { } verified )
            {
                return null;
            }

            var root = Path.GetDirectoryName( verified.Path );

            return root is null ? null : (root, verified.Identity);
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
        {
            return null;
        }
    }

    private static RecentCapture Describe( RecentCapture capture ) => capture with { Bundle = BundleAt( capture ) };

    private static CaptureBundle? BundleAt( RecentCapture capture )
    {
        var root = Path.GetDirectoryName( capture.Path );
        if ( capture.Bundle is not { } bundle || root is null || bundle.Bundle != root )
        {
            return null;
        }

        var image = Path.Combine( root, CaptureBundleWriter.ImageName );
        var marks = Path.Combine( root, CaptureBundleWriter.MarksName );

        return capture.Path == image && bundle.Image == image && bundle.Marks == marks ? bundle : null;
    }

    private SettingsFile<RecentCaptureList> HistoryFile( ) =>
        new( paths.CaptureRecents, RecentCapturesJson.Default.RecentCaptureList, Normalize, FileOperations.Durable, MaximumHistoryKiB * 1024 );

    private static RecentCaptureList WithCapture( RecentCaptureList list, RecordedCapture capture ) =>
        Normalize( new( [capture, .. list.Captures.Where( entry => entry.Capture.Path != capture.Capture.Path )] ) );

    private static RecentCaptureList Normalize( RecentCaptureList list )
    {
        if ( list.Captures.IsDefaultOrEmpty )
        {
            return RecentCaptureList.Empty;
        }

        var recent = list.Captures
            .Where( HasRecordedPaths )
            .OrderByDescending( entry => entry.Capture.CapturedAt )
            .ThenBy( entry => entry.Capture.Path, StringComparer.Ordinal )
            .Take( HistoryLimit )
            .ToImmutableArray( );

        return new( recent );
    }

    private static bool HasRecordedPaths( RecordedCapture entry ) => entry is { Capture.Path.Length: > 0, Root.Length: > 0 } &&
        Path.IsPathFullyQualified( entry.Capture.Path ) && Path.IsPathFullyQualified( entry.Root );
}
