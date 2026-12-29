using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// Finds the state machines that the code marks: an enum or abstract type named for a state and held by a field, and, whatever its
/// name, an enum or abstract type returned by a static pure <c>After</c> transition method. The baseline lists each one with the file
/// that declares it and the files that may assign it.
/// What the rules cannot see: a flag or nullable field that encodes a lifecycle, state kept in a collection or passed through a
/// method that builds the holder anew, and a writer reached only through reflection. Those stay a review matter.
/// </summary>
internal static class StateMachineRules
{
    internal const string BaselinePath = "tests/Wayscriber.Architecture.Tests/Baselines/state-machines.tsv";

    /// <summary>The writer column of a type that only carries data: nothing checks who assigns it.</summary>
    internal const string NotAMachine = "not a machine";

    internal const char WriterSeparator = ';';

    private static readonly string[] StateSuffixes = ["State", "Phase", "Stage", "Session", "Gesture", "Mode"];

    private const string TransitionName = "After";

    private const string VolatileType = "System.Threading.Volatile";

    private const string VolatileRead = "Read";

    internal sealed record Machine( string Name, string DeclaredIn );

    internal sealed record Assignment( string Machine, string File );

    internal sealed record Row( string Name, string DeclaredIn, string[] Writers )
    {
        public bool IsMachine => Writers is not [NotAMachine];
    }

    /// <summary>Every candidate type that a handwritten source of the project declares and a field of the project holds.</summary>
    internal static IEnumerable<Machine> Machines( string root, string project, CSharpCompilation compilation )
    {
        var directory = ProjectModel.ProjectDirectory( root, project );
        var declared = DeclaredTypes( compilation, directory );
        var held = HeldTypes( declared );
        var transitioned = TransitionedTypes( declared );

        return declared
            .Where( type => IsNamedMachine( type, held ) || transitioned.Contains( type ) )
            .Select( type => new Machine( type.ToDisplayString( ), DeclaringFile( root, type ) ) );
    }

    /// <summary>Every type a handwritten source of the project declares, by its full name, with the file that declares it.</summary>
    internal static IReadOnlyDictionary<string, string> Declared( string root, string project, CSharpCompilation compilation )
    {
        var directory = ProjectModel.ProjectDirectory( root, project );

        // File-local types may share a name; the first is enough to show that the name exists.
        return DeclaredTypes( compilation, directory )
            .GroupBy( type => type.ToDisplayString( ), StringComparer.Ordinal )
            .ToDictionary( group => group.Key, group => DeclaringFile( root, group.First( ) ), StringComparer.Ordinal );
    }

    /// <summary>Every assignment, in a handwritten source, of a field or property whose type is one of <paramref name="machines"/>.</summary>
    internal static IEnumerable<Assignment> Assignments( string root, string project, CSharpCompilation compilation, ISet<string> machines )
    {
        var directory = ProjectModel.ProjectDirectory( root, project );
        foreach ( var tree in compilation.SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) ) )
        {
            foreach ( var assignment in AssignmentsInTree( root, compilation, tree, machines ) )
            {
                yield return assignment;
            }
        }
    }

    internal static IEnumerable<Assignment> AssignmentsInTree( string root, CSharpCompilation compilation, SyntaxTree tree, ISet<string> machines )
    {
        var model = compilation.GetSemanticModel( tree );
        var file = RepositoryPath( root, tree.FilePath );
        foreach ( var target in WrittenTargets( tree, model ) )
        {
            var machine = StoredType( model.GetSymbolInfo( target ).Symbol );
            if ( machine is not null && machines.Contains( machine ) )
            {
                yield return new Assignment( machine, file );
            }
        }
    }

    internal static IReadOnlyList<Row> Baseline( string root ) => File
        .ReadAllLines( Path.Combine( root, BaselinePath ) )
        .Where( line => line.Length > 0 && !line.StartsWith( '#' ) )
        .Select( ParseRow )
        .ToArray( );

    internal static string RepositoryPath( string root, string path ) => Path
        .GetRelativePath( root, path )
        .Replace( Path.DirectorySeparatorChar, '/' );

    private static Row ParseRow( string line )
    {
        var columns = line.Split( '\t' );
        if ( columns.Length != 3 )
        {
            throw new InvalidOperationException( $"{BaselinePath}: expected type, declaring file and writers: {line}" );
        }

        var writers = columns[2]
            .Split( WriterSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

        return new Row( columns[0], columns[1], writers );
    }

    private static bool IsNamedMachine( INamedTypeSymbol type, HashSet<INamedTypeSymbol> held ) =>
        IsMachineShaped( type ) && IsNamedForState( type ) && held.Contains( type );

    private static bool IsNamedForState( INamedTypeSymbol type ) =>
        StateSuffixes.Any( suffix => type.Name.EndsWith( suffix, StringComparison.Ordinal ) );

    private static bool IsMachineShaped( ITypeSymbol type ) =>
        type.TypeKind == TypeKind.Enum || type is { TypeKind: TypeKind.Class, IsAbstract: true, IsStatic: false };

    /// <summary>The types a static <c>After</c> returns, alone or as a tuple's first element, among the types the project declares.</summary>
    private static HashSet<INamedTypeSymbol> TransitionedTypes( HashSet<INamedTypeSymbol> declared )
    {
        var transitioned = new HashSet<INamedTypeSymbol>( SymbolEqualityComparer.Default );
        var transitions = declared
            .SelectMany( type => type.GetMembers( TransitionName ) )
            .OfType<IMethodSymbol>( )
            .Where( method => method.IsStatic );

        foreach ( var transition in transitions )
        {
            if ( NextState( transition.ReturnType ) is INamedTypeSymbol next && IsDeclaredMachineShape( next, declared ) )
            {
                transitioned.Add( next );
            }
        }

        return transitioned;
    }

    private static bool IsDeclaredMachineShape( INamedTypeSymbol type, HashSet<INamedTypeSymbol> declared ) =>
        declared.Contains( type ) && IsMachineShaped( type );

    private static ITypeSymbol NextState( ITypeSymbol returned )
    {
        if ( returned is INamedTypeSymbol { IsTupleType: true } tuple )
        {
            return Unwrapped( tuple.TupleElements[0].Type );
        }

        return Unwrapped( returned );
    }

    private static HashSet<INamedTypeSymbol> DeclaredTypes( CSharpCompilation compilation, string directory )
    {
        var declared = new HashSet<INamedTypeSymbol>( SymbolEqualityComparer.Default );
        foreach ( var tree in compilation.SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) ) )
        {
            var model = compilation.GetSemanticModel( tree );
            var declarations = tree
                .GetRoot( )
                .DescendantNodes( )
                .OfType<BaseTypeDeclarationSyntax>( );

            foreach ( var declaration in declarations )
            {
                if ( model.GetDeclaredSymbol( declaration ) is INamedTypeSymbol type )
                {
                    declared.Add( type );
                }
            }
        }

        return declared;
    }

    private static HashSet<INamedTypeSymbol> HeldTypes( HashSet<INamedTypeSymbol> declared )
    {
        var held = new HashSet<INamedTypeSymbol>( SymbolEqualityComparer.Default );
        foreach ( var type in declared )
        {
            foreach ( var field in type.GetMembers( ).OfType<IFieldSymbol>( ).Where( field => !field.IsConst ) )
            {
                if ( Unwrapped( field.Type ) is INamedTypeSymbol stored )
                {
                    held.Add( stored );
                }
            }
        }

        return held;
    }

    private static string? StoredType( ISymbol? symbol )
    {
        var type = symbol switch
        {
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            _ => null
        };

        return type is null ? null : Unwrapped( type ).ToDisplayString( );
    }

    private static ITypeSymbol Unwrapped( ITypeSymbol type )
    {
        if ( type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable )
        {
            return nullable.TypeArguments[0];
        }

        return type.WithNullableAnnotation( NullableAnnotation.NotAnnotated );
    }

    /// <summary>
    /// The left side of every assignment, including a member of a <c>with</c> initializer (a record whose machine is replaced that
    /// way is written there), every <c>out</c> argument, and every <c>ref</c> argument except one that <c>Volatile.Read</c> only reads.
    /// </summary>
    private static IEnumerable<ExpressionSyntax> WrittenTargets( SyntaxTree tree, SemanticModel model )
    {
        var nodes = tree
            .GetRoot( )
            .DescendantNodes( );

        foreach ( var node in nodes )
        {
            if ( node is AssignmentExpressionSyntax assignment && !IsObjectInitializerMember( assignment ) )
            {
                yield return assignment.Left;
            }

            if ( node is ArgumentSyntax argument && IsWrittenArgument( argument, model ) )
            {
                yield return argument.Expression;
            }
        }
    }

    // An object initializer builds a new object; it does not change the state a holder already has.
    private static bool IsObjectInitializerMember( AssignmentExpressionSyntax assignment ) =>
        assignment.Parent is InitializerExpressionSyntax { RawKind: ( int ) SyntaxKind.ObjectInitializerExpression };

    private static bool IsWrittenArgument( ArgumentSyntax argument, SemanticModel model )
    {
        if ( argument.RefKindKeyword.IsKind( SyntaxKind.OutKeyword ) )
        {
            return true;
        }

        return argument.RefKindKeyword.IsKind( SyntaxKind.RefKeyword ) && !IsVolatileRead( argument, model );
    }

    private static bool IsVolatileRead( ArgumentSyntax argument, SemanticModel model ) =>
        argument.Parent?.Parent is InvocationExpressionSyntax invocation &&
        model.GetSymbolInfo( invocation ).Symbol is IMethodSymbol { Name: VolatileRead } method &&
        method.ContainingType.ToDisplayString( ) == VolatileType;

    // A partial type is owned by its shortest file name: ShowingState.cs rather than ShowingState.Requests.cs.
    private static string DeclaringFile( string root, INamedTypeSymbol type ) => type
        .DeclaringSyntaxReferences
        .Select( reference => RepositoryPath( root, reference.SyntaxTree.FilePath ) )
        .Where( path => !path.Split( '/' ).Any( part => part is "bin" or "obj" ) )
        .OrderBy( path => path.Length )
        .ThenBy( path => path, StringComparer.Ordinal )
        .First( );
}
