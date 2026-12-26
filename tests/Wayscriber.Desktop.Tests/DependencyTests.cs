using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

namespace Wayscriber.Desktop.Tests;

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
        "Wayscriber.App.Mac", "Wayscriber.Desktop.Tests", "Wayscriber.App.Mac.Tests", "Wayscriber.Configurator"
    ];

    /// <summary>The shared preview and the Windows app reference no Mac project, so no Mac assembly can reach the Windows build.</summary>
    [Theory]
    [InlineData( "Wayscriber.Desktop", "Wayscriber.Desktop.csproj" )]
    [InlineData( "Wayscriber.App.Windows", "Wayscriber.App.Windows.csproj" )]
    public void ThePortablePreviewAndTheWindowsAppReferenceNoMacProject( string folder, string file )
    {
        var path = Path.Combine( PreviewRepository.Root( ).FullName, "src", folder, file );

        var references = XDocument
            .Load( path )
            .Descendants( "ProjectReference" )
            .Select( element => Path.GetFileNameWithoutExtension( ( string? ) element.Attribute( "Include" ) ) )
            .ToArray( );

        Assert.DoesNotContain( "Wayscriber.Platform.Mac", references );
        Assert.DoesNotContain( "Wayscriber.App.Mac", references );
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
            "Wayscriber.Domain", "Wayscriber.Config", "Wayscriber.Interaction", "Wayscriber.Rendering", "Wayscriber.Services", "Wayscriber.Hosting"
        };
        Assert.DoesNotContain( references, name => name.StartsWith( "Wayscriber.", StringComparison.Ordinal ) && !allowed.Contains( name ) );
        AssertPortableServicesBoundary( metadata );
        var root = PreviewRepository.Root( );
        var project = XDocument.Load( Path.Combine( root.FullName, "src", "Wayscriber.Desktop", "Wayscriber.Desktop.csproj" ) );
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
        var configurator = XDocument.Load( Path.Combine( root.FullName, "src", "Wayscriber.Configurator", "Wayscriber.Configurator.csproj" ) );
        Assert.Contains( configurator.Descendants( "AvaloniaAccessUnstablePrivateApis" ), element => element.Value == "true" );
        var preview = XDocument.Load( Path.Combine( root.FullName, "src", "Wayscriber.App.Mac", "Wayscriber.App.Mac.csproj" ) );
        Assert.Contains( preview.Descendants( "Compile" ), element =>
            ( string? ) element.Attribute( "Include" ) == "../Wayscriber.Configurator/Companion/ManagedRenderServices.cs" );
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
            ["Wayscriber.Services"] = ["TokenNames"],
            ["Wayscriber.Services.Persistence"] =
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
            ["Wayscriber.Services.Images"] =
            [
                "SanitizedCopyService", "SanitizedCopy", "ImageImporter", "ImageAdmission", "ImageFileImportService",
                "HelperCommand", "ConfiguratorRunner", "CompanionResult", "CompanionKind"
            ],
            ["Wayscriber.Services.Clipboard"] = ["ShapeClipboardCodec", "ShapeClipboardContent", "ShapeClipboardRead", "ClipboardAsset"],
            // A0 admits shared style storage as well as validation; no Linux persistence coordinator or service graph is admitted.
            ["Wayscriber.Services.Styles"] = ["StyleLibrary", "StyleLibraryStore", "StyleLibraryProblem", "StyleLibraryJson"],
            ["Wayscriber.Services.Capture"] =
            [
                "CaptureName", "CaptureFileSaver", "CaptureFileResult", "ExportPrepared", "ExportPreparationFailure", "ExportPreparationService",
                "ExportPlan", "ExportRasterResolver", "ExportPixels", "SelectionImageExporter",
                "CaptureFilename", "PdfExportService", "PdfPrepared", "SvgExportService", "SvgPrepared", "SvgFile",
                "ReplayExportService", "ReplaySaved",
                "CaptureRecents", "RecentCapture", "CaptureBundle", "CaptureBundleWriter", "CaptureReportDetails",
                "CapturePixels", "AnnotatedDesktopCapture", "RegionReviewPreparation", "ReviewCutPreparation", "DirectCaptureResult",
                // B5 reuses only PixelRegion's pure OCR coordinate rounding; it never constructs the Linux/Tesseract service.
                "ScreenTextService",
                // The display text recognizer returns this transient OCR result; only Wayscriber.App.Windows constructs the Tesseract service.
                "ScreenTextRead", "ScreenTextOutcome",
                // Fills the page's redactions over the frozen desktop that recognition reads; it renders and runs no engine.
                "ScreenTextSource",
                // Optional constructor parameter on the portable preparer; the preview supplies no desktop backend in A1.
                "IDesktopCapture", "AcquisitionLifecycle"
            ],
            ["Wayscriber.Services.Processes"] = ["ProcessRunner", "IProcessRunner", "ProcessLimits", "ProcessResult", "ChildLifetime"],
            // The log files of the Windows and macOS apps; the app opens the log, the shared code only writes to it.
            ["Wayscriber.Services.Diagnostics"] = ["WindowsRunLog"],
            // The release check that Linux uses too. It asks the feed for a version and downloads nothing.
            ["Wayscriber.Services.Updates"] =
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
            if ( space.StartsWith( "Wayscriber.Services", StringComparison.Ordinal ) )
            {
                Assert.Contains( space, allowed.Keys );
                Assert.Contains( metadata.GetString( type.Name ), allowed[space] );
            }
        }
    }
}
