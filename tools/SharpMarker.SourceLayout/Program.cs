using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

foreach ( var file in args.SelectMany( EnumerateSourceFiles ) )
{
    var original = File.ReadAllText( file );

    var root = CSharpSyntaxTree
        .ParseText( original )
        .GetRoot( );

    root = new Braces( ).Visit( new StringChunks( ).Visit( root )! )!.NormalizeWhitespace( );
    var source = root.ToFullString( );
    for ( var pass = 0; pass < 100; pass++ )
    {
        var tree = CSharpSyntaxTree.ParseText( source );
        var syntax = tree.GetRoot( );
        var text = tree.GetText( );
        var changes = new List<TextChange>( );
        foreach ( var line in text.Lines.Where( line => line.Span.Length > 160 ) )
        {
            var indentation = line.ToString( )
                                  .Length -
                              line
                                  .ToString( )
                                  .TrimStart( ).Length;

            if ( line
                .ToString( )
                .TrimStart( )
                .StartsWith( "//", StringComparison.Ordinal ) )
            {
                var cut = line
                    .ToString( )
                    .LastIndexOf( ' ', 140 );

                if ( cut > indentation + 5 )
                {
                    var prefix = line
                        .ToString( )
                        .TrimStart( )
                        .StartsWith( "///", StringComparison.Ordinal )
                        ? "/// "
                        : "// ";

                    changes.Add( new( new TextSpan( line.Start + cut, 1 ), "\n" + new string( ' ', indentation ) + prefix ) );
                }

                continue;
            }

            var token = syntax
                .DescendantTokens( )
                .LastOrDefault( token => token.SpanStart >= line.Start &&
                                         token.Span.End < line.Start + 145 &&
                                         token.Span.End > line.Start + indentation + 8 &&
                                         token.Kind( ) is SyntaxKind.CommaToken
                                             or SyntaxKind.EqualsGreaterThanToken
                                             or SyntaxKind.PlusToken
                                             or SyntaxKind.CloseParenToken
                                             or SyntaxKind.EqualsToken
                                             or SyntaxKind.DotToken
                                             or SyntaxKind.OpenParenToken );

            if ( token.RawKind != 0 )
            {
                changes.Add( new( new TextSpan( token.Span.End, 0 ), "\n" + new string( ' ', Math.Min( 32, indentation + 4 ) ) ) );
            }
        }

        if ( changes.Count == 0 )
        {
            break;
        }

        source = text
            .WithChanges( changes )
            .ToString( );
    }

    var layout = CSharpSyntaxTree.ParseText( source );
    var lines = layout.GetText( );
    var spacing = new HashSet<int>( );
    foreach ( var node in layout
                 .GetRoot( )
                 .DescendantNodesAndSelf( ) )
    {
        if ( node is not EnumDeclarationSyntax )
        {
            var members = node
                .ChildNodes( )
                .OfType<MemberDeclarationSyntax>( )
                .ToArray( );

            for ( var i = 1; i < members.Length; i++ )
            {
                SpaceAfter( members[i - 1], members[i] );
            }
        }

        var statements = node
            .ChildNodes( )
            .OfType<StatementSyntax>( )
            .ToArray( );

        for ( var i = 1; i < statements.Length; i++ )
        {
            if ( statements[i - 1] is IfStatementSyntax )
            {
                SpaceAfter( statements[i - 1], statements[i] );
            }
        }
    }

    var output = lines
        .WithChanges( spacing.Select( position => new TextChange( new TextSpan( position, 0 ), "\n" ) ) )
        .ToString( );

    // Preserve conforming SDK files that the SDK would otherwise rewrite on the next build.
    if ( NormalizeLineEndingsAndTrailingWhitespace( original ) != NormalizeLineEndingsAndTrailingWhitespace( output ) )
    {
        File.WriteAllText( file, output );
    }

    void SpaceAfter( SyntaxNode before, SyntaxNode after )
    {
        var end = lines.Lines.GetLineFromPosition( before.Span.End ).LineNumber;

        var next = lines.Lines.GetLineFromPosition( after.SpanStart ).LineNumber;

        if ( Enumerable
            .Range( end + 1, Math.Max( 0, next - end - 1 ) )
            .Any( line => string.IsNullOrWhiteSpace( lines
                .Lines[line]
                .ToString( ) ) ) )
        {
            return;
        }

        var first = after
            .GetLeadingTrivia( )
            .FirstOrDefault( trivia => !string.IsNullOrWhiteSpace( trivia.ToString( ) ) );

        spacing.Add( lines.Lines.GetLineFromPosition( first.RawKind == 0 ? after.SpanStart : first.SpanStart )
            .Start );
    }
}

static IEnumerable<string> EnumerateSourceFiles( string path )
{
    if ( Directory.Exists( path ) )
    {
        return Directory.EnumerateFiles( path, "*.cs", SearchOption.AllDirectories );
    }

    return [path];
}

static string NormalizeLineEndingsAndTrailingWhitespace( string source )
{
    return source
        .ReplaceLineEndings( )
        .TrimEnd( );
}

internal sealed class Braces : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitIfStatement( IfStatementSyntax node ) =>
        base.VisitIfStatement( node.WithStatement( Block( node.Statement ) ) );

    public override SyntaxNode? VisitElseClause( ElseClauseSyntax node ) =>
        base.VisitElseClause( node.WithStatement( node.Statement is IfStatementSyntax ? node.Statement : Block( node.Statement ) ) );

    public override SyntaxNode? VisitForStatement( ForStatementSyntax node ) => base.VisitForStatement( node.WithStatement( Block( node.Statement ) ) );

    public override SyntaxNode? VisitForEachStatement( ForEachStatementSyntax node ) =>
        base.VisitForEachStatement( node.WithStatement( Block( node.Statement ) ) );

    public override SyntaxNode? VisitWhileStatement( WhileStatementSyntax node ) =>
        base.VisitWhileStatement( node.WithStatement( Block( node.Statement ) ) );

    public override SyntaxNode? VisitDoStatement( DoStatementSyntax node ) => base.VisitDoStatement( node.WithStatement( Block( node.Statement ) ) );

    public override SyntaxNode? VisitUsingStatement( UsingStatementSyntax node ) => base.VisitUsingStatement( node.WithStatement( Block( node.Statement ) ) );

    public override SyntaxNode? VisitLockStatement( LockStatementSyntax node ) => base.VisitLockStatement( node.WithStatement( Block( node.Statement ) ) );

    public override SyntaxNode? VisitFixedStatement( FixedStatementSyntax node ) => base.VisitFixedStatement( node.WithStatement( Block( node.Statement ) ) );

    public override SyntaxNode? VisitForEachVariableStatement( ForEachVariableStatementSyntax node ) =>
        base.VisitForEachVariableStatement( node.WithStatement( Block( node.Statement ) ) );

    private static BlockSyntax Block( StatementSyntax statement ) => statement as BlockSyntax ?? SyntaxFactory.Block( statement );
}

internal sealed class StringChunks : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitLiteralExpression( LiteralExpressionSyntax node )
    {
        if ( !node.IsKind( SyntaxKind.StringLiteralExpression ) || node.Token.Text.Length < 100 )
        {
            return base.VisitLiteralExpression( node );
        }

        var value = node.Token.ValueText;
        ExpressionSyntax? expression = null;
        for ( var start = 0; start < value.Length; start += 40 )
        {
            var part = SyntaxFactory.LiteralExpression( SyntaxKind.StringLiteralExpression,
                SyntaxFactory.Literal( value.Substring( start, Math.Min( 40, value.Length - start ) ) ) );

            expression = expression is null ? part : SyntaxFactory.BinaryExpression( SyntaxKind.AddExpression, expression, part );
        }

        return SyntaxFactory
            .ParenthesizedExpression( expression! )
            .WithTriviaFrom( node );
    }
}
