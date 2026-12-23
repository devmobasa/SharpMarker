using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Finds the workers of Services that render a page and have no row in a redaction output table. A worker is a type that uses a method of
/// <c>DocumentRaster</c>, <c>DocumentPdf</c> or <c>DocumentSvg</c>; the previews draw sample shapes, never a page of the user, and are left
/// out. It passes when a row of the Services table names it, in the row itself or in a method of the class that the row reaches. A worker
/// that only writes files with <c>DocumentPdf</c> and <c>DocumentSvg</c> also passes when the rows of the Rendering table call every method of
/// them it uses. One that uses <c>DocumentRaster</c> always needs a row in the Services table, since it chooses the page, the view and the
/// desktop that the pixels show.
/// What the rule cannot see: an output that is made in another way, such as text or a file built without these renderers, still needs its
/// row by hand. Only Services is read, so a worker in another project, such as a preview host, is not checked. A method of Rendering or a
/// shared helper type that wraps a renderer hides its callers, and a new nested type inside a worker that has a row passes with it. A worker
/// with several outputs passes while one of its rows is left, so a second output of the same worker needs its row by hand too. The tables
/// are read as syntax, so overloads of a method count as one.
/// </summary>
internal static class RedactionRowRules
{
    private const string PreviewFolder = "Previews";

    private const string RendererNamespace = "SharpMarker.Rendering";

    private const string ServicesTests = "SharpMarker.Services.Tests";

    private const string RenderingTests = "SharpMarker.Rendering.Tests";

    /// <summary>The fields of the Services tests that hold rows: the pictures, and the texts beside them.</summary>
    private static readonly string[] ServicesTables = ["Outputs", "Texts"];

    private static readonly string[] RenderingTables = ["Outputs"];

    /// <summary>The renderers of whole files, whose output the Rendering table can check for a worker.</summary>
    private static readonly string[] FileRenderers = ["DocumentPdf", "DocumentSvg"];

    private static readonly string[] Renderers = ["DocumentRaster", .. FileRenderers];

    /// <param name="Name">The outermost type that holds the calls, which is the one a row can name.</param>
    /// <param name="Methods">The renderer methods it uses, each as <c>DocumentRaster.Render</c>.</param>
    internal sealed record Worker( string Name, string[] Methods );

    /// <summary>The types of the project in <paramref name="directory"/> that use a renderer outside the previews.</summary>
    internal static Worker[] Workers( Compilation compilation, string directory )
    {
        var renderers = RendererTypes( compilation );
        var calls = compilation
            .SyntaxTrees.Where( tree => !IsPreview( directory, tree.FilePath ) )
            .SelectMany( tree => RendererUses( compilation.GetSemanticModel( tree ), tree, renderers ) );

        return calls
            .GroupBy( call => call.Type, call => call.Method, SymbolEqualityComparer.Default )
            .Select( type => new Worker( type.Key!.Name, Ordered( type ) ) )
            .OrderBy( worker => worker.Name, StringComparer.Ordinal )
            .ToArray( );
    }

    /// <summary>What to do about each worker that neither table covers.</summary>
    internal static string[] Missing( IEnumerable<Worker> workers, IEnumerable<SyntaxTree> servicesTable, IEnumerable<SyntaxTree> renderingTable )
    {
        var named = NamesUsed( RedactionTableReader.Reached( ServicesTests, ServicesTables, servicesTable ) );
        var rendered = FileRendererCalls( RedactionTableReader.Reached( RenderingTests, RenderingTables, renderingTable ) );

        return workers
            .Where( worker => !named.Contains( worker.Name ) && !rendered.IsSupersetOf( worker.Methods ) )
            .Select( worker => $"{worker.Name} renders a page with {string.Join( ", ", worker.Methods )} and no redaction row names it, " +
                               "in the row itself or in a method of the class that the row calls. " +
                               $"Add a row to RedactionOutputTests in {ServicesTests}." )
            .ToArray( );
    }

    /// <summary>The renderers as the project sees them. A renamed or moved one throws, since the rule would no longer see its callers.</summary>
    private static HashSet<ISymbol> RendererTypes( Compilation compilation )
    {
        var types = new HashSet<ISymbol>( SymbolEqualityComparer.Default );
        foreach ( var name in Renderers )
        {
            var type = compilation.GetTypeByMetadataName( $"{RendererNamespace}.{name}" );
            if ( type is null )
            {
                throw new InvalidOperationException( $"{RendererNamespace}.{name} is gone. Name what took its place in {nameof( RedactionRowRules )}." );
            }

            types.Add( type );
        }

        return types;
    }

    private static bool IsPreview( string directory, string path ) =>
        Path.GetRelativePath( directory, path ).StartsWith( PreviewFolder + Path.DirectorySeparatorChar, StringComparison.Ordinal );

    /// <summary>Every use of a renderer method, called or handed on as a delegate, with the outermost type around it.</summary>
    private static IEnumerable<(ISymbol Type, string Method)> RendererUses( SemanticModel model, SyntaxTree tree, HashSet<ISymbol> renderers )
    {
        foreach ( var name in tree.GetRoot( ).DescendantNodes( ).OfType<SimpleNameSyntax>( ) )
        {
            if ( model.GetSymbolInfo( name ).Symbol is IMethodSymbol method && renderers.Contains( method.ContainingType ) )
            {
                var type = name
                    .Ancestors( )
                    .OfType<BaseTypeDeclarationSyntax>( )
                    .Last( );

                yield return (model.GetDeclaredSymbol( type )!, $"{method.ContainingType.Name}.{method.Name}");
            }
        }
    }

    private static string[] Ordered( IEnumerable<string> methods ) => methods
        .Distinct( StringComparer.Ordinal )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    /// <summary>Every name that the code uses. Comments and string text are not names.</summary>
    private static HashSet<string> NamesUsed( IEnumerable<SyntaxNode> code ) => code
        .SelectMany( node => node.DescendantNodesAndSelf( ) )
        .OfType<SimpleNameSyntax>( )
        .Select( name => name.Identifier.ValueText )
        .ToHashSet( StringComparer.Ordinal );

    /// <summary>The methods of the file renderers that the code calls by the renderer's name.</summary>
    private static HashSet<string> FileRendererCalls( IEnumerable<SyntaxNode> code ) => code
        .SelectMany( node => node.DescendantNodesAndSelf( ) )
        .OfType<InvocationExpressionSyntax>( )
        .Select( FileRendererCall )
        .OfType<string>( )
        .ToHashSet( StringComparer.Ordinal );

    private static string? FileRendererCall( InvocationExpressionSyntax call )
    {
        if ( call.Expression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax type } access )
        {
            return null;
        }

        var renderer = type.Identifier.ValueText;

        return FileRenderers.Contains( renderer ) ? $"{renderer}.{access.Name.Identifier.ValueText}" : null;
    }
}
