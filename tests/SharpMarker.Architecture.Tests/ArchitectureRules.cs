using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

internal static class ArchitectureRules
{
    /// <summary>
    /// The production projects each project may reference. Foundation, the outcomes, deadlines and guards every layer shares, sits below
    /// all of them: it references none, and any of them may reference it.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string[]> AllowedReferences = new Dictionary<string, string[]>
    {
        ["Foundation"] = [],
        ["Domain"] = ["Foundation"],
        ["Config"] = ["Foundation"],
        ["Interaction"] = ["Foundation", "Domain", "Config"],
        ["Rendering"] = ["Foundation", "Domain", "Interaction"],
        ["Services"] = ["Foundation", "Domain", "Interaction", "Config", "Rendering"],
        ["Hosting"] = ["Foundation", "Domain", "Config", "Interaction", "Rendering", "Services"],
        ["Platform.Wayland"] = ["Foundation", "Domain", "Interaction", "Rendering"],
        ["Platform.Mac"] = ["Foundation"],
        ["Configurator"] = ["Foundation", "Config", "Services", "Domain"],
        ["App"] = ["Foundation", "Domain", "Config", "Interaction", "Rendering", "Services", "Hosting", "Platform.Wayland"]
    };

    /// <summary>
    /// The assemblies a production project may show its internals to: its own tests, and for Rendering the proof tool. A grant to another
    /// production project would let it use every internal member and erase the layer boundary in one direction.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string[]> InternalsGrants = new Dictionary<string, string[]>
    {
        ["Foundation"] = ["SharpMarker.Foundation.Tests"],
        ["Domain"] = ["SharpMarker.Domain.Tests"],
        ["Config"] = ["SharpMarker.Config.Tests"],
        ["Interaction"] = ["SharpMarker.Interaction.Tests"],
        ["Rendering"] = ["SharpMarker.Rendering.Tests", "smproof"],
        ["Services"] = ["SharpMarker.Services.Tests"],
        ["Hosting"] = ["SharpMarker.Hosting.Tests"],
        ["Platform.Wayland"] = ["SharpMarker.Platform.Tests"],
        ["Platform.Mac"] = ["SharpMarker.App.Mac.Tests"],
        ["Configurator"] = ["SharpMarker.Configurator.Tests", "SharpMarker.Configurator.Layout.Tests"],
        ["App"] = ["SharpMarker.App.Tests"]
    };

    /// <summary>
    /// The vendored libraries under <c>vendor/</c>, by project name: the production projects that may reference each, and the assemblies
    /// it shows its internals to. A copied library declares no public type, so it adds nothing to what the executables expose. Tessera,
    /// our own design system kept in its own repository, is the exception: its public types are its API, and no Avalonia type shares its
    /// namespace. The Configurator uses Tessera; Rendering uses Tessera.Tokens. Both grant no internals.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, VendoredLibrary> Vendored = new Dictionary<string, VendoredLibrary>
    {
        ["Avalonia.Unicode"] = new( ["Rendering"], ["SharpMarker.Rendering", "SharpMarker.Rendering.Tests", "SharpMarker.AotChecks"] ),
        ["Tessera"] = new( ["Configurator"], [], ExportsTypes: true ),
        ["Tessera.Tokens"] = new( ["Rendering"], [], ExportsTypes: true )
    };

    /// <param name="ExportsTypes">True for a first-party library whose public types are its API.</param>
    internal sealed record VendoredLibrary( string[] Users, string[] Grants, bool ExportsTypes = false );

    public static IReadOnlyList<string> InternalsViolations( string project, IEnumerable<string> grants ) => grants
        .Where( grant => !InternalsGrants[project]
            .Contains( grant ) )
        .Select( grant => $"{project} must not show its internals to {grant}" )
        .ToArray( );

    /// <summary>
    /// Production projects and vendored libraries a project may not reference. Any other assembly, from the runtime or a package, is not
    /// judged here.
    /// </summary>
    public static IReadOnlyList<string> ReferenceViolations( string project, IEnumerable<string> references ) => references
        .Where( reference => !IsAllowedReference( project, reference ) )
        .Select( reference => $"{project} must not reference {reference}" )
        .ToArray( );

    /// <summary>
    /// Project files, by repository path, that a production project may not reference: the rules here cover the production projects
    /// under <c>src/</c> and the vendored libraries under <c>vendor/</c>, and a project anywhere else, such as a tool, follows none of them.
    /// </summary>
    public static IReadOnlyList<string> ProjectPathViolations( string project, IEnumerable<string> paths ) => paths
        .Where( path => !IsSourceOrVendoredProject( path ) )
        .Select( path => $"{project} must not reference {path}: production projects reference only src and vendor projects" )
        .ToArray( );

    private static bool IsAllowedReference( string project, string reference )
    {
        if ( reference.StartsWith( "SharpMarker.", StringComparison.Ordinal ) )
        {
            return AllowedReferences[project]
                .Contains( reference["SharpMarker.".Length..] );
        }

        return !Vendored.TryGetValue( reference, out var vendored ) || vendored.Users.Contains( project );
    }

    private static bool IsSourceOrVendoredProject( string path )
    {
        var folder = path.Split( '/' )[0];

        return folder == "src" || (folder == "vendor" && Vendored.ContainsKey( Path.GetFileNameWithoutExtension( path ) ));
    }

    public static IReadOnlyList<string> SourceViolations( string project, Compilation compilation, SyntaxTree tree )
    {
        var model = compilation.GetSemanticModel( tree );
        var errors = new HashSet<string>( );
        var classifies = !IsKindOrPainter( tree.FilePath );
        foreach ( var node in tree
                     .GetRoot( )
                     .DescendantNodes( ) )
        {
            var symbol = model.GetSymbolInfo( node ).Symbol;

            var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
            if ( type is not null && (IsForbidden( project, type.ToDisplayString( ) ) || project == "Platform.Wayland" && IsDomainReference( type )) )
            {
                errors.Add( $"{tree.FilePath}: {project} must not use {type.ToDisplayString( )}" );
            }

            if ( project == "Foundation" && IsRuntimeTypeRead( symbol ) )
            {
                errors.Add( $"{tree.FilePath}: {project} must not read a type at run time with object.GetType or an attribute lookup" );
            }

            if ( type is not null && IsUnreferencedLayer( project, type ) )
            {
                errors.Add( $"{tree.FilePath}: {project} must not use {type.ToDisplayString( )} from a project it may not reference" );
            }

            if ( symbol is not null && ClockAccessRules.IsClockRead( symbol ) && !ClockAccessRules.MayReadTheClock( tree.FilePath ) )
            {
                errors.Add( $"{tree.FilePath}: {project} must be given a clock rather than read {symbol.ToDisplayString( )}" );
            }

            if ( ClockAccessRules.SystemTimer( model, node ) is { } timer && !ClockAccessRules.MayUseASystemTimer( tree.FilePath ) )
            {
                errors.Add( $"{tree.FilePath}: {project} must wait on its injected clock rather than {timer.ToDisplayString( )}" );
            }

            if ( project == "Platform.Wayland" &&
                 node is ExpressionSyntax &&
                 model.GetTypeInfo( node )
                     .Type is { IsValueType: false } value &&
                 IsDomainReference( value ) )
            {
                errors.Add( $"{tree.FilePath}: {project} must not use {value.ToDisplayString( )}" );
            }

            if ( !classifies )
            {
                continue;
            }

            foreach ( var shape in ClassifiedShapes( node, model ) )
            {
                var line = node
                               .GetLocation( )
                               .GetLineSpan( )
                               .StartLinePosition.Line +
                           1;

                errors.Add( $"{tree.FilePath}:{line}: shape classification by {shape.Name} belongs in Kinds or Painters" );
            }
        }

        return errors.ToArray( );
    }

    /// <summary>The concrete shape types that a node tests for, converts to or selects.</summary>
    internal static IEnumerable<INamedTypeSymbol> ClassifiedShapes( SyntaxNode node, SemanticModel model ) =>
        ClassifiedTypes( node, model )
            .OfType<INamedTypeSymbol>( )
            .Where( IsConcreteShape );

    // Every syntax that tests, converts to or selects a concrete shape type. Kinds and Painters own that dispatch.
    private static IEnumerable<ITypeSymbol?> ClassifiedTypes( SyntaxNode node, SemanticModel model ) => node switch
    {
        // shape is BoxShape, shape as BoxShape
        BinaryExpressionSyntax test when test.IsKind( SyntaxKind.IsExpression ) || test.IsKind( SyntaxKind.AsExpression ) =>
        [
            model.GetTypeInfo( test.Right )
                .Type
        ],

        // (BoxShape) shape
        CastExpressionSyntax cast =>
        [
            model.GetTypeInfo( cast.Type )
                .Type
        ],

        // is BoxShape box, case BoxShape box:, BoxShape box => ...
        DeclarationPatternSyntax pattern =>
        [
            model.GetTypeInfo( pattern.Type )
                .Type
        ],

        // is not BoxShape, BoxShape or LineShape => ...
        TypePatternSyntax pattern =>
        [
            model.GetTypeInfo( pattern.Type )
                .Type
        ],

        // is BoxShape { X: 1 }, case BoxShape { } box:
        RecursivePatternSyntax { Type: { } type } =>
        [
            model.GetTypeInfo( type )
                .Type
        ],

        // Type patterns that the parser reads as constants: BoxShape => ..., case BoxShape:
        ConstantPatternSyntax pattern =>
        [
            model.GetSymbolInfo( pattern.Expression )
                .Symbol as ITypeSymbol
        ],
        CaseSwitchLabelSyntax label =>
        [
            model.GetSymbolInfo( label.Value )
                .Symbol as ITypeSymbol
        ],

        // typeof(BoxShape) == shape.GetType( ), kind.ShapeType == typeof(BoxShape)
        TypeOfExpressionSyntax type =>
        [
            model.GetTypeInfo( type.Type )
                .Type
        ],

        // OfType<BoxShape>( ), Cast<BoxShape>( ) and any other method given a shape type argument
        GenericNameSyntax name when model.GetSymbolInfo( name )
            .Symbol is IMethodSymbol => name.TypeArgumentList.Arguments.Select( argument => model.GetTypeInfo( argument )
            .Type ),

        // Hidden casts: foreach (BoxShape box in shapes) and from BoxShape box in shapes
        ForEachStatementSyntax { Type.IsVar: false } loop when model.GetForEachStatementInfo( loop )
                .ElementConversion.IsExplicit =>
            [
                model.GetTypeInfo( loop.Type )
                    .Type
            ],
        FromClauseSyntax { Type: { } type } =>
        [
            model.GetTypeInfo( type )
                .Type
        ],
        JoinClauseSyntax { Type: { } type } =>
        [
            model.GetTypeInfo( type )
                .Type
        ],

        _ => []
    };

    private static bool IsDomainReference( ITypeSymbol type )
    {
        var name = type.ContainingNamespace?.ToDisplayString( );

        return !type.IsValueType && (name == "SharpMarker.Domain" || name?.StartsWith( "SharpMarker.Domain.", StringComparison.Ordinal ) == true);
    }

    /// <summary>
    /// A type from a <c>SharpMarker.*</c> project outside the allowed references. Project references are transitive and a constant leaves
    /// no assembly reference behind, so only the bound source shows such a use.
    /// </summary>
    private static bool IsUnreferencedLayer( string project, INamedTypeSymbol type )
    {
        var owner = OwningProject( type.ContainingNamespace?.ToDisplayString( ) );

        return owner is not null && owner != project && !AllowedReferences[project]
            .Contains( owner );
    }

    /// <summary>The project a namespace belongs to: each project declares <c>SharpMarker.</c> plus its own name, and nested namespaces.</summary>
    private static string? OwningProject( string? name ) => AllowedReferences.Keys.FirstOrDefault( project =>
        name == "SharpMarker." + project || name?.StartsWith( "SharpMarker." + project + ".", StringComparison.Ordinal ) == true );

    private static bool IsConcreteShape( INamedTypeSymbol type )
    {
        for ( var current = type.BaseType; current is not null; current = current.BaseType )
        {
            if ( current.Name == "Shape" )
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsKindOrPainter( string path ) => path
        .Replace( '\\', '/' )
        .Split( '/' )
        .Any( segment => segment is "Kinds" or "Painters" );

    internal static bool IsForbidden( string project, string type )
    {
        var graphicsAllowed = project is "Rendering" or "Services" or "Platform.Wayland";
        var filesAllowed = project is "Services" or "Config" or "App";

        return
            (!graphicsAllowed &&
             (type.StartsWith( "SkiaSharp.", StringComparison.Ordinal ) || type.StartsWith( "HarfBuzzSharp.", StringComparison.Ordinal ))) ||
            (project != "Platform.Wayland" && type.StartsWith( "Wayland.", StringComparison.Ordinal )) ||
            (project != "Services" && type == "System.Diagnostics.Process") ||
            (!filesAllowed && (type.StartsWith( "System.IO.File", StringComparison.Ordinal ) || type is "System.IO.Directory" or "System.IO.DirectoryInfo")) ||
            (project is "Foundation" or "Domain" or "Interaction" && type == "System.Diagnostics.Stopwatch") ||
            (project == "Domain" && type.StartsWith( "System.Text.Json.Serialization.", StringComparison.Ordinal )) ||
            (project == "Foundation" && IsReflection( type ));
    }

    /// <summary>
    /// <c>object.GetType</c>, the reflection entry that every type inherits, and <c>Attribute</c>'s lookups, which take a type and return
    /// no reflection type: no type rule sees either.
    /// </summary>
    private static bool IsRuntimeTypeRead( ISymbol? symbol ) =>
        symbol is IMethodSymbol { Name: "GetType", ContainingType.SpecialType: SpecialType.System_Object } || IsAttributeLookup( symbol );

    private static bool IsAttributeLookup( ISymbol? symbol ) =>
        symbol is IMethodSymbol { Name: "IsDefined" or "GetCustomAttribute" or "GetCustomAttributes" } method
        && method.ContainingType.ToDisplayString( ) == "System.Attribute";

    /// <summary>Foundation is Native AOT-clean by construction: it reads no type at run time and makes none.</summary>
    private static bool IsReflection( string type ) =>
        type.StartsWith( "System.Reflection.", StringComparison.Ordinal ) || type is "System.Type" or "System.Activator";
}
