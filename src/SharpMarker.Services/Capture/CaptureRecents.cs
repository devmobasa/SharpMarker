using System.Collections.Immutable;
using System.Text.Json.Serialization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Capture;

public sealed record RecentCapture( DateTimeOffset CapturedAt, string Path, bool Drawings, string? App = null, string? Window = null,
    CaptureBundle? Bundle = null );

internal sealed record RecentCaptureList( ImmutableArray<RecentCapture> Captures )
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
        .. (HistoryFile( ).Read( ).Value ?? RecentCaptureList.Empty)
            .Captures.Where( capture => File.Exists( capture.Path ) )
    ];

    public void Record( RecentCapture capture )
    {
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

            var list = WithCapture( read.Value ?? RecentCaptureList.Empty, capture );
            var saved = file.Save( list, read.Version );
            if ( saved.Success )
            {
                Recorded?.Invoke( capture );
            }

            if ( saved.Error != SettingsError.Conflict )
            {
                return;
            }
        }
    }

    public static byte[] ReadImage( string path ) => NativeFiles.ReadRegular( path, MaximumClipboardImageMiB * 1024 * 1024 );

    private SettingsFile<RecentCaptureList> HistoryFile( ) =>
        new( paths.CaptureRecents, RecentCapturesJson.Default.RecentCaptureList, Normalize, FileOperations.Durable, MaximumHistoryKiB * 1024 );

    private static RecentCaptureList WithCapture( RecentCaptureList list, RecentCapture capture ) =>
        Normalize( new( [capture, .. list.Captures.Where( entry => entry.Path != capture.Path )] ) );

    private static RecentCaptureList Normalize( RecentCaptureList list )
    {
        if ( list.Captures.IsDefaultOrEmpty )
        {
            return RecentCaptureList.Empty;
        }

        var recent = list.Captures
            .Where( capture => capture is not null && !string.IsNullOrWhiteSpace( capture.Path ) && Path.IsPathFullyQualified( capture.Path ) )
            .OrderByDescending( capture => capture.CapturedAt )
            .ThenBy( capture => capture.Path, StringComparer.Ordinal )
            .Take( HistoryLimit )
            .ToImmutableArray( );

        return new( recent );
    }
}
