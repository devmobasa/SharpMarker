using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Tooling;

/// <summary>A conservative syntax inventory. Every nonempty C# string needs extraction or an explicit non-UI review.</summary>
public static class StringInventory
{
    public sealed record Entry( string File, int Line, int Column, string Surface, string Kind, string Key, string Text, bool Allowed )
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

        var allowed = ReadAllowList( allowList );
        var entries = CollectEntries( root, source, allowed );
        var stale = StaleKeys( entries, allowed );

        return new( entries, Counts( entries ), stale );
    }

    private static Entry[] CollectEntries( string root, string source, IReadOnlySet<string> allowed ) => HostFolders( root )
        .Prepend( source )
        .SelectMany( SourceFiles )
        .SelectMany( file => ReadConfigurations( root, file, allowed ) )
        .OrderBy( entry => entry.File, StringComparer.Ordinal )
        .ThenBy( entry => entry.Line )
        .ThenBy( entry => entry.Column )
        .ThenBy( entry => entry.Key, StringComparer.Ordinal )
        .ToArray( );

    private static string[] StaleKeys( Entry[] entries, IReadOnlySet<string> allowed )
    {
        var keys = entries
            .Select( entry => entry.Key )
            .ToHashSet( StringComparer.Ordinal );

        return allowed
            .Except( keys, StringComparer.Ordinal )
            .Order( StringComparer.Ordinal )
            .ToArray( );
    }

    /// <summary>The macOS and Windows apps, which ship although their sources are outside src/. Their tests and the experiments are left out.</summary>
    private static IEnumerable<string> HostFolders( string root ) => LocalNames.HostFolders
        .Select( folder => Path.Combine( root, LocalNames.Spikes, folder ) )
        .Where( Directory.Exists );

    private static IEnumerable<string> SourceFiles( string source ) => Directory
        .EnumerateFiles( source, LocalNames.CSharpGlob, SearchOption.AllDirectories )
        .Where( file => !file
            .Split( Path.DirectorySeparatorChar )
            .Any( part => part is LocalNames.Bin or LocalNames.Obj ) );

    /// <summary>
    /// The literals of one file under <paramref name="root"/>, keyed as if the file were at <paramref name="asPath"/>. A key includes
    /// the file's path, so the keys a moved file had come from reading it at its new place as if it were still at its old one.
    /// </summary>
    public static IReadOnlyList<Entry> FileEntries( string root, string file, string asPath )
    {
        var none = new HashSet<string>( StringComparer.Ordinal );

        return ReadConfigurations( root, Path.Combine( root, file ), asPath, none )
            .OrderBy( entry => entry.Line )
            .ThenBy( entry => entry.Column )
            .ThenBy( entry => entry.Key, StringComparer.Ordinal )
            .ToArray( );
    }

    private static IEnumerable<Entry> ReadConfigurations( string root, string file, IReadOnlySet<string> allowed ) =>
        ReadConfigurations( root, file, RelativePath( root, file ), allowed );

    private static IEnumerable<Entry> ReadConfigurations( string root, string file, string relative, IReadOnlySet<string> allowed ) =>
        ReadEntries( root, file, relative, allowed, false )
            .Concat( ReadEntries( root, file, relative, allowed, true ) )
            .Distinct( );

    private static string RelativePath( string root, string file ) => Path
        .GetRelativePath( root, file )
        .Replace( '\\', '/' );

    private static IEnumerable<Entry> ReadEntries( string root, string file, string relative, IReadOnlySet<string> allowed, bool diagnostics )
    {
        var symbols = diagnostics ? new[] { LocalNames.Diagnostics } : [];
        var options = new CSharpParseOptions( LanguageVersion.Preview, preprocessorSymbols: symbols );
        var tree = CSharpSyntaxTree.ParseText( File.ReadAllText( file ), options, file );
        var errors = tree
            .GetDiagnostics( )
            .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error )
            .ToArray( );
        if ( errors.Length != 0 )
        {
            throw new InvalidDataException( $"Inventory cannot parse {Path.GetRelativePath( root, file )}: {errors[0]}" );
        }

        RefuseUnknownConditions( tree );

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

            yield return new( relative, line, position.Character + 1, Surface( relative ), kind, key, text,
                allowed.Contains( key ) || classification is not null )
            { Classification = classification };
        }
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

    private static void RefuseUnknownConditions( SyntaxTree tree )
    {
        var conditions = tree
            .GetRoot( )
            .DescendantTrivia( descendIntoTrivia: true )
            .Select( trivia => trivia.GetStructure( ) )
            .Where( node => node is IfDirectiveTriviaSyntax or ElifDirectiveTriviaSyntax )
            .SelectMany( node => node!
                .DescendantNodes( )
                .OfType<IdentifierNameSyntax>( ) );

        if ( conditions.Any( condition => condition.Identifier.ValueText != LocalNames.Diagnostics ) )
        {
            throw new InvalidDataException( "Inventory needs an explicit scan configuration for this preprocessor condition: " + tree.FilePath );
        }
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

    private static HashSet<string> ReadAllowList( string? file )
    {
        var keys = new HashSet<string>( StringComparer.Ordinal );
        if ( file is null )
        {
            return keys;
        }

        foreach ( var line in File
                     .ReadLines( file )
                     .Where( line => !string.IsNullOrWhiteSpace( line ) && !line.StartsWith( '#' ) ) )
        {
            var fields = line.Split( '\t', 2 );
            if ( fields.Length != 2 || fields[0].Length != LocalNames.Sha256Characters || string.IsNullOrWhiteSpace( fields[1] ) ||
                 !fields[0].All( char.IsAsciiHexDigit ) || !keys.Add( fields[0] ) )
            {
                throw new InvalidDataException( "Allow-list entries must be unique SHA-256 keys, a tab and a non-UI reason." );
            }
        }

        return keys;
    }
}

file static class LocalNames
{
    internal const string Source = "src";

    internal const string Spikes = "spikes";

    internal static readonly string[] HostFolders = ["DesktopPreview", "DesktopPreview.Mac", "WindowsProof", "WindowsLauncher"];

    internal const string Diagnostics = "WAYSCRIBER_DIAGNOSTICS";

    internal const string CSharpGlob = "*.cs";

    internal const string Bin = "bin";

    internal const string Obj = "obj";

    internal const string TopLevel = "top-level";

    internal const string ProjectPrefix = "SharpMarker.";

    internal const string RootSurface = "root";

    internal const int RootFileParts = 3;

    internal const int Sha256Characters = 64;

    internal const string Literal = "literal";

    internal const string Interpolated = "interpolated";

    internal const string Concatenated = "concatenated";

    internal const string ConcatenatedInterpolated = "concatenated+interpolated";
}
