using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.DesktopPreview;

internal static class PreviewFileIO
{
    internal static string StateDirectoryPath => Path.Combine( Environment.GetFolderPath( Environment.SpecialFolder.UserProfile ),
        LibraryDirectory, ApplicationSupportDirectory, StateDirectory );

    internal static string SettingsPath => Path.Combine( StateDirectoryPath, SettingsFile );

    internal static byte[] ReadBounded( string path, long limit )
    {
        using var stream = new FileStream( path, FileMode.Open, FileAccess.Read, FileShare.Read );
        if ( stream.Length > limit )
        {
            throw new FileTooLargeException( path, limit );
        }

        var bytes = new byte[checked(( int ) stream.Length)];
        stream.ReadExactly( bytes );
        if ( stream.ReadByte( ) != -1 )
        {
            throw new IOException( "The file changed while reading it. Please try again." );
        }

        return bytes;
    }

    internal static void Publish( string path, byte[] bytes, Action<string, string>? replace = null )
    {
        var temporary = path + TemporarySuffix + Guid.NewGuid( ).ToString( GuidFormats.Compact );
        try
        {
            FileOperations.WriteNewUserFile( temporary, stream => stream.Write( bytes ) );
            if ( replace is not null )
            {
                replace( temporary, path );
            }
            else
            {
                File.Move( temporary, path, overwrite: true );
            }
        }
        finally
        {
            File.Delete( temporary );
        }
    }

    internal static PreviewShortcut LoadShortcut( string path ) => LoadShortcuts( path ).Shortcut;

    internal static PreviewSettings LoadShortcuts( string path )
    {
        if ( !ProfileFileExists( path ) )
        {
            return PreviewSettings.Default;
        }

        var bytes = ReadProfileFile( path );
        var settings = JsonSerializer.Deserialize( bytes, PreviewSettingsJson.Default.PreviewSettings );
        if ( settings is not { Version: PreviewSettings.CurrentVersion } || !settings.IsValid( ) )
        {
            throw new InvalidDataException( "Invalid shortcut settings. The default will be used." );
        }

        return settings;
    }

    internal static void SaveShortcut( string path, PreviewShortcut shortcut )
    {
        if ( !shortcut.IsValid )
        {
            throw new ArgumentException( "Invalid drawing shortcut.", nameof( shortcut ) );
        }

        SaveShortcuts( path, LoadShortcuts( path ) with { Shortcut = shortcut } );
    }

    internal static void SaveShortcuts( string path, PreviewSettings settings )
    {
        if ( !settings.IsValid( ) )
        {
            throw new ArgumentException( "Invalid or duplicate drawing shortcuts.", nameof( settings ) );
        }

        var current = settings with { Version = PreviewSettings.CurrentVersion };
        var bytes = JsonSerializer.SerializeToUtf8Bytes( current, PreviewSettingsJson.Default.PreviewSettings );
        if ( OperatingSystem.IsWindows( ) )
        {
            FileOperations.Durable.Publish( path, bytes );

            return;
        }

        Directory.CreateDirectory( Path.GetDirectoryName( Path.GetFullPath( path ) )! );
        Publish( path, bytes );
    }

    /// <summary>The status line for a failed file action: a failure with a notice of its own in the user's language, any other as it is.</summary>
    internal static string Describe( Exception error, UiText text ) => error switch
    {
        PreviewNameTakenException => PreviewNameTakenException.Notice.Format( text ),
        PreviewNoticeException noticed => noticed.Notice( text ),
        _ => error.Message
    };

    /// <summary>Whether a failed file action, dialog or recovery write is reported to the user instead of ending the app.</summary>
    internal static bool IsFileActionError( Exception error ) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException;

    private static bool ProfileFileExists( string path ) => OperatingSystem.IsWindows( ) ? NativeFiles.Exists( path ) : File.Exists( path );

    private static byte[] ReadProfileFile( string path ) => OperatingSystem.IsWindows( )
        ? NativeFiles.ReadRegular( path, MaximumSettingsBytes )
        : ReadBounded( path, MaximumSettingsBytes );

    /// <summary>
    /// The macOS profile folder under Application Support. It is a persisted name of its own, so a later product rename moves no one's
    /// files.
    /// </summary>
    private const string StateDirectory = "Wayscriber";

    private const string LibraryDirectory = "Library";

    private const string ApplicationSupportDirectory = "Application Support";

    private const string SettingsFile = "settings.json";

    private const string TemporarySuffix = ".tmp-";

    private const int MaximumSettingsBytes = 4096;
}

[JsonSourceGenerationOptions( UseStringEnumConverter = true )]
[JsonSerializable( typeof( PreviewSettings ) )]
internal sealed partial class PreviewSettingsJson : JsonSerializerContext;
