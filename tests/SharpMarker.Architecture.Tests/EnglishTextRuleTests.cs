using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SharpMarker.Architecture.Tests;

public sealed class EnglishTextRuleTests
{
    [Theory]
    [InlineData( "For", "src/SharpMarker.Config/Localization/MacCapturePermissionText.cs", false )]
    [InlineData( "Other", "src/SharpMarker.Config/Localization/MacCapturePermissionText.cs", true )]
    [InlineData( "For", "src/SharpMarker.Config/Other.cs", true )]
    public void OnlyTheSharedMacPermissionSelectorCanChooseItsLanguageCatalogue( string method, string path, bool violation )
    {
        var source = $$"""
            namespace SharpMarker.Config;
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
        var tree = CSharpSyntaxTree.ParseText( "class Probe { object Read() => new SharpMarker.Interaction.Localization.UiText(\"en\", null!, null!); }",
            cancellationToken: TestContext.Current.CancellationToken );
        var compilation = CSharpCompilation.Create( "RequiredAreas", [tree], references,
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary ) );
        Assert.Contains( compilation.GetDiagnostics( TestContext.Current.CancellationToken ), diagnostic => diagnostic.Id == "CS9035" );
    }

    [Theory]
    [InlineData( "class Probe { string Read(SharpMarker.Interaction.Operations.WorkerNotice notice) => notice.Diagnostic; }" )]
    [InlineData( "class Probe { string Read(SharpMarker.Config.DocumentStatus status) => SharpMarker.Config.DocumentDiagnostics.FormatInvariant(status); }" )]
    [InlineData( "namespace SharpMarker.Config { static class DocumentDiagnostics { " +
        "static string FormatInvariant(DocumentStatus s) => \"diagnostic\"; static string Caption(DocumentStatus s) => FormatInvariant(s); } }",
        "src/SharpMarker.Config/Settings/DocumentDiagnostics.cs" )]
    [InlineData( "namespace SharpMarker.Config { static class DocumentDiagnostics { static string FormatInvariant(DocumentStatus s) => " +
        "SharpMarker.Services.Integration.SetupDiagnostics.FileStateInvariant(SharpMarker.Services.Integration.SetupFileState.Installed); } }",
        "src/SharpMarker.Configurator/DocumentDiagnostics.cs" )]
    [InlineData( "namespace Other { static class DocumentDiagnostics { static string FormatInvariant(SharpMarker.Config.DocumentStatus s) => " +
        "SharpMarker.Config.DocumentDiagnostics.FormatInvariant(s); } }", "src/SharpMarker.Config/Settings/DocumentDiagnostics.cs" )]
    [InlineData( "class Probe { string Read(SharpMarker.Services.Integration.SetupResult result) => " +
        "SharpMarker.Services.Integration.SetupDiagnostics.FormatInvariant(result); }" )]
    [InlineData( "class Probe { string Read(SharpMarker.Config.BuildInfo build) => SharpMarker.Config.BuildInfoDiagnostics.DetailsInvariant(build); }" )]
    [InlineData( "class Probe { System.Threading.Tasks.Task Read(SharpMarker.Config.DocumentStatus status) => " +
        "System.Console.Out.WriteLineAsync(SharpMarker.Config.DocumentDiagnostics.FormatInvariant(status)); }" )]
    [InlineData( "class Console { public static System.IO.TextWriter Error => System.Console.Out; } " +
        "class Probe { System.Threading.Tasks.Task Read(SharpMarker.Config.DocumentStatus status) => " +
        "Console.Error.WriteLineAsync(SharpMarker.Config.DocumentDiagnostics.FormatInvariant(status)); }" )]
    [InlineData( "namespace SharpMarker.Services.Integration { class SetupException(SetupIssue issue) : " +
        "System.IO.IOException(SetupDiagnostics.FormatInvariant(issue)); }", "src/SharpMarker.Configurator/SetupResult.cs" )]
    [InlineData( "namespace Other { class SetupException(SharpMarker.Services.Integration.SetupIssue issue) : " +
        "System.IO.IOException(SharpMarker.Services.Integration.SetupDiagnostics.FormatInvariant(issue)); }",
        "src/SharpMarker.Services/Integration/SetupResult.cs" )]
    [InlineData( "namespace SharpMarker.Services.Integration { class SetupException : System.IO.IOException { " +
        "string Caption(SetupIssue issue) => SetupDiagnostics.FormatInvariant(issue); } }",
        "src/SharpMarker.Services/Integration/SetupResult.cs" )]
    [InlineData( "class Probe { void Tell(string text) {} void Show(SharpMarker.Interaction.Operations.WorkerNotice notice) { Tell(notice.Diagnostic); } }" )]
    [InlineData( "class ProbeText { SharpMarker.Interaction.Operations.WorkerNotice notice; string Caption => notice.Diagnostic; }",
        "src/SharpMarker.Interaction/Localization/ProbeText.cs" )]
    [InlineData( "namespace SharpMarker.App { class ActiveApplication { object ResolveLanguage() => SharpMarker.Interaction.Localization.UiText.English; } }",
        "src/SharpMarker.App/Overlay/ActiveApplication.Configuration.cs" )]
    [InlineData( "using T = SharpMarker.Interaction.Localization.UiText; class Probe { object Read() => T.English; }" )]
    [InlineData( "class Probe { object Read() => new SharpMarker.Interaction.Localization.EnglishLabelText(); }" )]
    [InlineData( "class Probe { object Read() => SharpMarker.Interaction.Localization.BoardsText.English; }" )]
    [InlineData( "class Probe { object Read() => SharpMarker.Interaction.Localization.BoardsText.SimplifiedChinese; }" )]
    [InlineData( "namespace SharpMarker.App { class ApplicationLanguages { object CreateEnglish() => " +
                 "SharpMarker.Interaction.Localization.BoardsText.SimplifiedChinese; } }",
        "src/SharpMarker.App/Overlay/ApplicationLanguages.cs" )]
    [InlineData( "namespace SharpMarker.Interaction.Localization { class ProbeText { static object Other { get; } = BoardsText.English; } }" )]
    [InlineData( "namespace SharpMarker.Interaction.Localization { class ProbeText { object English { get; } = BoardsText.English; } }" )]
    [InlineData( "class Probe { string Read(SharpMarker.Interaction.Localization.BoardsText text) => text.BadgeFormat; }" )]
    [InlineData( "class Probe { object Read() => SharpMarker.Config.EnglishCommandText.Instance; }" )]
    [InlineData( "class Probe { object Read() => new SharpMarker.Config.EnglishInterfaceFontNoticeText(); }",
        "src/SharpMarker.Config/Integration/Probe.cs" )]
    [InlineData( "namespace SharpMarker.Config { class InterfaceFontNotice { object Other() => new EnglishInterfaceFontNoticeText(); } }",
        "src/SharpMarker.Config/Integration/InterfaceFontNotice.cs" )]
    [InlineData( "namespace SharpMarker.Config { class InterfaceFontNotice { object Take() => EnglishCommandText.Instance; } }",
        "src/SharpMarker.Config/Integration/InterfaceFontNotice.cs" )]
    [InlineData( "namespace SharpMarker.Config { class InterfaceFontNotice { object Take() => new EnglishInterfaceFontNoticeText(); } }",
        "src/SharpMarker.Config/Integration/Other.cs" )]
    [InlineData( "namespace Other { class InterfaceFontNotice { object Take() => new SharpMarker.Config.EnglishInterfaceFontNoticeText(); } }",
        "src/SharpMarker.Config/Integration/InterfaceFontNotice.cs" )]
    [InlineData( "class Probe { object Read() => new SharpMarker.Domain.EnglishCaptionsText(); }" )]
    [InlineData( "class Probe { void Read(SharpMarker.Interaction.Localization.LabelText text = null) {} }" )]
    [InlineData( "class Probe { void ApplyConfiguration(SharpMarker.Interaction.Localization.UiText text = null) {} }" )]
    [InlineData( "class ProbeText { } class Probe { object Read() => SharpMarker.Interaction.Localization.UiText.English; }" )]
    [InlineData( "class Probe { object ResolveLanguage() => new SharpMarker.Services.Shortcuts.EnglishServiceText(); }" )]
    [InlineData( "namespace SharpMarker.App { class ActiveApplication { object ResolveLanguage() => SharpMarker.Interaction.Localization.UiText.English; } }" )]
    [InlineData( "class Probe { void Read(SharpMarker.Services.Shortcuts.ServiceText text = null) {} }" )]
    [InlineData( "class Probe { object Read() => SharpMarker.Interaction.Localization.UiText.SimplifiedChinese; }" )]
    [InlineData( "class ProbeText { object Read() => SharpMarker.Interaction.Localization.UiText.English; }" )]
    [InlineData( "class Probe { object Main() => SharpMarker.Services.Shortcuts.ServiceText.English; }" )]
    [InlineData( "class Probe { object Read() => new SharpMarker.Services.Images.EnglishFileChooserText(); }" )]
    [InlineData( "class Probe { void Read(SharpMarker.Services.Images.FileChooserText text = null) {} }" )]
    [InlineData( "namespace SharpMarker.Configurator { class ConfiguratorLanguages { object CreateEnglish() => " +
                 "SharpMarker.Configurator.EditorText.SimplifiedChinese; } }",
        "src/SharpMarker.Configurator/Companion/ConfiguratorLanguages.cs" )]
    [InlineData( "class Probe { string Read(SharpMarker.Configurator.EditorText text) => text.SearchPlaceholderFormat; }" )]
    [InlineData( "class Probe { object Read() => SharpMarker.Configurator.ConfiguratorText.English; }" )]
    [InlineData( "namespace SharpMarker.App { class ApplicationLanguages { object CreateEnglish() => " +
                 "SharpMarker.Interaction.Localization.UiText.SimplifiedChinese; } }",
        "src/SharpMarker.App/Overlay/ApplicationLanguages.cs" )]
    [InlineData( "namespace SharpMarker.Interaction.Localization { abstract class EnglishProbeText : HudText { " +
                 "protected EnglishProbeText() : base(null, null!) {} object Read() => UiText.English; } }" )]
    [InlineData( "namespace SharpMarker.Configurator { abstract class ProbeText { object Read() => ConfiguratorText.English; } }" )]
    [InlineData( "class Probe { object Read() => new SharpMarker.Interaction.Localization.SimplifiedChineseHudText(); }" )]
    [InlineData( "namespace SharpMarker.App { class ApplicationLanguages { object Other() => " +
                 "SharpMarker.Interaction.Localization.UiText.SimplifiedChinese; } }",
        "src/SharpMarker.App/Overlay/ApplicationLanguages.cs" )]
    [InlineData( "class Probe { object Read() => new SharpMarker.Configurator.EnglishSettingsText(); }" )]
    [InlineData( "class Probe { void Read(SharpMarker.Configurator.ConfiguratorText text = null) {} }" )]
    [InlineData( "class Probe { void Read(SharpMarker.Configurator.ChoiceText text = null) {} }" )]
    [InlineData( "namespace SharpMarker.Configurator { class ConfiguratorLanguages { object Other() => ConfiguratorText.English; } }",
        "src/SharpMarker.Configurator/Companion/ConfiguratorLanguages.cs" )]
    [InlineData( "namespace SharpMarker.Configurator { class Other { object CreateEnglish() => ConfiguratorText.English; } }",
        "src/SharpMarker.Configurator/Companion/ConfiguratorLanguages.cs" )]
    [InlineData( "namespace Other { class ConfiguratorLanguages { object CreateEnglish() => SharpMarker.Configurator.ConfiguratorText.English; } }",
        "src/SharpMarker.Configurator/Companion/ConfiguratorLanguages.cs" )]
    [InlineData( "namespace SharpMarker.Configurator { class ConfiguratorLanguages { object CreateEnglish() => ConfiguratorText.English; } }",
        "src/SharpMarker.Configurator/Other.cs" )]
    [InlineData( "namespace Other { class ActiveApplication { object ResolveLanguage() => SharpMarker.Interaction.Localization.UiText.English; } }",
        "src/SharpMarker.App/Overlay/ActiveApplication.Configuration.cs" )]
    [InlineData( "namespace SharpMarker.App { class Other { object Main() => SharpMarker.Services.Shortcuts.ServiceText.English; } }",
        "src/SharpMarker.App/CommandLine/Program.cs" )]
    [InlineData( "namespace SharpMarker.App { class ApplicationLanguages { object Other() => SharpMarker.Interaction.Localization.UiText.English; } }",
        "src/SharpMarker.App/Overlay/ApplicationLanguages.cs" )]
    [InlineData( "namespace SharpMarker.Interaction.Localization { abstract class EnglishProbeText : HudText { " +
                 "protected EnglishProbeText() : base(null, " +
                 "new System.Collections.Generic.Dictionary<SharpMarker.Interaction.Input.MouseButton, string>()) {} " +
                 "string Caption(SharpMarker.Interaction.Operations.WorkerNotice n) => n.Diagnostic; } }",
        "src/SharpMarker.Interaction/Localization/EnglishProbeText.cs" )]
    [InlineData( "class Probe { object Read() => new SharpMarker.Configurator.EnglishKeybindingsText(); }" )]
    [InlineData( "class Probe { void Read(SharpMarker.Configurator.KeybindingsText text = null) {} }" )]
    [InlineData( "class Probe { void Read(SharpMarker.Configurator.ToolbarLayoutsText text = null) {} }" )]
    [InlineData( "class Probe { string Read(SharpMarker.Config.BindingIssue issue) => SharpMarker.Config.BindingValidation.FormatDiagnostic(issue); }",
        "src/SharpMarker.Configurator/Settings/Probe.cs" )]
    [InlineData( "class Probe { string Read(SharpMarker.Config.BindingProblem problem) => problem.FormatDiagnostic(); }",
        "src/SharpMarker.Configurator/Settings/Probe.cs" )]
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
            namespace SharpMarker.Configurator;

            internal sealed class ConfiguratorLanguages
            {
                private static object CreateSimplifiedChinese( ) => EditorText.SimplifiedChinese;
            }
            """;
        var assemblies = ( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!;
        var references = assemblies
            .Split( Path.PathSeparator )
            .Select( path => MetadataReference.CreateFromFile( path ) );
        var tree = CSharpSyntaxTree.ParseText( source, path: "src/SharpMarker.Configurator/Companion/ConfiguratorLanguages.cs",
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
        var tree = CSharpSyntaxTree.ParseText( "class Probe { SharpMarker.Interaction.Operations.WorkerNotice Notice() => \"Untranslated text\"; }",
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
            void Report(ILogger logger, SharpMarker.Interaction.Operations.WorkerNotice n)
            {
                logger.LogWarning("{Notice}", n.Diagnostic);
            }
        }
        """,
        "src/SharpMarker.App/Overlay/Probe.cs" )]
    [InlineData( "class Probe { string Print(SharpMarker.Interaction.Operations.WorkerNotice n) => n.Diagnostic; }",
        "src/SharpMarker.App/CommandLine/Probe.cs" )]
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
