using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

internal static class SourceSizeRules
{
    internal const int FileLines = 500;

    internal const int ClassLines = 1500;

    internal const int ClassFiles = 10;

    internal const int InstanceFields = 30;

    internal const string BaselineFile = "tests/SharpMarker.Architecture.Tests/Baselines/class-sizes.tsv";

    private const int ProjectPathParts = 2;

    internal sealed record ClassSize( string Name, int Lines, int Files, int Fields )
    {
        internal bool IsOverBudget => Lines > ClassLines || Files > ClassFiles || Fields > InstanceFields;

        internal bool Exceeds( ClassSize limit ) => Lines > limit.Lines || Files > limit.Files || Fields > limit.Fields;

        public override string ToString( ) => string.Join( '\t', Name, Lines, Files, Fields );
    }

    internal static bool IsHandwritten( string path ) =>
        !HasBuildOutputPart( path ) &&
        !path.StartsWith( "vendor/Avalonia.Unicode/", StringComparison.Ordinal ) &&
        !path.StartsWith( "tools/Wayland.SourceGenerator/", StringComparison.Ordinal );

    internal static string[] Files( string root ) => new[] { "src", "tests", "tools", "spikes" }
        .SelectMany( folder => Directory.EnumerateFiles( Path.Combine( root, folder ), "*.cs", SearchOption.AllDirectories ) )
        .Select( path => RepositoryPath( root, path ) )
        .Where( IsHandwritten )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    internal static int LineCount( string source ) => Microsoft.CodeAnalysis.Text.SourceText.From( source ).Lines.Count - (source.EndsWith( '\n' ) ? 1 : 0);

    internal static ClassSize[] Classes( IEnumerable<SyntaxTree> trees ) => trees
        .SelectMany( Declarations )
        .GroupBy( item => item.Name, StringComparer.Ordinal )
        .Select( MeasureClass )
        .OrderBy( size => size.Name, StringComparer.Ordinal )
        .ToArray( );

    internal static ClassSize[] ReadBaseline( string root ) => File
        .ReadAllLines( Path.Combine( root, BaselineFile ) )
        .Select( line => line.Split( '\t' ) )
        .Select( parts => new ClassSize( parts[0], int.Parse( parts[1] ), int.Parse( parts[2] ), int.Parse( parts[3] ) ) )
        .ToArray( );

    internal static ClassSize[] Unlisted( IEnumerable<ClassSize> actual, IEnumerable<ClassSize> baseline )
    {
        var limits = baseline.ToDictionary( size => size.Name, StringComparer.Ordinal );

        return actual
            .Where( size => size.IsOverBudget && (!limits.TryGetValue( size.Name, out var limit ) || size.Exceeds( limit )) )
            .ToArray( );
    }

    internal static ClassSize[] Stale( IEnumerable<ClassSize> actual, IEnumerable<ClassSize> baseline )
    {
        var sizes = actual.ToDictionary( size => size.Name, StringComparer.Ordinal );

        return baseline
            .Where( limit => !sizes.TryGetValue( limit.Name, out var size ) || !size.IsOverBudget || size != limit )
            .ToArray( );
    }

    private static bool HasBuildOutputPart( string path ) => path
        .Split( '/' )
        .Any( part => part is "bin" or "obj" );

    private static string RepositoryPath( string root, string path )
    {
        var relative = Path.GetRelativePath( root, path );

        return relative.Replace( '\\', '/' );
    }

    private static ClassSize MeasureClass( IGrouping<string, (string Name, string File, int Lines, int Fields)> declarations )
    {
        var files = declarations
            .Select( declaration => declaration.File )
            .Distinct( )
            .Count( );

        return new( declarations.Key, declarations.Sum( declaration => declaration.Lines ), files, declarations.Sum( declaration => declaration.Fields ) );
    }

    private static IEnumerable<(string Name, string File, int Lines, int Fields)> Declarations( SyntaxTree tree )
    {
        foreach ( var declaration in tree
                     .GetRoot( )
                     .DescendantNodes( )
                     .OfType<TypeDeclarationSyntax>( )
                     .Where( IsClass ) )
        {
            var span = declaration
                .GetLocation( )
                .GetLineSpan( );
            var lines = span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
            var fields = declaration.Members
                .OfType<FieldDeclarationSyntax>( )
                .Where( field => !field.Modifiers.Any( SyntaxKind.StaticKeyword ) && !field.Modifiers.Any( SyntaxKind.ConstKeyword ) )
                .Sum( field => field.Declaration.Variables.Count );

            yield return (Name( declaration, tree.FilePath ), tree.FilePath, lines, fields);
        }
    }

    private static bool IsClass( TypeDeclarationSyntax declaration ) => declaration is ClassDeclarationSyntax ||
        declaration is RecordDeclarationSyntax record && !record.ClassOrStructKeyword.IsKind( SyntaxKind.StructKeyword );

    private static string Name( TypeDeclarationSyntax declaration, string path )
    {
        var scopes = declaration
            .AncestorsAndSelf( )
            .Reverse( )
            .Select( Scope )
            .Where( name => name is not null );

        var name = string.Join( '.', scopes );
        if ( IsFileLocal( declaration ) )
        {
            return path + ":" + name;
        }

        // Different test and tool assemblies may declare the same namespace and class name.
        var project = path
            .Split( '/' )
            .Take( ProjectPathParts );

        return string.Join( '/', project ) + ":" + name;
    }

    private static bool IsFileLocal( TypeDeclarationSyntax declaration ) => declaration
        .AncestorsAndSelf( )
        .OfType<TypeDeclarationSyntax>( )
        .Any( type => type.Modifiers.Any( SyntaxKind.FileKeyword ) );

    private static string? Scope( SyntaxNode node ) => node switch
    {
        BaseNamespaceDeclarationSyntax space => space.Name.ToString( ),
        TypeDeclarationSyntax type => type.Identifier.ValueText + (type.Arity > 0 ? "`" + type.Arity : ""),
        _ => null
    };
}
