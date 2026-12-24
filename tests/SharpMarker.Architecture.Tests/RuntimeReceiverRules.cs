using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Finds types in a compilation that receive <c>InteractionRuntime</c> as a parameter and interfaces that at most one class or struct implements.
/// </summary>
internal static class RuntimeReceiverRules
{
    internal const string BaselineFile = "tests/SharpMarker.Architecture.Tests/Baselines/runtime-receivers.tsv";

    internal const string RuntimeTypeMetadataName = "SharpMarker.Interaction.Runtime.Host.InteractionRuntime";

    internal static string[] Receivers( Compilation compilation )
    {
        ArgumentNullException.ThrowIfNull( compilation );

        var runtimeType = compilation.GetTypeByMetadataName( RuntimeTypeMetadataName );
        if ( runtimeType is null )
        {
            return [];
        }

        var declaredTypes = DeclaredTypes( compilation.Assembly.GlobalNamespace );
        var receivers = new HashSet<string>( StringComparer.Ordinal );

        CollectMemberReceivers( declaredTypes, runtimeType, receivers );
        CollectLocalFunctionReceivers( compilation, runtimeType, receivers );

        return receivers
            .OrderBy( name => name, StringComparer.Ordinal )
            .ToArray( );
    }

    internal static string[] OneClassInterfaces( Compilation compilation )
    {
        ArgumentNullException.ThrowIfNull( compilation );

        var declaredTypes = DeclaredTypes( compilation.Assembly.GlobalNamespace );
        var interfaces = declaredTypes
            .Where( type => type.TypeKind == TypeKind.Interface )
            .ToArray( );

        var implementers = ImplementersByInterface( declaredTypes );

        return interfaces
            .Where( iface => ImplementerCount( iface, implementers ) <= 1 )
            .Select( iface => iface.ToDisplayString( ) )
            .Distinct( StringComparer.Ordinal )
            .OrderBy( name => name, StringComparer.Ordinal )
            .ToArray( );
    }

    internal static string[] ReadBaseline( string root ) => File
        .ReadAllLines( Path.Combine( root, BaselineFile ) )
        .Where( line => !string.IsNullOrWhiteSpace( line ) )
        .ToArray( );

    internal static string[] Unlisted( IEnumerable<string> actual, IEnumerable<string> baseline ) => actual
        .Except( baseline, StringComparer.Ordinal )
        .OrderBy( name => name, StringComparer.Ordinal )
        .ToArray( );

    internal static string[] Stale( IEnumerable<string> actual, IEnumerable<string> baseline ) => baseline
        .Except( actual, StringComparer.Ordinal )
        .OrderBy( name => name, StringComparer.Ordinal )
        .ToArray( );

    private static void CollectMemberReceivers( IReadOnlyList<INamedTypeSymbol> declaredTypes, INamedTypeSymbol runtimeType, HashSet<string> receivers )
    {
        foreach ( var type in declaredTypes )
        {
            if ( SymbolEqualityComparer.Default.Equals( type, runtimeType ) )
            {
                continue;
            }

            if ( IsReceiverType( type, runtimeType ) )
            {
                receivers.Add( type.ToDisplayString( ) );
            }
        }
    }

    private static void CollectLocalFunctionReceivers( Compilation compilation, INamedTypeSymbol runtimeType, HashSet<string> receivers )
    {
        foreach ( var tree in compilation.SyntaxTrees )
        {
            var model = compilation.GetSemanticModel( tree );
            var localFunctions = tree
                .GetRoot( )
                .DescendantNodes( )
                .OfType<LocalFunctionStatementSyntax>( );

            foreach ( var localFunction in localFunctions )
            {
                if ( model.GetDeclaredSymbol( localFunction ) is not IMethodSymbol method )
                {
                    continue;
                }

                if ( method.ContainingType is not { } owner || SymbolEqualityComparer.Default.Equals( owner, runtimeType ) )
                {
                    continue;
                }

                if ( HasRuntimeParameter( method, runtimeType ) )
                {
                    receivers.Add( owner.ToDisplayString( ) );
                }
            }
        }
    }

    private static bool IsReceiverType( INamedTypeSymbol type, INamedTypeSymbol runtimeType )
    {
        if ( type.TypeKind == TypeKind.Delegate )
        {
            return HasRuntimeParameter( type.DelegateInvokeMethod, runtimeType );
        }

        foreach ( var member in type.GetMembers( ) )
        {
            if ( member is IMethodSymbol method && IsCheckedMethodKind( method.MethodKind ) && HasRuntimeParameter( method, runtimeType ) )
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCheckedMethodKind( MethodKind kind ) =>
        kind is MethodKind.Constructor or MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation;

    private static bool HasRuntimeParameter( IMethodSymbol? method, INamedTypeSymbol runtimeType ) =>
        method is not null &&
        method.Parameters.Any( parameter => SymbolEqualityComparer.Default.Equals( parameter.Type, runtimeType ) );

    private static Dictionary<INamedTypeSymbol, HashSet<INamedTypeSymbol>> ImplementersByInterface( IReadOnlyList<INamedTypeSymbol> declaredTypes )
    {
        var byInterface = new Dictionary<INamedTypeSymbol, HashSet<INamedTypeSymbol>>( SymbolEqualityComparer.Default );
        foreach ( var type in declaredTypes )
        {
            if ( type.TypeKind is not (TypeKind.Class or TypeKind.Struct) )
            {
                continue;
            }

            foreach ( var iface in type.AllInterfaces )
            {
                var definition = iface.OriginalDefinition;
                if ( !byInterface.TryGetValue( definition, out var set ) )
                {
                    set = new HashSet<INamedTypeSymbol>( SymbolEqualityComparer.Default );
                    byInterface[definition] = set;
                }

                set.Add( type );
            }
        }

        return byInterface;
    }

    private static int ImplementerCount( INamedTypeSymbol iface, Dictionary<INamedTypeSymbol, HashSet<INamedTypeSymbol>> implementers )
    {
        if ( implementers.TryGetValue( iface.OriginalDefinition, out var set ) )
        {
            return set.Count;
        }

        return 0;
    }

    private static INamedTypeSymbol[] DeclaredTypes( INamespaceSymbol root )
    {
        var result = new List<INamedTypeSymbol>( );
        var pending = new Stack<INamespaceSymbol>( );
        pending.Push( root );

        while ( pending.TryPop( out var current ) )
        {
            foreach ( var type in current.GetTypeMembers( ) )
            {
                AddTypeAndNested( type, result );
            }

            foreach ( var child in current.GetNamespaceMembers( ) )
            {
                pending.Push( child );
            }
        }

        return result.ToArray( );
    }

    private static void AddTypeAndNested( INamedTypeSymbol type, List<INamedTypeSymbol> result )
    {
        var pending = new Stack<INamedTypeSymbol>( );
        pending.Push( type );

        while ( pending.TryPop( out var current ) )
        {
            result.Add( current );

            foreach ( var nested in current.GetTypeMembers( ) )
            {
                pending.Push( nested );
            }
        }
    }
}
