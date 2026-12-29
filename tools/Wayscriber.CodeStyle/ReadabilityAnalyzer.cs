using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Wayscriber.CodeStyle;

[DiagnosticAnalyzer( LanguageNames.CSharp )]
public sealed class ReadabilityAnalyzer : DiagnosticAnalyzer
{
    private const int MaxLineLength = 160;

    private const int MaxSuppressionArguments = 2;

    private static readonly DiagnosticDescriptor Braces = Rule( LocalNames.SMSTYLE001, "Control-flow bodies require braces" );

    private static readonly DiagnosticDescriptor Spacing = Rule( LocalNames.SMSTYLE002, "Separate members with a blank line" );

    private static readonly DiagnosticDescriptor Length = Rule( LocalNames.SMSTYLE003, "Wrap C# lines at 160 characters",
        "Wrap C# lines at 160 characters (line is {0} characters)" );

    private static readonly DiagnosticDescriptor GuardSpacing = Rule( LocalNames.SMSTYLE004, "Separate an if block from the next statement" );

    private static readonly DiagnosticDescriptor Suppression = Rule( LocalNames.SMSTYLE005, "Readability diagnostics cannot be suppressed",
        "Readability diagnostics cannot be suppressed ({0}:{1})" );

    private static readonly ImmutableArray<DiagnosticDescriptor> Supported = ImmutableArray.Create( Braces, Spacing, Length, GuardSpacing, Suppression );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Supported;

    private static DiagnosticDescriptor Rule( string id, string title, string? messageFormat = null ) =>
        new( id, title, messageFormat ?? title, "Readability", DiagnosticSeverity.Error, isEnabledByDefault: true,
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
        var attribute = ( AttributeSyntax ) context.Node;
        if ( attribute.ArgumentList is null )
        {
            return;
        }

        context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue( LocalNames.BuildPropertyWayscriberRepositoryRoot, out var repo );
        if ( IsVendorSource( context.Node.SyntaxTree.FilePath, repo ?? "" ) )
        {
            return;
        }

        var constructor = context.SemanticModel.GetSymbolInfo( attribute, context.CancellationToken )
            .Symbol as IMethodSymbol;

        if ( constructor?.ContainingType.Name is not (LocalNames.SuppressMessageAttribute or LocalNames.UnconditionalSuppressMessageAttribute) )
        {
            return;
        }

        if ( constructor.ContainingType.ToDisplayString( ) is not (LocalNames.SystemDiagnosticsCodeAnalysisSuppressMessageAttribute
                 or LocalNames.SystemDiagnosticsCodeAnalysisUnconditionalSuppressMessageAttribute) )
        {
            return;
        }

        var arguments = attribute.ArgumentList.Arguments;
        var limit = System.Math.Min( MaxSuppressionArguments, arguments.Count );
        for ( var index = 0; index < limit; index++ )
        {
            var constant = context.SemanticModel.GetConstantValue( arguments[index].Expression, context.CancellationToken );
            if ( constant.Value is string value &&
                 (value.StartsWith( "SMSTYLE", System.StringComparison.OrdinalIgnoreCase ) ||
                  value.StartsWith( "IDE0011", System.StringComparison.OrdinalIgnoreCase ) ||
                  value == LocalNames.Readability) )
            {
                var lineSpan = attribute
                    .GetLocation( )
                    .GetLineSpan( );
                var path = string.IsNullOrEmpty( lineSpan.Path ) ? context.Node.SyntaxTree.FilePath : lineSpan.Path;
                var line = lineSpan.StartLinePosition.Line + 1;

                // No source-symbol location: the offending attribute cannot suppress its own rejection.
                context.ReportDiagnostic( Diagnostic.Create( Suppression, Location.None, path, line ) );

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
        options.TryGetValue( LocalNames.BuildPropertyWayscriberGenerationPass, out var generation );
        if ( generation != LocalNames.True )
        {
            return false;
        }

        options.TryGetValue( LocalNames.BuildPropertyWayscriberFormattedGeneratorAssemblies, out var generatorAssemblies );

        return IsCompilerEmission( path, generatorAssemblies ) &&
               !context.Options.AdditionalFiles.Any( file => file.Path.Replace( '\\', '/' ) == path );
    }

    private static void Analyze( SyntaxTreeAnalysisContext context )
    {
        var path = context.Tree.FilePath.Replace( '\\', '/' );
        context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue( LocalNames.BuildPropertyWayscriberRepositoryRoot, out var repo );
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

            if ( node is BlockSyntax block )
            {
                CheckGuardSpacing( context, text, block.Statements );
            }
            else if ( node is SwitchSectionSyntax section )
            {
                CheckGuardSpacing( context, text, section.Statements );
            }

            if ( node is TypeDeclarationSyntax typeDeclaration )
            {
                CheckMemberSpacing( context, text, typeDeclaration.Members, skipGlobalStatements: false );
            }
            else if ( node is BaseNamespaceDeclarationSyntax namespaceDeclaration )
            {
                CheckMemberSpacing( context, text, namespaceDeclaration.Members, skipGlobalStatements: false );
            }
            else if ( node is CompilationUnitSyntax compilationUnit )
            {
                CheckMemberSpacing( context, text, compilationUnit.Members, skipGlobalStatements: true );
            }
        }

        foreach ( var line in text.Lines )
        {
            if ( line.Span.Length <= MaxLineLength )
            {
                continue;
            }

            // Multiline raw-string payloads are fixtures/data; the surrounding C# still observes the limit.
            var token = root.FindToken( line.Start );
            if ( token.Kind( ) is SyntaxKind.MultiLineRawStringLiteralToken && token.Span.Start < line.Start && token.Span.End > line.End )
            {
                continue;
            }

            var location = Location.Create( context.Tree, new TextSpan( line.Start + MaxLineLength, line.Span.Length - MaxLineLength ) );
            context.ReportDiagnostic( Diagnostic.Create( Length, location, line.Span.Length ) );
        }
    }

    private static void CheckGuardSpacing( SyntaxTreeAnalysisContext context, SourceText text, SyntaxList<StatementSyntax> statements )
    {
        for ( var index = 1; index < statements.Count; index++ )
        {
            if ( statements[index - 1] is not IfStatementSyntax )
            {
                continue;
            }

            var end = text.Lines.GetLineFromPosition( statements[index - 1].Span.End ).LineNumber;
            var next = text.Lines.GetLineFromPosition( statements[index].SpanStart ).LineNumber;
            if ( !HasBlankLineBetween( text, end, next ) )
            {
                context.ReportDiagnostic( Diagnostic.Create( GuardSpacing, statements[index].GetLocation( ) ) );
            }
        }
    }

    private static void CheckMemberSpacing( SyntaxTreeAnalysisContext context, SourceText text, SyntaxList<MemberDeclarationSyntax> members,
        bool skipGlobalStatements )
    {
        MemberDeclarationSyntax? previous = null;
        for ( var index = 0; index < members.Count; index++ )
        {
            var member = members[index];
            if ( skipGlobalStatements && member is GlobalStatementSyntax )
            {
                continue;
            }

            if ( previous is not null )
            {
                var end = text.Lines.GetLineFromPosition( previous.Span.End ).LineNumber;
                var start = text.Lines.GetLineFromPosition( member.SpanStart ).LineNumber;
                if ( !HasBlankLineBetween( text, end, start ) )
                {
                    context.ReportDiagnostic( Diagnostic.Create( Spacing, member.GetLocation( ) ) );
                }
            }

            previous = member;
        }
    }

    private static bool HasBlankLineBetween( SourceText text, int firstLine, int secondLine )
    {
        for ( var lineNumber = firstLine + 1; lineNumber < secondLine; lineNumber++ )
        {
            if ( IsBlankLine( text, text.Lines[lineNumber] ) )
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBlankLine( SourceText text, TextLine line )
    {
        var end = line.End;
        for ( var position = line.Start; position < end; position++ )
        {
            if ( !char.IsWhiteSpace( text[position] ) )
            {
                return false;
            }
        }

        return true;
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
    internal const string BuildPropertyWayscriberFormattedGeneratorAssemblies = "build_property.WayscriberFormattedGeneratorAssemblies";

    internal const string BuildPropertyWayscriberGenerationPass = "build_property.WayscriberGenerationPass";

    internal const string BuildPropertyWayscriberRepositoryRoot = "build_property.WayscriberRepositoryRoot";

    internal const char GeneratorAssemblySeparator = ',';

    internal const string Readability = "Readability";

    internal const string SMSTYLE001 = "SMSTYLE001";

    internal const string SMSTYLE002 = "SMSTYLE002";

    internal const string SMSTYLE003 = "SMSTYLE003";

    internal const string SMSTYLE004 = "SMSTYLE004";

    internal const string SMSTYLE005 = "SMSTYLE005";

    internal const string SuppressMessageAttribute = "SuppressMessageAttribute";

    internal const string SystemDiagnosticsCodeAnalysisSuppressMessageAttribute = "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute";

    internal const string SystemDiagnosticsCodeAnalysisUnconditionalSuppressMessageAttribute =
        "System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessageAttribute";

    internal const string ToolsWaylandSourceGenerator = "tools/Wayland.SourceGenerator/";

    internal const string True = "true";

    internal const string UnconditionalSuppressMessageAttribute = "UnconditionalSuppressMessageAttribute";

    internal const string VendorAvaloniaUnicode = "vendor/Avalonia.Unicode/";
}
