using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DependencyTests
{
    [Fact]
    public void TheSettingsQueueTakesNoUiProfileDelivery( )
    {
        var parameters = typeof( PreviewSettingsQueue )
            .GetMethods( BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly )
            .SelectMany( method => method.GetParameters( ) );

        Assert.DoesNotContain( parameters, parameter => parameter.ParameterType == typeof( Action<PreviewPreferences> ) );
        Assert.DoesNotContain( parameters, parameter => parameter.ParameterType == typeof( CommandCatalog ) );
    }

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
    public void PreviewCannotStartTheLinuxApplicationGraph( )
    {
        var file = new FileInfo( typeof( PreviewSession ).Assembly.Location );
        using var stream = file.OpenRead( );
        using var pe = new PEReader( stream );
        var metadata = pe.GetMetadataReader( );
        var references = metadata.AssemblyReferences.Select( handle => metadata.GetString( metadata.GetAssemblyReference( handle ).Name ) );
        var allowed = new[]
        {
            "SharpMarker.Domain", "SharpMarker.Config", "SharpMarker.Interaction", "SharpMarker.Rendering", "SharpMarker.Services", "SharpMarker.Platform.Mac"
        };
        Assert.DoesNotContain( references, name => name.StartsWith( "SharpMarker.", StringComparison.Ordinal ) && !allowed.Contains( name ) );
        AssertPortableServicesBoundary( metadata );
        var root = FindRoot( );
        var project = XDocument.Load( Path.Combine( root.FullName, "spikes", "DesktopPreview", "SharpMarker.DesktopPreview.csproj" ) );
        var declared = project.Descendants( "ProjectReference" )
            .Select( element => Path.GetFileNameWithoutExtension( ( string? ) element.Attribute( "Include" ) ) );
        Assert.Equal( allowed.Order( StringComparer.Ordinal ), declared.Order( StringComparer.Ordinal ) );
    }

    [Fact]
    public void MacCaptureHasNoAvaloniaOrServiceGraphDependencies( )
    {
        var assembly = typeof( SharpMarker.Platform.Mac.MacScreenCapture ).Assembly;
        Assert.DoesNotContain( assembly.GetReferencedAssemblies( ), reference =>
            reference.Name!.StartsWith( "Avalonia", StringComparison.Ordinal ) || reference.Name.StartsWith( "SharpMarker.", StringComparison.Ordinal ) );
        var project = XDocument.Load( Path.Combine( FindRoot( ).FullName, "src", "SharpMarker.Platform.Mac", "SharpMarker.Platform.Mac.csproj" ) );
        Assert.Empty( project.Descendants( "PackageReference" ) );
        Assert.Empty( project.Descendants( "ProjectReference" ) );
    }

    [Fact]
    public void ManagedClockBootstrapIsConfinedToThePreviewAndPinnedAvaloniaVersion( )
    {
        var root = FindRoot( );
        var packages = XDocument.Load( Path.Combine( root.FullName, "Directory.Packages.props" ) );
        var avalonia = packages.Descendants( "PackageVersion" ).Single( item => ( string? ) item.Attribute( "Include" ) == "Avalonia" );
        Assert.Equal( "12.2.0", ( string? ) avalonia.Attribute( "Version" ) );
        var configurator = XDocument.Load( Path.Combine( root.FullName, "src", "SharpMarker.Configurator", "SharpMarker.Configurator.csproj" ) );
        Assert.Contains( configurator.Descendants( "AvaloniaAccessUnstablePrivateApis" ), element => element.Value == "true" );
        var preview = XDocument.Load( Path.Combine( root.FullName, "spikes", "DesktopPreview", "SharpMarker.DesktopPreview.csproj" ) );
        Assert.Contains( preview.Descendants( "Compile" ), element =>
            ( string? ) element.Attribute( "Include" ) == "../../src/SharpMarker.Configurator/Companion/ManagedRenderServices.cs" );
        foreach ( var path in Directory.GetFiles( root.FullName, "*.csproj", SearchOption.AllDirectories ) )
        {
            var project = XDocument.Load( path );
            if ( project.Descendants( "AvaloniaAccessUnstablePrivateApis" ).Any( element => element.Value == "true" ) )
            {
                var name = Path.GetFileNameWithoutExtension( path );
                Assert.Contains( name, new[] { "SharpMarker.DesktopPreview", "SharpMarker.DesktopPreview.Tests", "SharpMarker.Configurator" } );
                Assert.Contains( project.Descendants( "MSBuildWarningsAsMessages" ), element => element.Value.Contains( "AVA3001", StringComparison.Ordinal ) );
            }
        }
    }

    private static DirectoryInfo FindRoot( )
    {
        var root = new DirectoryInfo( AppContext.BaseDirectory );
        while ( root is not null && !File.Exists( Path.Combine( root.FullName, "SharpMarker.slnx" ) ) )
        {
            root = root.Parent;
        }

        Assert.NotNull( root );

        return root;
    }

    private static void AssertPortableServicesBoundary( MetadataReader metadata )
    {
        var allowed = new Dictionary<string, string[]>
        {
            // Shared extension constants; no runtime service or Linux application entry point.
            ["SharpMarker.Services"] = ["TokenNames"],
            ["SharpMarker.Services.Persistence"] =
            [
                "SessionCodec", "LoadResult", "StoredSession", "LoadError", "HistoryWarning", "SessionStore", "SessionStorePolicy", "AutosaveDeadline",
                "SessionOperations", "SessionOperationResult", "SessionOperationError", "ActiveSession", "RetainedAsset",
                "SessionCatalogue", "CatalogueResult", "CatalogueEntry", "RecentSession", "SaveResult", "SaveError",
                "SessionInspection", "SessionClearing", "SessionClearResult", "SavedSessionState", "RecoverySessions",
                // Shared typed notice formatting; this static table does not construct a desktop service.
                "SessionErrorNotices",
                // Static validation of a custom Windows default session path; it opens no session store of its own.
                "WindowsSessionPath",
                // The profile's release marker uses only the shared file writer.
                "WhatsNewStore"
            ],
            ["SharpMarker.Services.Images"] =
            [
                "SanitizedCopyService", "SanitizedCopy", "ImageImporter", "ImageAdmission", "ImageFileImportService",
                "HelperCommand", "ConfiguratorRunner", "CompanionResult", "CompanionKind"
            ],
            ["SharpMarker.Services.Clipboard"] = ["ShapeClipboardCodec", "ShapeClipboardContent", "ShapeClipboardRead", "ClipboardAsset"],
            // A0 admits shared style storage as well as validation; no Linux persistence coordinator or service graph is admitted.
            ["SharpMarker.Services.Styles"] = ["StyleLibrary", "StyleLibraryStore", "StyleLibraryProblem", "StyleLibraryJson"],
            ["SharpMarker.Services.Capture"] =
            [
                "CaptureName", "CaptureFileSaver", "CaptureFileResult", "ExportPrepared", "ExportPreparationFailure", "ExportPreparationService",
                "ExportPlan", "ExportRasterResolver", "ExportPixels", "SelectionImageExporter",
                "CaptureFilename", "PdfExportService", "PdfPrepared", "SvgExportService", "SvgPrepared", "SvgFile",
                "ReplayExportService", "ReplaySaved",
                "CaptureRecents", "RecentCapture", "CaptureBundle", "CaptureBundleWriter", "CaptureReportDetails",
                "CapturePixels", "AnnotatedDesktopCapture", "RegionReviewPreparation", "ReviewCutPreparation", "DirectCaptureResult",
                // B5 reuses only PixelRegion's pure OCR coordinate rounding; it never constructs the Linux/Tesseract service.
                "ScreenTextService",
                // The display text recognizer returns this transient OCR result; only WindowsProof constructs the Tesseract service.
                "ScreenTextRead", "ScreenTextOutcome",
                // Optional constructor parameter on the portable preparer; the preview supplies no desktop backend in A1.
                "IDesktopCapture", "AcquisitionLifecycle"
            ],
            ["SharpMarker.Services.Processes"] = ["ProcessRunner", "IProcessRunner", "ProcessLimits", "ProcessResult", "ChildLifetime"]
        };

        foreach ( var handle in metadata.TypeReferences )
        {
            var type = metadata.GetTypeReference( handle );
            var space = metadata.GetString( type.Namespace );
            if ( space.StartsWith( "SharpMarker.Services", StringComparison.Ordinal ) )
            {
                Assert.Contains( space, allowed.Keys );
                Assert.Contains( metadata.GetString( type.Name ), allowed[space] );
            }
        }
    }
}
