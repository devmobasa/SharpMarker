using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

namespace SharpMarker.Desktop.Tests;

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

    /// <summary>The projects that may use Avalonia's unstable private APIs: the managed clock bootstrap's hosts and the tests that probe Avalonia.</summary>
    private static readonly string[] PrivateApiProjects =
    [
        "SharpMarker.App.Mac", "SharpMarker.Desktop.Tests", "SharpMarker.App.Mac.Tests", "SharpMarker.Configurator"
    ];

    /// <summary>The shared preview and the Windows app reference no Mac project, so no Mac assembly can reach the Windows build.</summary>
    [Theory]
    [InlineData( "SharpMarker.Desktop", "SharpMarker.Desktop.csproj" )]
    [InlineData( "SharpMarker.App.Windows", "SharpMarker.App.Windows.csproj" )]
    public void ThePortablePreviewAndTheWindowsAppReferenceNoMacProject( string folder, string file )
    {
        var path = Path.Combine( PreviewRepository.Root( ).FullName, "src", folder, file );

        var references = XDocument
            .Load( path )
            .Descendants( "ProjectReference" )
            .Select( element => Path.GetFileNameWithoutExtension( ( string? ) element.Attribute( "Include" ) ) )
            .ToArray( );

        Assert.DoesNotContain( "SharpMarker.Platform.Mac", references );
        Assert.DoesNotContain( "SharpMarker.App.Mac", references );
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
            "SharpMarker.Domain", "SharpMarker.Config", "SharpMarker.Interaction", "SharpMarker.Rendering", "SharpMarker.Services", "SharpMarker.Hosting"
        };
        Assert.DoesNotContain( references, name => name.StartsWith( "SharpMarker.", StringComparison.Ordinal ) && !allowed.Contains( name ) );
        AssertPortableServicesBoundary( metadata );
        var root = PreviewRepository.Root( );
        var project = XDocument.Load( Path.Combine( root.FullName, "src", "SharpMarker.Desktop", "SharpMarker.Desktop.csproj" ) );
        var declared = project.Descendants( "ProjectReference" )
            .Select( element => Path.GetFileNameWithoutExtension( ( string? ) element.Attribute( "Include" ) ) );
        Assert.Equal( allowed.Order( StringComparer.Ordinal ), declared.Order( StringComparer.Ordinal ) );
    }

    [Fact]
    public void ManagedClockBootstrapIsConfinedToThePreviewAndPinnedAvaloniaVersion( )
    {
        var root = PreviewRepository.Root( );
        var packages = XDocument.Load( Path.Combine( root.FullName, "Directory.Packages.props" ) );
        var avalonia = packages.Descendants( "PackageVersion" ).Single( item => ( string? ) item.Attribute( "Include" ) == "Avalonia" );
        Assert.Equal( "12.2.0", ( string? ) avalonia.Attribute( "Version" ) );
        var configurator = XDocument.Load( Path.Combine( root.FullName, "src", "SharpMarker.Configurator", "SharpMarker.Configurator.csproj" ) );
        Assert.Contains( configurator.Descendants( "AvaloniaAccessUnstablePrivateApis" ), element => element.Value == "true" );
        var preview = XDocument.Load( Path.Combine( root.FullName, "src", "SharpMarker.App.Mac", "SharpMarker.App.Mac.csproj" ) );
        Assert.Contains( preview.Descendants( "Compile" ), element =>
            ( string? ) element.Attribute( "Include" ) == "../SharpMarker.Configurator/Companion/ManagedRenderServices.cs" );
        foreach ( var path in Directory.GetFiles( root.FullName, "*.csproj", SearchOption.AllDirectories ) )
        {
            var project = XDocument.Load( path );
            if ( project.Descendants( "AvaloniaAccessUnstablePrivateApis" ).Any( element => element.Value == "true" ) )
            {
                var name = Path.GetFileNameWithoutExtension( path );
                Assert.Contains( name, PrivateApiProjects );
                Assert.Contains( project.Descendants( "MSBuildWarningsAsMessages" ), element => element.Value.Contains( "AVA3001", StringComparison.Ordinal ) );
            }
        }
    }

    private static void AssertPortableServicesBoundary( MetadataReader metadata )
    {
        var allowed = new Dictionary<string, string[]>
        {
            // Shared extension constants; no runtime service or Linux application entry point.
            ["SharpMarker.Services"] = ["TokenNames"],
            ["SharpMarker.Services.Persistence"] =
            [
                "SessionCodec", "LoadResult", "StoredSession", "LoadError", "HistoryWarning", "OpenedBackup",
                "SessionStore", "SessionStorePolicy", "AutosaveDeadline",
                "SessionOperations", "SessionOperationResult", "SessionOperationError", "ActiveSession", "RetainedAsset",
                "SessionCatalogue", "CatalogueResult", "CatalogueEntry", "CatalogueError", "RecentSession", "SaveResult", "SaveError",
                "SessionInspection", "SessionClearing", "SessionClearResult", "SessionNames", "SavedSessionState", "RecoverySessions", "RecoveryObservation",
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
                // The display text recognizer returns this transient OCR result; only SharpMarker.App.Windows constructs the Tesseract service.
                "ScreenTextRead", "ScreenTextOutcome",
                // Fills the page's redactions over the frozen desktop that recognition reads; it renders and runs no engine.
                "ScreenTextSource",
                // Optional constructor parameter on the portable preparer; the preview supplies no desktop backend in A1.
                "IDesktopCapture", "AcquisitionLifecycle"
            ],
            ["SharpMarker.Services.Processes"] = ["ProcessRunner", "IProcessRunner", "ProcessLimits", "ProcessResult", "ChildLifetime"],
            // The log files of the Windows and macOS apps; the app opens the log, the shared code only writes to it.
            ["SharpMarker.Services.Diagnostics"] = ["WindowsRunLog"],
            // The release check that Linux uses too. It asks the feed for a version and downloads nothing.
            ["SharpMarker.Services.Updates"] =
            [
                "ReleaseUpdateCheck", "ReleaseFeedClient", "UpdateCheckRecord", "UpdateResult",
                // Optional constructor parameter of the release check that asks a source checkout through git; the preview supplies none.
                "UpdateCheck"
            ]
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
