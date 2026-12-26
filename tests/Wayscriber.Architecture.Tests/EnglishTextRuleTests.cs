using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Wayscriber.Architecture.Tests;

public sealed class EnglishTextRuleTests
{
    [Theory]
    [InlineData( "For", "src/Wayscriber.Config/Localization/MacCapturePermissionText.cs", false )]
    [InlineData( "Other", "src/Wayscriber.Config/Localization/MacCapturePermissionText.cs", true )]
    [InlineData( "For", "src/Wayscriber.Config/Other.cs", true )]
    public void OnlyTheSharedMacPermissionSelectorCanChooseItsLanguageCatalogue( string method, string path, bool violation )
    {
        var source = $$"""
            namespace Wayscriber.Config;
            abstract class MacCapturePermissionText
            {
                static MacCapturePermissionText {{method}}() => new EnglishMacCapturePermissionText();
            }
            sealed class EnglishMacCapturePermissionText : MacCapturePermissionText {}
            """;
        var assemblies = ( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!;
        var references = assemblies.Split( Path.PathSeparator ).Select( path => MetadataReference.CreateFromFile( path ) );
        var tree = CSharpSyntaxTree.ParseText( source, path: path, cancellationToken: TestContext.Current.CancellationToken );
        var compilation = CSharpCompilation.Create( "MacPermissionLanguageSelection", [tree], references );

        Assert.Equal( violation, EnglishTextRules.Violations( compilation, tree ).Count > 0 );
    }

    [Fact]
    public void OmittingRuntimeAreasIsACompilerError( )
    {
        var assemblies = ( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!;
        var references = assemblies.Split( Path.PathSeparator ).Select( path => MetadataReference.CreateFromFile( path ) );
        var tree = CSharpSyntaxTree.ParseText( "class Probe { object Read() => new Wayscriber.Interaction.Localization.UiText(\"en\", null!, null!); }",
            cancellationToken: TestContext.Current.CancellationToken );
        var compilation = CSharpCompilation.Create( "RequiredAreas", [tree], references,
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary ) );
        Assert.Contains( compilation.GetDiagnostics( TestContext.Current.CancellationToken ), diagnostic => diagnostic.Id == "CS9035" );
    }

    [Theory]
    [InlineData( "class Probe { string Read(Wayscriber.Interaction.Operations.WorkerNotice notice) => notice.Diagnostic; }" )]
    [InlineData( "class Probe { string Read(Wayscriber.Config.DocumentStatus status) => Wayscriber.Config.DocumentDiagnostics.FormatInvariant(status); }" )]
    [InlineData( "namespace Wayscriber.Config { static class DocumentDiagnostics { " +
        "static string FormatInvariant(DocumentStatus s) => \"diagnostic\"; static string Caption(DocumentStatus s) => FormatInvariant(s); } }",
        "src/Wayscriber.Config/Settings/DocumentDiagnostics.cs" )]
    [InlineData( "namespace Wayscriber.Config { static class DocumentDiagnostics { static string FormatInvariant(DocumentStatus s) => " +
        "Wayscriber.Services.Integration.SetupDiagnostics.FileStateInvariant(Wayscriber.Services.Integration.SetupFileState.Installed); } }",
        "src/Wayscriber.Configurator/DocumentDiagnostics.cs" )]
    [InlineData( "namespace Other { static class DocumentDiagnostics { static string FormatInvariant(Wayscriber.Config.DocumentStatus s) => " +
        "Wayscriber.Config.DocumentDiagnostics.FormatInvariant(s); } }", "src/Wayscriber.Config/Settings/DocumentDiagnostics.cs" )]
    [InlineData( "class Probe { string Read(Wayscriber.Services.Integration.SetupResult result) => " +
        "Wayscriber.Services.Integration.SetupDiagnostics.FormatInvariant(result); }" )]
    [InlineData( "class Probe { string Read(Wayscriber.Config.BuildInfo build) => Wayscriber.Config.BuildInfoDiagnostics.DetailsInvariant(build); }" )]
    [InlineData( "class Probe { System.Threading.Tasks.Task Read(Wayscriber.Config.DocumentStatus status) => " +
        "System.Console.Out.WriteLineAsync(Wayscriber.Config.DocumentDiagnostics.FormatInvariant(status)); }" )]
    [InlineData( "class Console { public static System.IO.TextWriter Error => System.Console.Out; } " +
        "class Probe { System.Threading.Tasks.Task Read(Wayscriber.Config.DocumentStatus status) => " +
        "Console.Error.WriteLineAsync(Wayscriber.Config.DocumentDiagnostics.FormatInvariant(status)); }" )]
    [InlineData( "namespace Wayscriber.Services.Integration { class SetupException(SetupIssue issue) : " +
        "System.IO.IOException(SetupDiagnostics.FormatInvariant(issue)); }", "src/Wayscriber.Configurator/SetupResult.cs" )]
    [InlineData( "namespace Other { class SetupException(Wayscriber.Services.Integration.SetupIssue issue) : " +
        "System.IO.IOException(Wayscriber.Services.Integration.SetupDiagnostics.FormatInvariant(issue)); }",
        "src/Wayscriber.Services/Integration/SetupResult.cs" )]
    [InlineData( "namespace Wayscriber.Services.Integration { class SetupException : System.IO.IOException { " +
        "string Caption(SetupIssue issue) => SetupDiagnostics.FormatInvariant(issue); } }",
        "src/Wayscriber.Services/Integration/SetupResult.cs" )]
    [InlineData( "class Probe { void Tell(string text) {} void Show(Wayscriber.Interaction.Operations.WorkerNotice notice) { Tell(notice.Diagnostic); } }" )]
    [InlineData( "class ProbeText { Wayscriber.Interaction.Operations.WorkerNotice notice; string Caption => notice.Diagnostic; }",
        "src/Wayscriber.Interaction/Localization/ProbeText.cs" )]
    [InlineData( "namespace Wayscriber.App { class ActiveApplication { object ResolveLanguage() => Wayscriber.Interaction.Localization.UiText.English; } }",
        "src/Wayscriber.App/Overlay/ActiveApplication.Configuration.cs" )]
    [InlineData( "using T = Wayscriber.Interaction.Localization.UiText; class Probe { object Read() => T.English; }" )]
    [InlineData( "class Probe { object Read() => new Wayscriber.Interaction.Localization.EnglishLabelText(); }" )]
    [InlineData( "class Probe { object Read() => Wayscriber.Interaction.Localization.BoardsText.English; }" )]
    [InlineData( "class Probe { object Read() => Wayscriber.Interaction.Localization.BoardsText.SimplifiedChinese; }" )]
    [InlineData( "namespace Wayscriber.App { class ApplicationLanguages { object CreateEnglish() => " +
                 "Wayscriber.Interaction.Localization.BoardsText.SimplifiedChinese; } }",
        "src/Wayscriber.App/Overlay/ApplicationLanguages.cs" )]
    [InlineData( "namespace Wayscriber.Interaction.Localization { class ProbeText { static object Other { get; } = BoardsText.English; } }" )]
    [InlineData( "namespace Wayscriber.Interaction.Localization { class ProbeText { object English { get; } = BoardsText.English; } }" )]
    [InlineData( "class Probe { string Read(Wayscriber.Interaction.Localization.BoardsText text) => text.BadgeFormat; }" )]
    [InlineData( "class Probe { object Read() => Wayscriber.Config.EnglishCommandText.Instance; }" )]
    [InlineData( "class Probe { object Read() => new Wayscriber.Config.EnglishInterfaceFontNoticeText(); }",
        "src/Wayscriber.Config/Integration/Probe.cs" )]
    [InlineData( "namespace Wayscriber.Config { class InterfaceFontNotice { object Other() => new EnglishInterfaceFontNoticeText(); } }",
        "src/Wayscriber.Config/Integration/InterfaceFontNotice.cs" )]
    [InlineData( "namespace Wayscriber.Config { class InterfaceFontNotice { object Take() => EnglishCommandText.Instance; } }",
        "src/Wayscriber.Config/Integration/InterfaceFontNotice.cs" )]
    [InlineData( "namespace Wayscriber.Config { class InterfaceFontNotice { object Take() => new EnglishInterfaceFontNoticeText(); } }",
        "src/Wayscriber.Config/Integration/Other.cs" )]
    [InlineData( "namespace Other { class InterfaceFontNotice { object Take() => new Wayscriber.Config.EnglishInterfaceFontNoticeText(); } }",
        "src/Wayscriber.Config/Integration/InterfaceFontNotice.cs" )]
    [InlineData( "class Probe { object Read() => new Wayscriber.Domain.EnglishCaptionsText(); }" )]
    [InlineData( "class Probe { void Read(Wayscriber.Interaction.Localization.LabelText text = null) {} }" )]
    [InlineData( "class Probe { void ApplyConfiguration(Wayscriber.Interaction.Localization.UiText text = null) {} }" )]
    [InlineData( "class ProbeText { } class Probe { object Read() => Wayscriber.Interaction.Localization.UiText.English; }" )]
    [InlineData( "class Probe { object ResolveLanguage() => new Wayscriber.Services.Shortcuts.EnglishServiceText(); }" )]
    [InlineData( "namespace Wayscriber.App { class ActiveApplication { object ResolveLanguage() => Wayscriber.Interaction.Localization.UiText.English; } }" )]
    [InlineData( "class Probe { void Read(Wayscriber.Services.Shortcuts.ServiceText text = null) {} }" )]
    [InlineData( "class Probe { object Read() => Wayscriber.Interaction.Localization.UiText.SimplifiedChinese; }" )]
    [InlineData( "class ProbeText { object Read() => Wayscriber.Interaction.Localization.UiText.English; }" )]
    [InlineData( "class Probe { object Main() => Wayscriber.Services.Shortcuts.ServiceText.English; }" )]
    [InlineData( "class Probe { object Read() => new Wayscriber.Services.Images.EnglishFileChooserText(); }" )]
    [InlineData( "class Probe { void Read(Wayscriber.Services.Images.FileChooserText text = null) {} }" )]
    [InlineData( "namespace Wayscriber.Configurator { class ConfiguratorLanguages { object CreateEnglish() => " +
                 "Wayscriber.Configurator.EditorText.SimplifiedChinese; } }",
        "src/Wayscriber.Configurator/Companion/ConfiguratorLanguages.cs" )]
    [InlineData( "class Probe { string Read(Wayscriber.Configurator.EditorText text) => text.SearchPlaceholderFormat; }" )]
    [InlineData( "class Probe { object Read() => Wayscriber.Configurator.ConfiguratorText.English; }" )]
    [InlineData( "namespace Wayscriber.App { class ApplicationLanguages { object CreateEnglish() => " +
                 "Wayscriber.Interaction.Localization.UiText.SimplifiedChinese; } }",
        "src/Wayscriber.App/Overlay/ApplicationLanguages.cs" )]
    [InlineData( "namespace Wayscriber.Interaction.Localization { abstract class EnglishProbeText : HudText { " +
                 "protected EnglishProbeText() : base(null, null!) {} object Read() => UiText.English; } }" )]
    [InlineData( "namespace Wayscriber.Configurator { abstract class ProbeText { object Read() => ConfiguratorText.English; } }" )]
    [InlineData( "class Probe { object Read() => new Wayscriber.Interaction.Localization.SimplifiedChineseHudText(); }" )]
    [InlineData( "namespace Wayscriber.App { class ApplicationLanguages { object Other() => " +
                 "Wayscriber.Interaction.Localization.UiText.SimplifiedChinese; } }",
        "src/Wayscriber.App/Overlay/ApplicationLanguages.cs" )]
    [InlineData( "class Probe { object Read() => new Wayscriber.Configurator.EnglishSettingsText(); }" )]
    [InlineData( "class Probe { void Read(Wayscriber.Configurator.ConfiguratorText text = null) {} }" )]
    [InlineData( "class Probe { void Read(Wayscriber.Configurator.ChoiceText text = null) {} }" )]
    [InlineData( "namespace Wayscriber.Configurator { class ConfiguratorLanguages { object Other() => ConfiguratorText.English; } }",
        "src/Wayscriber.Configurator/Companion/ConfiguratorLanguages.cs" )]
    [InlineData( "namespace Wayscriber.Configurator { class Other { object CreateEnglish() => ConfiguratorText.English; } }",
        "src/Wayscriber.Configurator/Companion/ConfiguratorLanguages.cs" )]
    [InlineData( "namespace Other { class ConfiguratorLanguages { object CreateEnglish() => Wayscriber.Configurator.ConfiguratorText.English; } }",
        "src/Wayscriber.Configurator/Companion/ConfiguratorLanguages.cs" )]
    [InlineData( "namespace Wayscriber.Configurator { class ConfiguratorLanguages { object CreateEnglish() => ConfiguratorText.English; } }",
        "src/Wayscriber.Configurator/Other.cs" )]
    [InlineData( "namespace Other { class ActiveApplication { object ResolveLanguage() => Wayscriber.Interaction.Localization.UiText.English; } }",
        "src/Wayscriber.App/Overlay/ActiveApplication.Configuration.cs" )]
    [InlineData( "namespace Wayscriber.App { class Other { object Main() => Wayscriber.Services.Shortcuts.ServiceText.English; } }",
        "src/Wayscriber.App/CommandLine/Program.cs" )]
    [InlineData( "namespace Wayscriber.App { class ApplicationLanguages { object Other() => Wayscriber.Interaction.Localization.UiText.English; } }",
        "src/Wayscriber.App/Overlay/ApplicationLanguages.cs" )]
    [InlineData( "namespace Wayscriber.Interaction.Localization { abstract class EnglishProbeText : HudText { " +
                 "protected EnglishProbeText() : base(null, " +
                 "new System.Collections.Generic.Dictionary<Wayscriber.Interaction.Input.MouseButton, string>()) {} " +
                 "string Caption(Wayscriber.Interaction.Operations.WorkerNotice n) => n.Diagnostic; } }",
        "src/Wayscriber.Interaction/Localization/EnglishProbeText.cs" )]
    [InlineData( "class Probe { object Read() => new Wayscriber.Configurator.EnglishDocumentText(); }" )]
    [InlineData( "class Probe { void Read(Wayscriber.Configurator.KeybindingsText text = null) {} }" )]
    [InlineData( "class Probe { void Read(Wayscriber.Configurator.ToolbarLayoutsText text = null) {} }" )]
    [InlineData( "class Probe { string Read(Wayscriber.Config.BindingIssue issue) => Wayscriber.Config.BindingValidation.FormatDiagnostic(issue); }",
        "src/Wayscriber.Configurator/Settings/Probe.cs" )]
    [InlineData( "class Probe { string Read(Wayscriber.Config.BindingProblem problem) => problem.FormatDiagnostic(); }",
        "src/Wayscriber.Configurator/Settings/Probe.cs" )]
    public void DisplayCodeCannotChooseEnglishOrOmitText( string source, string file = "Panels/Probe.cs" )
    {
        var assemblies = ( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!;
        var references = assemblies
            .Split( Path.PathSeparator )
            .Select( path => MetadataReference.CreateFromFile( path ) );
        var tree = CSharpSyntaxTree.ParseText( source, path: file, cancellationToken: TestContext.Current.CancellationToken );
        var compilation = CSharpCompilation.Create( "EnglishLeak", [tree], references,
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary ) );
        Assert.DoesNotContain( compilation.GetDiagnostics( TestContext.Current.CancellationToken ),
            diagnostic => diagnostic.Severity == DiagnosticSeverity.Error );
        Assert.NotEmpty( EnglishTextRules.Violations( compilation, tree ) );
    }

    [Fact]
    public void ConfiguratorLanguagesMayUseStaticSimplifiedChineseTextInstance( )
    {
        const string source = """
            namespace Wayscriber.Configurator;

            internal sealed class ConfiguratorLanguages
            {
                private static object CreateSimplifiedChinese( ) => EditorText.SimplifiedChinese;
            }
            """;
        var assemblies = ( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!;
        var references = assemblies
            .Split( Path.PathSeparator )
            .Select( path => MetadataReference.CreateFromFile( path ) );
        var tree = CSharpSyntaxTree.ParseText( source, path: "src/Wayscriber.Configurator/Companion/ConfiguratorLanguages.cs",
            cancellationToken: TestContext.Current.CancellationToken );
        var compilation = CSharpCompilation.Create( "ConfiguratorChineseSelection", [tree], references,
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary ) );
        Assert.DoesNotContain( compilation.GetDiagnostics( TestContext.Current.CancellationToken ),
            diagnostic => diagnostic.Severity == DiagnosticSeverity.Error );
        Assert.Empty( EnglishTextRules.Violations( compilation, tree ) );
    }

    [Theory]
    [InlineData( "Interaction" )]
    [InlineData( "App" )]
    [InlineData( "Services" )]
    [InlineData( "Platform.Wayland" )]
    [InlineData( "Configurator" )]
    [InlineData( "Config" )]
    public void DisplayOwnersUseOnlySelectedText( string project )
    {
        var root = ProjectModel.RepositoryRoot( );
        var directory = ProjectModel.ProjectDirectory( root, project );
        var compilation = ProjectModel.Load( root, project );
        foreach ( var tree in compilation.SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) ) )
        {
            var violations = EnglishTextRules.Violations( compilation, tree );
            Assert.True( violations.Count == 0, string.Join( Environment.NewLine, violations ) );
        }
    }

    [Fact]
    public void WorkerNoticesCannotImplicitlyAcceptUntranslatedStrings( )
    {
        var assemblies = ( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!;
        var references = assemblies.Split( Path.PathSeparator ).Select( path => MetadataReference.CreateFromFile( path ) );
        var tree = CSharpSyntaxTree.ParseText( "class Probe { Wayscriber.Interaction.Operations.WorkerNotice Notice() => \"Untranslated text\"; }",
            cancellationToken: TestContext.Current.CancellationToken );
        var compilation = CSharpCompilation.Create( "NoticeContract", [tree], references,
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary ) );
        Assert.Contains( compilation.GetDiagnostics( TestContext.Current.CancellationToken ),
            diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Id == "CS0029" );
    }

    [Theory]
    [InlineData( """
        using Microsoft.Extensions.Logging;
        class Probe
        {
            void Report(ILogger logger, Wayscriber.Interaction.Operations.WorkerNotice n)
            {
                logger.LogWarning("{Notice}", n.Diagnostic);
            }
        }
        """,
        "src/Wayscriber.App/Overlay/Probe.cs" )]
    [InlineData( "class Probe { string Print(Wayscriber.Interaction.Operations.WorkerNotice n) => n.Diagnostic; }",
        "src/Wayscriber.App/CommandLine/Probe.cs" )]
    public void InvariantDiagnosticsRemainAvailableToLoggingAndCliOwners( string source, string file )
    {
        var assemblies = ( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!;
        var references = assemblies.Split( Path.PathSeparator ).Select( path => MetadataReference.CreateFromFile( path ) );
        var tree = CSharpSyntaxTree.ParseText( source, path: file, cancellationToken: TestContext.Current.CancellationToken );
        var compilation = CSharpCompilation.Create( "DiagnosticBoundary", [tree], references,
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary ) );
        Assert.DoesNotContain( compilation.GetDiagnostics( TestContext.Current.CancellationToken ),
            diagnostic => diagnostic.Severity == DiagnosticSeverity.Error );
        Assert.Empty( EnglishTextRules.Violations( compilation, tree ) );
    }
}
