using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wayscriber.Tooling;

/// <summary>A conservative syntax inventory. Every nonempty C# string needs extraction or an explicit non-UI review.</summary>
public static class StringInventory
{
    public sealed record Entry( string File, string Type, int Line, int Column, string Surface, string Kind, string Key, string Text, bool Allowed )
    {
        public string? Classification { get; init; }
    }

    public sealed record SurfaceCount( string Surface, int Occurrences, int Unique, int Unreviewed );

    public sealed record Report( IReadOnlyList<Entry> Entries, IReadOnlyList<SurfaceCount> Surfaces, IReadOnlyList<string> StaleAllowList )
    {
        public bool HasUnreviewed => StaleAllowList.Count != 0 || Entries.Any( entry => !entry.Allowed );
    }

    public static Report Scan( string root, string? allowList = null )
    {
        var source = Path.Combine( root, LocalNames.Source );
        if ( !Directory.Exists( source ) )
        {
            throw new ArgumentException( "Inventory root must contain src/." );
        }

        var allowed = AllowListRow.Read( allowList );
        var entries = CollectEntries( root, source, allowed );
        var stale = StaleRows( entries, allowed );

        return new( entries, Counts( entries ), stale );
    }

    private static Entry[] CollectEntries( string root, string source, IReadOnlySet<AllowListRow> allowed )
    {
        var files = SourceFiles( source )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        var results = new (Entry[] Entries, Exception? Error)[files.Length];
        Parallel.For( 0, files.Length, index =>
        {
            try
            {
                results[index] = (ReadConfigurations( root, files[index], allowed ), null);
            }
            catch ( Exception error )
            {
                results[index] = ([], error);
            }
        } );

        foreach ( var result in results )
        {
            if ( result.Error is not null )
            {
                ExceptionDispatchInfo
                    .Capture( result.Error )
                    .Throw( );
            }
        }

        return results
            .SelectMany( result => result.Entries )
            .OrderBy( entry => entry.File, StringComparer.Ordinal )
            .ThenBy( entry => entry.Line )
            .ThenBy( entry => entry.Column )
            .ThenBy( entry => entry.Key, StringComparer.Ordinal )
            .ToArray( );
    }

    /// <summary>The rows that review nothing, because no string matches the row or a rule covers every string that does.</summary>
    private static string[] StaleRows( Entry[] entries, IReadOnlySet<AllowListRow> allowed )
    {
        var needed = entries
            .Where( entry => entry.Classification is null )
            .Select( AllowListRow.Of )
            .ToHashSet( );

        return allowed
            .Except( needed )
            .Select( row => row.ToString( ) )
            .Order( StringComparer.Ordinal )
            .ToArray( );
    }

    private static IEnumerable<string> SourceFiles( string source ) => Directory
        .EnumerateFiles( source, LocalNames.CSharpGlob, SearchOption.AllDirectories )
        .Where( file => !file
            .Split( Path.DirectorySeparatorChar )
            .Any( part => part is LocalNames.Bin or LocalNames.Obj ) );

    /// <summary>The literals of one file under <paramref name="root"/>, reviewed by the rows of <paramref name="allowList"/> and the rules.</summary>
    public static IReadOnlyList<Entry> FileEntries( string root, string file, string? allowList = null ) =>
        ReadConfigurations( root, Path.Combine( root, file ), AllowListRow.Read( allowList ) )
            .OrderBy( entry => entry.Line )
            .ThenBy( entry => entry.Column )
            .ThenBy( entry => entry.Key, StringComparer.Ordinal )
            .ToArray( );

    private static Entry[] ReadConfigurations( string root, string file, IReadOnlySet<AllowListRow> allowed )
    {
        var sourceText = File.ReadAllText( file );
        var release = ReadEntries( root, file, sourceText, allowed, diagnostics: false, out var hasConditions );
        if ( !hasConditions )
        {
            return release;
        }

        var diagnostic = ReadEntries( root, file, sourceText, allowed, diagnostics: true, out _ );

        return release
            .Concat( diagnostic )
            .Distinct( )
            .ToArray( );
    }

    private static string RelativePath( string root, string file ) => Path
        .GetRelativePath( root, file )
        .Replace( '\\', '/' );

    private static Entry[] ReadEntries( string root, string file, string sourceText, IReadOnlySet<AllowListRow> allowed, bool diagnostics,
        out bool hasConditions )
    {
        var relative = RelativePath( root, file );
        var symbols = diagnostics ? new[] { LocalNames.Diagnostics } : [];
        var options = new CSharpParseOptions( LanguageVersion.Preview, preprocessorSymbols: symbols );
        var tree = CSharpSyntaxTree.ParseText( sourceText, options, file );
        var errors = tree
            .GetDiagnostics( )
            .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error )
            .ToArray( );

        if ( errors.Length != 0 )
        {
            throw new InvalidDataException( $"Inventory cannot parse {Path.GetRelativePath( root, file )}: {errors[0]}" );
        }

        hasConditions = ScanPreprocessorConditions( tree );

        var entries = new List<Entry>( );
        foreach ( var expression in StringRoots( tree ) )
        {
            var text = StringText( expression );
            if ( text.Length == 0 )
            {
                continue;
            }

            var type = EnclosingType( expression );
            var kind = Kind( expression );
            var key = Fingerprint( relative, type, kind, text );
            var position = expression
                .GetLocation( )
                .GetLineSpan( ).StartLinePosition;
            var line = position.Line + 1;

            var classification = InventoryClassification.Reason( expression, relative );

            var entry = new Entry( relative, type, line, position.Character + 1, Surface( relative ), kind, key, text, classification is not null )
            {
                Classification = classification
            };

            entries.Add( entry with { Allowed = entry.Allowed || allowed.Contains( AllowListRow.Of( entry ) ) } );
        }

        return entries.ToArray( );
    }

    private static IEnumerable<ExpressionSyntax> StringRoots( SyntaxTree tree ) => tree
        .GetRoot( )
        .DescendantNodes( )
        .OfType<ExpressionSyntax>( )
        .Where( IsStringRoot );

    private static string EnclosingType( ExpressionSyntax expression ) => expression
        .Ancestors( )
        .OfType<TypeDeclarationSyntax>( )
        .FirstOrDefault( )
        ?.Identifier.ValueText ?? LocalNames.TopLevel;

    private static bool ScanPreprocessorConditions( SyntaxTree tree )
    {
        var root = tree.GetRoot( );
        if ( !root.ContainsDirectives )
        {
            return false;
        }

        var hasConditions = false;
        foreach ( var trivia in root.DescendantTrivia( descendIntoTrivia: true ) )
        {
            var structure = trivia.GetStructure( );
            if ( structure is not (IfDirectiveTriviaSyntax or ElifDirectiveTriviaSyntax) )
            {
                continue;
            }

            hasConditions = true;
            var hasUnknown = structure
                .DescendantNodes( )
                .OfType<IdentifierNameSyntax>( )
                .Any( condition => condition.Identifier.ValueText != LocalNames.Diagnostics );

            if ( hasUnknown )
            {
                throw new InvalidDataException( "Inventory needs an explicit scan configuration for this preprocessor condition: " + tree.FilePath );
            }
        }

        return hasConditions;
    }

    private static bool IsStringRoot( ExpressionSyntax node )
    {
        if ( !IsStringLeaf( node ) && node is not BinaryExpressionSyntax { RawKind: ( int ) SyntaxKind.AddExpression } )
        {
            return false;
        }

        if ( node
            .Ancestors( )
            .Any( IsStringContainer ) )
        {
            return false;
        }

        return node is not BinaryExpressionSyntax || node
            .DescendantNodes( )
            .Any( IsStringLeaf );
    }

    private static bool IsStringContainer( SyntaxNode node ) => node is InterpolatedStringExpressionSyntax ||
        node is BinaryExpressionSyntax { RawKind: ( int ) SyntaxKind.AddExpression };

    private static bool IsStringLeaf( SyntaxNode node ) => node is InterpolatedStringExpressionSyntax ||
        node is LiteralExpressionSyntax { RawKind: ( int ) SyntaxKind.StringLiteralExpression or ( int ) SyntaxKind.Utf8StringLiteralExpression };

    private static string StringText( ExpressionSyntax node )
    {
        if ( node is LiteralExpressionSyntax literal )
        {
            return literal.Token.ValueText;
        }

        // Preserve expressions and placeholders rather than guessing their runtime values.
        return node
            .WithoutTrivia( )
            .NormalizeWhitespace( )
            .ToFullString( );
    }

    private static string Kind( ExpressionSyntax node )
    {
        if ( node is BinaryExpressionSyntax )
        {
            if ( node
                .DescendantNodes( )
                .Any( child => child is InterpolatedStringExpressionSyntax ) )
            {
                return LocalNames.ConcatenatedInterpolated;
            }

            return LocalNames.Concatenated;
        }

        return node is InterpolatedStringExpressionSyntax ? LocalNames.Interpolated : LocalNames.Literal;
    }

    private static string Surface( string file )
    {
        var parts = file.Split( '/' );
        var project = parts[1].Replace( LocalNames.ProjectPrefix, "", StringComparison.Ordinal );

        return project + "/" + (parts.Length > LocalNames.RootFileParts ? parts[2] : LocalNames.RootSurface);
    }

    private static string Fingerprint( string file, string type, string kind, string text )
    {
        var identity = string.Join( '\n', file, type, kind, text );

        return Convert.ToHexStringLower( SHA256.HashData( Encoding.UTF8.GetBytes( identity ) ) );
    }

    private static SurfaceCount[] Counts( IEnumerable<Entry> entries ) => entries
        .GroupBy( entry => entry.Surface, StringComparer.Ordinal )
        .OrderBy( group => group.Key, StringComparer.Ordinal )
        .Select( group => new SurfaceCount( group.Key, group.Count( ), UniqueCount( group ), group.Count( entry => !entry.Allowed ) ) )
        .ToArray( );

    private static int UniqueCount( IEnumerable<Entry> entries ) => entries
        .Select( entry => (entry.Kind, entry.Text) )
        .Distinct( )
        .Count( );
}

file static class LocalNames
{
    internal const string Source = "src";

    internal const string Diagnostics = "WAYSCRIBER_DIAGNOSTICS";

    internal const string CSharpGlob = "*.cs";

    internal const string Bin = "bin";

    internal const string Obj = "obj";

    internal const string TopLevel = "top-level";

    internal const string ProjectPrefix = "Wayscriber.";

    internal const string RootSurface = "root";

    internal const int RootFileParts = 3;

    internal const string Literal = "literal";

    internal const string Interpolated = "interpolated";

    internal const string Concatenated = "concatenated";

    internal const string ConcatenatedInterpolated = "concatenated+interpolated";
}
