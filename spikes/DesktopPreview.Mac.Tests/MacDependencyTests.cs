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

    [Fact]
    public void MacCaptureHasNoAvaloniaOrServiceGraphDependencies( )
    {
        var assembly = typeof( SharpMarker.Platform.Mac.MacScreenCapture ).Assembly;
        Assert.DoesNotContain( assembly.GetReferencedAssemblies( ), reference =>
            reference.Name!.StartsWith( "Avalonia", StringComparison.Ordinal ) || reference.Name.StartsWith( "SharpMarker.", StringComparison.Ordinal ) );
        var root = PreviewRepository.Root( ).FullName;
        var project = XDocument.Load( Path.Combine( root, "src", "SharpMarker.Platform.Mac", "SharpMarker.Platform.Mac.csproj" ) );
        Assert.Empty( project.Descendants( "PackageReference" ) );
        Assert.Empty( project.Descendants( "ProjectReference" ) );
    }

    /// <summary>The Mac app is the shared preview composed with Platform.Mac, and nothing else of the solution.</summary>
    [Fact]
    public void TheMacAppReferencesTheSharedPreviewAndPlatformMac( )
    {
        var path = Path.Combine( PreviewRepository.Root( ).FullName, "spikes", "DesktopPreview.Mac", "SharpMarker.DesktopPreview.Mac.csproj" );

        var references = XDocument
            .Load( path )
            .Descendants( "ProjectReference" )
            .Select( element => Path.GetFileNameWithoutExtension( ( string? ) element.Attribute( "Include" ) ) ?? "" )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        Assert.Equal( ["SharpMarker.DesktopPreview", "SharpMarker.Platform.Mac"], references );
    }
}
