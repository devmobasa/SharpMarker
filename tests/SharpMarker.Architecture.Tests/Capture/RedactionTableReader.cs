using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Reads what the rows of a <c>RedactionOutputTests</c> class run: the initializers of its tables, and the methods of the class that these
/// name, directly or through another method. A helper or a test that no row reaches is left out. Test projects have no recorded compiler
/// arguments, so the files are read as syntax and methods are followed by name, all overloads together.
/// </summary>
internal static class RedactionTableReader
{
    private const string TableClass = "RedactionOutputTests";

    /// <summary>The initializers of the named tables and every method they reach. A table that is not there throws, so the rule cannot go blind.</summary>
    internal static SyntaxNode[] Reached( string project, string[] tables, IEnumerable<SyntaxTree> trees )
    {
        var members = TableMembers( trees );
        var methods = members
            .OfType<MethodDeclarationSyntax>( )
            .ToLookup( method => method.Identifier.ValueText, StringComparer.Ordinal );

        var reached = new List<SyntaxNode>( );
        foreach ( var table in tables )
        {
            reached.Add( Initializer( project, table, members ) );
        }

        // The list grows while it is walked, until no method names another one that is new.
        var followed = new HashSet<string>( StringComparer.Ordinal );
        for ( var index = 0; index < reached.Count; index++ )
        {
            foreach ( var name in UnqualifiedNames( reached[index] ).Where( followed.Add ) )
            {
                reached.AddRange( methods[name] );
            }
        }

        return [.. reached];
    }

    /// <summary>The members of the class over all its partial files.</summary>
    private static MemberDeclarationSyntax[] TableMembers( IEnumerable<SyntaxTree> trees ) => trees
        .SelectMany( tree => tree.GetRoot( ).DescendantNodes( ) )
        .OfType<ClassDeclarationSyntax>( )
        .Where( type => type.Identifier.ValueText == TableClass )
        .SelectMany( type => type.Members )
        .ToArray( );

    private static ExpressionSyntax Initializer( string project, string table, IEnumerable<MemberDeclarationSyntax> members )
    {
        var field = members
            .OfType<FieldDeclarationSyntax>( )
            .SelectMany( declaration => declaration.Declaration.Variables )
            .FirstOrDefault( variable => variable.Identifier.ValueText == table );

        if ( field?.Initializer is null )
        {
            throw new InvalidOperationException( $"{TableClass} in {project} has no field {table} with its rows. " +
                                                 $"Name the table that took its place in {nameof( RedactionRowRules )}." );
        }

        return field.Initializer.Value;
    }

    /// <summary>The names that can mean a member of the class itself, not a member of something else as in <c>page.Asset</c>.</summary>
    private static IEnumerable<string> UnqualifiedNames( SyntaxNode node ) => node
        .DescendantNodesAndSelf( )
        .OfType<SimpleNameSyntax>( )
        .Where( name => !IsMemberOfAnother( name ) )
        .Select( name => name.Identifier.ValueText );

    private static bool IsMemberOfAnother( SimpleNameSyntax name ) => name.Parent is MemberAccessExpressionSyntax access && access.Name == name;
}
