using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Finds the public methods of the interaction controller that hand back nothing or an outcome, and whether each reaches a settle, which is a call
/// of the runtime's <c>SettleAfterChange</c> or <c>SettleWithoutOutcome</c>, in its own body or in one at most <see cref="DeepestBody"/> direct
/// calls below it. Lambdas, local functions, delegates and interface calls are not followed, as they may never run.
/// The rule cannot see a path that returns before the settle, a change made after it, a property setter, or a method that hands back anything
/// else, such as a bool. It finds the forgotten call, not a wrong branch.
/// </summary>
internal static class SettleRules
{
    private const string HostNamespace = "SharpMarker.Interaction.Runtime.Host.";

    private const string Controller = HostNamespace + "InteractionController";

    private const string Runtime = HostNamespace + "InteractionRuntime";

    private const string Exemption = HostNamespace + "SettlesNothingAttribute";

    private const string ExternalResult = HostNamespace + "ExternalCommandResult";

    private const string Outcome = "SharpMarker.Interaction.Runtime.Core.Outcome";

    /// <summary>How many calls below the controller's method a body is still read.</summary>
    internal const int DeepestBody = 3;

    private static readonly string[] SettleNames = ["SettleAfterChange", "SettleWithoutOutcome"];

    /// <summary>A controller method in scope, by its signature, as a name alone may stand for several overloads.</summary>
    internal sealed record EntryPoint( string Method, bool Settles, bool IsExempt );

    internal static IReadOnlyList<EntryPoint> EntryPoints( Compilation compilation )
    {
        var settles = Settles( compilation );
        var exemption = Declared( compilation, Exemption );
        ITypeSymbol[] results = [Declared( compilation, Outcome ), Declared( compilation, ExternalResult )];

        return Declared( compilation, Controller )
            .GetMembers( )
            .OfType<IMethodSymbol>( )
            .Where( method => IsInScope( method, results ) )
            .Select( method => new EntryPoint( method.ToDisplayString( SymbolDisplayFormat.CSharpShortErrorMessageFormat ),
                ReachesSettle( compilation, method, settles ), IsMarked( method, exemption ) ) )
            .ToArray( );
    }

    /// <summary>A renamed type fails here, so the rule cannot pass by finding nothing.</summary>
    private static INamedTypeSymbol Declared( Compilation compilation, string name )
    {
        var type = compilation.GetTypeByMetadataName( name );
        if ( type is null )
        {
            throw new InvalidOperationException( $"{name} is not declared; give the settle rule its new name." );
        }

        return type;
    }

    private static HashSet<ISymbol> Settles( Compilation compilation )
    {
        var runtime = Declared( compilation, Runtime );
        var settles = new HashSet<ISymbol>( SymbolEqualityComparer.Default );
        foreach ( var name in SettleNames )
        {
            var found = runtime.GetMembers( name );
            if ( found.IsEmpty )
            {
                throw new InvalidOperationException( $"{Runtime}.{name} is not declared; give the settle rule its new name." );
            }

            settles.UnionWith( found );
        }

        return settles;
    }

    private static bool IsInScope( IMethodSymbol method, ITypeSymbol[] results ) =>
        method is { MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public } &&
        (method.ReturnsVoid || IsResult( method.ReturnType, results ));

    private static bool IsResult( ITypeSymbol returned, ITypeSymbol[] results )
    {
        if ( returned is INamedTypeSymbol { IsTupleType: true } tuple )
        {
            return tuple.TupleElements.Any( element => IsResult( element.Type, results ) );
        }

        return results.Contains( returned, SymbolEqualityComparer.Default );
    }

    private static bool IsMarked( IMethodSymbol method, INamedTypeSymbol exemption ) => method
        .GetAttributes( )
        .Any( attribute => SymbolEqualityComparer.Default.Equals( attribute.AttributeClass, exemption ) );

    /// <summary>Goes down one level of calls at a time, so each method is read at its least depth and only once.</summary>
    private static bool ReachesSettle( Compilation compilation, IMethodSymbol entry, HashSet<ISymbol> settles )
    {
        var seen = new HashSet<ISymbol>( SymbolEqualityComparer.Default ) { entry };
        IMethodSymbol[] level = [entry];
        for ( var depth = 0; depth <= DeepestBody; depth++ )
        {
            var called = level
                .SelectMany( method => DirectCalls( compilation, method ) )
                .ToArray( );

            if ( called.Any( settles.Contains ) )
            {
                return true;
            }

            level = called
                .Where( seen.Add )
                .ToArray( );
        }

        return false;
    }

    private static IEnumerable<IMethodSymbol> DirectCalls( Compilation compilation, IMethodSymbol method )
    {
        foreach ( var reference in method.DeclaringSyntaxReferences )
        {
            var declaration = reference.GetSyntax( );
            var model = compilation.GetSemanticModel( declaration.SyntaxTree );
            var calls = declaration
                .DescendantNodes( RunsInPlace )
                .OfType<InvocationExpressionSyntax>( );

            foreach ( var call in calls )
            {
                if ( model.GetSymbolInfo( call ).Symbol is IMethodSymbol target && IsFollowed( target ) )
                {
                    yield return Definition( target );
                }
            }
        }
    }

    private static bool RunsInPlace( SyntaxNode node ) => node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);

    private static bool IsFollowed( IMethodSymbol target ) =>
        target is { MethodKind: MethodKind.Ordinary or MethodKind.ReducedExtension, ContainingType.TypeKind: not TypeKind.Interface };

    /// <summary>The method as it is declared, whatever types or receiver this call gives it.</summary>
    private static IMethodSymbol Definition( IMethodSymbol target )
    {
        var method = (target.ReducedFrom ?? target).OriginalDefinition;

        return method.PartialImplementationPart ?? method;
    }
}
