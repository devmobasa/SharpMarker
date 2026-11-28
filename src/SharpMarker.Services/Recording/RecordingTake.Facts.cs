using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Services.Recording;

public sealed record RecordingTakeInfo( string Folder, DateTimeOffset? Started, TimeSpan Duration, long Bytes, DateTimeOffset Modified );

public sealed partial class RecordingTake
{
    private const string TimestampHeader = "monotonic_microsec\trealtime_microsec";

    private const long TicksPerMicrosecond = TimeSpan.TicksPerMillisecond / 1000;

    /// <summary>Read-only discovery for diagnostics. It never contacts or stops a recorder.</summary>
    public static ImmutableArray<RecordingTakeInfo> ReadUnfinished( string root ) => Describe( Find( root ) );

    public static ImmutableArray<RecordingTakeInfo> Describe( IEnumerable<RecordingTake> takes ) =>
    [
        .. takes
            .Select( take => take.Inspect( ) )
            .OfType<RecordingTakeInfo>( )
            .OrderBy( take => take.Started )
            .ThenBy( take => take.Folder, StringComparer.Ordinal )
    ];

    public static RecordingFacts? Summarize( IEnumerable<RecordingTake> takes ) => Summarize( Describe( takes ) );

    internal static RecordingFacts? Summarize( ImmutableArray<RecordingTakeInfo> facts )
    {
        if ( facts.IsEmpty )
        {
            return null;
        }

        var identity = string.Join( "\n", facts.Select( take => string.Create( CultureInfo.InvariantCulture,
            $"{take.Folder}\t{take.Modified.UtcTicks}\t{take.Bytes}" ) ) );

        return new( identity, facts.Length, facts[0].Started, TimeSpan.FromTicks( facts.Sum( take => take.Duration.Ticks ) ), facts.Sum( take => take.Bytes ) );
    }

    /// <summary>Whether these facts describe this take's folder.</summary>
    internal bool IsDescribedBy( RecordingTakeInfo facts ) => facts.Folder == Folder;

    internal RecordingTakeInfo? Inspect( )
    {
        try
        {
            var video = new FileInfo( Video );
            if ( !video.Exists || video.Length == 0 )
            {
                return null;
            }

            var started = ReadStart( );
            var modified = new DateTimeOffset( video.LastWriteTimeUtc );
            var duration = started is { } start && modified > start ? modified - start : TimeSpan.Zero;

            return new( Folder, started, duration, video.Length, modified );
        }
        catch ( IOException )
        {
            // A condition removed by another process disappears on the next worker snapshot.
            return null;
        }
    }

    private DateTimeOffset? ReadStart( )
    {
        if ( !File.Exists( FirstFrame ) )
        {
            return null;
        }

        using var reader = File.OpenText( FirstFrame );
        if ( reader.ReadLine( ) != TimestampHeader )
        {
            return null;
        }

        var fields = reader.ReadLine( )?.Split( '\t' );
        if ( fields is not { Length: 2 } || !long.TryParse( fields[1], CultureInfo.InvariantCulture, out var micros ) )
        {
            return null;
        }

        var ticks = ( Int128 ) DateTimeOffset.UnixEpoch.Ticks + ( Int128 ) micros * TicksPerMicrosecond;
        if ( ticks < DateTimeOffset.MinValue.Ticks || ticks > DateTimeOffset.MaxValue.Ticks )
        {
            return null;
        }

        return new DateTimeOffset( ( long ) ticks, TimeSpan.Zero );
    }
}
