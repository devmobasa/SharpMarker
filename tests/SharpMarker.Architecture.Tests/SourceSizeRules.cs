using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

internal static class SourceSizeRules
{
    internal const int FileLines = 500;

    internal const int ClassLines = 1500;

    internal const int InstanceFields = 30;

    internal const string BaselineFile = "tests/SharpMarker.Architecture.Tests/Baselines/class-sizes.tsv";

    internal const int RowStepLines = 50;

    private const int RowSlackLines = 100;

    private const int ProjectPathParts = 2;

    private const string TextClassSuffix = "Text";

    internal sealed record ClassSize( string Name, int Lines, int Fields )
    {
        internal bool IsOverBudget => Lines > ClassLines || Fields > InstanceFields;

        /// <summary>A row limits only what is over the budget, so a class may use the rest of the budget freely.</summary>
        internal bool Exceeds( ClassSize limit ) =>
            Lines > Math.Max( ClassLines, limit.Lines ) ||
            Fields > Math.Max( InstanceFields, limit.Fields );

        public override string ToString( ) => string.Join( '\t', Name, Lines, Fields );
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
        .Select( parts => new ClassSize( parts[0], int.Parse( parts[1] ), int.Parse( parts[2] ) ) )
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
            .Where( limit => IsStale( limit, sizes.GetValueOrDefault( limit.Name ) ) )
            .ToArray( );
    }

    private static bool IsStale( ClassSize limit, ClassSize? size ) =>
        size is null || !size.IsOverBudget || limit.Lines - size.Lines > RowSlackLines;

    private static bool HasBuildOutputPart( string path ) => path
        .Split( '/' )
        .Any( part => part is "bin" or "obj" );

    private static string RepositoryPath( string root, string path )
    {
        var relative = Path.GetRelativePath( root, path );

        return relative.Replace( '\\', '/' );
    }

    private static ClassSize MeasureClass( IGrouping<string, (string Name, int Lines, int Fields, bool HoldsState)> declarations )
    {
        var lines = declarations.Sum( declaration => declaration.Lines );
        var fields = IsTextClass( declarations ) ? 0 : declarations.Sum( declaration => declaration.Fields );

        return new( declarations.Key, lines, fields );
    }

    /// <summary>A text class gets a field for each new message, so its fields do not show that it holds too much state.</summary>
    private static bool IsTextClass( IGrouping<string, (string Name, int Lines, int Fields, bool HoldsState)> declarations ) =>
        HasTextName( declarations.Key ) &&
        !declarations.Any( declaration => declaration.HoldsState );

    private static bool HasTextName( string name ) => name.EndsWith( TextClassSuffix, StringComparison.Ordinal );

    private static IEnumerable<(string Name, int Lines, int Fields, bool HoldsState)> Declarations( SyntaxTree tree )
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
                .ToArray( );

            var name = Name( declaration, tree.FilePath );
            var properties = StateProperties( declaration, HasTextName( name ) );
            var count = fields.Sum( field => field.Declaration.Variables.Count ) + properties.Length;
            var holdsState = fields.Any( HoldsState ) || properties.Any( HoldsState );

            yield return (name, lines, count, holdsState);
        }
    }

    /// <summary>The properties of a record are its data, and so are the read-only properties of a text class.</summary>
    private static PropertyDeclarationSyntax[] StateProperties( TypeDeclarationSyntax declaration, bool isText )
    {
        if ( declaration is not ClassDeclarationSyntax )
        {
            return [];
        }

        return declaration.Members
            .OfType<PropertyDeclarationSyntax>( )
            .Where( property => IsStateProperty( property ) && (!isText || IsSettable( property )) )
            .ToArray( );
    }

    /// <summary>The compiler gives a property a hidden field when an accessor has no body or names the field with the `field` keyword.</summary>
    private static bool IsStateProperty( PropertyDeclarationSyntax property )
    {
        if ( property.Modifiers.Any( IsWithoutInstanceField ) )
        {
            return false;
        }

        return HasAutoAccessor( property ) || UsesFieldKeyword( property );
    }

    private static bool IsWithoutInstanceField( SyntaxToken modifier ) =>
        modifier.Kind( ) is SyntaxKind.StaticKeyword or SyntaxKind.AbstractKeyword or SyntaxKind.ExternKeyword;

    private static bool HasAutoAccessor( PropertyDeclarationSyntax property ) =>
        property.AccessorList is { } list &&
        list.Accessors.Any( accessor => accessor is { Body: null, ExpressionBody: null } );

    private static bool UsesFieldKeyword( PropertyDeclarationSyntax property ) => property
        .DescendantNodes( )
        .OfType<FieldExpressionSyntax>( )
        .Any( );

    private static bool HoldsState( FieldDeclarationSyntax field ) =>
        !field.Modifiers.Any( SyntaxKind.ReadOnlyKeyword ) &&
        !(field.Declaration.Type is PredefinedTypeSyntax type && type.Keyword.IsKind( SyntaxKind.StringKeyword ));

    private static bool IsSettable( PropertyDeclarationSyntax property ) =>
        property.AccessorList is { } list &&
        list.Accessors.Any( SyntaxKind.SetAccessorDeclaration );

    private static bool HoldsState( PropertyDeclarationSyntax property ) =>
        IsSettable( property ) &&
        !(property.Type is PredefinedTypeSyntax type && type.Keyword.IsKind( SyntaxKind.StringKeyword ));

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
