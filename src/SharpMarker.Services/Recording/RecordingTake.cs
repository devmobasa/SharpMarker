using System.Collections.Immutable;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Recording;

/// <summary>A take's private folder and the files in it.</summary>
public sealed partial class RecordingTake
{
    /// <summary>The file the recorder keeps the desktop's screen choice in: in the take's folder, or in the recordings folder to remember it.</summary>
    internal const string PortalTokenFile = LocalNames.PortalToken;

    private const int IdLength = 12;

    private RecordingTake( string folder ) => Folder = folder;

    private string Folder { get; }

    internal string Video => Path.Combine( Folder, LocalNames.Video );

    internal string Muxed => Path.Combine( Folder, LocalNames.Muxed );

    internal string Socket => Path.Combine( Folder, LocalNames.Socket );

    internal string PortalToken => Path.Combine( Folder, LocalNames.PortalToken );

    /// <summary>The recorder writes this beside the video when the first frame arrives.</summary>
    internal string FirstFrame => Video + LocalNames.FirstFrameSuffix;

    /// <summary>Whether the video has anything in it, from one look at the file: a take deleted meanwhile has none, rather than failing the look.</summary>
    internal bool HasVideo
    {
        get
        {
            var video = new FileInfo( Video );

            return video.Exists && video.Length > 0;
        }
    }

    /// <summary>A new take in <paramref name="root"/>. Its folder comes separately, so that it can be known as under way before anything can find it.</summary>
    internal static RecordingTake For( string root )
    {
        var id = Guid.NewGuid( ).ToString( ConfigTokens.GuidFormats.Compact )[..IdLength];

        return new( Path.Combine( root, id ) );
    }

    internal void MakeFolder( )
    {
        Directory.CreateDirectory( Folder );
        if ( !OperatingSystem.IsWindows( ) )
        {
            File.SetUnixFileMode( Folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    internal static ImmutableArray<RecordingTake> Find( string root )
    {
        if ( !Directory.Exists( root ) )
        {
            return [];
        }

        return [.. Directory.GetDirectories( root ).Select( folder => new RecordingTake( folder ) )];
    }

    internal bool IsSameAs( RecordingTake? other ) => other?.Folder == Folder;

    internal void Delete( )
    {
        if ( Directory.Exists( Folder ) )
        {
            Directory.Delete( Folder, recursive: true );
        }
    }
}

file static class LocalNames
{
    internal const string FirstFrameSuffix = ".ts";

    internal const string Muxed = "take.mp4";

    internal const string PortalToken = "portal-token";

    internal const string Socket = "gsr.sock";

    internal const string Video = "take.mkv";
}
