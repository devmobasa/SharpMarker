using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

SourceLayoutFormatter.FormatAll( args );

file static class SourceLayoutFormatter
{
    internal static void FormatAll( string[] paths )
    {
        var files = paths
            .SelectMany( EnumerateSourceFiles )
            .Select( Path.GetFullPath )
            .Distinct( StringComparer.Ordinal )
            .ToArray( );

        if ( files.Length <= 1 )
        {
            foreach ( var file in files )
            {
                FormatFile( file );
            }
        }
        else
        {
            Parallel.ForEach( files, FormatFile );
        }
    }

    private static void FormatFile( string file )
    {
        var original = File.ReadAllText( file );

        var root = CSharpSyntaxTree
            .ParseText( original )
            .GetRoot( );

        root = new Braces( ).Visit( new StringChunks( ).Visit( root )! )!.NormalizeWhitespace( );
        var source = root.ToFullString( );
        var tree = CSharpSyntaxTree.ParseText( source );
        var text = tree.GetText( );
        for ( var pass = 0; pass < LayoutLimits.MaxWrapPasses; pass++ )
        {
            if ( !HasLongLine( text ) )
            {
                break;
            }

            var changes = CollectLineWrapChanges( tree.GetRoot( ), text );
            if ( changes.Count == 0 )
            {
                break;
            }

            source = text
                .WithChanges( changes )
                .ToString( );

            tree = CSharpSyntaxTree.ParseText( source );
            text = tree.GetText( );
        }

        var spacing = CollectSpacingPositions( tree.GetRoot( ), text );

        var output = text
            .WithChanges( spacing.Select( position => new TextChange( new TextSpan( position, 0 ), "\n" ) ) )
            .ToString( );

        // Preserve conforming SDK files that the SDK would otherwise rewrite on the next build.
        if ( NormalizeLineEndingsAndTrailingWhitespace( original ) != NormalizeLineEndingsAndTrailingWhitespace( output ) )
        {
            File.WriteAllText( file, output );
        }
    }

    private static bool HasLongLine( SourceText text )
    {
        foreach ( var line in text.Lines )
        {
            if ( line.Span.Length > LayoutLimits.MaxLineLength )
            {
                return true;
            }
        }

        return false;
    }

    private static List<TextChange> CollectLineWrapChanges( SyntaxNode syntax, SourceText text )
    {
        var changes = new List<TextChange>( );
        foreach ( var line in text.Lines )
        {
            if ( line.Span.Length <= LayoutLimits.MaxLineLength )
            {
                continue;
            }

            var content = line.ToString( );
            var trimmed = content.TrimStart( );
            var indentation = content.Length - trimmed.Length;
            if ( trimmed.StartsWith( "//", StringComparison.Ordinal ) )
            {
                AddCommentWrapChanges( changes, line.Start, content, trimmed, indentation );

                continue;
            }

            AddCodeWrapChanges( changes, syntax, line.Start, line.End, indentation );
        }

        return changes;
    }

    private static void AddCommentWrapChanges( List<TextChange> changes, int lineStart, string content, string trimmed, int indentation )
    {
        var prefix = trimmed.StartsWith( "///", StringComparison.Ordinal ) ? "/// " : "// ";
        var indentText = new string( ' ', indentation );
        var segmentStart = 0;
        while ( content.Length - segmentStart > LayoutLimits.MaxLineLength )
        {
            var maxLength = segmentStart == 0 ? LayoutLimits.CommentWrapColumn : LayoutLimits.CommentWrapColumn - indentation - prefix.Length;
            var minOffset = segmentStart == 0 ? indentation + LayoutLimits.CommentMinCutOffset : LayoutLimits.CommentMinCutOffset;
            var limit = Math.Min( content.Length - 1, segmentStart + maxLength );
            var minCut = segmentStart + minOffset;
            if ( limit <= minCut )
            {
                return;
            }

            var cut = content.LastIndexOf( ' ', limit, limit - minCut );
            if ( cut <= minCut )
            {
                return;
            }

            changes.Add( new( new TextSpan( lineStart + cut, 1 ), "\n" + indentText + prefix ) );
            segmentStart = cut + 1;
        }
    }

    private static void AddCodeWrapChanges( List<TextChange> changes, SyntaxNode syntax, int lineStart, int lineEnd, int indentation )
    {
        var searchSpan = new TextSpan( lineStart, lineEnd - lineStart );
        var segmentStart = lineStart;
        var segmentIndent = indentation;
        var nextIndent = Math.Min( LayoutLimits.MaxWrapIndent, indentation + LayoutLimits.WrapIndentStep );
        SyntaxToken lastGood = default;

        foreach ( var token in syntax.DescendantTokens( searchSpan ) )
        {
            if ( token.SpanStart < segmentStart || !IsWrapTokenKind( token.Kind( ) ) )
            {
                continue;
            }

            var prefixWidth = segmentStart == lineStart ? 0 : segmentIndent;
            var tokenEndColumn = prefixWidth + (token.Span.End - segmentStart);
            if ( tokenEndColumn >= LayoutLimits.TokenWrapEndOffset )
            {
                if ( lastGood.RawKind == 0 )
                {
                    break;
                }

                EmitCodeWrap( changes, lastGood.Span.End, nextIndent );
                segmentStart = lastGood.Span.End;
                segmentIndent = nextIndent;
                nextIndent = Math.Min( LayoutLimits.MaxWrapIndent, nextIndent + LayoutLimits.WrapIndentStep );
                lastGood = default;

                if ( segmentIndent + (lineEnd - segmentStart) <= LayoutLimits.MaxLineLength )
                {
                    return;
                }

                prefixWidth = segmentIndent;
                tokenEndColumn = prefixWidth + (token.Span.End - segmentStart);
            }

            var minColumn = segmentIndent + LayoutLimits.TokenWrapMinOffset;
            if ( tokenEndColumn > minColumn && tokenEndColumn < LayoutLimits.TokenWrapEndOffset )
            {
                lastGood = token;
            }
        }

        if ( lastGood.RawKind != 0 )
        {
            EmitCodeWrap( changes, lastGood.Span.End, nextIndent );
        }
    }

    private static void EmitCodeWrap( List<TextChange> changes, int position, int nextIndent ) =>
        changes.Add( new( new TextSpan( position, 0 ), "\n" + new string( ' ', nextIndent ) ) );

    private static bool IsWrapTokenKind( SyntaxKind kind ) => kind is SyntaxKind.CommaToken
        or SyntaxKind.EqualsGreaterThanToken
        or SyntaxKind.PlusToken
        or SyntaxKind.CloseParenToken
        or SyntaxKind.EqualsToken
        or SyntaxKind.DotToken
        or SyntaxKind.OpenParenToken;

    private static HashSet<int> CollectSpacingPositions( SyntaxNode root, SourceText lines )
    {
        var spacing = new HashSet<int>( );
        foreach ( var node in root.DescendantNodesAndSelf( ) )
        {
            var checkMembers = node is not EnumDeclarationSyntax;
            MemberDeclarationSyntax? previousMember = null;
            StatementSyntax? previousStatement = null;
            foreach ( var child in node.ChildNodes( ) )
            {
                if ( checkMembers && child is MemberDeclarationSyntax member )
                {
                    if ( previousMember is not null )
                    {
                        AddSpacingAfter( lines, spacing, previousMember, member );
                    }

                    previousMember = member;
                }

                if ( child is StatementSyntax statement )
                {
                    if ( previousStatement is IfStatementSyntax )
                    {
                        AddSpacingAfter( lines, spacing, previousStatement, statement );
                    }

                    previousStatement = statement;
                }
            }
        }

        return spacing;
    }

    private static void AddSpacingAfter( SourceText lines, HashSet<int> spacing, SyntaxNode before, SyntaxNode after )
    {
        var end = lines.Lines.GetLineFromPosition( before.Span.End ).LineNumber;
        var next = lines.Lines.GetLineFromPosition( after.SpanStart ).LineNumber;
        for ( var line = end + 1; line < next; line++ )
        {
            if ( string.IsNullOrWhiteSpace( lines.Lines[line].ToString( ) ) )
            {
                return;
            }
        }

        var first = after
            .GetLeadingTrivia( )
            .FirstOrDefault( trivia => !string.IsNullOrWhiteSpace( trivia.ToString( ) ) );

        var anchor = first.RawKind == 0 ? after.SpanStart : first.SpanStart;
        spacing.Add( lines.Lines.GetLineFromPosition( anchor ).Start );
    }

    private static IEnumerable<string> EnumerateSourceFiles( string path )
    {
        if ( Directory.Exists( path ) )
        {
            return Directory.EnumerateFiles( path, "*.cs", SearchOption.AllDirectories );
        }

        return [path];
    }

    private static string NormalizeLineEndingsAndTrailingWhitespace( string source )
    {
        return source
            .ReplaceLineEndings( )
            .TrimEnd( );
    }
}

file static class LayoutLimits
{
    internal const int CommentMinCutOffset = 5;

    internal const int CommentWrapColumn = 140;

    internal const int MaxLineLength = 160;

    internal const int MaxWrapIndent = 32;

    internal const int MaxWrapPasses = 100;

    internal const int MinStringLiteralLength = 100;

    internal const int StringChunkLength = 40;

    internal const int TokenWrapEndOffset = 145;

    internal const int TokenWrapMinOffset = 8;

    internal const int WrapIndentStep = 4;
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
        if ( !node.IsKind( SyntaxKind.StringLiteralExpression ) || node.Token.Text.Length < LayoutLimits.MinStringLiteralLength )
        {
            return base.VisitLiteralExpression( node );
        }

        var value = node.Token.ValueText;
        ExpressionSyntax? expression = null;
        for ( var start = 0; start < value.Length; start += LayoutLimits.StringChunkLength )
        {
            var chunkLength = Math.Min( LayoutLimits.StringChunkLength, value.Length - start );
            var part = SyntaxFactory.LiteralExpression( SyntaxKind.StringLiteralExpression,
                SyntaxFactory.Literal( value.Substring( start, chunkLength ) ) );

            expression = expression is null ? part : SyntaxFactory.BinaryExpression( SyntaxKind.AddExpression, expression, part );
        }

        return SyntaxFactory
            .ParenthesizedExpression( expression! )
            .WithTriviaFrom( node );
    }
}
