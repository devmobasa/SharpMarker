using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

namespace Wayscriber.App.Mac.Tests;

/// <summary>The Mac preview's native boundary and its project graph.</summary>
public sealed class MacDependencyTests
{
    [Fact]
    public void MacNativeBoundaryDoesNotReferenceManagedFileOperations( )
    {
        using var stream = File.OpenRead( typeof( Wayscriber.Platform.Mac.MacScreenCaptureBackend ).Assembly.Location );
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
        var references = typeof( Wayscriber.Platform.Mac.MacScreenCapture )
            .Assembly.GetReferencedAssemblies( )
            .Select( reference => reference.Name! )
            .ToArray( );

        Assert.DoesNotContain( references, name => name.StartsWith( "Avalonia", StringComparison.Ordinal ) );
        Assert.Equal( ["Wayscriber.Foundation"], references.Where( name => name.StartsWith( "Wayscriber.", StringComparison.Ordinal ) ) );

        var path = Path.Combine( PreviewRepository.Root( ).FullName, "src", "Wayscriber.Platform.Mac", "Wayscriber.Platform.Mac.csproj" );
        Assert.Empty( XDocument.Load( path ).Descendants( "PackageReference" ) );
        Assert.Equal( ["Wayscriber.Foundation"], ProjectReferences( path ) );
    }

    /// <summary>The Mac app is the shared preview composed with Platform.Mac, and nothing else of the solution.</summary>
    [Fact]
    public void TheMacAppReferencesTheSharedPreviewAndPlatformMac( )
    {
        var path = Path.Combine( PreviewRepository.Root( ).FullName, "src", "Wayscriber.App.Mac", "Wayscriber.App.Mac.csproj" );

        Assert.Equal( ["Wayscriber.Desktop", "Wayscriber.Platform.Mac"], ProjectReferences( path ) );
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
