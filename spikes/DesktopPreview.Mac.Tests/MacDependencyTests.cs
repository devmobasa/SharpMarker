using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>The Mac preview's native boundary and its project graph.</summary>
public sealed class MacDependencyTests
{
    [Fact]
    public void MacNativeBoundaryDoesNotReferenceManagedFileOperations( )
    {
        using var stream = File.OpenRead( typeof( SharpMarker.Platform.Mac.MacScreenCaptureBackend ).Assembly.Location );
        using var pe = new PEReader( stream );
        var metadata = pe.GetMetadataReader( );
        foreach ( var handle in metadata.TypeReferences )
        {
            var type = metadata.GetTypeReference( handle );
            if ( metadata.GetString( type.Namespace ) == "System.IO" )
            {
                var name = metadata.GetString( type.Name );
                Assert.False( name.StartsWith( "File", StringComparison.Ordinal ) || name is "Directory" or "DirectoryInfo", name );
            }
        }
    }

    /// <summary>Foundation, which depends on nothing, is all of the solution that the capture may use.</summary>
    [Fact]
    public void MacCaptureHasNoAvaloniaOrServiceGraphDependencies( )
    {
        var references = typeof( SharpMarker.Platform.Mac.MacScreenCapture )
            .Assembly.GetReferencedAssemblies( )
            .Select( reference => reference.Name! )
            .ToArray( );

        Assert.DoesNotContain( references, name => name.StartsWith( "Avalonia", StringComparison.Ordinal ) );
        Assert.Equal( ["SharpMarker.Foundation"], references.Where( name => name.StartsWith( "SharpMarker.", StringComparison.Ordinal ) ) );

        var path = Path.Combine( PreviewRepository.Root( ).FullName, "src", "SharpMarker.Platform.Mac", "SharpMarker.Platform.Mac.csproj" );
        Assert.Empty( XDocument.Load( path ).Descendants( "PackageReference" ) );
        Assert.Equal( ["SharpMarker.Foundation"], ProjectReferences( path ) );
    }

    /// <summary>The Mac app is the shared preview composed with Platform.Mac, and nothing else of the solution.</summary>
    [Fact]
    public void TheMacAppReferencesTheSharedPreviewAndPlatformMac( )
    {
        var path = Path.Combine( PreviewRepository.Root( ).FullName, "spikes", "DesktopPreview.Mac", "SharpMarker.DesktopPreview.Mac.csproj" );

        Assert.Equal( ["SharpMarker.DesktopPreview", "SharpMarker.Platform.Mac"], ProjectReferences( path ) );
    }

    private static string[] ProjectReferences( string path ) =>
    [
        .. XDocument
            .Load( path )
            .Descendants( "ProjectReference" )
            .Select( element => Path.GetFileNameWithoutExtension( ( string? ) element.Attribute( "Include" ) ) ?? "" )
            .Order( StringComparer.Ordinal )
    ];
}
