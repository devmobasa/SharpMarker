using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wayscriber.Architecture.Tests;

/// <summary>Display owners receive a selected snapshot; only the runtime constructor chooses the initial English language.</summary>
internal static class EnglishTextRules
{
    internal sealed class ScanCache
    {
        private readonly ConcurrentDictionary<ISymbol, SymbolVerdict> _symbols = new( SymbolEqualityComparer.IncludeNullability );

        internal SymbolVerdict Symbol( ISymbol symbol ) => _symbols.GetOrAdd( symbol, EvaluateSymbol );

        private static SymbolVerdict EvaluateSymbol( ISymbol symbol )
        {
            var catalogueReference = IsCatalogueReference( symbol );
            var pattern = symbol is IPropertySymbol property && IsPattern( property );
            var workerDiagnostic = IsWorkerDiagnostic( symbol );
            var bindingDiagnostic = IsBindingDiagnostic( symbol );
            var settingsDiagnostic = IsSettingsDiagnostic( symbol );

            return new( catalogueReference, pattern, workerDiagnostic, bindingDiagnostic, settingsDiagnostic );
        }
    }

    internal readonly record struct SymbolVerdict( bool CatalogueReference, bool Pattern, bool WorkerDiagnostic, bool BindingDiagnostic,
        bool SettingsDiagnostic );

    internal static IReadOnlyList<string> Violations( Compilation compilation, SyntaxTree tree ) => Violations( compilation, tree, new ScanCache( ) );

    internal static IReadOnlyList<string> Violations( Compilation compilation, SyntaxTree tree, ScanCache cache )
    {
        var model = compilation.GetSemanticModel( tree );
        var errors = new HashSet<string>( );
        var inConfigurator = tree.FilePath.Contains( "/Wayscriber.Configurator/", StringComparison.Ordinal );
        var isCliOwner = IsCliOwner( tree.FilePath );
        foreach ( var node in tree
                     .GetRoot( )
                     .DescendantNodes( ) )
        {
            var symbol = model.GetSymbolInfo( node ).Symbol;
            if ( symbol is not null )
            {
                var verdict = cache.Symbol( symbol );
                if ( verdict.CatalogueReference && !IsCatalogueDefinition( node, model ) &&
                     !IsRuntimeDefault( node, symbol ) && !IsApplicationComposition( node, model ) && !IsReadableFontNotice( node, model, symbol ) )
                {
                    errors.Add( $"{tree.FilePath}: Language catalogues belong in the selected snapshot" );
                }

                if ( verdict.Pattern && symbol is IPropertySymbol property && !IsInsideOwner( node, model, property ) )
                {
                    errors.Add( $"{tree.FilePath}: only the methods of a text class may fill in its patterns" );
                }

                if ( verdict.WorkerDiagnostic && !isCliOwner && !IsLoggerArgument( node, model ) )
                {
                    errors.Add( $"{tree.FilePath}: worker diagnostics are restricted to logs and CLI output" );
                }

                if ( verdict.BindingDiagnostic && inConfigurator )
                {
                    errors.Add( $"{tree.FilePath}: binding problems must use the selected snapshot" );
                }

                if ( verdict.SettingsDiagnostic && !isCliOwner && !IsLoggerArgument( node, model ) &&
                     !IsSetupExceptionInitializer( node, model ) && !IsSettingsDiagnosticDefinition( node, model ) )
                {
                    errors.Add( $"{tree.FilePath}: invariant Settings diagnostics are restricted to logs, CLI and the typed setup exception" );
                }
            }

            if ( node is ParameterSyntax { Default: not null } parameter &&
                 model.GetDeclaredSymbol( parameter ) is IParameterSymbol value && IsTextArea( value.Type ) && !IsEntryPoint( parameter ) )
            {
                errors.Add( $"{tree.FilePath}: text arguments must be required" );
            }
        }

        return errors
            .Order( StringComparer.Ordinal )
            .ToArray( );
    }

    private static bool IsCatalogueReference( ISymbol? symbol )
    {
        if ( symbol is IPropertySymbol { Name: "English" or "SimplifiedChinese", IsStatic: true } instance && IsTextArea( instance.ContainingType ) )
        {
            return true;
        }

        var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;

        return type is { } && IsLanguageImplementation( type ) &&
               type.Name.EndsWith( "Text", StringComparison.Ordinal ) &&
               IsTextNamespace( type.ContainingNamespace.ToDisplayString( ) );
    }

    private static bool IsLanguageImplementation( INamedTypeSymbol type ) =>
        type.Name.StartsWith( "English", StringComparison.Ordinal ) || type.Name.StartsWith( "SimplifiedChinese", StringComparison.Ordinal );

    /// <summary>A pattern that a text class with one instance for each language shows only through its methods, for example BadgeFormat.</summary>
    private static bool IsPattern( IPropertySymbol property ) =>
        property.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal &&
        property.Name.EndsWith( "Format", StringComparison.Ordinal ) && IsTextArea( property.ContainingType );

    private static bool IsInsideOwner( SyntaxNode node, SemanticModel model, IPropertySymbol member ) => node
        .Ancestors( )
        .OfType<BaseTypeDeclarationSyntax>( )
        .Any( declaration => SymbolEqualityComparer.Default.Equals( model.GetDeclaredSymbol( declaration ), member.ContainingType ) );

    private static bool IsReadableFontNotice( SyntaxNode node, SemanticModel model, ISymbol? reference )
    {
        // This notice is shown only when CJK glyphs are missing, so its guidance must remain readable in English.
        var referenceType = reference as INamedTypeSymbol ?? reference?.ContainingType;
        var method = node.FirstAncestorOrSelf<MethodDeclarationSyntax>( );
        var owner = method is null ? null : model.GetDeclaredSymbol( method );

        return referenceType?.ToDisplayString( ) == "Wayscriber.Config.EnglishInterfaceFontNoticeText" &&
               owner is { Name: "Take", ContainingType: { } type } && type.ToDisplayString( ) == "Wayscriber.Config.InterfaceFontNotice" &&
               node.SyntaxTree.FilePath.EndsWith( "/Wayscriber.Config/Integration/InterfaceFontNotice.cs", StringComparison.Ordinal );
    }

    private static bool IsRuntimeDefault( SyntaxNode node, ISymbol? symbol )
    {
        var constructor = node.FirstAncestorOrSelf<ConstructorDeclarationSyntax>( );
        var assignment = node.FirstAncestorOrSelf<AssignmentExpressionSyntax>( );

        return symbol is { Name: "English", ContainingType.Name: "UiText" } &&
               constructor?.Identifier.ValueText == "InteractionRuntime" &&
               assignment?.Left is IdentifierNameSyntax { Identifier.ValueText: "UiText" };
    }

    private static bool IsTextArea( ITypeSymbol type ) => type.Name.EndsWith( "Text", StringComparison.Ordinal ) &&
        IsTextNamespace( type.ContainingNamespace.ToDisplayString( ) );

    private static bool IsTextNamespace( string value ) => value is "Wayscriber.Interaction.Localization" or "Wayscriber.Config" or "Wayscriber.Domain" or
        "Wayscriber.App" or "Wayscriber.Configurator" || value.StartsWith( "Wayscriber.Services", StringComparison.Ordinal );

    private static bool IsApplicationComposition( SyntaxNode node, SemanticModel model )
    {
        var method = node.FirstAncestorOrSelf<MethodDeclarationSyntax>( );
        if ( method is null || model.GetDeclaredSymbol( method ) is not { ContainingType: { } type } symbol )
        {
            return false;
        }

        var file = node.SyntaxTree.FilePath;

        var reference = model.GetSymbolInfo( node ).Symbol;
        var referenceType = reference as INamedTypeSymbol ?? reference?.ContainingType;
        if ( IsMacCaptureComposition( type, symbol, referenceType, file ) )
        {
            return true;
        }

        var chinese = reference is { Name: "SimplifiedChinese", IsStatic: true } ||
            referenceType?.Name.StartsWith( "SimplifiedChinese", StringComparison.Ordinal ) == true;
        if ( symbol.Name != (chinese ? "CreateSimplifiedChinese" : "CreateEnglish") )
        {
            return false;
        }

        return type.Name == "ApplicationLanguages" && type.ContainingNamespace.ToDisplayString( ) == "Wayscriber.App" &&
               file.EndsWith( "/Wayscriber.App/Overlay/ApplicationLanguages.cs", StringComparison.Ordinal ) ||
               type.Name == "ConfiguratorLanguages" && type.ContainingNamespace.ToDisplayString( ) == "Wayscriber.Configurator" &&
               file.EndsWith( "/Wayscriber.Configurator/Companion/ConfiguratorLanguages.cs", StringComparison.Ordinal );
    }

    private static bool IsMacCaptureComposition( INamedTypeSymbol owner, ISymbol method, INamedTypeSymbol? catalogue, string file ) =>
        owner.ToDisplayString( ) == "Wayscriber.Config.MacCapturePermissionText" &&
        method.Name == "For" && catalogue?.Name is "EnglishMacCapturePermissionText" or "SimplifiedChineseMacCapturePermissionText" &&
        file.EndsWith( "/Wayscriber.Config/Localization/MacCapturePermissionText.cs", StringComparison.Ordinal );

    private static bool IsCatalogueDefinition( SyntaxNode node, SemanticModel model )
    {
        var declaration = node.Ancestors( ).OfType<BaseTypeDeclarationSyntax>( ).FirstOrDefault( );
        if ( declaration is null || model.GetDeclaredSymbol( declaration ) is not INamedTypeSymbol type ||
             !IsTextNamespace( type.ContainingNamespace.ToDisplayString( ) ) || !type.Name.EndsWith( "Text", StringComparison.Ordinal ) )
        {
            return false;
        }

        return type.Name is "UiText" or "ConfiguratorText" or "WorkerDiagnosticText" or "SessionDiagnosticText" || IsLanguageInstance( node ) ||
               !type.IsAbstract && IsLanguageImplementation( type ) && type.BaseType?.Name.EndsWith( "Text", StringComparison.Ordinal ) == true;
    }

    /// <summary>What sets a text class's own static instance for a language.</summary>
    private static bool IsLanguageInstance( SyntaxNode node )
    {
        var property = node.FirstAncestorOrSelf<PropertyDeclarationSyntax>( );

        return property is { Identifier.ValueText: "English" or "SimplifiedChinese", Initializer: { } initializer } &&
               property.Modifiers.Any( SyntaxKind.StaticKeyword ) && initializer.Contains( node );
    }

    private static bool IsWorkerDiagnostic( ISymbol? symbol ) =>
        symbol is IPropertySymbol { Name: "Diagnostic", ContainingType.Name: "WorkerNotice" } &&
        symbol.ContainingNamespace.ToDisplayString( ) == "Wayscriber.Interaction.Operations";

    private static bool IsBindingDiagnostic( ISymbol? symbol ) =>
        symbol is IMethodSymbol { Name: "FormatDiagnostic", ContainingType.Name: "BindingValidation" or "BindingProblem" } &&
        symbol.ContainingNamespace.ToDisplayString( ) == "Wayscriber.Config";

    private static bool IsSettingsDiagnostic( ISymbol? symbol ) => symbol is IMethodSymbol method &&
        (method.ContainingType.ToDisplayString( ) is "Wayscriber.Config.DocumentDiagnostics" or "Wayscriber.Config.BuildInfoDiagnostics" or
            "Wayscriber.Services.Integration.SetupDiagnostics");

    private static bool IsSetupExceptionInitializer( SyntaxNode node, SemanticModel model )
    {
        var initializer = node.FirstAncestorOrSelf<PrimaryConstructorBaseTypeSyntax>( );
        var declaration = initializer?.FirstAncestorOrSelf<ClassDeclarationSyntax>( );

        return declaration is not null && model.GetDeclaredSymbol( declaration )?.ToDisplayString( ) ==
            "Wayscriber.Services.Integration.SetupException" &&
            node.SyntaxTree.FilePath.EndsWith( "/Wayscriber.Services/Integration/SetupResult.cs", StringComparison.Ordinal );
    }

    private static bool IsSettingsDiagnosticDefinition( SyntaxNode node, SemanticModel model )
    {
        var declaration = node.FirstAncestorOrSelf<MethodDeclarationSyntax>( );
        var method = declaration is null ? null : model.GetDeclaredSymbol( declaration );
        if ( !IsSettingsDiagnostic( method ) )
        {
            return false;
        }

        var file = node.SyntaxTree.FilePath;
        var expected = method!.ContainingType.Name switch
        {
            "DocumentDiagnostics" => "/Wayscriber.Config/Settings/DocumentDiagnostics.cs",
            "BuildInfoDiagnostics" => "/Wayscriber.Config/Integration/BuildInfo.cs",
            _ => "/Wayscriber.Services/Integration/SetupDiagnostics.cs"
        };
        if ( !file.EndsWith( expected, StringComparison.Ordinal ) )
        {
            return false;
        }

        return method.Name is "FormatInvariant" or "ExceptionInvariant" or "FileStateInvariant" or "DetailsInvariant" or "CommitInvariant" or
            "StatusInvariant" or "ProcessFailureInvariant" or "UnsupportedSchema" or "ReadFailed" or "WriteBlocked" or
            "FileIssue" or "Issues" or "Validation";
    }

    private static bool IsCliOwner( string file ) => file.Contains( "/Wayscriber.App/CommandLine/", StringComparison.Ordinal );

    private static bool IsLoggerArgument( SyntaxNode node, SemanticModel model )
    {
        var argument = node.FirstAncestorOrSelf<ArgumentSyntax>( );
        if ( argument?.Parent?.Parent is not InvocationExpressionSyntax call || model.GetSymbolInfo( call ).Symbol is not IMethodSymbol method )
        {
            return false;
        }

        return method.ContainingNamespace.ToDisplayString( ) == "Microsoft.Extensions.Logging" &&
               method.Name is "Log" or "LogTrace" or "LogDebug" or "LogInformation" or "LogWarning" or "LogError" or "LogCritical" ||
               IsStandardErrorWrite( call, method, model );
    }

    private static bool IsStandardErrorWrite( InvocationExpressionSyntax call, IMethodSymbol method, SemanticModel model )
    {
        if ( method.Name != "WriteLineAsync" || call.Expression is not MemberAccessExpressionSyntax member )
        {
            return false;
        }

        return model.GetSymbolInfo( member.Expression ).Symbol is IPropertySymbol
        {
            Name: "Error", ContainingType.Name: "Console", ContainingNamespace.Name: "System"
        };
    }

    private static bool IsEntryPoint( ParameterSyntax parameter )
    {
        var owner = parameter.Parent?.Parent;
        var type = parameter.FirstAncestorOrSelf<TypeDeclarationSyntax>( );

        return owner is ConstructorDeclarationSyntax { Identifier.ValueText: "InteractionRuntime" or "InteractionController" } ||
               owner is MethodDeclarationSyntax { Identifier.ValueText: "ApplyConfiguration" } &&
               type?.Identifier.ValueText is "InteractionRuntime" or "InteractionController";
    }
}
