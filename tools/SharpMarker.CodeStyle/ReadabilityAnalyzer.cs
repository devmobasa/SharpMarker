using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace SharpMarker.CodeStyle;

[DiagnosticAnalyzer( LanguageNames.CSharp )]
public sealed class ReadabilityAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Braces = Rule( LocalNames.SMSTYLE001, "Control-flow bodies require braces" );

    private static readonly DiagnosticDescriptor Spacing = Rule( LocalNames.SMSTYLE002, "Separate members with a blank line" );

    private static readonly DiagnosticDescriptor Length = Rule( LocalNames.SMSTYLE003, "Wrap C# lines at 160 characters" );

    private static readonly DiagnosticDescriptor GuardSpacing = Rule( LocalNames.SMSTYLE004, "Separate an if block from the next statement" );

    private static readonly DiagnosticDescriptor Suppression = Rule( LocalNames.SMSTYLE005, "Readability diagnostics cannot be suppressed" );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create( Braces, Spacing, Length, GuardSpacing, Suppression );

    private static DiagnosticDescriptor Rule( string id, string message ) =>
        new( id, message, message, "Readability", DiagnosticSeverity.Error, isEnabledByDefault: true,
            customTags: [WellKnownDiagnosticTags.NotConfigurable] );

    public override void Initialize( AnalysisContext context )
    {
        context.ConfigureGeneratedCodeAnalysis( GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics );
        context.EnableConcurrentExecution( );
        context.RegisterSyntaxTreeAction( Analyze );
        context.RegisterSyntaxNodeAction( RejectSuppression, SyntaxKind.Attribute );
    }

    private static void RejectSuppression( SyntaxNodeAnalysisContext context )
    {
        context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue( LocalNames.BuildPropertySharpMarkerRepositoryRoot, out var repo );
        if ( IsVendorSource( context.Node.SyntaxTree.FilePath, repo ?? "" ) )
        {
            return;
        }

        var attribute = ( AttributeSyntax ) context.Node;
        var constructor = context.SemanticModel.GetSymbolInfo( attribute, context.CancellationToken )
            .Symbol as IMethodSymbol;

        if ( constructor?.ContainingType.ToDisplayString( ) is not (LocalNames.SystemDiagnosticsCodeAnalysisSuppressMessageAttribute
                 or LocalNames.SystemDiagnosticsCodeAnalysisUnconditionalSuppressMessageAttribute) ||
             attribute.ArgumentList is null )
        {
            return;
        }

        foreach ( var argument in attribute.ArgumentList.Arguments.Take( 2 ) )
        {
            var constant = context.SemanticModel.GetConstantValue( argument.Expression, context.CancellationToken );
            if ( constant.Value is string value &&
                 (value.StartsWith( "SMSTYLE", System.StringComparison.OrdinalIgnoreCase ) ||
                  value.StartsWith( "IDE0011", System.StringComparison.OrdinalIgnoreCase ) ||
                  value == LocalNames.Readability) )
            {
                // No source-symbol location: the offending attribute cannot suppress its own rejection.
                context.ReportDiagnostic( Diagnostic.Create( Suppression, Location.None ) );

                return;
            }
        }
    }

    private static bool IsCompilerEmission( string path, string? generatorAssemblies )
    {
        if ( generatorAssemblies is null )
        {
            return false;
        }

        // With emitted files enabled, Roslyn reports absolute paths under the compiler output directory.
        var segments = path.Split( '/' );

        return generatorAssemblies
            .Split( LocalNames.GeneratorAssemblySeparator )
            .Any( assembly => segments.Contains( assembly, System.StringComparer.Ordinal ) );
    }

    private static bool ShouldDeferLayout( SyntaxTreeAnalysisContext context, string path )
    {
        var options = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
        options.TryGetValue( LocalNames.BuildPropertySharpMarkerGenerationPass, out var generation );
        if ( generation != LocalNames.True )
        {
            return false;
        }

        options.TryGetValue( LocalNames.BuildPropertySharpMarkerFormattedGeneratorAssemblies, out var generatorAssemblies );

        return IsCompilerEmission( path, generatorAssemblies ) &&
               !context.Options.AdditionalFiles.Any( file => file.Path.Replace( '\\', '/' ) == path );
    }

    private static void Analyze( SyntaxTreeAnalysisContext context )
    {
        var path = context.Tree.FilePath.Replace( '\\', '/' );
        context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue( LocalNames.BuildPropertySharpMarkerRepositoryRoot, out var repo );
        if ( IsVendorSource( path, repo ?? "" ) )
        {
            return;
        }

        if ( ShouldDeferLayout( context, path ) )
        {
            // Only raw in-memory compiler emissions defer layout checks to the formatted final compilation.
            // Handwritten sources and every physical emitted source remain analyzed in both passes.
            return;
        }

        var root = context.Tree.GetRoot( context.CancellationToken );
        var text = context.Tree.GetText( context.CancellationToken );
        foreach ( var node in root.DescendantNodesAndSelf( ) )
        {
            var body = Body( node );
            if ( body is not null and not BlockSyntax && !(node is ElseClauseSyntax && body is IfStatementSyntax) )
            {
                context.ReportDiagnostic( Diagnostic.Create( Braces, body.GetLocation( ) ) );
            }

            var statements = node
                .ChildNodes( )
                .OfType<StatementSyntax>( )
                .ToArray( );

            for ( var i = 1; i < statements.Length; i++ )
            {
                if ( statements[i - 1] is not IfStatementSyntax )
                {
                    continue;
                }

                var end = text.Lines.GetLineFromPosition( statements[i - 1].Span.End ).LineNumber;

                var next = text.Lines.GetLineFromPosition( statements[i].SpanStart ).LineNumber;

                if ( !Enumerable
                        .Range( end + 1, System.Math.Max( 0, next - end - 1 ) )
                        .Any( line => string.IsNullOrWhiteSpace( text
                            .Lines[line]
                            .ToString( ) ) ) )
                {
                    context.ReportDiagnostic( Diagnostic.Create( GuardSpacing, statements[i]
                        .GetLocation( ) ) );
                }
            }

            var members = node is EnumDeclarationSyntax
                ? new MemberDeclarationSyntax[0]
                : node
                    .ChildNodes( )
                    .OfType<MemberDeclarationSyntax>( )
                    .Where( member => member is not GlobalStatementSyntax )
                    .ToArray( );

            for ( var i = 1; i < members.Length; i++ )
            {
                var previous = text.Lines.GetLineFromPosition( members[i - 1].Span.End ).LineNumber;

                var start = text.Lines.GetLineFromPosition( members[i].SpanStart ).LineNumber;

                if ( !Enumerable
                        .Range( previous + 1, System.Math.Max( 0, start - previous - 1 ) )
                        .Any( line => string.IsNullOrWhiteSpace( text
                            .Lines[line]
                            .ToString( ) ) ) )
                {
                    context.ReportDiagnostic( Diagnostic.Create( Spacing, members[i]
                        .GetLocation( ) ) );
                }
            }
        }

        foreach ( var line in text.Lines )
        {
            if ( line.Span.Length <= 160 )
            {
                continue;
            }

            // Multiline raw-string payloads are fixtures/data; the surrounding C# still observes the limit.
            var token = root.FindToken( line.Start );
            if ( token.Kind( ) is SyntaxKind.MultiLineRawStringLiteralToken && token.Span.Start < line.Start && token.Span.End > line.End )
            {
                continue;
            }

            context.ReportDiagnostic( Diagnostic.Create( Length, Location.Create( context.Tree, new TextSpan( line.Start + 160, line.Span.Length - 160 ) ) ) );
        }
    }

    public static bool IsVendorSource( string path, string repositoryRoot )
    {
        path = path.Replace( '\\', '/' );
        repositoryRoot = repositoryRoot
            .Replace( '\\', '/' )
            .TrimEnd( '/' );

        if ( repositoryRoot.Length > 0 )
        {
            if ( !path.StartsWith( repositoryRoot + "/", System.StringComparison.Ordinal ) )
            {
                return false;
            }

            path = path.Substring( repositoryRoot.Length + 1 );
        }

        return path.StartsWith( LocalNames.VendorAvaloniaUnicode, System.StringComparison.Ordinal ) ||
               path.StartsWith( LocalNames.ToolsWaylandSourceGenerator, System.StringComparison.Ordinal );
    }

    private static StatementSyntax? Body( SyntaxNode node ) => node switch
    {
        IfStatementSyntax statement => statement.Statement,
        ElseClauseSyntax statement => statement.Statement,
        ForStatementSyntax statement => statement.Statement,
        ForEachStatementSyntax statement => statement.Statement,
        ForEachVariableStatementSyntax statement => statement.Statement,
        WhileStatementSyntax statement => statement.Statement,
        DoStatementSyntax statement => statement.Statement,
        UsingStatementSyntax statement => statement.Statement,
        LockStatementSyntax statement => statement.Statement,
        FixedStatementSyntax statement => statement.Statement,
        _ => null
    };
}

file static class LocalNames
{
    internal const string BuildPropertySharpMarkerFormattedGeneratorAssemblies = "build_property.SharpMarkerFormattedGeneratorAssemblies";

    internal const string BuildPropertySharpMarkerGenerationPass = "build_property.SharpMarkerGenerationPass";

    internal const string BuildPropertySharpMarkerRepositoryRoot = "build_property.SharpMarkerRepositoryRoot";

    internal const char GeneratorAssemblySeparator = ',';

    internal const string Readability = "Readability";

    internal const string SMSTYLE001 = "SMSTYLE001";

    internal const string SMSTYLE002 = "SMSTYLE002";

    internal const string SMSTYLE003 = "SMSTYLE003";

    internal const string SMSTYLE004 = "SMSTYLE004";

    internal const string SMSTYLE005 = "SMSTYLE005";

    internal const string SystemDiagnosticsCodeAnalysisSuppressMessageAttribute = "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute";

    internal const string SystemDiagnosticsCodeAnalysisUnconditionalSuppressMessageAttribute =
        "System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessageAttribute";

    internal const string ToolsWaylandSourceGenerator = "tools/Wayland.SourceGenerator/";

    internal const string True = "true";

    internal const string VendorAvaloniaUnicode = "vendor/Avalonia.Unicode/";
}
