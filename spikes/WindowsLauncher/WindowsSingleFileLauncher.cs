using System.Buffers.Binary;
using System.Reflection.PortableExecutable;
using System.Runtime.Versioning;
using System.Text;
using SharpMarker.Config.Storage;

namespace SharpMarker.WindowsLauncher;

/// <summary>Validates the Windows GUI apphost and the .NET single-file bundle written by the publisher.</summary>
[SupportedOSPlatform( "windows" )]
internal static class WindowsSingleFileLauncher
{
    internal static void Require( string path )
    {
        using var handle = NativeFiles.OpenRegular( path );
        using var input = new FileStream( handle, FileAccess.Read );
        try
        {
            if ( !IsStandaloneGui( input ) )
            {
                throw InvalidLauncher( path );
            }
        }
        catch ( Exception error ) when ( error is EndOfStreamException or BadImageFormatException or FormatException )
        {
            throw InvalidLauncher( path, error );
        }
    }

    private static bool IsStandaloneGui( Stream input )
    {
        using var executable = new PEReader( input, PEStreamOptions.LeaveOpen );
        var headers = executable.PEHeaders;
        if ( headers.PEHeader?.Subsystem != Subsystem.WindowsGui || headers.SectionHeaders.IsEmpty )
        {
            return false;
        }

        var imageEnd = headers.SectionHeaders.Max( section => ( long ) section.PointerToRawData + section.SizeOfRawData );
        if ( imageEnd is <= 0 or > MaximumImageBytes || imageEnd >= input.Length )
        {
            return false;
        }

        var image = new byte[( int ) imageEnd];
        input.Position = 0;
        input.ReadExactly( image );
        var marker = image.AsSpan( ).IndexOf( BundleMarker );
        if ( marker < sizeof( long ) )
        {
            return false;
        }

        var offset = BinaryPrimitives.ReadInt64LittleEndian( image.AsSpan( marker - sizeof( long ) ) );
        return offset >= imageEnd && offset < input.Length && HasRuntime( input, imageEnd, offset );
    }

    // .NET bundle v6 records file locations ahead of the manifest and compresses individual entries.
    private static bool HasRuntime( Stream input, long imageEnd, long manifest )
    {
        input.Position = manifest;
        using var reader = new BinaryReader( input, Encoding.UTF8, leaveOpen: true );
        if ( reader.ReadUInt32( ) != BundleMajor || reader.ReadUInt32( ) != BundleMinor )
        {
            return false;
        }

        var entries = reader.ReadInt32( );
        if ( entries is <= 0 or > MaximumEntries )
        {
            return false;
        }

        _ = ReadString( reader ); // Bundle identifier.
        input.Seek( RuntimeConfigHeaderBytes, SeekOrigin.Current );
        var names = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        for ( var i = 0; i < entries; i++ )
        {
            var offset = reader.ReadInt64( );
            var size = reader.ReadInt64( );
            var compressed = reader.ReadInt64( );
            _ = reader.ReadByte( ); // Entry type.
            var name = ReadString( reader );
            var stored = compressed > 0 ? compressed : size;
            if ( size < 0 || compressed < 0 || compressed > size || offset < imageEnd || offset > manifest || stored > manifest - offset )
            {
                return false;
            }

            if ( size > 0 && !names.Add( name ) )
            {
                return false;
            }
        }

        return names.IsSupersetOf( RequiredLauncherEntries );
    }

    private static string ReadString( BinaryReader reader )
    {
        var size = reader.Read7BitEncodedInt( );
        if ( size is <= 0 or > MaximumNameBytes )
        {
            throw new FormatException( "Invalid .NET bundle name size." );
        }

        var bytes = reader.ReadBytes( size );
        if ( bytes.Length != size )
        {
            throw new EndOfStreamException( );
        }

        return Encoding.UTF8.GetString( bytes );
    }

    private static IOException InvalidLauncher( string path, Exception? error = null ) =>
        new( $"Use the self-contained Windows GUI launcher from a published bundle: {path}", error );

    private const uint BundleMajor = 6;

    private const uint BundleMinor = 0;

    private const int RuntimeConfigHeaderBytes = 5 * sizeof( long );

    private const int MaximumImageBytes = 32 * 1024 * 1024;

    private const int MaximumEntries = 4096;

    private const int MaximumNameBytes = 4096;

    // The marker is part of the .NET apphost ABI. An unbundled GUI apphost has a zero header offset.
    private static readonly byte[] BundleMarker = Convert.FromHexString( "8B1202B96A612038727B930214D7A03213F5B9E6EFAE3318EE3B2DCE24B36AAE" );

    private static readonly string[] RequiredLauncherEntries =
    [
        $"{WindowsPreviewLayout.LauncherApp}.dll", $"{WindowsPreviewLayout.LauncherApp}.deps.json",
        $"{WindowsPreviewLayout.LauncherApp}.runtimeconfig.json", "System.Private.CoreLib.dll"
    ];
}
