using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.Foundation;

namespace SharpMarker.WindowsLauncher;

internal sealed record ShellShortcut( string Target, string Arguments, string WorkingDirectory, string Description,
    int ShowCommand = ShellShortcutDefaults.ShowNormal, ushort Hotkey = ShellShortcutDefaults.NoHotkey,
    string IconPath = ShellShortcutDefaults.NoIconPath, int IconIndex = ShellShortcutDefaults.DefaultIconIndex )
{
    /// <summary>
    /// Whether this shortcut is <paramref name="expected"/> in every field: the target and working folder ignoring case, as Windows
    /// compares paths, and the rest exactly.
    /// </summary>
    internal bool Matches( ShellShortcut expected ) =>
        string.Equals( Target, expected.Target, StringComparison.OrdinalIgnoreCase ) &&
        string.Equals( WorkingDirectory, expected.WorkingDirectory, StringComparison.OrdinalIgnoreCase ) &&
        Arguments == expected.Arguments && Description == expected.Description && ShowCommand == expected.ShowCommand &&
        Hotkey == expected.Hotkey && IconPath == expected.IconPath && IconIndex == expected.IconIndex;
}

internal static class ShellShortcutDefaults
{
    internal const int ShowNormal = 1;

    internal const ushort NoHotkey = 0;

    internal const string NoIconPath = "";

    internal const int DefaultIconIndex = 0;
}

/// <summary>Serializes Shell links through native COM without resolving or invoking their targets.</summary>
[SupportedOSPlatform( OsPlatformNames.Windows )]
internal static unsafe partial class WindowsShellShortcut
{
    internal const int MaximumBytes = 64 * 1024;

    internal static byte[] Write( ShellShortcut value )
    {
        using var link = new Link( );
        Set( link.Handle, SetPath, value.Target );
        Set( link.Handle, SetArguments, value.Arguments );
        Set( link.Handle, SetWorkingDirectory, value.WorkingDirectory );
        Set( link.Handle, SetDescription, value.Description );
        SetLaunchOptions( link.Handle, value );
        var stream = CreateMemoryStream( null, 0 );
        try
        {
            var save = ( delegate* unmanaged[Stdcall]< nint, nint, int, int > ) Slot( link.Persist, PersistSave );
            Check( save( link.Persist, stream, 0 ) );
            return ReadContents( stream );
        }
        finally
        {
            Release( stream );
        }
    }

    internal static ShellShortcut Read( byte[] bytes )
    {
        using var link = new Link( );
        fixed ( byte* buffer = bytes )
        {
            var stream = CreateMemoryStream( buffer, ( uint ) bytes.Length );
            try
            {
                var load = ( delegate* unmanaged[Stdcall]< nint, nint, int > ) Slot( link.Persist, PersistLoad );
                Check( load( link.Persist, stream ) );
                return ReadShortcut( link.Handle );
            }
            finally
            {
                Release( stream );
            }
        }
    }

    private static ShellShortcut ReadShortcut( nint link )
    {
        var show = ( delegate* unmanaged[Stdcall]< nint, int*, int > ) Slot( link, GetShowCommand );
        int showCommand;
        Check( show( link, &showCommand ) );

        var hotkey = ( delegate* unmanaged[Stdcall]< nint, ushort*, int > ) Slot( link, GetHotkey );
        ushort key;
        Check( hotkey( link, &key ) );

        var icon = ( delegate* unmanaged[Stdcall]< nint, char*, int, int*, int > ) Slot( link, GetIcon );
        var text = new char[MaximumCharacters];
        int iconIndex;
        fixed ( char* buffer = text )
        {
            Check( icon( link, buffer, text.Length, &iconIndex ) );
        }

        return new( RawTarget( link ), Get( link, GetArguments ), Get( link, GetWorkingDirectory ),
            Get( link, GetDescription ), showCommand, key, Text( text ), iconIndex );
    }

    private static void SetLaunchOptions( nint link, ShellShortcut value )
    {
        var show = ( delegate* unmanaged[Stdcall]< nint, int, int > ) Slot( link, SetShowCommand );
        Check( show( link, value.ShowCommand ) );

        var hotkey = ( delegate* unmanaged[Stdcall]< nint, ushort, int > ) Slot( link, SetHotkey );
        Check( hotkey( link, value.Hotkey ) );

        var icon = ( delegate* unmanaged[Stdcall]< nint, char*, int, int > ) Slot( link, SetIcon );
        fixed ( char* path = value.IconPath )
        {
            Check( icon( link, path, value.IconIndex ) );
        }
    }

    private static string RawTarget( nint link )
    {
        var text = new char[MaximumCharacters];
        fixed ( char* buffer = text )
        {
            var get = ( delegate* unmanaged[Stdcall]< nint, char*, int, nint, uint, int > ) Slot( link, GetPath );
            Check( get( link, buffer, text.Length, 0, RawPath ) );
        }

        return Text( text );
    }

    private static string Get( nint link, int slot )
    {
        var text = new char[MaximumCharacters];
        fixed ( char* buffer = text )
        {
            var get = ( delegate* unmanaged[Stdcall]< nint, char*, int, int > ) Slot( link, slot );
            Check( get( link, buffer, text.Length ) );
        }

        return Text( text );
    }

    private static string Text( char[] text )
    {
        var terminator = Array.IndexOf( text, '\0' );
        if ( terminator < 0 )
        {
            throw new InvalidDataException( "The shortcut string is too long." );
        }

        return new string( text, 0, terminator );
    }

    private static void Set( nint link, int slot, string value )
    {
        fixed ( char* text = value )
        {
            var set = ( delegate* unmanaged[Stdcall]< nint, char*, int > ) Slot( link, slot );
            Check( set( link, text ) );
        }
    }

    private static byte[] ReadContents( nint stream )
    {
        var seek = ( delegate* unmanaged[Stdcall]< nint, long, uint, ulong*, int > ) Slot( stream, StreamSeek );
        ulong length;
        Check( seek( stream, 0, SeekEnd, &length ) );
        if ( length == 0 || length > MaximumBytes )
        {
            throw new InvalidDataException( "The shortcut is empty or too large." );
        }

        var bytes = new byte[( int ) length];
        Check( seek( stream, 0, SeekStart, null ) );
        fixed ( byte* buffer = bytes )
        {
            uint read;
            var readStream = ( delegate* unmanaged[Stdcall]< nint, byte*, uint, uint*, int > ) Slot( stream, StreamRead );
            Check( readStream( stream, buffer, ( uint ) bytes.Length, &read ) );
            if ( read != bytes.Length )
            {
                throw new InvalidDataException( "The shortcut could not be read in full." );
            }
        }

        return bytes;
    }

    private static nint CreateMemoryStream( byte* bytes, uint size )
    {
        var stream = SHCreateMemStream( bytes, size );
        if ( stream == 0 )
        {
            throw new IOException( "Windows could not open the shortcut stream." );
        }

        return stream;
    }

    private static nint Slot( nint instance, int index ) => (*( nint** ) instance)[index];

    private static void Check( int result ) => Marshal.ThrowExceptionForHR( result, -1 );

    private static void Release( nint instance )
    {
        if ( instance != 0 )
        {
            var release = ( delegate* unmanaged[Stdcall]< nint, uint > ) Slot( instance, ReleaseReference );
            _ = release( instance );
        }
    }

    private sealed class Link : IDisposable
    {
        private readonly bool _uninitialize;

        internal Link( )
        {
            var initialized = CoInitializeEx( 0, ApartmentThreaded );
            if ( initialized != ChangedApartment )
            {
                Check( initialized );
                _uninitialize = true;
            }

            try
            {
                Check( CoCreateInstance( in LinkClass, 0, InProcessServer, in ShellLink, out var handle ) );
                Handle = handle;
                var query = ( delegate* unmanaged[Stdcall]< nint, Guid*, nint*, int > ) Slot( Handle, QueryInterface );
                var iid = PersistStream;
                nint persist;
                Check( query( Handle, &iid, &persist ) );
                Persist = persist;
            }
            catch
            {
                Dispose( );
                throw;
            }
        }

        internal nint Handle { get; }

        internal nint Persist { get; }

        public void Dispose( )
        {
            Release( Persist );
            Release( Handle );
            if ( _uninitialize )
            {
                CoUninitialize( );
            }
        }
    }

    private const int MaximumCharacters = 32768;

    private const uint RawPath = 4;

    private const uint InProcessServer = 1;

    private const uint ApartmentThreaded = 2;

    private const int ChangedApartment = unchecked(( int ) 0x80010106);

    private const uint SeekStart = 0;

    private const uint SeekEnd = 2;

    // Slots follow the Windows SDK declarations for IUnknown, IShellLinkW, IPersistStream, and IStream.
    private const int QueryInterface = 0;

    private const int ReleaseReference = 2;

    private const int GetPath = 3;

    private const int GetDescription = 6;

    private const int SetDescription = 7;

    private const int GetWorkingDirectory = 8;

    private const int SetWorkingDirectory = 9;

    private const int GetArguments = 10;

    private const int SetArguments = 11;

    private const int GetHotkey = 12;

    private const int SetHotkey = 13;

    private const int GetShowCommand = 14;

    private const int SetShowCommand = 15;

    private const int GetIcon = 16;

    private const int SetIcon = 17;

    private const int SetPath = 20;

    private const int PersistLoad = 5;

    private const int PersistSave = 6;

    private const int StreamRead = 3;

    private const int StreamSeek = 5;

    private static readonly Guid LinkClass = new( "00021401-0000-0000-C000-000000000046" );

    private static readonly Guid ShellLink = new( "000214F9-0000-0000-C000-000000000046" );

    private static readonly Guid PersistStream = new( "00000109-0000-0000-C000-000000000046" );

    [LibraryImport( "ole32.dll" )]
    private static partial int CoInitializeEx( nint reserved, uint flags );

    [LibraryImport( "ole32.dll" )]
    private static partial void CoUninitialize( );

    [LibraryImport( "ole32.dll" )]
    private static partial int CoCreateInstance( in Guid classId, nint outer, uint context, in Guid interfaceId, out nint instance );

    [LibraryImport( "shlwapi.dll" )]
    private static partial nint SHCreateMemStream( byte* bytes, uint length );
}
