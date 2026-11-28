using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// A constant string in a project's <c>Names</c> tables has one owner. Names that several projects share go in the lowest project all of
/// them may reference, and the others refer to it, so a value declared in two projects is either a copy that can drift
/// or two meanings that are spelled alike. <see cref="Repeated"/> lists the second kind with the reason for each.
/// </summary>
internal static partial class NameTableRules
{
    /// <summary>One string constant in a <c>Names</c> table: its value, its project and its table and name, such as <c>PathNames.Owner</c>.</summary>
    internal sealed record Declaration( string Value, string Project, string Name );

    /// <summary>A value that several projects declare on purpose, the projects that declare it, and why each keeps its own.</summary>
    internal sealed record RepeatedValue( string Value, string[] Projects, string Reason );

    /// <summary>
    /// The string constants that a file directly in a <c>Names</c> folder declares. A constant that only names another constant, such as
    /// <c>DaemonAction = CommandLineNames.DaemonAction</c>, refers to that one's value and declares none of its own.
    /// </summary>
    public static IEnumerable<Declaration> Declarations( string project, Compilation compilation, SyntaxTree tree )
    {
        if ( !IsNamesTable( tree.FilePath ) )
        {
            return [];
        }

        var model = compilation.GetSemanticModel( tree );

        return tree
            .GetRoot( )
            .DescendantNodes( )
            .OfType<FieldDeclarationSyntax>( )
            .Where( field => field.Modifiers.Any( SyntaxKind.ConstKeyword ) )
            .SelectMany( field => field.Declaration.Variables )
            .Where( variable => !IsAlias( variable, model ) )
            .Select( variable => model.GetDeclaredSymbol( variable ) )
            .OfType<IFieldSymbol>( )
            .Where( field => field.ConstantValue is string )
            .Select( field => new Declaration( ( string ) field.ConstantValue!, project, field.ContainingType.Name + "." + field.Name ) );
    }

    /// <summary>
    /// Each value declared in more than one project that <see cref="Repeated"/> does not list for exactly those projects, with every
    /// declaration of it: <c>".owner": Config PathNames.Owner, Services StorageNames.Owner</c>.
    /// </summary>
    public static IReadOnlyList<string> Unlisted( IEnumerable<Declaration> declarations ) => ByValue( declarations )
        .Where( group => ProjectsOf( group ).Length > 1 && !IsListed( group.Key, ProjectsOf( group ) ) )
        .Select( group => $"\"{group.Key}\": " + string.Join( ", ", group.Select( declaration => declaration.Project + " " + declaration.Name ) ) )
        .ToArray( );

    /// <summary>Entries of <see cref="Repeated"/> whose value is no longer declared in exactly the projects they name.</summary>
    public static IReadOnlyList<string> Stale( IEnumerable<Declaration> declarations )
    {
        var projects = ByValue( declarations )
            .ToDictionary( group => group.Key, ProjectsOf, StringComparer.Ordinal );

        return Repeated
            .Select( entry => (Entry: entry, Declared: projects.GetValueOrDefault( entry.Value, [] )) )
            .Where( pair => !pair.Declared.SequenceEqual( Sorted( pair.Entry.Projects ) ) )
            .Select( pair => Mismatch( pair.Entry, pair.Declared ) )
            .ToArray( );
    }

    private static string Mismatch( RepeatedValue entry, string[] declared ) =>
        $"\"{entry.Value}\" is listed for {string.Join( ", ", entry.Projects )} but declared in {string.Join( ", ", declared )}";

    private static bool IsNamesTable( string path ) => Path.GetFileName( Path.GetDirectoryName( path ) ) == "Names";

    private static bool IsAlias( VariableDeclaratorSyntax variable, SemanticModel model ) =>
        variable.Initializer?.Value is IdentifierNameSyntax or MemberAccessExpressionSyntax &&
        model.GetSymbolInfo( variable.Initializer.Value )
            .Symbol is IFieldSymbol { IsConst: true };

    private static IEnumerable<IGrouping<string, Declaration>> ByValue( IEnumerable<Declaration> declarations ) => declarations
        .OrderBy( declaration => declaration.Project, StringComparer.Ordinal )
        .ThenBy( declaration => declaration.Name, StringComparer.Ordinal )
        .GroupBy( declaration => declaration.Value, StringComparer.Ordinal )
        .OrderBy( group => group.Key, StringComparer.Ordinal );

    private static string[] ProjectsOf( IGrouping<string, Declaration> group ) => Sorted( group.Select( declaration => declaration.Project ) );

    private static string[] Sorted( IEnumerable<string> projects ) => projects
        .Distinct( StringComparer.Ordinal )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    private static bool IsListed( string value, string[] projects ) => Repeated.Any( entry => entry.Value == value &&
                                                                                             Sorted( entry.Projects )
                                                                                                 .SequenceEqual( projects ) );
}
