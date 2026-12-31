using System.Collections.Generic;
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
        context.RegisterCompilationStartAction( RegisterCompilation );
    }

    private static void RegisterCompilation( CompilationStartAnalysisContext compilationContext )
    {
        var state = CreateState( compilationContext.Options, compilationContext.Compilation );
        compilationContext.RegisterSyntaxTreeAction( context => Analyze( context, state ) );
        compilationContext.RegisterSyntaxNodeAction( context => RejectSuppression( context, state ), SyntaxKind.Attribute );
    }

    private static CompilationState CreateState( AnalyzerOptions options, Compilation compilation )
    {
        var globalOptions = options.AnalyzerConfigOptionsProvider.GlobalOptions;
        globalOptions.TryGetValue( LocalNames.BuildPropertyWayscriberRepositoryRoot, out var repositoryRoot );
        globalOptions.TryGetValue( LocalNames.BuildPropertyWayscriberGenerationPass, out var generation );
        var isGenerationPass = generation == LocalNames.True;
        HashSet<string>? generatorAssemblies = null;
        if ( isGenerationPass &&
             globalOptions.TryGetValue( LocalNames.BuildPropertyWayscriberFormattedGeneratorAssemblies, out var rawAssemblies ) &&
             !string.IsNullOrEmpty( rawAssemblies ) )
        {
            generatorAssemblies = new( rawAssemblies.Split( LocalNames.GeneratorAssemblySeparator ), System.StringComparer.Ordinal );
        }

        var additionalFiles = new HashSet<string>( System.StringComparer.Ordinal );
        foreach ( var file in options.AdditionalFiles )
        {
            additionalFiles.Add( file.Path.Replace( '\\', '/' ) );
        }

        return new( repositoryRoot ?? "", isGenerationPass, generatorAssemblies, additionalFiles, compilation );
    }

    private static void RejectSuppression( SyntaxNodeAnalysisContext context, CompilationState state )
    {
        var attribute = ( AttributeSyntax ) context.Node;
        if ( attribute.ArgumentList is null || !CanBeSuppressionAttribute( attribute, state ) )
        {
            return;
        }

        if ( IsVendorSource( context.Node.SyntaxTree.FilePath, state.RepositoryRoot ) )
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

    private static bool CanBeSuppressionAttribute( AttributeSyntax attribute, CompilationState state )
    {
        if ( IsSuppressionName( RightmostName( attribute.Name ) ) )
        {
            return true;
        }

        var first = LeftmostName( attribute.Name );
        if ( first.Length == 0 || first == LocalNames.Global )
        {
            return false;
        }

        return HasMatchingLocalAlias( attribute, first ) || state.HasGlobalAlias( first );
    }

    private static bool IsSuppressionName( string name ) => name is LocalNames.SuppressMessage
        or LocalNames.SuppressMessageAttribute
        or LocalNames.UnconditionalSuppressMessage
        or LocalNames.UnconditionalSuppressMessageAttribute;

    private static string RightmostName( NameSyntax name ) => name switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax aliasQualified => aliasQualified.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => ""
    };

    private static string LeftmostName( NameSyntax name )
    {
        var current = name;
        while ( current is QualifiedNameSyntax qualified )
        {
            current = qualified.Left;
        }

        return current switch
        {
            AliasQualifiedNameSyntax aliasQualified => aliasQualified.Alias.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => ""
        };
    }

    private static bool HasMatchingLocalAlias( AttributeSyntax attribute, string aliasName )
    {
        for ( var node = attribute.Parent; node is not null; node = node.Parent )
        {
            var usings = node switch
            {
                BaseNamespaceDeclarationSyntax ns => ns.Usings,
                CompilationUnitSyntax unit => unit.Usings,
                _ => default
            };

            foreach ( var directive in usings )
            {
                if ( directive.Alias is { } alias && alias.Name.Identifier.ValueText == aliasName )
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsCompilerEmission( string path, HashSet<string>? generatorAssemblies )
    {
        if ( generatorAssemblies is null || generatorAssemblies.Count == 0 )
        {
            return false;
        }

        // With emitted files enabled, Roslyn reports absolute paths under the compiler output directory.
        foreach ( var segment in path.Split( '/' ) )
        {
            if ( generatorAssemblies.Contains( segment ) )
            {
                return true;
            }
        }

        return false;
    }

    private static bool ShouldDeferLayout( CompilationState state, string path )
    {
        if ( !state.IsGenerationPass )
        {
            return false;
        }

        return IsCompilerEmission( path, state.GeneratorAssemblies ) && !state.AdditionalFiles.Contains( path );
    }

    private static void Analyze( SyntaxTreeAnalysisContext context, CompilationState state )
    {
        var path = context.Tree.FilePath.Replace( '\\', '/' );
        if ( IsVendorSource( path, state.RepositoryRoot ) )
        {
            return;
        }

        if ( ShouldDeferLayout( state, path ) )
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

    private sealed class CompilationState
    {
        private readonly System.Lazy<HashSet<string>?> _globalAliases;

        internal string RepositoryRoot { get; }

        internal bool IsGenerationPass { get; }

        internal HashSet<string>? GeneratorAssemblies { get; }

        internal HashSet<string> AdditionalFiles { get; }

        internal CompilationState( string repositoryRoot, bool isGenerationPass, HashSet<string>? generatorAssemblies,
            HashSet<string> additionalFiles, Compilation compilation )
        {
            RepositoryRoot = repositoryRoot;
            IsGenerationPass = isGenerationPass;
            GeneratorAssemblies = generatorAssemblies;
            AdditionalFiles = additionalFiles;
            _globalAliases = new( ( ) => CollectGlobalAliases( compilation ) );
        }

        internal bool HasGlobalAlias( string name ) => _globalAliases.Value?.Contains( name ) == true;

        private static HashSet<string>? CollectGlobalAliases( Compilation compilation )
        {
            HashSet<string>? aliases = null;
            foreach ( var tree in compilation.SyntaxTrees )
            {
                if ( tree.GetRoot( ) is not CompilationUnitSyntax unit )
                {
                    continue;
                }

                foreach ( var directive in unit.Usings )
                {
                    if ( !directive.GlobalKeyword.IsKind( SyntaxKind.None ) && directive.Alias is { } alias )
                    {
                        aliases ??= new( System.StringComparer.Ordinal );
                        aliases.Add( alias.Name.Identifier.ValueText );
                    }
                }
            }

            return aliases;
        }
    }
}

file static class LocalNames
{
    internal const string BuildPropertyWayscriberFormattedGeneratorAssemblies = "build_property.WayscriberFormattedGeneratorAssemblies";

    internal const string BuildPropertyWayscriberGenerationPass = "build_property.WayscriberGenerationPass";

    internal const string BuildPropertyWayscriberRepositoryRoot = "build_property.WayscriberRepositoryRoot";

    internal const char GeneratorAssemblySeparator = ',';

    internal const string Global = "global";

    internal const string Readability = "Readability";

    internal const string SMSTYLE001 = "SMSTYLE001";

    internal const string SMSTYLE002 = "SMSTYLE002";

    internal const string SMSTYLE003 = "SMSTYLE003";

    internal const string SMSTYLE004 = "SMSTYLE004";

    internal const string SMSTYLE005 = "SMSTYLE005";

    internal const string SuppressMessage = "SuppressMessage";

    internal const string SuppressMessageAttribute = "SuppressMessageAttribute";

    internal const string SystemDiagnosticsCodeAnalysisSuppressMessageAttribute = "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute";

    internal const string SystemDiagnosticsCodeAnalysisUnconditionalSuppressMessageAttribute =
        "System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessageAttribute";

    internal const string ToolsWaylandSourceGenerator = "tools/Wayland.SourceGenerator/";

    internal const string True = "true";

    internal const string UnconditionalSuppressMessage = "UnconditionalSuppressMessage";

    internal const string UnconditionalSuppressMessageAttribute = "UnconditionalSuppressMessageAttribute";

    internal const string VendorAvaloniaUnicode = "vendor/Avalonia.Unicode/";
}
